using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Azure.Data.Tables;
using Happie.Shared.Contracts;
using Microsoft.Playwright;
using Xunit.Sdk;
using Xunit.v3;

namespace Happie.E2ETests.Infrastructure;

/// <summary>
/// Starts a private copy of the app once per test run: the current code of the Functions API and the Blazor app, built into
/// a folder of the test output, an Azurite with empty storage, all on test ports, plus a seeded household with long lists and a
/// headless Chromium. The app a developer runs on the usual ports and its local data are never used or changed.
/// </summary>
public sealed class HappieAppFixture : IAsyncLifetime
{
    /// <summary>The address of the Blazor dev server of the test run.</summary>
    public const string WebUrl = "http://localhost:5295";

    /// <summary>The address of the Functions API of the test run. Matches ApiBaseUrl in wwwroot/appsettings.E2E.json.</summary>
    public const string ApiUrl = "http://localhost:7171/api/";

    /// <summary>The prefix of the saved dishes that make the saved dish list long.</summary>
    public const string SavedDishPrefix = "E2E dish";

    /// <summary>The prefix of the guests that make the guest list long.</summary>
    public const string GuestPrefix = "E2E guest";

    /// <summary>
    /// The connection string of the Azurite of the test run. The account name and key are the public, fixed emulator account,
    /// not a secret; only the ports differ from UseDevelopmentStorage=true.
    /// </summary>
    public const string StorageConnectionString =
        "DefaultEndpointsProtocol=http;AccountName=devstoreaccount1;" +
        "AccountKey=Eby8vdM02xNOcqFlqUwJPLlmEtlCDXJ1OUzFT50uSRZ6IFsuFq2UVErCz4I6tq/K1SZFPTOtr/KBHBeksoGMGw==;" +
        "BlobEndpoint=http://127.0.0.1:10100/devstoreaccount1;" +
        "QueueEndpoint=http://127.0.0.1:10101/devstoreaccount1;" +
        "TableEndpoint=http://127.0.0.1:10102/devstoreaccount1;";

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

    private const int AzuriteBlobPort = 10100;
    private const int AzuriteQueuePort = 10101;
    private const int AzuriteTablePort = 10102;
    private const int ApiPort = 7171;
    private const int WebPort = 5295;
    private const int LongListLength = 25;

    // The Blazor environment of the test run. With it the app loads wwwroot/appsettings.E2E.json.
    private const string WebEnvironment = "E2E";

    // How long the app may take to start in the browser before the run stops.
    private static readonly TimeSpan AppBootTimeout = TimeSpan.FromSeconds(10);

    private readonly List<ManagedProcess> _startedProcesses = [];
    private readonly IMessageSink _messageSink;
    private readonly Stopwatch _startStopwatch = new();
    private IPlaywright? _playwright;
    private IBrowser? _browser;
    private string _repositoryRoot = string.Empty;
    private string _appDirectory = string.Empty;

    /// <summary>Initializes a new instance of <see cref="HappieAppFixture"/> that reports its start-up steps to the test output.</summary>
    public HappieAppFixture(IMessageSink messageSink)
    {
        _messageSink = messageSink;
    }

    /// <summary>The folder that holds Happie.slnx.</summary>
    public string RepositoryRoot => _repositoryRoot;

    /// <summary>The logged-in state placed in the browser before each test.</summary>
    public E2ESession Session { get; private set; } = new(string.Empty, string.Empty, string.Empty, string.Empty, string.Empty);

    /// <summary>The API client, signed in as the seeded housemate.</summary>
    public HappieApiClient Api { get; private set; } = new(ApiUrl);

    public async ValueTask InitializeAsync()
    {
        _repositoryRoot = FindRepositoryRoot();
        _appDirectory = Path.Combine(AppContext.BaseDirectory, "app-under-test");
        await EnsurePortsFreeAsync(AzuriteBlobPort, AzuriteQueuePort, AzuriteTablePort, ApiPort, WebPort);

        try
        {
            _startStopwatch.Start();

            // Azurite needs no build, so it starts while the API and the Blazor app build.
            Report("Building the API and the Blazor app from the current code, and starting Azurite.");
            var azuriteTask = StartAzuriteAsync();
            await BuildAppAsync();
            await azuriteTask;
            Report("Build done. Starting the API and the dev server.");
            SeedHousehold();

            await Task.WhenAll(StartApiAsync(), StartWebAsync());
            Report("API and dev server started. Seeding the test data.");
            await SeedLongListsAsync();

            _playwright = await Playwright.CreateAsync();
            _browser = await _playwright.Chromium.LaunchAsync(new BrowserTypeLaunchOptions { Headless = true });
            Report("Checking that the app starts in the browser.");
            await EnsureWebAppBootsAsync(_browser);
            Report("App ready. Running the tests.");
        }
        catch
        {
            // A failed start does not reach DisposeAsync, so the servers started so far would keep running and block the next run.
            await DisposeAsync();
            throw;
        }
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

        DeleteAzuriteData();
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

    // Writes a start-up step to the test output, with the seconds since the start, so a long start shows where it is.
    private void Report(string message) =>
        _messageSink.OnMessage(new DiagnosticMessage(string.Create(CultureInfo.InvariantCulture, $"[E2E {_startStopwatch.Elapsed.TotalSeconds,5:0.0} s] {message}")));

    // The test run never reuses a server it did not start, because that server can run other code or other data.
    private static async Task EnsurePortsFreeAsync(params int[] ports)
    {
        foreach (var port in ports)
        {
            if (await PortProbe.IsOpenAsync(port))
            {
                throw new InvalidOperationException(
                    $"Port {port} is already in use. The end-to-end tests start their own Azurite (ports {AzuriteBlobPort}-{AzuriteTablePort}), " +
                    $"API (port {ApiPort}) and dev server (port {WebPort}). A test run that was stopped halfway may have left one running: " +
                    $"stop the process that listens on port {port} and run the tests again.");
            }
        }
    }

    // Builds the current API and Blazor code into a folder of the test output, so the build never touches the bin folders
    // of an app a developer runs at the same time.
    private async Task BuildAppAsync()
    {
        Directory.CreateDirectory(_appDirectory);
        var solutionPath = Path.Combine(_appDirectory, "app-under-test.slnx");
        var apiProject = Path.Combine(_repositoryRoot, "Happie.Api", "Happie.Api.csproj");
        var webProject = Path.Combine(_repositoryRoot, "Happie.Web", "Happie.Web.csproj");
        await File.WriteAllTextAsync(
            solutionPath,
            $"<Solution>{Environment.NewLine}  <Project Path=\"{apiProject}\" />{Environment.NewLine}  <Project Path=\"{webProject}\" />{Environment.NewLine}</Solution>{Environment.NewLine}");

        // The Blazor environment is fixed at build time, so the build sets it to make the app load wwwroot/appsettings.E2E.json.
        var arguments = $"build \"{solutionPath}\" --configuration Debug --artifacts-path \"{GetArtifactsPath()}\" " +
            $"-p:WasmApplicationEnvironmentName={WebEnvironment} --verbosity quiet --nologo";
        var build = ManagedProcess.Start("dotnet", arguments, _repositoryRoot);
        _startedProcesses.Add(build);
        var exitCode = await build.WaitForExitAsync(TimeSpan.FromMinutes(10));
        if (exitCode != 0)
            throw new InvalidOperationException($"Building the API and the Blazor app for the end-to-end tests failed.{Environment.NewLine}{build.RecentOutput}");
    }

    // Starts an Azurite with an empty data folder on the test ports.
    private async Task StartAzuriteAsync()
    {
        var dataPath = GetAzuriteDataPath();
        DeleteAzuriteData();
        Directory.CreateDirectory(dataPath);

        var arguments = $"--silent --location \"{dataPath}\" --blobPort {AzuriteBlobPort} --queuePort {AzuriteQueuePort} --tablePort {AzuriteTablePort}";
        await StartServerAsync(AzuriteTablePort, "azurite", arguments, _repositoryRoot, TimeSpan.FromSeconds(30));
    }

    // Starts the built API on the test port. Environment variables take precedence over local.settings.json, so the API uses the test storage.
    private Task StartApiAsync()
    {
        var environment = new Dictionary<string, string>
        {
            ["TableStorageConnectionString"] = StorageConnectionString,
            ["AzureWebJobsStorage"] = StorageConnectionString,
        };
        var apiOutputPath = Path.Combine(GetArtifactsPath(), "bin", "Happie.Api", "debug");
        var webOrigin = WebUrl.TrimEnd('/');
        return StartServerAsync(ApiPort, "func", $"start --port {ApiPort} --cors {webOrigin}", apiOutputPath, TimeSpan.FromMinutes(3), environment);
    }

    // Starts the built Blazor app on the test port. Its build set the E2E environment, so it calls the API of the test run.
    private Task StartWebAsync()
    {
        var webProject = Path.Combine(_repositoryRoot, "Happie.Web");
        var arguments = $"run --project \"{webProject}\" --no-build --artifacts-path \"{GetArtifactsPath()}\" --no-launch-profile --urls {WebUrl}";
        return StartServerAsync(WebPort, "dotnet", arguments, _repositoryRoot, TimeSpan.FromMinutes(2));
    }

    private async Task StartServerAsync(
        int port,
        string command,
        string arguments,
        string workingDirectory,
        TimeSpan timeout,
        IReadOnlyDictionary<string, string>? environment = null)
    {
        var process = ManagedProcess.Start(command, arguments, workingDirectory, environment);
        _startedProcesses.Add(process);
        await PortProbe.WaitUntilOpenAsync(port, timeout, process);
    }

    private string GetArtifactsPath() => Path.Combine(_appDirectory, "artifacts");

    private string GetAzuriteDataPath() => Path.Combine(_appDirectory, "azurite");

    // Azurite keeps its data in files, so the next run would otherwise start with the data of this run.
    private void DeleteAzuriteData()
    {
        var dataPath = GetAzuriteDataPath();
        if (string.IsNullOrEmpty(_appDirectory) || !Directory.Exists(dataPath))
            return;

        try
        {
            Directory.Delete(dataPath, recursive: true);
        }
        catch (IOException)
        {
            // A file is still locked by an Azurite that is shutting down. The next run deletes the folder before it starts.
        }
    }

    // When Blazor does not start (for example because a framework file answers 404), every test waits for its own timeout.
    // Opens the app once and fails the run at once with the browser errors instead.
    private static async Task EnsureWebAppBootsAsync(IBrowser browser)
    {
        await using var context = await browser.NewContextAsync(new BrowserNewContextOptions { BaseURL = WebUrl });
        var page = await context.NewPageAsync();
        var errors = new List<string>();
        // A failed resource is reported with its address; the matching console message has none, so it is skipped.
        page.Response += (_, response) =>
        {
            if (response.Status >= 400)
                errors.Add($"{response.Status} {response.Url}");
        };
        page.Console += (_, message) =>
        {
            if (message.Type == "error" && !message.Text.StartsWith("Failed to load resource", StringComparison.Ordinal))
                errors.Add(message.Text);
        };
        page.PageError += (_, error) => errors.Add(error);

        // Without these settings the app calls the API of another environment, and every test that needs data waits for its timeout.
        var loadedTestSettings = false;
        page.Response += (_, response) =>
        {
            if (response.Ok && response.Url.EndsWith($"/appsettings.{WebEnvironment}.json", StringComparison.Ordinal))
                loadedTestSettings = true;
        };

        await page.GotoAsync("/");
        try
        {
            // Blazor removes the loading indicator from index.html once the app has rendered.
            await page.Locator("#app .loading-progress").WaitForAsync(new LocatorWaitForOptions
            {
                State = WaitForSelectorState.Detached,
                Timeout = (float)AppBootTimeout.TotalMilliseconds,
            });
        }
        catch (TimeoutException)
        {
            var details = errors.Count == 0 ? "The browser reported no errors." : "Browser errors:" + Environment.NewLine + string.Join(Environment.NewLine, errors);
            throw new InvalidOperationException(
                $"The app on {WebUrl} did not start within {AppBootTimeout.TotalSeconds} seconds.{Environment.NewLine}{details}");
        }

        if (!loadedTestSettings)
        {
            throw new InvalidOperationException(
                $"The app on {WebUrl} started without loading appsettings.{WebEnvironment}.json, so it would call another API than {ApiUrl}. " +
                $"The build must set WasmApplicationEnvironmentName to {WebEnvironment}.");
        }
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
