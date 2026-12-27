# Design Document

## Overview

The release notes feature has four parts:

1. **In-app view.** The version becomes a link. On desktop it sits in the sidebar between the avatar and the settings button and opens `SettingsModal` on the release notes view. On mobile it stays in the modal and switches the modal content. The notes list has a back arrow in the header. No second dialog and no new route.
2. **Data file.** `Happie.Web/wwwroot/release-notes.json` holds the released entries and an `unreleased` list. Both languages are stored per note. The file ships with the PWA, so the service worker caches it like every other `.json` asset.
3. **Build pipeline.** A small console tool stamps the `unreleased` notes into a new entry for the current `App_Version`. After both deployments succeed, a final job commits the result back to `main`.
4. **Agent workflow.** A steering document tells the coding agent to propose a Dutch and English note before every merge or commit to `main`, and to add nothing without an answer from the user.

### Key Decisions

| Decision | Choice | Reason |
|---|---|---|
| Where to show the notes | Same `SettingsModal`, with a view switch and back button | Requirement 1 and 10.2. The list is short, so it needs no page, route, or second dialog. |
| Where the version link sits | Sidebar bottom row on desktop (centered between avatar and settings button), `SettingsModal` About section on mobile | The settings modal already holds radio-style toggles and a logout button, so a version button there looks like an action. On desktop the sidebar has room. On mobile the header has none. |
| Look of the version link | One `VersionLink` component, a `<button type="button">` styled as a text link | A link-styled control that does not navigate is semantically a button, so keyboard and screen reader behavior stay correct. The look is what the user asked for (1.12). |
| Hiding the version in the modal on desktop | CSS media query at 641px, the same breakpoint as `MainLayout.razor.css` | The modal is one component for both layouts. No JavaScript viewport detection. |
| Where the models live | `Happie.Shared/ReleaseNotes/` | The web app and the stamping tool need identical models and validation. Requirement 4.4 is updated to match. |
| Stamping tool | Console project `tools/ReleaseNotes/Happie.ReleaseNotesTool` (.NET 10) with `stamp` and `apply` commands | Reuses the shared models, is testable, and avoids JSON editing with `sed` or `jq` in YAML. |
| Commit back | A final `commit-release-notes` job that runs `apply` on a fresh checkout of `main` | Prevents overwriting notes that were merged during the build, and makes a retry safe. |
| Fetching the file | A typed `HttpClient` with the app base address, wrapped in `ReleaseNotesService` | The existing `HttpClient` points at the API base address. The notes are a static file. |
| Version ordering | Numeric comparison with `System.Version` | `1.0.9` must sort before `1.0.10`. |
| Backfill | Agent-run, one time, output to a draft file and a review document | Requirement 9. The shipped file is not touched before the review. |

## Architecture

```mermaid
flowchart LR
    subgraph Dev[Development]
        A[Agent proposes note<br/>before merge or commit to main] --> B[User: accept, replace or skip]
        B --> C[(release-notes.json<br/>unreleased list)]
    end
    subgraph CI[deploy.yml]
        C --> D[build-and-test job<br/>stamp command]
        D --> E[Stamped file in happie-web artifact<br/>and entry artifact]
        E --> F[deploy-swa and deploy-functions]
        F --> G[commit-release-notes job<br/>apply command on fresh main]
    end
    G --> C
    subgraph App[Happie PWA]
        E --> H[ReleaseNotesService]
        H --> I[ReleaseNotesView in SettingsModal]
    end
```

Pipeline order inside `build-and-test`: tests, `Stamp version in appsettings.json`, **`Stamp release notes`** (new), then the two publish steps. The stamped `release-notes.json` is therefore inside the `happie-web` artifact, and the Blazor assets manifest hash covers the stamped content. A separate small artifact `release-notes-entry` carries the stamped entry to the commit job.

```mermaid
sequenceDiagram
    participant Build as build-and-test
    participant Deploy as deploy-swa / deploy-functions
    participant Commit as commit-release-notes
    participant Main as main
    Build->>Build: stamp (unreleased to entry, version, date)
    Build->>Deploy: happie-web artifact
    Build->>Commit: release-notes-entry artifact
    Deploy-->>Commit: both succeeded
    Commit->>Main: checkout latest main
    Commit->>Commit: apply entry (add entry, remove stamped notes)
    Commit->>Main: commit and push with [skip ci]
    alt push rejected
        Commit->>Main: fetch, apply again, push once more
    end
```

## Components and Interfaces

### Shared models and logic (`Happie.Shared/ReleaseNotes/`, namespace `Happie.Shared.ReleaseNotes`)

One type per file.

```csharp
// A note with a text per language.
public sealed record LocalizedNote(string Nl, string En)
{
    // Returns the text of the requested language, or the other language when it is empty.
    public string GetText(Locale locale);
}

public sealed record ReleaseNoteEntry(string Version, string Date, IReadOnlyList<LocalizedNote> Notes);

public sealed record ReleaseNotesFile(
    IReadOnlyList<LocalizedNote> Unreleased,
    IReadOnlyList<ReleaseNoteEntry> Releases)
{
    // Releases ordered by descending numeric version.
    public IReadOnlyList<ReleaseNoteEntry> GetOrderedReleases();

    // Returns a list of problems. An empty list means the file is valid.
    public IReadOnlyList<string> Validate();
}

public static class ReleaseNotesStamper
{
    // Moves the unreleased notes into a new entry. Returns the new file and the entry, or no entry when nothing was unreleased.
    public static StampResult Stamp(ReleaseNotesFile file, string version, DateOnly date);

    // Adds a stamped entry and removes exactly its notes from the unreleased list. Does nothing when the version already exists.
    public static ReleaseNotesFile Apply(ReleaseNotesFile file, ReleaseNoteEntry entry);
}

public sealed record StampResult(ReleaseNotesFile File, ReleaseNoteEntry? Entry);

public static class ReleaseNotesSerializer
{
    public static ReleaseNotesFile Deserialize(string json);
    public static string Serialize(ReleaseNotesFile file);
}
```

`Locale` already exists in `Happie.Shared.Domain`. Serialization uses camelCase names, indented output and one note per line, so notes that two branches add to `unreleased` rarely conflict.

`Validate` reports: a version that is not `major.minor.patch` or `major.minor.build.revision` numeric, a duplicate version, a date that is not ISO 8601, an entry without notes, and any note whose Dutch or English text is empty or whitespace.

### Stamping tool (`tools/ReleaseNotes/Happie.ReleaseNotesTool`)

| Command | Arguments | Behavior |
|---|---|---|
| `stamp` | `--file <path> --version <v> --date <yyyy-MM-dd> --entry-out <path>` | Validates the file. Fails (exit code 1) when the file is invalid or the version already exists. When `unreleased` has notes, writes the stamped file in place and writes the entry to `--entry-out`. Otherwise changes nothing and writes no entry file. |
| `apply` | `--file <path> --entry <path>` | Validates the file, then adds the entry and removes its notes from `unreleased`. Exits 0 without changes when the version already exists. |

The version is computed in the pipeline exactly like the existing `Stamp version in appsettings.json` step (`version.txt` + `.` + `github.run_number`), stored in a step output, and reused for both steps. The date is the build date in UTC.

### Pipeline changes (`.github/workflows/deploy.yml`)

- `build-and-test`: new step `Stamp release notes` between the version stamp and the publish steps. It runs `dotnet run --project tools/ReleaseNotes/Happie.ReleaseNotesTool -- stamp ...`. New step `Upload release notes entry` uploads the entry file only when it exists.
- New job `commit-release-notes`:
  - `needs: [build-and-test, deploy-swa, deploy-functions]`, so a failed deployment never commits (7.5).
  - `permissions: contents: write` on this job only (7.7). The other jobs keep the default token permissions.
  - Skips when there is no entry artifact (7.4).
  - Checks out `main`, runs `apply`, stages only `Happie.Web/wwwroot/release-notes.json` (7.3), and commits as `github-actions[bot]` with message `Update release notes for <version> [skip ci]` (7.2).
  - On a rejected push: `git fetch`, `git reset --hard origin/main`, run `apply` again, push once more (7.6). If that also fails, the job fails. The deployment stays as it is.
- `concurrency` is not changed. Two overlapping runs have different run numbers, and `apply` only touches its own notes.

If `main` is protected, the workflow needs a bypass for `github-actions[bot]`. This is a repository setting, so the design documents it in `infrastructure.md`. Whether `main` is protected is not known from the repository and must be checked before the first run.

### Web components (`Happie.Web`)

| Component | Role |
|---|---|
| `ReleaseNotesService` (`Happie.Web/Services/`) | Registered scoped, with a typed `HttpClient` whose base address is `NavigationManager.BaseUri`. `LoadAsync()` fetches `release-notes.json`, deserializes it with `ReleaseNotesSerializer`, and keeps the result in memory for the session. A failed load is not remembered, so opening the view again retries. |
| `ReleaseNotesView` (`Happie.Web/Components/`) | Renders the list. Parameters: none. It loads through the service, shows `LoadingDots` inside a `.loading-delayed` wrapper while loading, an error paragraph on failure, an empty message when there are no releases, and otherwise one block per entry. |
| `VersionLink` (`Happie.Web/Components/`) | Shows `v{AppVersion}` from `IConfiguration` as a `<button type="button" class="version-link">` styled as a text link (primary color, underline on hover and focus, no border or background). Parameter `OnClick` (`EventCallback`). `aria-label` is `VersionLink_AriaLabel` ("Open release notes"). Used by `SettingsModal` and `Sidebar`. |
| `SettingsModal` (changed) | Owns `_showReleaseNotes`. The version line becomes a `VersionLink` inside the `settings-modal__version` paragraph, after the existing "Version:" label. New parameter `ShowReleaseNotesOnOpen`. In `OnParametersSet`, when `IsOpen` changes from false to true, `_showReleaseNotes` is set to `ShowReleaseNotesOnOpen`, so closing and reopening with the settings button always starts on the settings content (1.8). In the notes view the title is `ReleaseNotes_Title`, a back button goes in `TitlePrefix`, and `Footer` is `null`, which removes the logout button (1.9). |
| `SettingsButton` (changed) | Keeps `_isOpen` and adds `_showReleaseNotesOnOpen`. `Open()` sets it to false. New public method `OpenReleaseNotes()` sets it to true and opens the modal. It passes the flag to `SettingsModal.ShowReleaseNotesOnOpen`. |
| `Sidebar` (changed) | Holds `@ref` to its `SettingsButton`. The bottom row renders `HousemateAvatar`, `VersionLink` (with `OnClick` calling `OpenReleaseNotes()`), and `SettingsButton`. `MobileHeader` is unchanged and its `SettingsButton` is never asked to open the notes directly. |

`ReleaseNotesView` markup, per entry:

```razor
<section class="release-notes__entry">
    <h3 class="release-notes__version">v@entry.Version <span class="release-notes__date">@FormatDate(entry.Date)</span></h3>
    <ul class="release-notes__list">
        @foreach (var note in entry.Notes)
        {
            <li>@note.GetText(_locale)</li>
        }
    </ul>
</section>
```

The locale comes from `CultureInfo.CurrentUICulture`, as in `i18n-conventions.md`. The date is formatted with `"d MMMM yyyy"` and the current UI culture. A language switch reloads the page (`LocaleSwitcher` forces a reload), so the view always renders in the active language, and the view also re-renders from the culture on each render.

The back button has `aria-label` `ReleaseNotes_Back`, and the version link has `aria-label` `VersionLink_AriaLabel` (1.11). Styling uses theme tokens only, in `VersionLink.razor.css`, `SettingsModal.razor.css` and `ReleaseNotesView.razor.css`. The body keeps the `modal-shell__body` scroll (2.8).

### Version placement per layout

- **Desktop (min-width 641px).** `Sidebar.razor.css` changes `.sidebar__bottom-row` from `justify-content: space-between` to a three-column grid, `grid-template-columns: 1fr auto 1fr`, with the avatar `justify-self: start`, the version link in the middle column, and the settings button `justify-self: end`. This centers the link between the two outer items whatever their widths (1.3). `SettingsModal.razor.css` adds `@media (min-width: 641px) { .settings-modal__version { display: none; } }`, so the About line disappears from the modal on desktop (1.2).
- **Mobile (below 641px).** The `MobileHeader` stays as it is. The version stays in the modal as a `VersionLink` (1.1), and activating it sets `_showReleaseNotes` (1.4).
- **Sidebar link.** Activating it calls `SettingsButton.OpenReleaseNotes()`, which opens the modal on the notes view (1.5). The back arrow then shows the settings content, and closing the modal closes everything.

New `AppStrings` keys (Dutch in `AppStrings.resx`, English in `AppStrings.en.resx`): `ReleaseNotes_Title`, `ReleaseNotes_Back`, `ReleaseNotes_Empty`, `ReleaseNotes_LoadFailed`, `VersionLink_AriaLabel`.

Guests: `SettingsModal`, `Sidebar` and `VersionLink` are not page-gated, and the notes are a static file, so guests can use the view without backend policy changes (1.10).

### Offline

`release-notes.json` is a `wwwroot` file with a `.json` extension, so it is in the assets manifest and matches `offlineAssetsInclude` in `service-worker.published.js`. No service worker change is needed (3.2). The pipeline stamps before `dotnet publish`, so the manifest hash matches the published file.

### Writing rules and agent workflow (`.kiro/steering/release-notes.md`)

Front matter: `inclusion: fileMatch`, `fileMatchPattern: "**/release-notes.json,**/ReleaseNotes/**"`. Because merging does not open a matching file, `project-context.md` also gets a line in the "Mandatory steering lookup" section: before merging a branch into `main` or committing to `main`, read `release-notes.md` and run the proposal flow. The index table gets a row (8.8).

Content:

1. **Writing rules**: one line per feature that names it and does not describe how it works; bugfixes collapse into a general "bugs fixed" note unless one matters to housemates; nothing for refactors, tests, build, dependencies or other internal work; plain language from the housemate's point of view; Dutch and English for every note.
2. **Proposal flow** (Requirement 5): before a merge or direct commit to `main`, the agent shows a proposal with a Dutch text and an English text and asks with `user_input` with three options: accept, supply different text, skip. It asks for every merge or commit, including internal changes (then it proposes "skip" as the recommended option, but still asks). If the user supplies only one language, the agent proposes a translation and asks for confirmation. Only after an explicit answer does the agent add the note to `unreleased` in `release-notes.json`, as part of the merge or commit. Skip adds nothing.
3. **Mechanics**: where the file is, the JSON shape, one note per line, never write a version number into `unreleased`, never edit `releases` by hand except during the backfill.

### Backfill (one time, run by the agent)

1. List the successful runs of `deploy.yml` for `main` and `workflow_dispatch` through the GitHub REST API (`GET /repos/{owner}/{repo}/actions/workflows/deploy.yml/runs?status=success`). The GitHub CLI (`gh`) is not installed on this machine, so the agent uses the REST API with a token from the `GITHUB_TOKEN` environment variable, and asks the user for one if the repository is private and no token is set. A run with conclusion `success` means build, tests and both deployments succeeded (9.2).
2. For each run, read `version.txt` at the run's `head_sha` with `git show` and combine it with the run number to get the App_Version. Runs from before the version stamping step existed have no version and are listed as skipped with that reason.
3. For consecutive deployed runs, read `git log <previous sha>..<sha>` and the merged pull request titles (from merge commit messages and the API) to find the changes (9.3).
4. Draft notes according to the Writing_Rules. Versions with nothing worth mentioning are skipped (9.5).
5. Write `artifacts/release-notes-backfill/review.md` with, per version, the date, the proposed notes (Dutch and English) and the commits it is based on, plus a section of skipped versions with the reason (9.6). The draft entries are stored in `artifacts/release-notes-backfill/release-notes.draft.json`.
6. After the user's feedback is processed, and only after approval, the entries are merged into `Happie.Web/wwwroot/release-notes.json` (9.7, 9.8).
7. If the history cannot be read, the agent reports the failure and does not write the draft into the shipped file (9.9).

### Prompt file removal (last step)

`.kiro/specs/feature-prompts/release-notes.md` is currently staged but not committed. As the final task, after everything else is implemented and verified:

1. Run `git log --oneline -- .kiro/specs/feature-prompts/release-notes.md`. If it prints a commit, the content is in history.
2. If it prints nothing, stop and ask the user to commit the file. The agent does not commit it on its own.
3. Only then delete the file, and report the commit hash where the original can be found with `git show <hash>:.kiro/specs/feature-prompts/release-notes.md`.

## Data Models

`Happie.Web/wwwroot/release-notes.json`:

```json
{
  "unreleased": [
    { "nl": "Openbare gerechten toegevoegd", "en": "Public dishes added" }
  ],
  "releases": [
    {
      "version": "1.0.42",
      "date": "2026-01-05",
      "notes": [
        { "nl": "Donkere modus toegevoegd", "en": "Dark mode added" },
        { "nl": "Diverse bugs opgelost", "en": "Various bugs fixed" }
      ]
    }
  ]
}
```

Rules enforced by `Validate`: each `version` appears once, `date` is `yyyy-MM-dd`, every entry has at least one note, and every note has a non-empty `nl` and `en`. The empty file is `{ "unreleased": [], "releases": [] }`, and it is the starting state before the backfill.

## Error Handling

| Situation | Behavior |
|---|---|
| File cannot be fetched or parsed in the app | `ReleaseNotesView` shows `ReleaseNotes_LoadFailed` and the back button stays available (3.4). The next open retries. |
| Note without text for the active language | `LocalizedNote.GetText` returns the other language (3.5). Validation rejects such notes in `unreleased` and `releases` in the pipeline, so this only guards hand-edited data. |
| No releases | `ReleaseNotes_Empty` message (2.6). |
| File invalid during `stamp` or `apply` | The tool prints the problems and exits with code 1, so the build fails (6.6). |
| Version already stamped during `stamp` | Exit code 1 (6.7). `apply` treats the same situation as already done and exits 0. |
| Push rejected in `commit-release-notes` | Re-apply on the latest `main` and push once more, then fail the job (7.6). |
| GitHub history unreadable during the backfill | Report and write nothing into the shipped file (9.9). |

## Testing Strategy

Property-based tests use FsCheck with xUnit (already used in the repository), with at least 100 iterations per property. They cover the pure logic in `Happie.Shared`. Because the logic is a serializer and a transformer, round-trip, invariant and idempotence properties fit. UI rendering, the pipeline, the steering document and the backfill are not suited to property tests and use the strategies below.

| Area | Strategy | Location |
|---|---|---|
| `ReleaseNotesSerializer`, `ReleaseNotesStamper`, `GetOrderedReleases`, `GetText`, `Validate` | FsCheck properties (see Correctness Properties) plus a few example tests | `Happie.Shared.Tests/ReleaseNotes/` |
| Stamping tool commands | Example tests for exit codes and file output with temporary files | `Happie.Shared.Tests/ReleaseNotes/` or a tool test project |
| `ReleaseNotesService` | xUnit examples with the mock HTTP handler: success, fetch failure, malformed JSON, retry after failure | `Happie.Web.Tests/Services/` |
| `SettingsModal`, `SettingsButton`, `VersionLink` and `ReleaseNotesView` | bUnit examples: version link opens the view, back returns, closing and reopening resets, `ShowReleaseNotesOnOpen` opens on the notes view, footer hidden, loading, error, empty, language fallback, date formatting, no unreleased shown, accessible names, link styling class and no radio or button classes | `Happie.Web.Tests/Components/` |
| `Sidebar` | bUnit examples: the bottom row holds avatar, version link and settings button in that order, and clicking the link opens the modal on the notes view | `Happie.Web.Tests/Layout/` |
| Desktop and mobile placement (CSS) | Not testable in bUnit. Checked by Playwright at a desktop and a mobile viewport: link centered in the sidebar row, version line hidden in the modal on desktop and shown on mobile. | `Happie.E2ETests/` |
| Pipeline (`deploy.yml`) | Not unit tested. Verified by reading the workflow, by running the tool commands locally against a copy of the file, and by the first real run on `main`. | n/a |
| Steering and agent workflow | Reviewed manually. | n/a |
| Backfill | Reviewed by the user through the review document. | n/a |
| Screenshots | The release notes view in the `SettingsModal` (desktop and mobile), the settings modal on mobile with the version link, and the sidebar with the version link are new or changed visual states and go into both screenshot manifests (see `screenshot-comparison.md`). | `Happie.E2ETests/Screenshots/`, `tools/screenshots/` |
| Prompt file removal | Checked with `git log -- <path>` before deleting. | n/a |

## Correctness Properties

A property is a statement that holds for all valid inputs. Each property below maps to exactly one FsCheck test in `Happie.Shared.Tests/ReleaseNotes/`, configured for at least 100 iterations, and tagged `// Feature: release-notes, Property {N}: {description}`. Generators produce files with distinct and duplicate versions, notes with Dutch and English texts (including empty ones for the invalid cases), and `System.Version`-shaped version strings with numeric parts above 9.

### Property 1: Serialization round trip

*For any* `ReleaseNotesFile`, deserializing the serialized JSON yields a file equal to the original, including the `unreleased` notes, and every entry's version, date and notes with both languages.

**Validates: Requirements 4.1, 4.2**

### Property 2: Releases are ordered by descending numeric version

*For any* list of release entries, `GetOrderedReleases` returns the same entries (as a permutation) in descending order of the numeric version, so `1.0.10` comes before `1.0.9`.

**Validates: Requirements 2.1**

### Property 3: Text selection by language with fallback

*For any* `LocalizedNote` and any `Locale`, `GetText` returns the text of that locale when it is not empty, and otherwise returns the text of the other locale.

**Validates: Requirements 2.3, 3.5**

### Property 4: Versions are unique per file

*For any* `ReleaseNotesFile`, `Validate` reports a duplicate-version problem if and only if two entries in the file share the same version.

**Validates: Requirements 4.3**

### Property 5: Entries and notes must be complete

*For any* `ReleaseNotesFile` in which an entry has no notes, or in which any note in `releases` or `unreleased` has an empty or whitespace-only Dutch or English text, `Validate` reports at least one problem. *For any* file in which every entry has notes and every note has both texts, versions are distinct and dates are ISO 8601, `Validate` reports none.

**Validates: Requirements 4.5, 5.11, 5.12**

### Property 6: Stamping moves the unreleased notes into a new first entry

*For any* valid file with at least one unreleased note, a version that is not yet present, and any date, `Stamp` returns a file in which the unreleased list is empty, the first release has that version, the date, and exactly the previous unreleased notes in order, and the remaining releases are the previous releases in unchanged order.

**Validates: Requirements 6.2, 6.3, 6.8**

### Property 7: Stamping with nothing unreleased changes nothing

*For any* valid file with an empty unreleased list, `Stamp` returns a file equal to the input and no entry.

**Validates: Requirements 6.4**

### Property 8: Stamping an existing version fails

*For any* valid file and any version that already has an entry, `Stamp` fails and does not return a changed file.

**Validates: Requirements 6.7**

### Property 9: Applying a stamped entry is exact and idempotent

*For any* valid file and entry whose version is not yet present, `Apply` returns a file whose releases contain the entry as the newest entry and whose unreleased list equals the previous unreleased list with one occurrence of each of the entry's notes removed, so notes added after the build remain. *For any* result of `Apply`, applying the same entry again returns an equal file.

**Validates: Requirements 7.6**

## Requirement Coverage Notes

Criteria that are not covered by a property are covered by the strategy in the Testing Strategy table: UI behavior (1.x, 2.2, 2.4 to 2.7, 3.3, 3.4, 10.2) by bUnit examples, with the CSS placement in 1.2, 1.3 and 1.12 by Playwright and screenshots, loading and the offline manifest (3.1, 3.2) by service tests and a check of the published assets manifest, the pipeline (6.1, 6.5, 6.9, 7.1 to 7.5, 7.7) by workflow review and the first run, the tool exit codes (6.6) by examples, the steering and agent workflow (5.1 to 5.10, 8.x, 10.3, 10.4) by manual review, the backfill (9.x) by the user's review of the review document, and the prompt file removal (11.x) by the git history check above.
