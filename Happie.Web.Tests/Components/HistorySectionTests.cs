using Bunit;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Happie.Shared.Resources;
using Happie.Web.Components;
using Happie.Web.Resources;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moq;

namespace Happie.Web.Tests.Components;

/// <summary>Tests for <see cref="HistorySection"/>.</summary>
public class HistorySectionTests : BunitContext
{
    private const string GuestColor = "#33AA55";

    private readonly Mock<IStringLocalizer<AppStrings>> _localizerMock = new();
    private readonly Guid _guestId = Guid.NewGuid();

    public HistorySectionTests()
    {
        SetupLocalizer();

        Services.AddSingleton(_localizerMock.Object);
        Services.AddSingleton<SharedStringResolver>();
    }

    [Fact]
    public void Render_EntryWithColorOfPersonNotAttending_UsesEntryColor()
    {
        // Arrange.
        var entry = CreateEntry(GuestColor);

        // Act.
        var cut = Render<HistorySection>(parameters => parameters
            .Add(x => x.History, new List<HistoryEntryDto> { entry })
            .Add(x => x.Attendance, new List<AttendanceDto>()));

        // Assert.
        Assert.Contains(GuestColor, cut.Find(".avatar").GetAttribute("style"), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Render_EntryWithoutColorAndNotAttending_UsesGreyFallback()
    {
        // Arrange.
        var entry = CreateEntry(null);

        // Act.
        var cut = Render<HistorySection>(parameters => parameters
            .Add(x => x.History, new List<HistoryEntryDto> { entry })
            .Add(x => x.Attendance, new List<AttendanceDto>()));

        // Assert.
        Assert.Contains("#9E9E9E", cut.Find(".avatar").GetAttribute("style"), StringComparison.OrdinalIgnoreCase);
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

    private HistoryEntryDto CreateEntry(string? color) =>
        new(DateTimeOffset.Now, _guestId, "Gina", ChangeType.GuestRemoved, TranslationKeys.HistoryGuestRemoved, "{}", color);
}
