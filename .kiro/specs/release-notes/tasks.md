# Implementation Plan: Release Notes

## Overview

The plan builds the shared models and stamping logic first, then the stamping tool and pipeline, the data file and web service, the UI, the steering document, the backfill, and finally the removal of the feature prompt file. All code is C#, the pipeline is GitHub Actions YAML.

Before each task, read the matching steering files (`.kiro/steering/`): `coding-conventions.md` and `project-context.md` always, `testing-conventions.md` and `bunit-testing.md` before any test, `ui-conventions.md`, `i18n-conventions.md` and `loading-strategy.md` before any `.razor` or CSS change, `screenshot-comparison.md` before the UI placement task. New `.cs` and `.razor` files are created with LF by `fs_write` and must be converted to CRLF afterwards, as `coding-conventions.md` describes.

## Tasks

- [x] 1. Shared release notes models, serializer, validation and stamper
  - [x] 1.1 Create the model types in `Happie.Shared/ReleaseNotes/`
    - One type per file, namespace `Happie.Shared.ReleaseNotes`: `LocalizedNote` (with `GetText(Locale)` that falls back to the other language when the requested text is empty), `ReleaseNoteEntry`, `ReleaseNotesFile`, `StampResult`.
    - Use `Locale` from `Happie.Shared.Domain`.
    - _Requirements: 2.3, 3.5, 4.1, 4.2, 4.4_

  - [x] 1.2 Create `ReleaseNotesSerializer`
    - `Deserialize(string json)` and `Serialize(ReleaseNotesFile file)` with camelCase names, indented output and one note per line.
    - _Requirements: 4.1, 4.2, 4.4_

  - [x] 1.3 Implement `ReleaseNotesFile.GetOrderedReleases()` and `Validate()`
    - Order by descending numeric version with `System.Version`.
    - `Validate` reports bad version format, duplicate versions, non-ISO dates, entries without notes, and notes (in `releases` and `unreleased`) with an empty or whitespace Dutch or English text.
    - _Requirements: 2.1, 4.3, 4.5, 5.11, 5.12_

  - [x] 1.4 Create `ReleaseNotesStamper` with `Stamp` and `Apply`
    - `Stamp` moves the unreleased notes into a new first entry, empties `unreleased`, returns the file unchanged and no entry when nothing is unreleased, and fails when the version already exists or the file is invalid.
    - `Apply` adds an entry as the newest entry and removes one occurrence of each of its notes from `unreleased`. It returns the file unchanged when the version already exists.
    - _Requirements: 6.2, 6.3, 6.4, 6.7, 6.8, 7.6_

  - [x] 1.5 Write property test for serialization round trip (Property 1)
    - **Property 1: Serialization round trip**
    - **Validates: Requirements 4.1, 4.2**

  - [x] 1.6 Write property test for release ordering (Property 2)
    - **Property 2: Releases are ordered by descending numeric version**
    - Generate versions with numeric parts above 9.
    - **Validates: Requirements 2.1**

  - [x] 1.7 Write property test for language selection with fallback (Property 3)
    - **Property 3: Text selection by language with fallback**
    - **Validates: Requirements 2.3, 3.5**

  - [x] 1.8 Write property test for unique versions (Property 4)
    - **Property 4: Versions are unique per file**
    - **Validates: Requirements 4.3**

  - [x] 1.9 Write property test for complete entries and notes (Property 5)
    - **Property 5: Entries and notes must be complete**
    - **Validates: Requirements 4.5, 5.11, 5.12**

  - [x] 1.10 Write property test for stamping with unreleased notes (Property 6)
    - **Property 6: Stamping moves the unreleased notes into a new first entry**
    - **Validates: Requirements 6.2, 6.3, 6.8**

  - [x] 1.11 Write property test for stamping with nothing unreleased (Property 7)
    - **Property 7: Stamping with nothing unreleased changes nothing**
    - **Validates: Requirements 6.4**

  - [x] 1.12 Write property test for stamping an existing version (Property 8)
    - **Property 8: Stamping an existing version fails**
    - **Validates: Requirements 6.7**

  - [x] 1.13 Write property test for applying a stamped entry (Property 9)
    - **Property 9: Applying a stamped entry is exact and idempotent**
    - Generate unreleased lists with duplicate notes and with notes that were added after the build.
    - **Validates: Requirements 7.6**

- [x] 2. Checkpoint: shared logic
  - Build the solution and run `Happie.Shared.Tests`. Ensure all tests pass, and ask the user if questions arise.

- [x] 3. Stamping tool and pipeline
  - [x] 3.1 Create the console project `tools/ReleaseNotes/Happie.ReleaseNotesTool`
    - Reference `Happie.Shared` and add the project to the solution.
    - Command `stamp --file --version --date --entry-out`: validate, fail with exit code 1 on an invalid file or an existing version, write the stamped file and the entry file only when notes were unreleased.
    - Command `apply --file --entry`: validate, apply, exit 0 without changes when the version exists.
    - Print the validation problems to standard error.
    - _Requirements: 6.2, 6.3, 6.4, 6.6, 6.7, 7.6_

  - [x] 3.2 Write example tests for the tool commands
    - Test exit codes and file output with temporary files: stamp with notes, stamp without notes writes no entry file, invalid file fails, existing version fails, apply twice leaves the file unchanged.
    - _Requirements: 6.4, 6.6, 6.7, 7.6_

  - [x] 3.3 Update `.github/workflows/deploy.yml`
    - In `build-and-test`: compute the version once as a step output, add `Stamp release notes` after the version stamp and before the two publish steps, and add `Upload release notes entry` that uploads the entry file only when it exists.
    - Add job `commit-release-notes` with `needs: [build-and-test, deploy-swa, deploy-functions]`, `permissions: contents: write` on that job only, skip when there is no entry artifact, checkout `main`, run `apply`, stage only `Happie.Web/wwwroot/release-notes.json`, commit as `github-actions[bot]` with message `Update release notes for <version> [skip ci]`, and on a rejected push fetch, reset to `origin/main`, apply again and push once more.
    - Keep `workflow_dispatch` behaving like a push to `main`.
    - _Requirements: 6.1, 6.5, 6.9, 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7_

  - [x] 3.4 Document the commit-back requirements in `infrastructure.md`
    - Describe the `commit-release-notes` job, the `contents: write` permission, and the bypass that `github-actions[bot]` needs when `main` is protected. Ask the user whether `main` is protected.
    - _Requirements: 7.1, 7.7_

- [x] 4. Data file and web service
  - [x] 4.1 Create `Happie.Web/wwwroot/release-notes.json`
    - Start with `{ "unreleased": [], "releases": [] }`, in the serializer's format.
    - _Requirements: 4.1, 4.2_

  - [x] 4.2 Create `ReleaseNotesService` and register it
    - `Happie.Web/Services/ReleaseNotesService.cs`: typed `HttpClient` with `NavigationManager.BaseUri` as base address, `LoadAsync()` that fetches and deserializes `release-notes.json`, keeps the result for the session, and does not remember failures.
    - Register it in `Happie.Web/Program.cs`.
    - _Requirements: 3.1, 3.4_

  - [x] 4.3 Write tests for `ReleaseNotesService`
    - Cover success, HTTP failure, malformed JSON, retry after a failure, and no second request after a success.
    - _Requirements: 3.1, 3.4_

- [x] 5. User interface
  - [x] 5.1 Add the `VersionLink` component and the new resource strings
    - `Happie.Web/Components/VersionLink.razor` with `VersionLink.razor.css`: a `<button type="button" class="version-link">` styled as a text link with theme tokens, `OnClick` parameter, `aria-label` from `VersionLink_AriaLabel`.
    - Add `ReleaseNotes_Title`, `ReleaseNotes_Back`, `ReleaseNotes_Empty`, `ReleaseNotes_LoadFailed` and `VersionLink_AriaLabel` to `AppStrings.resx` (Dutch) and `AppStrings.en.resx` (English).
    - _Requirements: 1.11, 1.12, 10.1_

  - [x] 5.2 Create `ReleaseNotesView`
    - `Happie.Web/Components/ReleaseNotesView.razor` with CSS: loads through `ReleaseNotesService`, shows `LoadingDots` in `.loading-delayed` while loading, the error text on failure, the empty message when there are no releases, and otherwise one block per entry (version, date formatted with `"d MMMM yyyy"` and the UI culture, notes through `GetText`). Never shows `unreleased`.
    - Follow `loading-strategy.md`.
    - _Requirements: 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 2.8, 3.3, 3.4, 3.5_

  - [x] 5.3 Update `SettingsModal`
    - Replace the version text with a `VersionLink` after the "Version:" label, hidden at `min-width: 641px` by CSS.
    - Add `_showReleaseNotes` and the parameter `ShowReleaseNotesOnOpen`, applied in `OnParametersSet` when `IsOpen` changes from false to true.
    - In the notes view: title `ReleaseNotes_Title`, back button in `TitlePrefix`, `ReleaseNotesView` as content, no footer. Stay on the same `ModalShell`.
    - _Requirements: 1.1, 1.2, 1.4, 1.6, 1.7, 1.8, 1.9, 1.10, 10.2_

  - [x] 5.4 Update `SettingsButton`
    - Add `_showReleaseNotesOnOpen`, set to false by `Open()`, and the public method `OpenReleaseNotes()` that sets it to true and opens the modal. Pass it to `SettingsModal`.
    - _Requirements: 1.5, 1.8_

  - [x] 5.5 Update `Sidebar` and its CSS
    - Hold `@ref` to the `SettingsButton`. Render `HousemateAvatar`, `VersionLink` and `SettingsButton` in the bottom row. The link calls `OpenReleaseNotes()`.
    - Change `.sidebar__bottom-row` to a grid with `grid-template-columns: 1fr auto 1fr`, avatar `justify-self: start`, settings button `justify-self: end`.
    - _Requirements: 1.3, 1.5, 1.10_

  - [x] 5.6 Write bUnit tests for the UI components
    - `Happie.Web.Tests/Components/`: `VersionLinkTests`, `ReleaseNotesViewTests` (loading, error, empty, order, date format per culture, language fallback, no unreleased shown), extend `SettingsModalTests` (link opens the view, back returns, close and reopen resets, `ShowReleaseNotesOnOpen`, logout hidden, one dialog only, accessible name, link class and no button classes), and `SettingsButton` tests for `OpenReleaseNotes()`.
    - `Happie.Web.Tests/Layout/`: Sidebar test for the bottom row order and for the link opening the notes view.
    - Add the new resource keys check to the existing localization test pattern if one exists.
    - _Requirements: 1.1, 1.4, 1.5, 1.6, 1.7, 1.8, 1.9, 1.10, 1.11, 1.12, 2.1, 2.2, 2.5, 2.6, 2.7, 3.3, 3.4, 3.5, 10.1, 10.2_

  - [x] 5.7 Add Playwright placement checks and screenshot manifest entries
    - Read `screenshot-comparison.md` first and ask the user for the screenshot mode.
    - Check at a desktop viewport that the link is centered in the sidebar row and the modal hides the version line, and at a mobile viewport that the modal shows the link.
    - Add the release notes view (desktop and mobile), the mobile settings modal with the link, and the sidebar with the link to both screenshot manifests.
    - _Requirements: 1.2, 1.3, 1.12_

- [x] 6. Checkpoint: code complete
  - Build the solution, run `Happie.Shared.Tests`, `Happie.Web.Tests`, the tool tests and the new Playwright checks. Check `git diff --check main`. Ensure all tests pass, and ask the user if questions arise.

- [x] 7. Steering and project documentation
  - [x] 7.1 Write `.kiro/steering/release-notes.md`
    - Front matter `inclusion: fileMatch` with `fileMatchPattern: "**/release-notes.json,**/ReleaseNotes/**"`.
    - Content: the writing rules (one line for a feature, bugfixes combined, no internal changes, housemate's point of view in plain language, Dutch and English for every note, skip versions without noticeable change) and the proposal flow from Requirement 5 (propose a Dutch and English text before every merge or commit to `main`, ask with three choices, accept, supply other text or skip, ask for a translation confirmation when only one language is supplied, always ask, never add without an answer), plus the file mechanics.
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.7, 5.8, 5.9, 5.10, 8.1, 8.2, 8.3, 8.4, 8.5, 8.6, 8.7_

  - [x] 7.2 Update `project-context.md`
    - Add the steering index row for `release-notes.md`, a line in the "Mandatory steering lookup" section that requires reading it before merging into or committing to `main`, the new components (`VersionLink`, `ReleaseNotesView`) in the component table, the changed `SettingsModal` description, and a note about the sidebar version link.
    - _Requirements: 5.10, 8.8, 10.3, 10.4, 10.5_

- [x] 8. Backfill of earlier versions
  - [x] 8.1 Collect the deployed versions and their changes
    - List the successful runs of `deploy.yml` through the GitHub REST API (`gh` is not installed, so use `GITHUB_TOKEN` and ask the user for one if the repository is private and none is set). For each run, combine `version.txt` at the run's `head_sha` with the run number, and read `git log <previous deployed sha>..<sha>` and the merged pull request titles.
    - If the history cannot be read, report the failure and stop without changing `release-notes.json`.
    - _Requirements: 9.1, 9.2, 9.3, 9.9_

  - [x] 8.2 Draft the notes and the review document
    - Write the draft entries to `artifacts/release-notes-backfill/release-notes.draft.json` and the review document `artifacts/release-notes-backfill/review.md` with each version, date, Dutch and English notes and the commits they are based on, and the skipped versions with the reason. Follow the writing rules from task 7.1.
    - Do not change `Happie.Web/wwwroot/release-notes.json`.
    - _Requirements: 9.4, 9.5, 9.6, 9.7_

  - [x] 8.3 Process the user's feedback on the review document
    - Present the review document and ask the user which versions to drop and which notes to change. Update the draft and the review document until the user approves.
    - _Requirements: 9.8_

  - [x] 8.4 Merge the approved entries into `release-notes.json`
    - Merge the approved entries into `Happie.Web/wwwroot/release-notes.json`, run the tool's validation on the result, and check the view with the local app.
    - _Requirements: 9.7, 4.3, 4.5_

- [x] 9. Remove the feature prompt file
  - [x] 9.1 Check that the prompt file is in the Git history
    - Run `git log --oneline -- .kiro/specs/feature-prompts/release-notes.md`. If it prints no commit, ask the user to commit the file (it is staged but not committed at the time of writing) and wait.
    - _Requirements: 11.2, 11.3_

  - [x] 9.2 Delete the prompt file
    - Only after all other tasks are done and task 9.1 found a commit, delete `.kiro/specs/feature-prompts/release-notes.md` and report the commit hash where the original can be found.
    - _Requirements: 11.1, 11.4_

## Notes

- Property tests use FsCheck with xUnit, at least 100 iterations, tagged `// Feature: release-notes, Property {N}: {description}`.
- Task 8 needs network access to GitHub and probably a `GITHUB_TOKEN`. Task 8.3 waits for the user's review.
- Task 3.3 changes the deployment workflow. Check whether `main` is protected (task 3.4) before the first run on `main`.
- Task 9.2 is the last task and must not run before 9.1 confirms the prompt file is committed.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1"] },
    { "id": 1, "tasks": ["1.2", "1.3"] },
    { "id": 2, "tasks": ["1.4", "1.5", "1.6", "1.7", "1.8", "1.9"] },
    { "id": 3, "tasks": ["1.10", "1.11", "1.12", "1.13"] },
    { "id": 4, "tasks": ["2"] },
    { "id": 5, "tasks": ["3.1", "4.1", "5.1", "7.1"] },
    { "id": 6, "tasks": ["3.2", "3.3", "4.2", "7.2"] },
    { "id": 7, "tasks": ["3.4", "4.3", "5.2"] },
    { "id": 8, "tasks": ["5.3"] },
    { "id": 9, "tasks": ["5.4"] },
    { "id": 10, "tasks": ["5.5"] },
    { "id": 11, "tasks": ["5.6", "5.7"] },
    { "id": 12, "tasks": ["6"] },
    { "id": 13, "tasks": ["8.1"] },
    { "id": 14, "tasks": ["8.2"] },
    { "id": 15, "tasks": ["8.3"] },
    { "id": 16, "tasks": ["8.4"] },
    { "id": 17, "tasks": ["9.1"] },
    { "id": 18, "tasks": ["9.2"] }
  ]
}
```
