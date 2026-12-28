using System.Text.Json.Nodes;
using Microsoft.Playwright;

namespace Happie.E2ETests.Infrastructure;

/// <summary>
/// Gives a page a Production_Version and fixed release notes. The local development version 1.0.0 is never reported,
/// so without this the What's new modal cannot open.
/// </summary>
public static class WhatsNewSetup
{
    /// <summary>The app version under test.</summary>
    public const string CurrentVersion = "1.0.13";

    /// <summary>The version a housemate used before the update. Releases 1.0.11 to 1.0.13 are new for them.</summary>
    public const string StoredVersion = "1.0.10";

    /// <summary>The text of a note of an older release that sits behind the previous versions button.</summary>
    public const string PreviousNoteText = "Public dishes added";

    // Three new releases and two older ones. The new releases have long details, so the dialog body scrolls on a small screen.
    private const string FixedReleaseNotes = """
        {
          "unreleased": [],
          "releases": [
            {
              "version": "1.0.13",
              "date": "2026-03-20",
              "notes": [
                {
                  "nl": "Een hele week tegelijk plannen",
                  "en": "Plan dinner for a whole week",
                  "nlDetails": "Je kunt nu meerdere dagen in een keer invullen. Kies de dagen in de kalender en vul de aanwezigheid en het gerecht één keer in. Alle gekozen dagen krijgen dezelfde gegevens, ook als een huisgenoot al iets had ingevuld. Daarna pas je een dag nog steeds los aan.",
                  "enDetails": "You can now fill in several days at once. Pick the days in the calendar and enter the attendance and the dish one time. All chosen days get the same data, also when a housemate had already filled in something. Afterwards you can still change a single day on its own."
                },
                { "nl": "Kleinere verbeteringen", "en": "Smaller fixes" }
              ]
            },
            {
              "version": "1.0.12",
              "date": "2026-03-10",
              "notes": [
                {
                  "nl": "Opmerkingen met een kleur",
                  "en": "Colored comments",
                  "nlDetails": "Opmerkingen krijgen de kleur van de huisgenoot die ze schreef. Zo zie je in één oogopslag wie wat heeft geschreven, ook als er veel opmerkingen op een dag staan. De kleur volgt de keuze die je op de pagina Huisgenoten maakt.",
                  "enDetails": "Comments get the color of the housemate who wrote them. This shows at a glance who wrote what, also when a day has many comments. The color follows the choice you make on the Housemates page."
                }
              ]
            },
            {
              "version": "1.0.11",
              "date": "2026-03-01",
              "notes": [
                {
                  "nl": "Gerechten delen met andere huishoudens",
                  "en": "Share dishes with other households",
                  "nlDetails": "Je kunt een eigen gerecht openbaar maken. Andere huishoudens zien het dan in hun lijst met openbare gerechten en kunnen het kopiëren. Je eigen gerecht blijft van jou en je kunt het altijd weer verbergen.",
                  "enDetails": "You can make one of your own dishes public. Other households then see it in their list of public dishes and can copy it. Your own dish stays yours and you can hide it again at any time."
                }
              ]
            },
            {
              "version": "1.0.10",
              "date": "2026-02-20",
              "notes": [
                { "nl": "Openbare gerechten toegevoegd", "en": "Public dishes added" }
              ]
            },
            {
              "version": "1.0.9",
              "date": "2026-02-14",
              "notes": [
                { "nl": "Donkere modus toegevoegd", "en": "Dark mode added" }
              ]
            }
          ]
        }
        """;

    /// <summary>Makes the app report the version under test and serve the fixed release notes.</summary>
    public static async Task RouteAsync(IPage page, string version = CurrentVersion)
    {
        await RouteAppVersionAsync(page, version);
        await RouteReleaseNotesAsync(page);
    }

    /// <summary>Replaces the AppVersion of the configuration file that the app loads at startup.</summary>
    public static Task RouteAppVersionAsync(IPage page, string version)
    {
        return page.RouteAsync("**/appsettings.json", async route =>
        {
            var response = await route.FetchAsync();
            var settings = JsonNode.Parse(await response.TextAsync())!.AsObject();
            settings["AppVersion"] = version;

            await route.FulfillAsync(new RouteFulfillOptions
            {
                Response = response,
                ContentType = "application/json",
                Body = settings.ToJsonString(),
            });
        });
    }

    /// <summary>Serves the fixed release notes instead of the shipped file, which grows with every release.</summary>
    public static Task RouteReleaseNotesAsync(IPage page)
    {
        return page.RouteAsync("**/release-notes.json", route => route.FulfillAsync(new RouteFulfillOptions
        {
            Status = 200,
            ContentType = "application/json",
            Body = FixedReleaseNotes,
        }));
    }
}
