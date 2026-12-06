using Bunit;
using Bunit.TestDoubles;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Components;
using Happie.Web.Pages;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Tests.Helpers;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Moq;
using RichardSzalay.MockHttp;
using MockHttp = RichardSzalay.MockHttp.MockHttpMessageHandler;

namespace Happie.Web.Tests.Pages;

/// <summary>Tests the Guests section of <see cref="HousematesPage"/> in a housemate session.</summary>
public class HousematesPageGuestsSectionTests : BunitContext
{
    private const string GuestListSelector = "ul[aria-label=Guests_Title]";

    private readonly MockHttp _mockHttp = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();
    private readonly Mock<IConnectivityService> _connectivityMock = new();
    private readonly Mock<ICachedApiClient> _cachedApiMock = new();

    private readonly GuestDto _firstGuest = new(Guid.NewGuid(), "Gina", HousemateColors.Palette[5], false, 0);
    private readonly GuestDto _secondGuest = new(Guid.NewGuid(), "Gus", HousemateColors.Palette[6], false, 1);

    public HousematesPageGuestsSectionTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        SetupHousemates();
        _connectivityMock.Setup(x => x.IsOnline).Returns(true);

        var httpClient = _mockHttp.ToHttpClient();
        httpClient.BaseAddress = new Uri("http://localhost/api/");
        Services.AddSingleton(httpClient);

        Services.AddSingleton(_localizerMock.Object);
        Services.AddSingleton(_connectivityMock.Object);
        Services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        Services.AddSingleton(new Mock<ICacheStore>().Object);
        Services.AddSingleton(_cachedApiMock.Object);

        Services.AddSingleton(serviceProvider =>
            new LocaleService(serviceProvider.GetRequiredService<IJSRuntime>()));
        Services.AddScoped(serviceProvider =>
            new ActiveHousemateService(serviceProvider.GetRequiredService<IJSRuntime>()));
        Services.AddScoped<SessionService>();
        Services.AddSingleton(serviceProvider =>
            new PushNotificationService(
                serviceProvider.GetRequiredService<IJSRuntime>(),
                serviceProvider.GetRequiredService<HttpClient>(),
                serviceProvider.GetRequiredService<LocaleService>(),
                serviceProvider.GetRequiredService<IConfiguration>(),
                NullLogger<PushNotificationService>.Instance));
        Services.AddSingleton(new SyncToastState(new FakeDelayService()));
    }

    [Fact]
    public void Render_HousemateSessionWithGuests_ListsGuestsInSortOrder()
    {
        // Arrange.
        SetupGetGuests(_secondGuest, _firstGuest);

        // Act.
        var cut = RenderPageWithGuests();

        // Assert.
        var names = cut.FindAll($"{GuestListSelector} .housemates-page__name").Select(x => x.TextContent).ToList();
        Assert.Equal(new List<string> { "Gina", "Gus" }, names);
    }

    [Fact]
    public void Render_HousemateSessionWithoutGuests_ShowsEmptyMessage()
    {
        // Arrange.
        SetupGetGuests();

        // Act.
        var cut = RenderPage();
        cut.WaitForState(() => cut.FindAll(".housemates-page__section-message").Count > 0, TimeSpan.FromSeconds(5));

        // Assert.
        Assert.Equal("Guests_Empty", cut.Find(".housemates-page__section-message").TextContent.Trim());
    }

    [Fact]
    public void Render_HousemateSessionWithGuests_MarksGuestRowsReadOnly()
    {
        // Arrange.
        SetupGetGuests(_firstGuest, _secondGuest);

        // Act.
        var cut = RenderPageWithGuests();

        // Assert.
        Assert.Equal(2, cut.FindAll($"{GuestListSelector} li.housemates-page__item--readonly").Count);
    }

    [Fact]
    public async Task RenameAccept_NewName_UpdatesGuestName()
    {
        // Arrange.
        SetupGetGuests(_firstGuest, _secondGuest);
        SetupUpdateGuest(_firstGuest.Id, "Renamed", null, success: true);
        var cut = RenderPageWithGuests();
        await cut.Find($"{GuestListSelector} [aria-label=Housemates_Rename]").ClickAsync();
        cut.Find($"{GuestListSelector} input.housemates-page__input").Input("Renamed");

        // Act.
        await cut.Find($"{GuestListSelector} .housemates-page__action-btn--accept").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.UpdateGuestAsync(_firstGuest.Id, "Renamed", null), Times.Once);
    }

    [Fact]
    public async Task ColorSelect_FreeColor_UpdatesGuestColor()
    {
        // Arrange.
        SetupGetGuests(_firstGuest);
        SetupUpdateGuestColor(_firstGuest.Id, success: true);
        var cut = RenderPageWithGuests();
        await cut.Find($"{GuestListSelector} [aria-label=Housemates_ChangeColor]").ClickAsync();

        // Act.
        await cut.FindAll("button.color-modal__swatch").Last().ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.UpdateGuestAsync(_firstGuest.Id, null, It.Is<string?>(color => color != null)), Times.Once);
    }

    [Fact]
    public async Task ChangeColorClick_Guest_DisablesOnlyColorsOfOtherPersons()
    {
        // Arrange.
        SetupGetGuests(_firstGuest, _secondGuest);
        var cut = RenderPageWithGuests();

        // Act.
        await cut.Find($"{GuestListSelector} li:first-child [aria-label=Housemates_ChangeColor]").ClickAsync();

        // Assert.
        var disabledColors = cut.FindAll(".color-modal__swatch--disabled")
            .Select(x => x.GetAttribute("style")!)
            .ToList();
        Assert.Equal(2, disabledColors.Count);
        Assert.All(cut.FindAll(".color-modal__swatch--disabled"), x => Assert.Equal("✕", x.TextContent));
    }

    [Fact]
    public async Task ColorSelect_ColorConflict_ShowsErrorToast()
    {
        // Arrange.
        SetupGetGuests(_firstGuest);
        SetupUpdateGuestColor(_firstGuest.Id, success: false);
        var cut = RenderPageWithGuests();
        await cut.Find($"{GuestListSelector} [aria-label=Housemates_ChangeColor]").ClickAsync();

        // Act.
        await cut.FindAll("button.color-modal__swatch").Last().ClickAsync();

        // Assert.
        Assert.Equal("Housemates_SaveError", cut.Find(".toast--error").TextContent.Trim());
    }

    [Fact]
    public async Task MoveDown_FirstGuest_ReordersGuests()
    {
        // Arrange.
        SetupGetGuests(_firstGuest, _secondGuest);
        SetupReorderGuests(success: true);
        var cut = RenderPageWithGuests();
        await cut.FindAll($"{GuestListSelector} .overflow-menu__trigger").First().ClickAsync();

        // Act.
        await cut.Find($"{GuestListSelector} .overflow-menu__item:not(.overflow-menu__item--danger)").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(
            x => x.ReorderGuestsAsync(It.Is<IReadOnlyList<Guid>>(ids => ids.SequenceEqual(new[] { _secondGuest.Id, _firstGuest.Id }))),
            Times.Once);
    }

    [Fact]
    public async Task StatisticsButtonClick_Guest_NavigatesToGuestStatistics()
    {
        // Arrange.
        SetupGetGuests(_firstGuest);
        var cut = RenderPageWithGuests();

        // Act.
        await cut.Find($"{GuestListSelector} [aria-label=Housemates_Statistics]").ClickAsync();

        // Assert.
        var navigationManager = (BunitNavigationManager)Services.GetRequiredService<NavigationManager>();
        Assert.EndsWith($"/housemates/{_firstGuest.Id}/stats", navigationManager.History.Last().Uri);
    }

    [Fact]
    public async Task DeleteConfirm_Guest_DeletesGuest()
    {
        // Arrange.
        SetupGetGuests(_firstGuest);
        SetupDeleteGuest(success: true);
        var cut = RenderPageWithGuests();
        await cut.Find($"{GuestListSelector} .overflow-menu__trigger").ClickAsync();
        await cut.Find($"{GuestListSelector} .overflow-menu__item--danger").ClickAsync();

        // Act.
        await cut.Find(".modal-btn--danger").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.DeleteGuestAsync(_firstGuest.Id), Times.Once);
    }

    [Fact]
    public void Render_HousemateSessionWithGuests_ShowsGuestInfoText()
    {
        // Arrange.
        SetupGetGuests(_firstGuest);

        // Act.
        var cut = RenderPageWithGuests();

        // Assert.
        Assert.Equal("Guests_InfoText", cut.Find(".housemates-page__info-text").TextContent.Trim());
    }

    [Fact]
    public async Task ChangePasswordClick_Guest_OpensPasswordModal()
    {
        // Arrange.
        SetupGetGuests(_firstGuest);
        var cut = RenderPageWithGuests();
        await cut.Find($"{GuestListSelector} .overflow-menu__trigger").ClickAsync();

        // Act.
        await cut.Find($"{GuestListSelector} .overflow-menu__item:not(.overflow-menu__item--danger)").ClickAsync();

        // Assert.
        Assert.Single(cut.FindAll(".modal-dialog input[type=password]"));
    }

    [Fact]
    public async Task PasswordSave_ValidPassword_UpdatesGuestPasswordAndClosesModal()
    {
        // Arrange.
        const string password = "new-guest-password";
        SetupGetGuests(_firstGuest);
        SetupUpdateGuestPassword(_firstGuest.Id, new GuestMutationResult(true, _firstGuest, null, null));
        var cut = await OpenPasswordModalAsync();
        cut.Find(".modal-dialog input[type=password]").Input(password);

        // Act.
        await cut.Find(".modal-btn--primary").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.UpdateGuestPasswordAsync(_firstGuest.Id, password), Times.Once);
        Assert.Empty(cut.FindAll(".modal-dialog"));
    }

    [Fact]
    public async Task PasswordInput_PasswordShorterThanMinimum_DisablesSaveButton()
    {
        // Arrange.
        SetupGetGuests(_firstGuest);
        var cut = await OpenPasswordModalAsync();

        // Act.
        cut.Find(".modal-dialog input[type=password]").Input(new string('a', GuestSelectionModal.MinimumPasswordLength - 1));

        // Assert.
        Assert.True(cut.Find(".modal-btn--primary").HasAttribute("disabled"));
    }

    [Fact]
    public async Task PasswordSave_PasswordRejected_KeepsModalOpenWithError()
    {
        // Arrange.
        SetupGetGuests(_firstGuest);
        SetupUpdateGuestPassword(_firstGuest.Id, new GuestMutationResult(false, null, "VALIDATION_ERROR", "This password is already in use."));
        var cut = await OpenPasswordModalAsync();
        cut.Find(".modal-dialog input[type=password]").Input("new-guest-password");

        // Act.
        await cut.Find(".modal-btn--primary").ClickAsync();

        // Assert.
        Assert.Equal("GuestModal_PasswordRejected", cut.Find(".housemates-page__modal-error").TextContent.Trim());
    }

    private async Task<IRenderedComponent<HousematesPage>> OpenPasswordModalAsync()
    {
        var cut = RenderPageWithGuests();
        await cut.Find($"{GuestListSelector} .overflow-menu__trigger").ClickAsync();
        await cut.Find($"{GuestListSelector} .overflow-menu__item:not(.overflow-menu__item--danger)").ClickAsync();

        return cut;
    }

    private IRenderedComponent<HousematesPage> RenderPage() => Render<HousematesPage>();

    private IRenderedComponent<HousematesPage> RenderPageWithGuests()
    {
        var cut = RenderPage();
        cut.WaitForState(() => cut.FindAll($"{GuestListSelector} li").Count > 0, TimeSpan.FromSeconds(5));
        return cut;
    }

    private void SetupHousemates()
    {
        var housemates = new List<HousemateDto> { new(Guid.NewGuid(), "Bob", HousemateColors.Palette[0]) };

        _mockHttp
            .When(HttpMethod.Get, "http://localhost/api/housemates")
            .Respond("application/json", System.Text.Json.JsonSerializer.Serialize(housemates));
    }

    private void SetupGetGuests(params GuestDto[] guests)
    {
        _cachedApiMock
            .Setup(x => x.GetGuestsAsync())
            .ReturnsAsync(new GuestsFetchResult(guests.ToList(), false, false));
    }

    private void SetupUpdateGuest(Guid guestId, string? name, string? color, bool success)
    {
        var result = success
            ? new GuestMutationResult(true, _firstGuest, null, null)
            : new GuestMutationResult(false, null, "COLOR_CONFLICT", "Color in use.");

        _cachedApiMock
            .Setup(x => x.UpdateGuestAsync(guestId, name, color))
            .ReturnsAsync(result);
    }

    private void SetupUpdateGuestColor(Guid guestId, bool success)
    {
        var result = success
            ? new GuestMutationResult(true, _firstGuest, null, null)
            : new GuestMutationResult(false, null, "COLOR_CONFLICT", "Color in use.");

        _cachedApiMock
            .Setup(x => x.UpdateGuestAsync(guestId, null, It.IsAny<string?>()))
            .ReturnsAsync(result);
    }

    private void SetupReorderGuests(bool success)
    {
        _cachedApiMock
            .Setup(x => x.ReorderGuestsAsync(It.IsAny<IReadOnlyList<Guid>>()))
            .ReturnsAsync(success);
    }

    private void SetupDeleteGuest(bool success)
    {
        _cachedApiMock
            .Setup(x => x.DeleteGuestAsync(It.IsAny<Guid>()))
            .ReturnsAsync(success);
    }

    private void SetupUpdateGuestPassword(Guid guestId, GuestMutationResult result)
    {
        _cachedApiMock
            .Setup(x => x.UpdateGuestPasswordAsync(guestId, It.IsAny<string>()))
            .ReturnsAsync(result);
    }

    private void SetupLocalizer()
    {
        _localizerMock
            .Setup(x => x[It.IsAny<string>()])
            .Returns((string key) => new LocalizedString(key, key));

        _localizerMock
            .Setup(x => x[It.IsAny<string>(), It.IsAny<object[]>()])
            .Returns((string key, object[] _) => new LocalizedString(key, key));
    }
}
