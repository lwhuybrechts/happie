using System.Text.Json;
using Azure.Data.Tables;
using Happie.Shared.Contracts;
using Microsoft.Playwright;

namespace Happie.E2ETests.Infrastructure;

/// <summary>
/// Starts everything the end-to-end tests need once per test run: Azurite, the Functions API and the Blazor dev server
/// (each only when it is not already running), a seeded household with long lists, and a headless Chromium.
/// </summary>
public sealed class HappieAppFixture : IAsyncLifetime
{
    /// <summary>The address of the Blazor dev server.</summary>
    public const string WebUrl = "http://localhost:5195";

    /// <summary>The prefix of the saved dishes that make the saved dish list long.</summary>
    public const string SavedDishPrefix = "E2E dish";

    /// <summary>The prefix of the guests that make the guest list long.</summary>
    public const string GuestPrefix = "E2E guest";

    /// <summary>The connection string of the local Azurite storage emulator.</summary>
    public const string StorageConnectionString = "UseDevelopmentStorage=true";

    /// <summary>The ID of the seeded test household.</summary>
    public const string HouseholdId = "00000000-0000-0000-0000-000000000001";

    /// <summary>The ID of the seeded housemate Alice.</summary>
    public const string AliceId = "00000000-0000-0000-0000-000000000002";

    /// <summary>The ID of the seeded housemate Bob.</summary>
    public const string BobId = "00000000-0000-0000-0000-000000000003";

    /// <summary>The password of the seeded test household.</summary>
    public const string HouseholdPassword = "happie";

    // Sets English on every page load, unless a screenshot state switched the language and stored the keepLocale flag for this tab.
    private const string LocaleScript = "if (!sessionStorage.getItem('keepLocale')) localStorage.setItem('locale', 'en');";

    private const int AzuritePort = 10002;
    private const int ApiPort = 7071;
    private const int WebPort = 5195;
    private const string ApiUrl = "http://localhost:7071/api/";
    private const int LongListLength = 25;

    private readonly List<ManagedProcess> _startedProcesses = [];
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private string _repositoryRoot = string.Empty;

    /// <summary>The folder that holds Happie.slnx.</summary>
    public string RepositoryRoot => _repositoryRoot;

    /// <summary>The logged-in state placed in the browser before each test.</summary>
    public E2ESession Session { get; private set; } = new(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);

    /// <summary>The API client, signed in as the seeded housemate.</summary>
    public HappieApiClient Api { get; private set; } = new(ApiUrl);

    public async ValueTask InitializeAsync()
    {
        _repositoryRoot = FindRepositoryRoot();

        await EnsureRunningAsync(AzuritePort, "azurite", "--silent", _repositoryRoot, TimeSpan.FromSeconds(30));
        SeedHousehold();
        await EnsureRunningAsync(ApiPort, "func", "start", Path.Combine(_repositoryRoot, "Happie.Api"), TimeSpan.FromMinutes(3));
        await EnsureRunningAsync(
            WebPort,
            "dotnet",
            $"run --project Happie.Web --no-launch-profile --urls {WebUrl}",
            _repositoryRoot,
            TimeSpan.FromMinutes(5),
            new Dictionary<string, string> { ["ASPNETCORE_ENVIRONMENT"] = "Development" });

        await SeedLongListsAsync();

        _playwright = await Playwright.CreateAsync();
        _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
    }

    /// <summary>Seeds the household, the housemates and the long lists again. The screenshot capture calls this after it has emptied the household.</summary>
    public async Task SeedBaselineAsync()
    {
        SeedHousehold();
        await SeedLongListsAsync();
    }

    public async ValueTask DisposeAsync()
    {
        if (_browser is not null)
            await _browser.CloseAsync();

        _playwright?.Dispose();
        Api.Dispose();

        foreach (var process in _startedProcesses)
            process.Dispose();
    }

    /// <summary>
    /// Opens a new page for the device that is already logged in as the seeded housemate. A height overrides the device's default height.
    /// A page that is not logged in starts at the login screen.
    /// </summary>
    public async Task<IPage> NewPageAsync(DeviceType device, int? height = null, bool loggedIn = true)
    {
        var isPhone = device == DeviceType.Phone;
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            ViewportSize = isPhone
                ? new ViewportSize { Width = 390, Height = height ?? 844 }
                : new ViewportSize { Width = 1280, Height = height ?? 800 },
            DeviceScaleFactor = isPhone ? 2 : 1,
            IsMobile = isPhone,
            HasTouch = isPhone,
            Locale = "en",
            BaseURL = WebUrl,
        });

        if (loggedIn)
            await context.AddInitScriptAsync(CreateLoginScript());
        else
            await context.AddInitScriptAsync(LocaleScript);

        var page = await context.NewPageAsync();
        page.SetDefaultTimeout(30_000);
        return page;
    }

    private string CreateLoginScript()
    {
        var values = new Dictionary<string, string>
        {
            ["jwt"] = Session.Jwt,
            ["householdId"] = Session.HouseholdId,
            ["activeHousemateId"] = Session.HousemateId,
            ["activeHousemateName"] = Session.HousemateName,
            ["activeHousemateColor"] = Session.HousemateColor,
        };

        var statements = values.Select(x => $"localStorage.setItem({JsonSerializer.Serialize(x.Key)}, {JsonSerializer.Serialize(x.Value)});");
        return string.Join(Environment.NewLine, statements) + Environment.NewLine + LocaleScript;
    }

    private async Task EnsureRunningAsync(
        int port,
        string command,
        string arguments,
        string workingDirectory,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        if (await PortProbe.IsOpenAsync(port))
            return;

        var process = ManagedProcess.Start(command, arguments, workingDirectory, environment);
        _startedProcesses.Add(process);
        await PortProbe.WaitUntilOpenAsync(port, timeout, process);
    }

    // Inserts the same test household and housemates as the local seed script. Upserts keep it repeatable.
    private static void SeedHousehold()
    {
        var householdsClient = new TableClient(StorageConnectionString, "Households");
        householdsClient.CreateIfNotExists();
        householdsClient.UpsertEntity(new TableEntity("households", HouseholdId)
        {
            ["Name"] = "Test Household",
            // Bcrypt hash of the household password.
            ["PasswordHash"] = "$2a$11$qa7dtLgVeLxVbxunMy2n2OIQXU8mZx5K8C4okHgF8LdbejOpXRboi",
        });

        var housematesClient = new TableClient(StorageConnectionString, "Housemates");
        housematesClient.CreateIfNotExists();
        housematesClient.UpsertEntity(new TableEntity(HouseholdId, "00000000-0000-0000-0000-000000000002")
        {
            ["Name"] = "Alice",
            ["Color"] = "#EF5350",
            ["IsDeleted"] = false,
        });
        housematesClient.UpsertEntity(new TableEntity(HouseholdId, "00000000-0000-0000-0000-000000000003")
        {
            ["Name"] = "Bob",
            ["Color"] = "#1E88E5",
            ["IsDeleted"] = false,
        });
    }

    private async Task SeedLongListsAsync()
    {
        var (token, housemate) = await LoginWithRetryAsync();
        Api.Authenticate(token, housemate.Id);
        Session = new E2ESession(token, HouseholdId, housemate.Id.ToString(), housemate.Name, housemate.Color);

        foreach (var number in Enumerable.Range(1, LongListLength))
        {
            await Api.CreateSavedDishAsync($"{SavedDishPrefix} {number:00}");
            await Api.CreateGuestAsync($"{GuestPrefix} {number:00}");
        }
    }

    // The Functions host opens its port before all functions are ready, so the first logins can fail.
    private async Task<(string Token, HousemateDto Housemate)> LoginWithRetryAsync()
    {
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(60);

        while (true)
        {
            try
            {
                return await Api.LoginAsync(HouseholdPassword);
            }
            catch (HttpRequestException) when (DateTime.UtcNow < deadline)
            {
                await Task.Delay(1000);
            }
        }
    }

    private static string FindRepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Happie.slnx")))
            directory = directory.Parent;

        return directory?.FullName ?? throw new InvalidOperationException("Could not find Happie.slnx above the test output directory.");
    }
}
