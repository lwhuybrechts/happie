using Bunit;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Components;

/// <summary>Tests for <see cref="GuestSelectionModal"/>.</summary>
public class GuestSelectionModalTests : BunitContext
{
    private const string Date = "2030-01-15";

    private readonly Mock<ICachedApiClient> _cachedApiMock = new();
    private readonly Mock<IConnectivityService> _connectivityMock = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();

    public GuestSelectionModalTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();
        _connectivityMock.Setup(x => x.IsOnline).Returns(true);

        Services.AddSingleton(_cachedApiMock.Object);
        Services.AddSingleton(_connectivityMock.Object);
        Services.AddSingleton(_localizerMock.Object);
    }

    [Fact]
    public async Task OpenAsync_ExistingGuests_ListsGuestsThatDoNotAttendYet()
    {
        // Arrange.
        var attendingGuest = CreateGuest("Attending", 0);
        var availableGuest = CreateGuest("Available", 1);
        SetupGetGuests(attendingGuest, availableGuest);
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));

        // Act.
        await OpenAsync(cut, attendingGuest.Id);

        // Assert.
        var names = cut.FindAll(".guest-modal__guest-name").Select(x => x.TextContent).ToList();
        Assert.Equal(new List<string> { "Available" }, names);
    }

    [Fact]
    public async Task GuestButtonClick_ExistingGuest_AddsGuestToDay()
    {
        // Arrange.
        var guest = CreateGuest("Available", 0);
        SetupGetGuests(guest);
        SetupAddGuestToDay(guest.Id);
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));
        await OpenAsync(cut);

        // Act.
        await cut.Find(".guest-modal__guest-btn").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.AddGuestToDayAsync(Date, guest.Id), Times.Once);
    }

    [Fact]
    public async Task CreateButtonClick_NewGuestWithoutPassword_CreatesGuestAndAddsToDay()
    {
        // Arrange.
        var guest = CreateGuest("New Guest", 0);
        SetupGetGuests();
        SetupCreateGuest("New Guest", null, guest);
        SetupAddGuestToDay(guest.Id);
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));
        await OpenAsync(cut);
        await cut.Find(".guest-modal__new-btn").ClickAsync();
        cut.Find("input[type=text]").Input("  New Guest  ");

        // Act.
        await cut.Find(".guest-modal__create-btn").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.AddGuestToDayAsync(Date, guest.Id), Times.Once);
    }

    [Fact]
    public async Task Render_PasswordShorterThanMinimum_DisablesCreateButton()
    {
        // Arrange.
        SetupGetGuests();
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));
        await OpenAsync(cut);
        await cut.Find(".guest-modal__new-btn").ClickAsync();
        cut.Find("input[type=text]").Input("New Guest");

        // Act.
        cut.Find("input[type=password]").Input(new string('a', GuestSelectionModal.MinimumPasswordLength - 1));

        // Assert.
        Assert.True(cut.Find(".guest-modal__create-btn").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Render_PasswordOfMinimumLength_EnablesCreateButton()
    {
        // Arrange.
        SetupGetGuests();
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));
        await OpenAsync(cut);
        await cut.Find(".guest-modal__new-btn").ClickAsync();
        cut.Find("input[type=text]").Input("New Guest");

        // Act.
        cut.Find("input[type=password]").Input(new string('a', GuestSelectionModal.MinimumPasswordLength));

        // Assert.
        Assert.False(cut.Find(".guest-modal__create-btn").HasAttribute("disabled"));
    }

    [Fact]
    public async Task Render_EmptyName_DisablesCreateButton()
    {
        // Arrange.
        SetupGetGuests();
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));

        await OpenAsync(cut);

        // Act.
        await cut.Find(".guest-modal__new-btn").ClickAsync();

        // Assert.
        Assert.True(cut.Find(".guest-modal__create-btn").HasAttribute("disabled"));
    }

    [Fact]
    public async Task OpenAsync_HouseholdWithoutGuests_ShowsNoGuestsMessage()
    {
        // Arrange.
        SetupGetGuests();
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));

        // Act.
        await OpenAsync(cut);

        // Assert.
        Assert.Equal("GuestModal_Empty", cut.Find(".guest-modal__message").TextContent.Trim());
    }

    [Fact]
    public async Task OpenAsync_AllGuestsAlreadyAttend_ShowsAllAddedMessage()
    {
        // Arrange.
        var attendingGuest = CreateGuest("Attending", 0);
        SetupGetGuests(attendingGuest);
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));

        // Act.
        await OpenAsync(cut, attendingGuest.Id);

        // Assert.
        Assert.Equal("GuestModal_AllAdded", cut.Find(".guest-modal__message").TextContent.Trim());
    }

    [Fact]
    public async Task OpenAsync_NewGuestNotRequested_HidesNewGuestForm()
    {
        // Arrange.
        SetupGetGuests();
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));

        // Act.
        await OpenAsync(cut);

        // Assert.
        Assert.Single(cut.FindAll(".guest-modal__new-btn"));
        Assert.Empty(cut.FindAll("input"));
        Assert.Empty(cut.FindAll(".guest-modal__create-btn"));
    }

    [Fact]
    public async Task NewGuestButtonClick_NewGuestNotRequested_ShowsNewGuestForm()
    {
        // Arrange.
        SetupGetGuests();
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));
        await OpenAsync(cut);

        // Act.
        await cut.Find(".guest-modal__new-btn").ClickAsync();

        // Assert.
        Assert.Empty(cut.FindAll(".guest-modal__new-btn"));
        Assert.Equal(2, cut.FindAll("input").Count);
        Assert.Single(cut.FindAll(".guest-modal__create-btn"));
    }

    [Fact]
    public async Task OpenAsync_ExistingGuests_ShowsAvatarWithInitial()
    {
        // Arrange.
        SetupGetGuests(CreateGuest("Available", 0));
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));

        // Act.
        await OpenAsync(cut);

        // Assert.
        Assert.Equal("A", cut.Find(".guest-modal__guest-btn .avatar__initial").TextContent);
    }

    [Fact]
    public async Task OpenAsync_SlowFetch_OpensWithLoadingDotsBeforeGuestsArrive()
    {
        // Arrange.
        var pendingFetch = new TaskCompletionSource<GuestsFetchResult>();
        SetupGetGuestsPending(pendingFetch);
        var cut = Render<GuestSelectionModal>(parameters => parameters.Add(x => x.Date, Date));

        // Act.
        var openTask = cut.InvokeAsync(() => cut.Instance.OpenAsync([]));

        // Assert.
        cut.WaitForState(() => cut.FindAll(".guest-modal__loading").Count == 1, TimeSpan.FromSeconds(5));
        pendingFetch.SetResult(new GuestsFetchResult([CreateGuest("Available", 0)], false, false));
        await openTask;
        Assert.Single(cut.FindAll(".guest-modal__guest-btn"));
    }

    private static async Task OpenAsync(IRenderedComponent<GuestSelectionModal> cut, params Guid[] attendingGuestIds)
    {
        await cut.InvokeAsync(() => cut.Instance.OpenAsync(attendingGuestIds));
    }

    private void SetupGetGuests(params GuestDto[] guests)
    {
        _cachedApiMock
            .Setup(x => x.GetGuestsAsync())
            .ReturnsAsync(new GuestsFetchResult(guests.ToList(), false, false));
    }

    private void SetupGetGuestsPending(TaskCompletionSource<GuestsFetchResult> pendingFetch)
    {
        _cachedApiMock
            .Setup(x => x.GetGuestsAsync())
            .Returns(pendingFetch.Task);
    }

    private void SetupCreateGuest(string name, string? password, GuestDto created)
    {
        _cachedApiMock
            .Setup(x => x.CreateGuestAsync(name, password))
            .ReturnsAsync(new GuestMutationResult(true, created, null, null));
    }

    private void SetupAddGuestToDay(Guid guestId)
    {
        _cachedApiMock
            .Setup(x => x.AddGuestToDayAsync(Date, guestId))
            .ReturnsAsync(true);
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

    private static GuestDto CreateGuest(string name, int sortOrder) =>
        new(Guid.NewGuid(), name, HousemateColors.Palette[sortOrder], false, sortOrder);
}
