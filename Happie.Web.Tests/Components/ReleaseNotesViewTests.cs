using System.Globalization;
using Bunit;
using Happie.Shared.ReleaseNotes;
using Happie.Web.Components;
using Happie.Web.Services;
using Happie.Web.Tests.Helpers;
using Microsoft.Extensions.DependencyInjection;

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

    [Fact]
    public void Render_NotesWithAndWithoutDetails_ShowsToggleOnlyForNoteWithDetails()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(CreateEntryWithMixedNotes("1.0.2")));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal(
            (1, 2),
            (cut.FindAll(".release-notes__toggle").Count, cut.FindAll(".release-notes__list li").Count));
    }

    [Fact]
    public void Render_NoteWithDetailsWithoutNewSinceVersion_IsCollapsed()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(CreateEntryWithMixedNotes("1.0.2")));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal(
            ("false", 0),
            (cut.Find(".release-notes__toggle").GetAttribute("aria-expanded"), cut.FindAll(".release-notes__details").Count));
    }

    [Fact]
    public void Render_NoNewSinceVersion_ShowsNoPreviousVersionsButton()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(
            CreateEntryWithMixedNotes("1.0.2"),
            CreateEntryWithMixedNotes("1.0.1")));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        Assert.Equal((0, 2), (cut.FindAll(".release-notes__previous").Count, cut.FindAll(".release-notes__entry").Count));
    }

    [Fact]
    public void Click_CollapsedToggle_ShowsDetailsAndSetsAriaExpandedTrue()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(CreateEntryWithMixedNotes("1.0.2")));
        var cut = Render<ReleaseNotesView>();

        // Act.
        cut.Find(".release-notes__toggle").Click();

        // Assert.
        Assert.Equal(
            ("true", "Details of dark mode"),
            (cut.Find(".release-notes__toggle").GetAttribute("aria-expanded"), cut.Find(".release-notes__details").TextContent.Trim()));
    }

    [Fact]
    public void Click_ExpandedToggle_HidesDetailsAndSetsAriaExpandedFalse()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(CreateEntryWithMixedNotes("1.0.2")));
        var cut = Render<ReleaseNotesView>();
        cut.Find(".release-notes__toggle").Click();

        // Act.
        cut.Find(".release-notes__toggle").Click();

        // Assert.
        Assert.Equal(
            ("false", 0),
            (cut.Find(".release-notes__toggle").GetAttribute("aria-expanded"), cut.FindAll(".release-notes__details").Count));
    }

    [Fact]
    public void Click_Toggle_LeavesOtherNotesAndEntriesUnaffected()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(
            CreateEntryWithMixedNotes("1.0.2"),
            CreateEntryWithMixedNotes("1.0.1")));
        var cut = Render<ReleaseNotesView>();

        // Act.
        cut.FindAll(".release-notes__toggle")[0].Click();

        // Assert.
        Assert.Equal(
            ["true", "false"],
            cut.FindAll(".release-notes__toggle").Select(x => x.GetAttribute("aria-expanded")).ToList());
    }

    [Fact]
    public void Click_ToggleOfOneNote_DoesNotChangeSecondNoteWithDetailsInSameEntry()
    {
        // Arrange.
        SetupCulture("en");
        var entry = new ReleaseNoteEntry("1.0.2", "2026-01-05",
        [
            new LocalizedNote("Eerste", "First", "Eerste details", "First details"),
            new LocalizedNote("Tweede", "Second", "Tweede details", "Second details"),
        ]);
        this.RegisterReleaseNotesService(CreateFile(entry));
        var cut = Render<ReleaseNotesView>();

        // Act.
        cut.FindAll(".release-notes__toggle")[1].Click();

        // Assert.
        Assert.Equal(
            ["Second details"],
            cut.FindAll(".release-notes__details").Select(x => x.TextContent.Trim()).ToList());
    }

    [Fact]
    public void Render_NoteWithDetails_UsesButtonElementOfTypeButtonWithNoteText()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(CreateEntryWithMixedNotes("1.0.2")));

        // Act.
        var cut = Render<ReleaseNotesView>();

        // Assert.
        var toggle = cut.Find(".release-notes__toggle");
        Assert.Equal(("BUTTON", "button", "Dark mode"), (toggle.TagName, toggle.GetAttribute("type"), toggle.TextContent.Trim()));
    }

    [Theory]
    [InlineData("nl", "English only details")]
    [InlineData("en", "Alleen Nederlandse details")]
    public void Click_DetailsMissingActiveLanguage_ShowsDetailsInOtherLanguage(string culture, string expectedDetails)
    {
        // Arrange.
        SetupCulture(culture);
        var note = culture == "nl"
            ? new LocalizedNote("Donkere modus", "Dark mode", "", "English only details")
            : new LocalizedNote("Donkere modus", "Dark mode", "Alleen Nederlandse details", "");
        this.RegisterReleaseNotesService(CreateFile(new ReleaseNoteEntry("1.0.2", "2026-01-05", [note])));
        var cut = Render<ReleaseNotesView>();

        // Act.
        cut.Find(".release-notes__toggle").Click();

        // Assert.
        Assert.Equal(expectedDetails, cut.Find(".release-notes__details").TextContent.Trim());
    }

    [Fact]
    public void Click_DetailsContainMarkup_ShowsMarkupAsText()
    {
        // Arrange.
        SetupCulture("en");
        const string markup = "<b>Bold</b> & <script>alert(1)</script>";
        var note = new LocalizedNote("Donkere modus", "Dark mode", markup, markup);
        this.RegisterReleaseNotesService(CreateFile(new ReleaseNoteEntry("1.0.2", "2026-01-05", [note])));
        var cut = Render<ReleaseNotesView>();

        // Act.
        cut.Find(".release-notes__toggle").Click();

        // Assert.
        var details = cut.Find(".release-notes__details");
        Assert.Equal((markup, 0), (details.TextContent.Trim(), details.Children.Length));
    }

    [Fact]
    public async Task Click_GuestSession_ExpandsDetails()
    {
        // Arrange.
        SetupCulture("en");
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey).SetResult(ActiveHousemateService.GuestRole);
        this.RegisterReleaseNotesService(CreateFile(CreateEntryWithMixedNotes("1.0.2")));
        await Services.GetRequiredService<ActiveHousemateService>().InitializeAsync();
        var cut = Render<ReleaseNotesView>();

        // Act.
        cut.Find(".release-notes__toggle").Click();

        // Assert.
        Assert.Equal(
            (true, "true"),
            (Services.GetRequiredService<ActiveHousemateService>().IsGuest, cut.Find(".release-notes__toggle").GetAttribute("aria-expanded")));
    }

    [Fact]
    public void Render_NewSinceVersion_ShowsOnlyNewEntries()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(
            CreateEntryWithMixedNotes("1.0.1"),
            CreateEntryWithMixedNotes("1.0.2"),
            CreateEntryWithMixedNotes("1.0.3")));

        // Act.
        var cut = Render<ReleaseNotesView>(parameters => parameters.Add(x => x.NewSinceVersion, "1.0.1"));

        // Assert.
        Assert.Equal(
            ["v1.0.3", "v1.0.2"],
            cut.FindAll(".release-notes__version").Select(x => x.FirstChild!.TextContent.Trim()).ToList());
    }

    [Fact]
    public void Render_NewSinceVersion_ShowsDetailsOfNewEntriesExpanded()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(
            CreateEntryWithMixedNotes("1.0.1"),
            CreateEntryWithMixedNotes("1.0.2")));

        // Act.
        var cut = Render<ReleaseNotesView>(parameters => parameters.Add(x => x.NewSinceVersion, "1.0.1"));

        // Assert.
        Assert.Equal(
            ("true", "Details of dark mode"),
            (cut.Find(".release-notes__toggle").GetAttribute("aria-expanded"), cut.Find(".release-notes__details").TextContent.Trim()));
    }

    [Fact]
    public void Click_ExpandedToggleWithNewSinceVersion_CollapsesDetails()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(
            CreateEntryWithMixedNotes("1.0.1"),
            CreateEntryWithMixedNotes("1.0.2")));
        var cut = Render<ReleaseNotesView>(parameters => parameters.Add(x => x.NewSinceVersion, "1.0.1"));

        // Act.
        cut.Find(".release-notes__toggle").Click();

        // Assert.
        Assert.Equal(
            ("false", 0),
            (cut.Find(".release-notes__toggle").GetAttribute("aria-expanded"), cut.FindAll(".release-notes__details").Count));
    }

    [Fact]
    public void Render_NewSinceVersionWithPreviousEntries_ShowsPreviousVersionsButton()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(
            CreateEntryWithMixedNotes("1.0.1"),
            CreateEntryWithMixedNotes("1.0.2")));

        // Act.
        var cut = Render<ReleaseNotesView>(parameters => parameters.Add(x => x.NewSinceVersion, "1.0.1"));

        // Assert.
        var button = cut.Find(".release-notes__previous");
        Assert.Equal(("BUTTON", "WhatsNew_ShowPrevious"), (button.TagName, button.TextContent.Trim()));
    }

    [Fact]
    public void Render_NewSinceVersionWithoutPreviousEntries_ShowsNoPreviousVersionsButton()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(CreateEntryWithMixedNotes("1.0.2")));

        // Act.
        var cut = Render<ReleaseNotesView>(parameters => parameters.Add(x => x.NewSinceVersion, "1.0.1"));

        // Assert.
        Assert.Empty(cut.FindAll(".release-notes__previous"));
    }

    [Fact]
    public void Click_PreviousVersionsButton_ShowsPreviousEntriesCollapsedAndRemovesButton()
    {
        // Arrange.
        SetupCulture("en");
        this.RegisterReleaseNotesService(CreateFile(
            CreateEntryWithMixedNotes("1.0.1"),
            CreateEntryWithMixedNotes("1.0.2")));
        var cut = Render<ReleaseNotesView>(parameters => parameters.Add(x => x.NewSinceVersion, "1.0.1"));

        // Act.
        cut.Find(".release-notes__previous").Click();

        // Assert.
        Assert.Equal(
            ("v1.0.2,v1.0.1", "true,false", 0),
            (string.Join(",", cut.FindAll(".release-notes__version").Select(x => x.FirstChild!.TextContent.Trim())),
                string.Join(",", cut.FindAll(".release-notes__toggle").Select(x => x.GetAttribute("aria-expanded"))),
                cut.FindAll(".release-notes__previous").Count));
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

    private static ReleaseNoteEntry CreateEntryWithMixedNotes(string version) =>
        new(version, "2026-01-05",
        [
            new LocalizedNote("Donkere modus", "Dark mode", "Details van donkere modus", "Details of dark mode"),
            new LocalizedNote("Diverse bugs opgelost", "Various bugs fixed"),
        ]);
}
