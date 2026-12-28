# Design Document

## Overview

This feature extends the finished `release-notes` and `version-tracking` features in three steps.

1. **Note details.** A note in `release-notes.json` gets optional details in both languages. `ReleaseNotesView` shows a note with details as a button that expands the details inline. The writing rules are revised as one set, the agent proposal flow covers details, the stamping tool keeps details with their note, and a one-time backfill drafts details for the existing releases.
2. **Session start.** The version report moves from `LoginPage` to the first render of `MainLayout` with a signed-in housemate. That moment is the new definition of a session start, and it also covers app starts on a deep link and reloads on any page.
3. **What's new modal.** The version report endpoint already stores the last reported app version on each housemate. It now returns the value it replaces. When that previous version is lower than the running `App_Version` and release notes exist in between, `SettingsModal` opens on its What's new view. It reuses `ReleaseNotesView` in a mode that shows only the new versions with their details expanded, a "Show previous versions" button, and a hint where to find the release notes later.

### Key Decisions

| Decision | Choice | Reason |
|---|---|---|
| Where details live | Optional `nlDetails` and `enDetails` on the note, not on the release entry | A version can hold several notes (1.0.89 has two), and the details explain one note. Stamping and `Apply` then move details with the note without extra rules. For a version with one note, tapping the note is the same as tapping the version. |
| Shape of details in the model | Two optional strings on `LocalizedNote`, not a nested record | The record keeps value equality, so `Apply` compares a note and its details in one comparison (2.9). The serializer stays a flat one-line writer. |
| How details are shown | Inline expansion in the same list, with a `<button>` as the toggle | No second view and no navigation. A button gives keyboard support and `aria-expanded` for free. |
| Details length | Usually one to three sentences by the writing rules, with a hard limit of 1000 characters per language in `Validate` | A large or complicated feature may need more than three sentences. The writing rules keep the aim short, and the hard limit only catches runaway text. 1000 characters is about six to eight sentences, and the longest example so far (1.0.132) is about 230. |
| Source of the previous version | The `AppVersion` on the housemate record, returned by `PUT /api/housemates/version` | `version-tracking` already stores it per housemate, so no second record is needed (6.11). The existing request does a read and a write on the same row, so returning the old value costs nothing extra and cannot race with the overwrite. |
| Alternative rejected | A separate `GET` before the `PUT`, or a new `lastSeenVersion` column | A second call can race with the overwrite and doubles the requests. A new column duplicates data and must be kept in sync. |
| Response of the report | Status 200 with `{ "previousVersion": ... }` for a Production_Version, 204 for `1.0.0` | The local development version never persists, so there is nothing to return. A new response type `ReportVersionResponse` follows the contract naming rules. |
| Definition of a session start | The first render of `MainLayout` in an app lifecycle while a housemate is signed in | A new app version only becomes active when the WebAssembly app loads, because the service worker update needs a full reload. One app lifecycle with a signed-in housemate is therefore exactly the unit in which the version can change. `VersionTracker` already uses that unit through its in-memory flag. |
| Where the report runs | `SessionStartHost` in `MainLayout`, no longer `LoginPage` | Every signed-in page uses `MainLayout`, so the report runs for a fresh login, a return visit, a push notification link that opens `/day/...` directly, and a reload on any page (7.1 to 7.4). Today `LoginPage` is skipped in the last two cases, and the stored version stays old. |
| Alternative rejected | Keep the calls in `LoginPage` and add one in `MainLayout` | Two call sites for one event. The tracker flag would prevent double reports, but the rule "a session starts in `MainLayout`" is simpler to keep correct. |
| First start after deployment | Works without special handling | Housemates that used the app before have a stored version, so the modal shows at once. A housemate with no stored version has nothing to compare, so nothing shows. |
| Guests | The report still runs, no modal | The report runs for every signed-in session as today, and the backend answers 404 for guests, so guests never have a previous version. The host also skips the check for a guest session. |
| When the version counts as seen | At the session start, when the report overwrites it | There is no separate acknowledgement, which is the price of reusing the stored value. A user who closes the app with the modal open does not see it again. This is accepted. |
| Decision logic | Pure `WhatsNewSelector.GetNewEntries` in `Happie.Shared/ReleaseNotes` | The rules have several cases (no value, invalid value, equal, lower, no entries). A pure function is testable with FsCheck, and the same version comparison orders the list. |
| How the host gets the previous version | `VersionTracker.GetPreviousVersionAsync()` awaits the one report task | The tracker fires the report in the background. The host waits for the same task in `OnAfterRenderAsync`, so rendering and navigation are not delayed (8.3). |
| Reuse of the list | Parameter `NewSinceVersion` on `ReleaseNotesView` | Requirement 11.1. Without the parameter the view behaves exactly as today. |
| Reuse of the dialog | A What's new view in `SettingsModal`, opened through the parameter `WhatsNewSinceVersion` | Requirement 11.9. `SettingsModal` already switches between a settings view and a release notes view, so the update message is a third view of the same dialog and needs no second dialog, CSS file or test class. |
| Alternative rejected | A separate `WhatsNewModal` around `ReleaseNotesView` | It was built first and replaced on the user's request: it duplicated the dialog frame around the same list. A shared dialog extracted from both was also rejected, because it adds a component for one reuse. |
| Previous versions | Hidden behind a button inside the view, below the new entries | The button scrolls with the content, so the footer keeps the hint and the close button. |
| Where-to-find hint | Two strings, one per layout, switched by the 641px media query | The same pattern as the version line in `SettingsModal`. No JavaScript viewport detection. |
| Pipeline | No change to `deploy.yml`, tool and models change | The tool already serializes the whole entry. The pipeline passes the entry file between jobs without reading it. |
| Details for existing releases | One-time Details_Backfill with a review document | Requirement 5. The user approves before the shipped file changes. |

## Architecture

```mermaid
flowchart TD
    A[MainLayout first render<br/>housemate signed in] --> B[SessionStartHost]
    B --> C[VersionTracker.ReportVersionAsync<br/>fire and forget, once per app lifecycle]
    C --> D[PUT /api/housemates/version]
    D --> E[HousemateHandler.ReportVersionAsync<br/>read old AppVersion, write new]
    E -->|200 previousVersion| F[report task result]
    E -->|204, 404, failure, skipped| F0[no previous version]
    B -->|not a guest session| G[WhatsNewService.CheckAsync]
    G --> H[await VersionTracker.GetPreviousVersionAsync]
    F --> H
    F0 --> H
    G --> I[ReleaseNotesService.LoadAsync]
    H --> J[WhatsNewSelector.GetNewEntries]
    I --> J
    J -->|no entries| Z[Nothing]
    J -->|entries| K[SettingsModal open on What's new view]
    K --> L[ReleaseNotesView NewSinceVersion]
```

```mermaid
sequenceDiagram
    participant U as User
    participant L as MainLayout / SessionStartHost
    participant T as VersionTracker
    participant A as API
    participant V as ReleaseNotesView
    U->>L: opens the app (any signed-in page)
    L->>T: ReportVersionAsync
    T->>A: PUT housemates/version (1.0.133)
    L->>T: GetPreviousVersionAsync (waits)
    A-->>T: 200 previousVersion 1.0.130
    T-->>L: 1.0.130
    L->>V: open modal, NewSinceVersion 1.0.130
    V-->>U: 1.0.131 to 1.0.133, details expanded, "Show previous versions"
    U->>V: Show previous versions
    V-->>U: 1.0.130 and older, collapsed
    U->>L: Close
```

## Components and Interfaces

### Backend: version report returns the previous version

| Item | Change |
|---|---|
| `Happie.Shared/Contracts/ReportVersionResponse.cs` | New. `record ReportVersionResponse(string? PreviousVersion)` with `[JsonPropertyName("previousVersion")]`. Name follows the `Response` suffix rule for top-level response envelopes. |
| `Happie.Api/Results/ReportVersionResult.cs` | New. `record ReportVersionResult(ReportVersionOutcome Outcome, string? PreviousVersion)`. Internal handler return type, in `Happie.Api.Results`. |
| `IHousemateHandler.ReportVersionAsync` and `HousemateHandler` | Return `ReportVersionResult`. After the existing validation, `1.0.0` check and lookup, keep `housemate.AppVersion` as `PreviousVersion` before `housemate with { AppVersion = trimmedVersion }` is written. `Skipped`, `NotFound` and `ValidationError` carry a null `PreviousVersion`. |
| `HousematesFunction.ReportVersionAsync` | `Success` returns `new OkObjectResult(new ReportVersionResponse(previousVersion))`. `Skipped` stays `NoContentResult`. Error mapping and the authorization policy stay unchanged. |
| `Happie.Api` mappers, entities, `HousemateDto` | No change. `HousemateDto` still has no version property. |

The caller can read only the value of their own record, because the housemate comes from the request headers (6.5). The previous version is a version string that the same housemate sent earlier, so it reveals nothing new to them.

### Client: `VersionTracker`

`ReportVersionAsync()` keeps its signature, preconditions (once per app lifecycle, online, not `1.0.0`) and fire-and-forget behavior (6.10, 7.6). Inside, `SendVersionAsync` now returns `Task<string?>`: it sends the request with the existing 10 second timeout, and when the status is 200 it reads `ReportVersionResponse` and returns `PreviousVersion`. It returns null for every other status and for every exception. The tracker keeps the task in a field.

New method `GetPreviousVersionAsync()` returns the result of that task, or a completed task with null when no report was started. It never throws, because the task catches everything.

### Client: session start

| Component | Role |
|---|---|
| `SessionStartHost` (`Components/`) | Rendered once in `MainLayout`, after `<SyncToast />`. In `OnAfterRenderAsync(firstRender)`, when `ActiveHousemateService.Id.HasValue`, it calls `VersionTracker.ReportVersionAsync()` (7.1 to 7.4, 7.7). When the session is not a guest session, it then calls `WhatsNewService.CheckAsync()`, stores the result, and re-renders with `<SettingsModal IsOpen="true" WhatsNewSinceVersion="..." />` (8.2, 8.5). `OnClose` closes the modal. |
| `LoginPage` (changed) | The two calls to `VersionTracker.ReportVersionAsync()` and the `@inject VersionTracker` are removed (7.5). Its redirect logic stays as it is. |
| `MainLayout` (changed) | Renders `<SessionStartHost />`. Its existing first-render logic (push permission, pending navigation) stays. A pending navigation from a push notification for another household clears the session and reloads, which starts a new app lifecycle, so no report goes to the wrong household. |

`SessionStartHost` reads the housemate id from `ActiveHousemateService`, the same source that `MainLayout` uses for its first-render logic, so it waits for the same initialization. The housemate switch on `HousematesPage` does not re-render `MainLayout` for the first time, and the tracker flag blocks any further report, so the `version-tracking` rule about housemate switches still holds (7.6).

### Shared models and logic (`Happie.Shared/ReleaseNotes/`, namespace `Happie.Shared.ReleaseNotes`)

One type per file. Existing types are listed with their changes only.

```csharp
// Changed: optional details per language.
public sealed record LocalizedNote(string Nl, string En, string? NlDetails = null, string? EnDetails = null)
{
    // Existing. Returns the text of the requested language, or the other language when it is empty.
    public string GetText(Locale locale);

    // True when either details text is set, even when it is invalid. Used by the serializer and by Validate.
    public bool HasDetails { get; }

    // Returns the details of the requested language, or the other language when it is empty.
    // Returns null when the note has no usable details in either language.
    public string? GetDetails(Locale locale);
}

// Entries split by a version threshold.
public sealed record ReleaseNotesPartition(
    IReadOnlyList<ReleaseNoteEntry> NewEntries,
    IReadOnlyList<ReleaseNoteEntry> PreviousEntries);

public static class WhatsNewSelector
{
    // Returns the releases with reportedVersion < version <= currentVersion, newest first.
    // Returns an empty list when a version does not parse, or when currentVersion is not higher than reportedVersion.
    public static IReadOnlyList<ReleaseNoteEntry> GetNewEntries(ReleaseNotesFile file, string? reportedVersion, string currentVersion);
}
```

Changes to existing types:

- `ReleaseNotesFile.Partition(string sinceVersion)` returns a `ReleaseNotesPartition`. `NewEntries` holds the releases with a version greater than `sinceVersion`, `PreviousEntries` the others, both in descending numeric order. A `sinceVersion` that does not parse puts all entries in `NewEntries`.
- `ReleaseNotesFile.Validate` also reports, for notes in `unreleased` and `releases`: only one of `NlDetails` and `EnDetails` set, either one empty or whitespace, or either longer than 1000 characters (2.3, 2.4). A note without details stays valid (2.2). The limit is a constant `MaxDetailsLength`.
- `ReleaseNotesSerializer` writes `, "nlDetails": "...", "enDetails": "..."` after `en`, on the same line, only when `HasDetails` is true (2.6, 2.7). Reading uses the record's optional constructor parameters, so existing files load unchanged.
- `ReleaseNotesStamper.Stamp` and `Apply` need no new logic: details are part of the note record, so they move with the note (2.8), and `Apply` removes a note from `unreleased` by record equality, so the same texts with other details remain (2.9). Tests pin this down.

Versions compare with `System.Version`. The app version has the form `1.0.133`, and `Version.TryParse` accepts it.

### Stamping and commit-back pipeline

The pipeline needs details support only through the tool and the models:

- `stamp` writes the Entry_File with `System.Text.Json` and camelCase names from `ReleaseNoteEntry`, so `nlDetails` and `enDetails` appear in it (2.10). `apply` reads it with the same options (2.11). `.github/workflows/deploy.yml` passes the file as an artifact and does not read it, so it needs no change.
- Both commands call `Validate` before they write, so invalid details stop the build (2.12). This is the same guard as for invalid texts (`release-notes` requirement 6.6).
- Example tests in the tool tests run the real commands on temporary files with details in the Unreleased_Section and check the Entry_File and the final file.

### Web services and components (`Happie.Web`)

| Component | Role |
|---|---|
| `WhatsNewService` (`Services/`) | Scoped. Constructor takes `VersionTracker`, `ReleaseNotesService`, `IConfiguration` (key `AppVersion`) and `ILogger`. `CheckAsync()` returns the previous version string when the modal must open, otherwise null. A field marks the check as done after the first call (8.1). It awaits `GetPreviousVersionAsync()`, returns null when that is null, loads the release notes, and calls `WhatsNewSelector.GetNewEntries`. A load failure is logged at warning level and returns null (8.11). It uses no `localStorage` (6.11). |
| `SettingsModal` (changed) | Gets a third view, What's new, next to the settings view and the release notes view (11.9). New parameter `WhatsNewSinceVersion` (`string?`). When it is set at the moment the dialog opens, the dialog opens on the What's new view: title `WhatsNew_Title`, no back arrow, body `<ReleaseNotesView NewSinceVersion="@WhatsNewSinceVersion" />`, and the footer with the hint and a close button instead of the logout button. Otherwise the existing rules apply (`ShowReleaseNotesOnOpen`, settings view). The view is kept in one private enum field (`Settings`, `ReleaseNotes`, `WhatsNew`) instead of the current bool. There is no separate `WhatsNewModal` component. |
| `ReleaseNotesView` (changed) | New parameter `NewSinceVersion` (`string?`). Null keeps today's behavior (all entries, nothing expanded, no button). When set, it uses `Partition` to split the entries. |

Footer of the What's new view in `SettingsModal`:

```razor
<div class="whats-new__hint">
    <p class="whats-new__hint-text whats-new__hint-text--desktop">@Localizer["WhatsNew_HintDesktop"]</p>
    <p class="whats-new__hint-text whats-new__hint-text--mobile">@Localizer["WhatsNew_HintMobile"]</p>
</div>
<div class="modal-actions">
    <button type="button" class="modal-btn modal-btn--primary" @onclick="OnClose">@Localizer["Close"]</button>
</div>
```

The exact close string key and button class come from the existing resources and `ui-conventions.md`. `SettingsModal.razor.css` hides `--mobile` at `min-width: 641px` and `--desktop` below it, the same breakpoint as `MainLayout.razor.css`. Both texts are in the DOM, so a test asserts both and CSS decides which one is visible.

### `ReleaseNotesView` changes

Rendering of a note, per entry:

```razor
<li class="release-notes__item">
    @if (details is null)
    {
        @text
    }
    else
    {
        <button type="button" class="release-notes__toggle" aria-expanded="@(isExpanded ? "true" : "false")"
                @onclick="() => Toggle(entry.Version, noteIndex)">
            <span>@text</span>
            <span class="release-notes__chevron" aria-hidden="true">...</span>
        </button>
        @if (isExpanded)
        {
            <p class="release-notes__details">@details</p>
        }
    }
</li>
```

- `details` is `note.GetDetails(locale)`. A null result gives plain text (1.2).
- `_expanded` is a `HashSet<(string Version, int Index)>`. It is filled when loading finishes: empty without `NewSinceVersion` (1.3), and with the key of every note with details in the new entries when `NewSinceVersion` is set (9.5). `Toggle` adds or removes one key (1.4 to 1.6, 9.6).
- `@details` renders as an encoded text node, so markup shows as text (1.11). Longer details wrap. The view adds no paragraph splitting.
- The chevron points down when collapsed and up when expanded. The accessible name of the button is the note text, and `aria-expanded` carries the state (1.7).
- With `NewSinceVersion` set, only `Partition(...).NewEntries` render at first. While `PreviousEntries` is not empty and `_showPrevious` is false, a `<button type="button" class="release-notes__previous">` with `WhatsNew_ShowPrevious` renders below the list (9.7, 9.9). Activating it sets `_showPrevious`, so the previous entries render after the new ones with nothing expanded (9.8) and the button disappears.
- Styling in `ReleaseNotesView.razor.css` with theme tokens: the toggle looks like body text with a chevron and a visible focus ring, the details are indented, muted, and wrap, and the previous-versions button looks like a text link.
- A language change reloads the page (see the `release-notes` design), so details render in the new language (1.9). The locale is read on each render, so the view does not depend on that.

New `AppStrings` keys (Dutch in `AppStrings.resx`, English in `AppStrings.en.resx`):

| Key | Dutch | English |
|---|---|---|
| `WhatsNew_Title` | Wat is er nieuw | What's new |
| `WhatsNew_ShowPrevious` | Eerdere versies tonen | Show previous versions |
| `WhatsNew_HintDesktop` | Je kunt de release notes opnieuw openen door op het versienummer in de zijbalk te klikken. | You can open the release notes again by clicking the version number in the sidebar. |
| `WhatsNew_HintMobile` | Je kunt de release notes opnieuw openen in de instellingen, door op het versienummer te klikken. | You can open the release notes again in settings, by clicking the version number. |

The Dutch texts are checked against the tone of the existing resources during implementation.

### Writing rules, agent flow, and backfill

**Example notes.** The English details are the user's texts. The Dutch texts are proposals that the user reviews with the Details_Backfill.

| Version | Short note | Details (en) | Details (nl, proposed) |
|---|---|---|---|
| 1.0.133 | Added release notes | In the settings popup it's now possible to see what features were added in each app version. | In het instellingenscherm kun je nu zien welke functies er in elke versie van de app zijn toegevoegd. |
| 1.0.132 | Share dishes with other households | Dishes can now be shared, so other households can find them and copy them to their household. It's also possible to compare different versions of the same dish, and copy over some parts of a recipe, or replace the entire recipe. | Gerechten kunnen nu worden gedeeld, zodat andere huishoudens ze kunnen vinden en naar hun eigen huishouden kunnen kopiëren. Je kunt ook verschillende versies van hetzelfde gerecht vergelijken en onderdelen van een recept overnemen, of het hele recept vervangen. |

**Revising the steering document** (`.kiro/steering/release-notes.md`, Requirement 4). The current document is written for short texts only, and one rule would now contradict the details: "Do not describe how it works" is written as a rule for the feature note. The revision restructures it as one set:

1. **Short text rules** (kept): one line that names the feature and does not describe how it works, bugfixes combined, no internal changes, versions without a noticeable change left out, housemate's point of view in plain language, Dutch and English.
2. **Details rules** (new): optional; say what the feature offers and what the housemate can now do; as short as the change allows, usually one to three sentences, and longer only for a large or complicated change; the result and not the mechanism; none for notes that explain themselves. The hard limit of 1000 characters per language is stated as an upper bound, not a target. The rules about point of view, plain language, internal changes and both languages are stated to apply to details too.
3. **Examples**: the existing good and bad short texts, plus the two example notes above with short text and details.
4. **Proposal flow** (Requirement 3): the proposal contains the Dutch and English short text and, for a new feature, Dutch and English details. For a self-explanatory note the agent proposes no details and says so. The three choices stay accept, supply different texts, and skip. If the user supplies only one language, for the note or for its details, the agent proposes a translation and asks for confirmation. Supplied texts get only the details that the user supplied or confirmed. Nothing is added without an explicit answer. The "always ask" and "skip is recommended for internal changes" rules stay.
5. **File mechanics**: the JSON shape includes `nlDetails` and `enDetails`, one note per line, never write a version number into `unreleased`, and `releases` is edited by hand only during the version backfill and the Details_Backfill.

**Details backfill** (Requirement 5, one time, run by the agent):

1. For each note of each release in `release-notes.json`, find the sources that belong to its version: the commits and merged pull requests between the previous deployed commit and the version's commit (the mapping from version to commit is in `artifacts/release-notes-backfill/collected.json` from the version backfill), and the feature specs in `.kiro/specs` that those commits touch, such as `guest-attendance`, `public-dishes` and `dish-recipes`.
2. Draft Dutch and English details per note, following the revised writing rules. Use the user's texts for 1.0.133 and 1.0.132, with the proposed Dutch translations.
3. Leave a note without details when it explains itself, for example "Version number shown in the app", "App icon used as browser favicon" and "Various bugs fixed", and list it with the reason.
4. Write `artifacts/release-notes-details/details.draft.json` (version, note index, `nlDetails`, `enDetails`) and `artifacts/release-notes-details/review.md` with, per version, the date, the short note, the proposed Dutch and English details and the sources, and at the end the notes left without details and a reason (5.5).
5. Show the review document to the user, and process feedback until the user approves (5.7).
6. Merge only approved details into `Happie.Web/wwwroot/release-notes.json`, matched by version and note index. Compare the file before and after with the details removed, to prove that short texts, versions and dates stay unchanged (5.8). Run the tool's validation on the result and check the view in the local app.
7. If the history or the specs cannot be read, report the failure and change nothing (5.9).

### Offline

`release-notes.json` is a `wwwroot` file, so the service worker caches it already. The version report is skipped when the device is offline (`version-tracking` requirement 5.3), so there is no previous version and no modal. This is intended: the stored version has not been replaced, so the modal appears at the next online app start.

### Documentation

- `project-context.md`: add `SessionStartHost` to the component table, describe the What's new view and `WhatsNewSinceVersion` in the `SettingsModal` row, extend the `ReleaseNotesView` row with the Details_Toggle and the `NewSinceVersion` mode, and note in the API conventions that `PUT /api/housemates/version` returns the previous version (11.4, 11.5, 11.7).
- `.kiro/specs/version-tracking/requirements.md`: add a short note at the top of the introduction that `whats-new` replaces its Session_Start definition and its 204 response for a Production_Version (11.8). The rest of that document stays as it is.

## Data Models

`Happie.Web/wwwroot/release-notes.json` (shape only, the texts are an example):

```json
{
  "unreleased": [],
  "releases": [
    {
      "version": "1.0.42",
      "date": "2026-01-05",
      "notes": [
        { "nl": "Donkere modus toegevoegd", "en": "Dark mode added", "nlDetails": "Kies in de instellingen tussen een lichte, een donkere of de systeemstand.", "enDetails": "Choose between a light, a dark or the system theme in the settings." },
        { "nl": "Diverse bugs opgelost", "en": "Various bugs fixed" }
      ]
    }
  ]
}
```

Rules enforced by `Validate` (in addition to the existing ones): details are either both absent or both present, non-empty, and at most 1000 characters each.

`PUT /api/housemates/version` response for a Production_Version:

```json
{ "previousVersion": "1.0.130" }
```

`previousVersion` is null when the housemate never reported a version. The request body and the 204 response for `1.0.0` are unchanged.

## Error Handling

| Situation | Behavior |
|---|---|
| Details without a text for the active language | `GetDetails` returns the other language (1.10). `Validate` rejects such details in the pipeline, so this only guards hand-edited data. |
| Details empty, one-sided or too long in the file | `Validate` reports it, the tool exits with code 1, and the build fails (2.3, 2.4, 2.12). |
| Housemate has no stored version | The endpoint returns `previousVersion: null`, and no modal shows (6.3, 8.6). |
| Report skipped, failed, timed out, or answered with another status than 200 | The tracker returns no previous version, and no modal shows (6.9). The stored version stays or is replaced by the next successful report. |
| Previous version is not a valid version | `GetNewEntries` returns an empty list, and no modal shows (8.7). |
| Current version not higher than the previous one (local build, rollback, a second device that is ahead) | Empty list and no modal (8.8). |
| Release notes file cannot be loaded during the check | No modal and no message, and the failure is logged (8.11). The version is already replaced, so the housemate does not get the modal for this update. |
| Check called a second time in one app lifecycle | Returns null without any work (8.1). |
| `MainLayout` renders without a signed-in housemate | No report and no check (7.7). |
| Git history or specs unreadable during the Details_Backfill | Report and write nothing into the shipped file (5.9). |

## Testing Strategy

Property-based tests use FsCheck with xUnit (already used in the repository), with at least 100 iterations per property. They cover the pure logic in `Happie.Shared.Tests/ReleaseNotes/` (serializer, validation, selection, stamper, `WhatsNewSelector`, `Partition`) and the report handler in `Happie.Api.Tests/Handlers/`. UI rendering, the client services, the layout, the steering and the backfill are not suited to property tests and use the strategies below.

| Area | Strategy | Location |
|---|---|---|
| `LocalizedNote`, `ReleaseNotesFile`, `ReleaseNotesSerializer`, `ReleaseNotesStamper`, `WhatsNewSelector` | FsCheck properties (see Correctness Properties) plus a few example tests | `Happie.Shared.Tests/ReleaseNotes/` |
| Stamping tool commands with details | Example tests with temporary files: details in the Entry_File and in the final file, invalid details make `stamp` and `apply` exit with code 1 | tool test location from the `release-notes` spec |
| `HousemateHandler.ReportVersionAsync` | FsCheck property for previous and stored versions, plus examples: null stored version, `1.0.0`, unknown housemate, deleted housemate, guest, whitespace version, another housemate's version is not returned | `Happie.Api.Tests/Handlers/` |
| `HousematesFunction` report endpoint | Examples: 200 with body, 200 with null, 204 for `1.0.0`, error mapping unchanged. `HousemateDto` still has no version property (existing test). | `Happie.Api.Tests/Functions/` |
| `VersionTracker` | Examples with the mock HTTP handler: 200 with a value, 200 with null, 204, 404, exception, timeout, offline, second call, `GetPreviousVersionAsync` without a report. Existing tests keep passing. | `Happie.Web.Tests/Services/` |
| `WhatsNewService` | Examples with a fake tracker and the mock HTTP handler: no previous version, invalid version, equal and lower versions, higher with and without entries, load failure, second check, delayed tracker task, no `localStorage` call | `Happie.Web.Tests/Services/` |
| `SessionStartHost`, `MainLayout` and `LoginPage` | bUnit examples: reports and checks when a housemate is signed in, does neither without one, reports but does not check for a guest session, a second render does not report again, modal opens with the previous version, close closes, one dialog only; `LoginLayout` does not contain the host; `LoginPage` no longer calls the tracker | `Happie.Web.Tests/Components/`, `Happie.Web.Tests/Layout/`, `Happie.Web.Tests/Pages/` |
| `SettingsModal` What's new view | bUnit examples: opens on the What's new view when `WhatsNewSinceVersion` is set, title in both languages, no back arrow, no logout button, both hint texts above the close button, close button and callback, `ReleaseNotesView` gets the version; without the parameter the settings and release notes views behave as before | `Happie.Web.Tests/Components/` |
| `ReleaseNotesView` with details | bUnit examples: toggle only for notes with details, collapsed in settings mode, expand and collapse, other notes unaffected, `aria-expanded`, button element, language fallback, markup shown as text, guest session | `Happie.Web.Tests/Components/` |
| `ReleaseNotesView` with `NewSinceVersion` | bUnit examples: only new entries, new details expanded, collapse works, button only with previous entries, button reveals previous entries collapsed and disappears, no parameter keeps the old behavior | `Happie.Web.Tests/Components/` |
| Deep link and reload (end to end) | Playwright: a signed-in housemate with an older stored version opens `/day/{date}` directly and also reloads `/calendar`, and the modal opens in the first case and the stored version is updated | `Happie.E2ETests/` |
| Layout and hint per viewport (CSS) | Playwright at a desktop and a mobile viewport: right hint, footer visible while the body scrolls | `Happie.E2ETests/` |
| Resource strings | The existing localization test pattern for both resx files | `Happie.Web.Tests/` |
| Steering, agent flow, documentation | Reviewed manually | n/a |
| Details backfill | Reviewed by the user through the review document, plus the before and after comparison | n/a |
| Screenshots | The What's new modal (desktop and mobile, previous versions hidden and shown) and the release notes view with one note expanded and one collapsed are new visual states and go into both manifests (see `screenshot-comparison.md`). | `Happie.E2ETests/Screenshots/`, `tools/screenshots/` |

## Correctness Properties

A property is a statement that holds for all valid inputs. Each property below maps to exactly one FsCheck test, configured for at least 100 iterations, and tagged `// Feature: whats-new, Property {N}: {description}`. Properties 1 to 6 and 8 to 10 live in `Happie.Shared.Tests/ReleaseNotes/`, property 7 in `Happie.Api.Tests/Handlers/`. Generators produce files with distinct and duplicate versions, `System.Version`-shaped strings with numeric parts above 9, notes with and without details, texts of lengths around 1000, empty and whitespace texts, and reported versions that are missing, invalid, lower, equal or higher than the current version.

### Property 1: Serialization round trip

*For any* `ReleaseNotesFile`, including notes with and without details, deserializing the serialized JSON yields a file equal to the original.

**Validates: Requirements 2.1, 2.5**

### Property 2: Details selection by language with fallback

*For any* `LocalizedNote` and any `Locale`, `GetDetails` returns null when both details texts are null or empty, returns the details of that locale when it is not empty, and otherwise returns the details of the other locale.

**Validates: Requirements 1.8, 1.10**

### Property 3: Details must be complete and within the limit

*For any* `ReleaseNotesFile` in which a note in `releases` or `unreleased` has only one of the two details texts, has an empty or whitespace-only details text, or has a details text longer than 1000 characters in either language, `Validate` reports at least one problem. *For any* file whose notes have either no details or two non-empty details texts of at most 1000 characters (including exactly 1000), and which is otherwise valid, `Validate` reports no problem about details.

**Validates: Requirements 2.2, 2.3, 2.4**

### Property 4: Serialized notes are one line and omit absent details

*For any* `ReleaseNotesFile`, the serialized JSON contains each note on exactly one line, and the serialized text of a note without details contains no `nlDetails` or `enDetails` property.

**Validates: Requirements 2.6, 2.7**

### Property 5: Stamping keeps the details

*For any* valid file with unreleased notes, some of them with details, and a version that is not yet present, the first release after `Stamp` contains exactly the previous unreleased notes in order, each with its original details.

**Validates: Requirements 2.8**

### Property 6: Applying a stamped entry compares notes with their details

*For any* valid file and entry whose version is not yet present, `Apply` returns a file whose unreleased list equals the previous unreleased list with one occurrence of each of the entry's notes removed, where a note matches only when both texts and both details are equal. An unreleased note with the same texts but different details remains. *For any* result of `Apply`, applying the same entry again returns an equal file.

**Validates: Requirements 2.9**

### Property 7: The report returns the stored version and stores the reported one

*For any* housemate whose stored version is null or any version string, and any reported Production_Version, `ReportVersionAsync` returns `Success` with a previous version equal to the stored version, and a read of the housemate afterwards holds the reported version (trimmed).

**Validates: Requirements 6.1, 6.2, 6.3**

### Property 8: No entries unless the previous version is valid and lower

*For any* file, and any reported version that is null, empty, not a version, or not lower than the current version, or any current version that is not a version, `GetNewEntries` returns an empty list.

**Validates: Requirements 8.6, 8.7, 8.8**

### Property 9: The new entries are exactly those between the two versions

*For any* file, and any reported version and current version that parse and where the current version is higher, `GetNewEntries` returns exactly the releases with a version greater than the reported version and not greater than the current version, in descending numeric version order. The list is empty if and only if no such release exists.

**Validates: Requirements 8.9, 8.10, 9.3**

### Property 10: Partition by version threshold

*For any* file and parseable threshold, `Partition` returns two lists that together are a permutation of the file's releases and have no entry in common. Every entry in `NewEntries` has a version greater than the threshold, every entry in `PreviousEntries` has a version not greater than the threshold, and both lists are in descending numeric version order.

**Validates: Requirements 9.3, 9.4, 9.8**

## Requirement Coverage Notes

Criteria that are not covered by a property are covered by the strategy in the Testing Strategy table: the toggle behavior (1.1 to 1.7, 1.9, 1.11, 1.12) and the modal behavior (9.1, 9.2, 9.5 to 9.7, 9.9 to 9.11, 9.13, 10.1, 11.1 to 11.3) by bUnit examples, the pipeline behavior (2.10 to 2.12) by the tool example tests, the endpoint and tracker behavior (6.4 to 6.10) by handler, function and tracker examples, the session start (7.1 to 7.7) by `SessionStartHost`, `LoginPage` and tracker examples and the end-to-end deep link and reload check, the check timing and guests (8.1 to 8.5, 8.11) by service and host examples, the absence of a separate record (6.11) by the service tests and code review, the layout and the hint per viewport (9.12, 10.2, 10.3) by Playwright and screenshots, the agent flow and writing rules (3.x, 4.x) by manual review of the steering document, the backfill (5.x) by the user's review of its review document with the before and after comparison for 5.8, and the documentation (11.4 to 11.8) by manual review.
