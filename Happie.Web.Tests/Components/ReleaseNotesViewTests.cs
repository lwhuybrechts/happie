using System.Globalization;
using Bunit;
using Happie.Shared.ReleaseNotes;
using Happie.Web.Components;
using Happie.Web.Tests.Helpers;

namespace Happie.Web.Tests.Components;

public class ReleaseNotesViewTests : BunitContext
{
    public ReleaseNotesViewTests()
    {
        this.RegisterSettingsServices();
    }

    [Fact]
    public void Render_WhileLoading_ShowsDelayedLoadingDotsOnly()
    {
        // Arrange.
        var pendingLoad = new TaskCompletionSource<ReleaseNotesFile>();
        this.RegisterReleaseNotesService(() => pendingLoad.Task);

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal(
            (1, 1, 0, 0),
            (cut.FindAll(".loading-delayed").Count,
                cut.FindComponents<LoadingDots>().Count,
                cut.FindAll(".release-notes__entry").Count,
                cut.FindAll(".release-notes__message").Count));
    }

    [Fact]
    public void Render_LoadFails_ShowsErrorAlert()
    {
        // Arrange.
        this.RegisterReleaseNotesService(() => Task.FromException<ReleaseNotesFile>(new HttpRequestException()));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        var alert = cut.Find("[role='alert']");
        Assert.Equal(("ReleaseNotes_LoadFailed", 0), (alert.TextContent.Trim(), cut.FindAll(".release-notes__entry").Count));
    }

    [Fact]
    public void Render_NoReleases_ShowsEmptyMessage()
    {
        // Arrange.
        this.RegisterReleaseNotesService(new ReleaseNotesFile([], []));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal(
            ("ReleaseNotes_Empty", 0),
            (cut.Find(".release-notes__message").TextContent.Trim(), cut.FindAll(".release-notes__entry").Count));
    }

    [Fact]
    public void Render_Releases_ShowsNewestVersionFirstUsingNumericOrder()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(
            CreateEntry("1.0.9", "2026-01-01"),
            CreateEntry("1.0.10", "2026-01-03"),
            CreateEntry("1.0.2", "2025-12-01")));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal(
            ["v1.0.10", "v1.0.9", "v1.0.2"],
            cut.FindAll(".release-notes__version").Select(x => x.FirstChild!.TextContent.Trim()).ToList());
    }

    [Theory]
    [InlineData("en", "5 January 2026")]
    [InlineData("nl", "5 januari 2026")]
    public void Render_Culture_FormatsDateInThatCulture(string culture, string expectedDate)
    {
        // Arrange.
        SetupCulture(culture);
        this.RegisterReleaseNotesService(CreateFile(CreateEntry("1.0.2", "2026-01-05")));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal(expectedDate, cut.Find(".release-notes__date").TextContent.Trim());
    }

    [Theory]
    [InlineData("en", "Dark mode")]
    [InlineData("nl", "Donkere modus")]
    public void Render_Culture_ShowsNoteInThatLanguage(string culture, string expectedNote)
    {
        // Arrange.
        SetupCulture(culture);
        this.RegisterReleaseNotesService(CreateFile(CreateEntry("1.0.2", "2026-01-05")));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal(expectedNote, cut.Find(".release-notes__list li").TextContent.Trim());
    }

    [Theory]
    [InlineData("nl", "Only English")]
    [InlineData("en", "Alleen Nederlands")]
    public void Render_NoteMissingActiveLanguage_FallsBackToOtherLanguage(string culture, string expectedNote)
    {
        // Arrange.
        SetupCulture(culture);
        var note = culture == "nl" ? new LocalizedNote("", "Only English") : new LocalizedNote("Alleen Nederlands", "");
        this.RegisterReleaseNotesService(CreateFile(new ReleaseNoteEntry("1.0.2", "2026-01-05", [note])));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal(expectedNote, cut.Find(".release-notes__list li").TextContent.Trim());
    }

    [Fact]
    public void Render_UnreleasedNotes_AreNotShown()
    {
        // Arrange.
        SetupCulture("en");
        var releaseNotes = new ReleaseNotesFile(
            [new LocalizedNote("Nog niet uit", "Not out yet")],
            [CreateEntry("1.0.2", "2026-01-05")]);
        this.RegisterReleaseNotesService(releaseNotes);

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.DoesNotContain("Not out yet", cut.Markup);
    }

    private static void SetupCulture(string culture)
    {
        CultureInfo.CurrentUICulture = new CultureInfo(culture);
        CultureInfo.CurrentCulture = new CultureInfo(culture);
    }

    private static ReleaseNotesFile CreateFile(params ReleaseNoteEntry[] entries) =>
        new([], entries);

    private static ReleaseNoteEntry CreateEntry(string version, string date) =>
        new(version, date, [new LocalizedNote("Donkere modus", "Dark mode")]);
}
