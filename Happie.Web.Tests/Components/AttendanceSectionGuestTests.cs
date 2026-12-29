using Bunit;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Web.Components;
using Happie.Web.Resources;
using Happie.Web.Services.Caching;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Components;

/// <summary>Tests the guest rows of <see cref="AttendanceSection"/>.</summary>
public class AttendanceSectionGuestTests : BunitContext
{
    private const string Date = "2030-01-15";

    private readonly Mock<ICachedApiClient> _cachedApiMock = new();
    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();

    private readonly Guid _guestId = Guid.NewGuid();

    public AttendanceSectionGuestTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        SetupLocalizer();

        Services.AddSingleton(_cachedApiMock.Object);
        Services.AddSingleton(_localizerMock.Object);
    }

    [Fact]
    public void Render_GuestAttendance_RendersStatusButtonsWithEatingInActive()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);

        // Act.
        var cut = RenderAttendanceSection(guest);

        // Assert.
        var buttons = cut.FindAll(".attendance-section__row--guest .attendance-section__btn");
        Assert.Equal(
            new[] { ("✓", true), ("?", false), ("✗", false) },
            buttons.Select(x => (x.TextContent.Trim(), x.ClassList.Contains("attendance-section__btn--active"))).ToArray());
    }

    [Fact]
    public void Render_GuestAttendance_RendersChefButtonAndStatusButtonGroup()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);

        // Act.
        var cut = RenderAttendanceSection(guest);

        // Assert.
        Assert.Equal(
            (1, 1),
            (cut.FindAll(".attendance-section__row--guest .attendance-section__chef-btn").Count,
             cut.FindAll(".attendance-section__row--guest .attendance-section__btn-group").Count));
    }

    [Fact]
    public void Render_HousemateAndGuestAttendance_RendersStatusButtonsOnBothRows()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);

        // Act.
        var cut = RenderAttendanceSection(guest);

        // Assert.
        Assert.Equal(6, cut.FindAll(".attendance-section__btn").Count);
    }

    [Fact]
    public void Render_NoGuestAttendance_RendersNoGuestRows()
    {
        // Arrange & Act.
        var cut = RenderAttendanceSection();

        // Assert.
        Assert.Empty(cut.FindAll(".attendance-section__row--guest"));
    }

    [Fact]
    public async Task ChefButtonClick_GuestRow_SavesGuestChefStatus()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);
        SetupSaveGuestChefStatus();
        var cut = RenderAttendanceSection(guest);

        // Act.
        await cut.Find(".attendance-section__row--guest .attendance-section__chef-btn").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.SaveGuestChefStatusAsync(Date, _guestId, true), Times.Once);
    }

    [Fact]
    public async Task NotEatingInButtonClick_GuestRowOnWideViewport_RemovesGuestFromDay()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);
        SetupRemoveGuestFromDay();
        var cut = RenderAttendanceSection(guest);

        // Act.
        await cut.Find(".attendance-section__row--guest .attendance-section__btn:last-child").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.RemoveGuestFromDayAsync(Date, _guestId), Times.Once);
    }

    [Fact]
    public async Task EatingInButtonClick_GuestRowOnWideViewport_DoesNotRemoveGuest()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);
        var cut = RenderAttendanceSection(guest);

        // Act.
        await cut.Find(".attendance-section__row--guest .attendance-section__btn:first-child").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.RemoveGuestFromDayAsync(It.IsAny<string>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task NotEatingInButtonClick_GuestRowOnNarrowViewport_ExpandsFirstAndRemovesGuestAfterSecondClick()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);
        SetupRemoveGuestFromDay();
        SetupNarrowViewport();
        var cut = RenderAttendanceSection(guest);
        var activeButton = cut.Find(".attendance-section__row--guest .attendance-section__btn--active");
        await activeButton.ClickAsync();
        _cachedApiMock.Verify(x => x.RemoveGuestFromDayAsync(It.IsAny<string>(), It.IsAny<Guid>()), Times.Never);

        // Act.
        await cut.Find(".attendance-section__row--guest .attendance-section__btn:last-child").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.RemoveGuestFromDayAsync(Date, _guestId), Times.Once);
    }

    [Fact]
    public async Task QuestionMarkButtonClick_GuestRowOnNarrowViewport_SavesUnknownStatusWithoutRemovingGuest()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);
        SetupNarrowViewport();
        SetupSaveGuestStatus(AttendanceStatus.Unknown);
        var cut = RenderAttendanceSection(guest);
        await cut.Find(".attendance-section__row--guest .attendance-section__btn--active").ClickAsync();

        // Act.
        await cut.Find(".attendance-section__row--guest .attendance-section__btn:nth-child(2)").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.SaveGuestStatusAsync(Date, _guestId, AttendanceStatus.Unknown), Times.Once);
        _cachedApiMock.Verify(x => x.RemoveGuestFromDayAsync(It.IsAny<string>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task QuestionMarkButtonClick_GuestRowOnWideViewport_SavesUnknownStatus()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);
        SetupSaveGuestStatus(AttendanceStatus.Unknown);
        var cut = RenderAttendanceSection(guest);

        // Act.
        await cut.Find(".attendance-section__row--guest .attendance-section__btn:nth-child(2)").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.SaveGuestStatusAsync(Date, _guestId, AttendanceStatus.Unknown), Times.Once);
    }

    [Fact]
    public async Task CheckButtonClick_UnknownGuestRowOnWideViewport_SavesEatingInStatus()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false) with { Status = AttendanceStatus.Unknown };
        SetupSaveGuestStatus(AttendanceStatus.EatingIn);
        var cut = RenderAttendanceSection(guest);

        // Act.
        await cut.Find(".attendance-section__row--guest .attendance-section__btn:first-child").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.SaveGuestStatusAsync(Date, _guestId, AttendanceStatus.EatingIn), Times.Once);
    }

    [Fact]
    public async Task QuestionMarkButtonClick_GuestRowOnWideViewportSaveFails_RollsBackToEatingIn()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false);
        _cachedApiMock
            .Setup(x => x.SaveGuestStatusAsync(Date, _guestId, AttendanceStatus.Unknown))
            .ReturnsAsync(false);
        var cut = RenderAttendanceSection(guest);

        // Act.
        await cut.Find(".attendance-section__row--guest .attendance-section__btn:nth-child(2)").ClickAsync();

        // Assert.
        Assert.Equal("✓", cut.Find(".attendance-section__row--guest .attendance-section__btn--active").TextContent.Trim());
    }

    [Fact]
    public void Render_UnknownGuestAttendance_RendersQuestionMarkActive()
    {
        // Arrange.
        var guest = CreateGuestAttendance(false) with { Status = AttendanceStatus.Unknown };

        // Act.
        var cut = RenderAttendanceSection(guest);

        // Assert.
        Assert.Equal("?", cut.Find(".attendance-section__row--guest .attendance-section__btn--active").TextContent.Trim());
    }

    [Fact]
    public void Render_GuestSessionNotAttending_ShowsJoinButtonInsteadOfAddGuestIcon()
    {
        // Act.
        var cut = RenderGuestSession();

        // Assert.
        Assert.Single(cut.FindAll(".attendance-section__join-btn"));
        Assert.Empty(cut.FindAll(".attendance-section__add-guest-btn"));
    }

    [Fact]
    public void Render_GuestSessionAttending_HidesJoinButtonAndAddGuestIcon()
    {
        // Act.
        var cut = RenderGuestSession(CreateGuestAttendance(false));

        // Assert.
        Assert.Empty(cut.FindAll(".attendance-section__join-btn"));
        Assert.Empty(cut.FindAll(".attendance-section__add-guest-btn"));
    }

    [Fact]
    public void Render_HousemateSession_ShowsAddGuestIconWithoutJoinButton()
    {
        // Act.
        var cut = RenderAttendanceSection();

        // Assert.
        Assert.Single(cut.FindAll(".attendance-section__add-guest-btn"));
        Assert.Empty(cut.FindAll(".attendance-section__join-btn"));
    }

    [Fact]
    public async Task JoinButtonClick_GuestSession_AddsGuestToDay()
    {
        // Arrange.
        SetupAddGuestToDay();
        var cut = RenderGuestSession();

        // Act.
        await cut.Find(".attendance-section__join-btn").ClickAsync();

        // Assert.
        _cachedApiMock.Verify(x => x.AddGuestToDayAsync(Date, _guestId), Times.Once);
    }

    [Fact]
    public async Task MouseEnter_HousemateRowInGuestSessionOnNarrowPointerViewport_KeepsRowCollapsed()
    {
        // Arrange.
        SetupNarrowViewport();
        SetupPointerDevice();
        var cut = RenderGuestSession(CreateGuestAttendance(false));

        // Act.
        await cut.Find(".attendance-section__row:not(.attendance-section__row--guest)").TriggerEventAsync("onmouseenter", new MouseEventArgs());

        // Assert.
        Assert.Empty(cut.FindAll(".attendance-section__btn-group--expanded"));
    }

    [Fact]
    public async Task MouseEnter_OwnGuestRowOnReadOnlyDayOnNarrowPointerViewport_KeepsRowCollapsed()
    {
        // Arrange.
        SetupNarrowViewport();
        SetupPointerDevice();
        var cut = RenderGuestSession(CreateGuestAttendance(false));
        cut.Render(parameters => parameters.Add(x => x.IsReadOnly, true));

        // Act.
        await cut.Find(".attendance-section__row--guest").TriggerEventAsync("onmouseenter", new MouseEventArgs());

        // Assert.
        Assert.Empty(cut.FindAll(".attendance-section__btn-group--expanded"));
    }

    [Fact]
    public async Task MouseEnter_OwnGuestRowOnNarrowPointerViewport_ExpandsRow()
    {
        // Arrange.
        SetupNarrowViewport();
        SetupPointerDevice();
        var cut = RenderGuestSession(CreateGuestAttendance(false));

        // Act.
        await cut.Find(".attendance-section__row--guest").TriggerEventAsync("onmouseenter", new MouseEventArgs());

        // Assert.
        Assert.Single(cut.FindAll(".attendance-section__btn-group--expanded"));
    }

    private IRenderedComponent<AttendanceSection> RenderGuestSession(params AttendanceDto[] guests)
    {
        var housemate = new AttendanceDto(Guid.NewGuid(), "Alice", HousemateColors.Palette[0], AttendanceStatus.Unknown, false);

        return Render<AttendanceSection>(parameters => parameters
            .Add(x => x.Date, Date)
            .Add(x => x.Attendance, new List<AttendanceDto> { housemate })
            .Add(x => x.GuestAttendance, guests.ToList())
            .Add(x => x.ActivePersonId, _guestId)
            .Add(x => x.IsGuestSession, true));
    }

    private IRenderedComponent<AttendanceSection> RenderAttendanceSection(params AttendanceDto[] guests)
    {
        var housemate = new AttendanceDto(Guid.NewGuid(), "Alice", HousemateColors.Palette[0], AttendanceStatus.Unknown, false);

        return Render<AttendanceSection>(parameters => parameters
            .Add(x => x.Date, Date)
            .Add(x => x.Attendance, new List<AttendanceDto> { housemate })
            .Add(x => x.GuestAttendance, guests.ToList())
            .Add(x => x.ActivePersonId, housemate.HousemateId));
    }

    private void SetupSaveGuestChefStatus()
    {
        _cachedApiMock
            .Setup(x => x.SaveGuestChefStatusAsync(Date, _guestId, It.IsAny<bool>()))
            .ReturnsAsync(true);
    }

    private void SetupAddGuestToDay()
    {
        _cachedApiMock
            .Setup(x => x.AddGuestToDayAsync(Date, _guestId))
            .ReturnsAsync(true);
    }

    private void SetupRemoveGuestFromDay()
    {
        _cachedApiMock
            .Setup(x => x.RemoveGuestFromDayAsync(Date, _guestId))
            .ReturnsAsync(true);
    }

    private void SetupSaveGuestStatus(AttendanceStatus status)
    {
        _cachedApiMock
            .Setup(x => x.SaveGuestStatusAsync(Date, _guestId, status))
            .ReturnsAsync(true);
    }

    private void SetupNarrowViewport()
    {
        JSInterop.Setup<bool>("happie.registerViewportListener", _ => true).SetResult(true);
    }

    private void SetupPointerDevice()
    {
        JSInterop.Setup<bool>("happie.hasPointerDevice").SetResult(true);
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

    private AttendanceDto CreateGuestAttendance(bool isChef) =>
        new(_guestId, "Gina", HousemateColors.Palette[1], AttendanceStatus.EatingIn, isChef);
}
