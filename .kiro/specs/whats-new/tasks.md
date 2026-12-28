# Implementation Plan: What's New

## Overview

The plan extends the shared release notes models with details and the update selection, changes the version report to return the previous version, moves the report to the session start in `MainLayout`, then builds the web parts (view, service, modal, host), the steering and documentation, and finally the one-time details backfill. All code is C#.

Before each task, read the matching steering files (`.kiro/steering/`): `coding-conventions.md` and `project-context.md` always, `api-conventions.md`, `domain-rules.md` and `entity-conventions.md` before any change in `Happie.Api/` or `Happie.Shared/Contracts`, `testing-conventions.md` and `bunit-testing.md` before any test, `ui-conventions.md`, `i18n-conventions.md` and `loading-strategy.md` before any `.razor` or CSS change, `screenshot-comparison.md` and `local-dev.md` before the Playwright and screenshot task. New `.cs` and `.razor` files are created with LF by `fs_write` and must be converted to CRLF afterwards, as `coding-conventions.md` describes. This spec builds on the finished `release-notes` and `version-tracking` specs.

## Tasks

- [x] 1. Shared models and logic
  - [x] 1.1 Add details to `LocalizedNote`, `Validate` and the serializer
    - `LocalizedNote`: optional `NlDetails` and `EnDetails` parameters (default null), `HasDetails`, and `GetDetails(Locale)` with fallback to the other language and null when there are no usable details.
    - `ReleaseNotesFile.Validate`: report details where only one language is set, a text is empty or whitespace, or a text is longer than `MaxDetailsLength` (1000) characters, in `unreleased` and `releases`. A note without details stays valid.
    - `ReleaseNotesSerializer`: write `"nlDetails"` and `"enDetails"` after `en` on the same line only when `HasDetails` is true, and read them back. Files without details must load unchanged.
    - Check that `ReleaseNotesStamper.Stamp` and `Apply` keep the details and compare notes with their details. Change them only when that is not the case.
    - _Requirements: 1.8, 1.10, 2.1, 2.2, 2.3, 2.4, 2.5, 2.6, 2.7, 2.8, 2.9_

  - [x] 1.2 Add `Partition` and `WhatsNewSelector`
    - New files in `Happie.Shared/ReleaseNotes/`, one type each: `ReleaseNotesPartition` and `WhatsNewSelector`. Add `ReleaseNotesFile.Partition(string sinceVersion)`.
    - `GetNewEntries` follows the design: compare with `System.Version`, return an empty list for a missing, invalid or not lower reported version and for an invalid current version, otherwise the releases between the two versions, newest first.
    - _Requirements: 8.6, 8.7, 8.8, 8.9, 8.10, 9.3, 9.4, 9.8_

  - [x] 1.3 Extend the property test for the serialization round trip (Property 1)
    - **Property 1: Serialization round trip**
    - Extend the generators with notes that have details and notes that have none.
    - **Validates: Requirements 2.1, 2.5**

  - [x] 1.4 Write property test for details selection by language (Property 2)
    - **Property 2: Details selection by language with fallback**
    - **Validates: Requirements 1.8, 1.10**

  - [x] 1.5 Write property test for details validation (Property 3)
    - **Property 3: Details must be complete and within the limit**
    - Generate lengths around the limit, including exactly 1000 and 1001 characters.
    - **Validates: Requirements 2.2, 2.3, 2.4**

  - [x] 1.6 Write property test for the serialized note format (Property 4)
    - **Property 4: Serialized notes are one line and omit absent details**
    - **Validates: Requirements 2.6, 2.7**

  - [x] 1.7 Write property test for stamping with details (Property 5)
    - **Property 5: Stamping keeps the details**
    - **Validates: Requirements 2.8**

  - [x] 1.8 Write property test for applying a stamped entry with details (Property 6)
    - **Property 6: Applying a stamped entry compares notes with their details**
    - Generate an unreleased note with the same texts as a stamped note but different details.
    - **Validates: Requirements 2.9**

  - [x] 1.9 Write property test for no entries without a valid lower version (Property 8)
    - **Property 8: No entries unless the previous version is valid and lower**
    - **Validates: Requirements 8.6, 8.7, 8.8**

  - [x] 1.10 Write property test for the entries between two versions (Property 9)
    - **Property 9: The new entries are exactly those between the two versions**
    - Generate version parts above 9 and versions that are equal to the reported or the current version.
    - **Validates: Requirements 8.9, 8.10, 9.3**

  - [x] 1.11 Write property test for the partition by threshold (Property 10)
    - **Property 10: Partition by version threshold**
    - **Validates: Requirements 9.3, 9.4, 9.8**

  - [x] 1.12 Extend the stamping tool example tests for details
    - Run the real `stamp` and `apply` commands on temporary files whose unreleased notes have details. Check that the Entry_File, the stamped file and the final file keep the details, that notes added after the build remain, and that a file with invalid details makes both commands exit with code 1.
    - _Requirements: 2.3, 2.4, 2.8, 2.9, 2.10, 2.11, 2.12_

- [x] 2. Version report returns the previous version
  - [x] 2.1 Change the contract, the handler and the function
    - Add `Happie.Shared/Contracts/ReportVersionResponse.cs` (`PreviousVersion`, wire name `previousVersion`) and `Happie.Api/Results/ReportVersionResult.cs` (`Outcome`, `PreviousVersion`).
    - Change `IHousemateHandler.ReportVersionAsync` and `HousemateHandler` to return `ReportVersionResult`, with the stored `AppVersion` read before it is overwritten. The `1.0.0` skip, validation and not found behavior stay.
    - Change `HousematesFunction.ReportVersionAsync`: `Success` returns `OkObjectResult` with `ReportVersionResponse`, `Skipped` stays 204, error mapping stays the same.
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7_

  - [x] 2.2 Write tests for the report handler and function
    - **Property 7: The report returns the stored version and stores the reported one**
    - Add the FsCheck property with generated stored and reported versions. Update `HousemateHandlerVersionTests` and the function tests: null stored version, `1.0.0`, unknown or deleted housemate, guest, whitespace version, response body and status codes. Keep the existing test that `HousemateDto` has no `AppVersion` property.
    - **Validates: Requirements 6.1, 6.2, 6.3**
    - _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5, 6.6, 6.7_

  - [x] 2.3 Return the previous version from `VersionTracker`
    - `SendVersionAsync` returns `Task<string?>` and reads `ReportVersionResponse` for status 200, and returns null for every other status and every exception. Keep the task in a field. Add `GetPreviousVersionAsync()`, which returns the task result or null when no report was started. Keep all existing preconditions, the 10 second timeout and the fire-and-forget behavior.
    - Update `VersionTrackerTests` and `VersionTrackerPropertyTests` for the new return value: 200 with a value, 200 with null, 204, 404, exception, timeout, offline, second call, no report started.
    - _Requirements: 6.8, 6.9, 6.10, 7.6_

- [x] 3. Checkpoint: backend and shared logic
  - Build the solution and run `Happie.Shared.Tests`, `Happie.Api.Tests`, `Happie.Web.Tests` for `VersionTracker`, and the tool tests. Ensure all tests pass, and ask the user if questions arise.

- [x] 4. Web: view, service, session start and modal
  - [x] 4.1 Add the resource strings
    - Add `WhatsNew_Title`, `WhatsNew_ShowPrevious`, `WhatsNew_HintDesktop` and `WhatsNew_HintMobile` to `AppStrings.resx` (Dutch) and `AppStrings.en.resx` (English), with the texts from the design. Check the Dutch tone against the existing resources, and find the existing key for "Close".
    - _Requirements: 9.2, 10.2, 10.3, 11.2_

  - [x] 4.2 Add the Details_Toggle and the `NewSinceVersion` mode to `ReleaseNotesView`
    - A note with `GetDetails(locale)` not null renders as a `<button type="button" class="release-notes__toggle">` with the note text, a decorative chevron and `aria-expanded`, and the details paragraph below it when expanded. A note without details stays plain text. Keep the expanded state in a `HashSet<(string Version, int Index)>`.
    - Add the parameter `NewSinceVersion`. Without it, nothing is expanded and the behavior is unchanged. With it, only the new entries render, their notes with details start expanded, and a `release-notes__previous` button shows below them while previous entries exist. Activating the button renders the previous entries collapsed and removes the button.
    - Style in `ReleaseNotesView.razor.css` with theme tokens: focus ring, indented muted details that wrap, flipping chevron, text-link look for the previous-versions button.
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.8, 1.9, 1.10, 1.11, 1.12, 9.3, 9.4, 9.5, 9.6, 9.7, 9.8, 9.9, 9.13, 11.1_

  - [x] 4.3 Create `WhatsNewService` and register it
    - `Happie.Web/Services/WhatsNewService.cs` as described in the design: `CheckAsync()` once per app lifecycle, awaits `VersionTracker.GetPreviousVersionAsync()`, loads the release notes, calls `WhatsNewSelector.GetNewEntries`, returns the previous version when there are entries, and logs and returns null on a load failure. No `localStorage`. Register it in `Program.cs`.
    - _Requirements: 6.11, 8.1, 8.3, 8.6, 8.7, 8.8, 8.9, 8.10, 8.11_

  - [x] 4.4 Create `WhatsNewModal`
    - `Happie.Web/Components/WhatsNewModal.razor` with CSS: a `ModalShell` with the title, `ReleaseNotesView` with `NewSinceVersion`, and a footer with both hint texts above the close button. The CSS shows one hint per layout at the 641px breakpoint.
    - _Requirements: 9.1, 9.2, 9.10, 9.11, 9.12, 10.1, 10.2, 10.3, 11.3_

  - [x] 4.5 Create `SessionStartHost`, add it to `MainLayout`, and remove the report from `LoginPage`
    - `Happie.Web/Components/SessionStartHost.razor`: on first render, when `ActiveHousemateService.Id.HasValue`, call `VersionTracker.ReportVersionAsync()`. When the session is not a guest session, then call `WhatsNewService.CheckAsync()` and open `WhatsNewModal` with the returned version. Close on `OnClose`.
    - Render it in `MainLayout.razor` after `SyncToast`. `LoginLayout` stays unchanged.
    - Remove both `VersionTracker.ReportVersionAsync()` calls and the `@inject VersionTracker` from `LoginPage.razor`, and update any `LoginPage` test that expected the report.
    - _Requirements: 7.1, 7.2, 7.3, 7.4, 7.5, 7.6, 7.7, 8.2, 8.4, 8.5, 8.10, 11.3_

  - [x] 4.6 Write bUnit tests for `ReleaseNotesView`
    - Extend `ReleaseNotesViewTests`: toggle only for notes with details, collapsed without `NewSinceVersion`, expand and collapse, other notes unaffected, `aria-expanded` value, button element, language fallback, markup in details shown as text, guest session, plus the `NewSinceVersion` cases: only new entries, new details expanded, collapse works, previous button only with previous entries, button reveals previous entries collapsed and disappears, no parameter keeps the old behavior.
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 1.5, 1.6, 1.7, 1.9, 1.10, 1.11, 1.12, 9.4, 9.5, 9.6, 9.7, 9.8, 9.9, 9.13, 11.1_

  - [x] 4.7 Write tests for `WhatsNewService`
    - Cover no previous version, invalid version, equal and lower versions, higher with and without entries, load failure, a second check in the same app lifecycle, a tracker task that finishes late, and that no `localStorage` call is made. Use a fake tracker and the mock HTTP handler.
    - _Requirements: 6.11, 8.1, 8.3, 8.6, 8.7, 8.8, 8.9, 8.10, 8.11_

  - [x] 4.8 Write bUnit tests for `WhatsNewModal`, `SessionStartHost` and `LoginPage`
    - Modal: `ModalShell`, title in both languages, both hint texts above the close button, close button and callback.
    - Host: reports and checks when a housemate is signed in, does neither without one, reports but does not check for a guest session, a second render does not report again, opens with the previous version, close closes the modal, only one dialog. Check that `LoginLayout` does not render the host and that `LoginPage` no longer calls the tracker. Extend the localization test for the new keys.
    - _Requirements: 7.1, 7.5, 7.6, 7.7, 8.2, 8.4, 8.5, 9.1, 9.2, 9.10, 9.11, 10.1, 11.2, 11.3_

  - [x] 4.9 Add Playwright checks and screenshot manifest entries
    - Ask the user for the screenshot mode. Seed a housemate whose stored version is older than the app version under test. Check that opening `/day/{date}` directly as a signed-in housemate opens the modal and updates the stored version, that a reload on `/calendar` reports as well, that the new details are expanded, that the previous-versions button works, that the right hint shows at a desktop and a mobile viewport, and that the footer stays visible while the body scrolls.
    - Add the What's new modal (desktop and mobile, previous versions hidden and shown) and the release notes view with one note expanded and one collapsed to both manifests.
    - _Requirements: 7.2, 7.3, 9.12, 10.2, 10.3, 11.6_

- [x] 5. Checkpoint: code complete
  - Build the solution, run `Happie.Shared.Tests`, `Happie.Api.Tests`, `Happie.Web.Tests`, the tool tests and the new Playwright checks. Check `git diff --check main`. Ensure all tests pass, and ask the user if questions arise.

- [x] 6. Steering and project documentation
  - [x] 6.1 Revise `.kiro/steering/release-notes.md` as one rule set for short texts and details
    - Restructure the document as described in the design: short text rules (kept, with "do not describe how it works" scoped to the short text), details rules (what the feature offers and what the housemate can now do, as short as the change allows, usually one to three sentences and longer only for a large or complicated change, a hard limit of 1000 characters per language that is not a target, the result for the housemate, none for self-explanatory notes), the statement that point of view, plain language, no internal changes and both languages apply to details, examples with the short texts and the two example notes of 1.0.133 and 1.0.132, the extended proposal flow (suggested details in both languages or an explicit statement that there are none, the same three choices, translation confirmation also for details, supplied texts get only supplied or confirmed details), and file mechanics with `nlDetails` and `enDetails`. Name the Details_Backfill next to the version backfill as the other case where `releases` is edited by hand. Check the finished document for contradictions.
    - _Requirements: 3.1, 3.2, 3.3, 3.4, 3.5, 3.6, 3.7, 3.8, 4.1, 4.2, 4.3, 4.4, 4.5, 4.6, 4.7, 4.8, 4.9, 4.10_

  - [x] 6.2 Update `project-context.md` and the `version-tracking` spec
    - In `project-context.md`: add `SessionStartHost` and `WhatsNewModal` to the component table, extend the `ReleaseNotesView` row with the Details_Toggle and the `NewSinceVersion` mode, and add a line to the API conventions that `PUT /api/housemates/version` returns the previous version.
    - In `.kiro/specs/version-tracking/requirements.md`: add a short note at the top of the introduction that `whats-new` replaces its Session_Start definition and its 204 response for a Production_Version.
    - _Requirements: 11.4, 11.5, 11.7, 11.8_

- [x] 7. Details backfill for existing releases
  - [x] 7.1 Draft the details and the review document
    - Follow the "Details backfill" section of the design: find the sources per note (commits, pull requests, feature specs, `artifacts/release-notes-backfill/collected.json`), write `artifacts/release-notes-details/details.draft.json` and `artifacts/release-notes-details/review.md` with the user's texts for 1.0.133 and 1.0.132 and proposed Dutch translations, and the list of notes left without details with a reason. Do not change `Happie.Web/wwwroot/release-notes.json`. If the history or specs cannot be read, report it and stop.
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.5, 5.6, 5.9_

  - [x] 7.2 Process the user's feedback on the review document
    - Present the review document and ask the user which details to change or drop. Update the draft and the review document until the user approves.
    - _Requirements: 5.7_

  - [x] 7.3 Merge the approved details into `release-notes.json`
    - Add only approved details to the matching notes by version and note index. Check that the file without its details equals the file before. Run the tool's validation on the result and check the view and the What's new modal with the local app.
    - _Requirements: 5.8, 2.2, 2.3, 2.4_

- [x] 8. Final checkpoint
  - Build the solution, run all test projects, and check `git diff --check main`. Ensure all tests pass, and ask the user if questions arise.

- [x] 9. Replace `WhatsNewModal` with a What's new view in `SettingsModal`
  - [x] 9.1 Capture the `before` screenshot set
    - The user chose mode `focused` with `before` and `after`. Capture `before` on the current code, before any change of task 9: `HAPPIE_SCREENSHOT_MODE=focused`, `HAPPIE_SCREENSHOT_FEATURE=whats-new-settings-view`, `HAPPIE_SCREENSHOT_LABEL=before`, `HAPPIE_SCREENSHOT_STATES` with the What's new, release notes and settings modal states, both viewports. Do not change code.
    - _Requirements: 11.6_

  - [x] 9.2 Add the What's new view to `SettingsModal` and remove `WhatsNewModal`
    - Follow the design: parameter `WhatsNewSinceVersion`, a private view enum (`Settings`, `ReleaseNotes`, `WhatsNew`), title `WhatsNew_Title`, no back arrow, `ReleaseNotesView` with `NewSinceVersion`, and the hint footer with the close button instead of the logout button. Move the hint CSS into `SettingsModal.razor.css`.
    - `SessionStartHost` renders `SettingsModal` with `WhatsNewSinceVersion`. Delete `WhatsNewModal.razor` and its CSS. Keep the resource keys.
    - _Requirements: 9.1, 9.2, 9.10, 9.11, 9.12, 10.1, 10.2, 10.3, 11.1, 11.3, 11.9_

  - [x] 9.3 Update the tests, screenshot drivers and documentation
    - Move the `WhatsNewModalTests` cases to `SettingsModalTests` as the design's test table describes, and delete `WhatsNewModalTests`. Update `SessionStartHostTests`, the Playwright `WhatsNewTests` and the screenshot drivers and manifests where they name `WhatsNewModal` (keep the state ids). Update the `project-context.md` component table (remove the `WhatsNewModal` row, extend the `SettingsModal` row).
    - _Requirements: 11.4, 11.6, 11.9_

  - [x] 9.4 Capture the `after` set and generate the index
    - Same mode, feature, states and viewports as 9.1, with label `after`. Generate `index.html` with `-Labels before,after -Mode focused -StatePrefix ...`. Look at the images, list the visible differences, and report the full path of the index.
    - _Requirements: 11.6_

  - [x] 9.5 Checkpoint
    - Build the solution, run `Happie.Web.Tests` and the Playwright `WhatsNewTests` and screenshot manifest tests, and check `git diff --check main`.

## Notes

- Property tests use FsCheck with xUnit, at least 100 iterations, tagged `// Feature: whats-new, Property {N}: {description}`.
- Task 7 needs the revised rules from task 6.1 and the validation from task 1.1. Task 7.2 waits for the user's review.
- `deploy.yml` needs no change. The tool and models carry the details through stamping and commit-back, and task 1.12 pins that down.
- The report changes from 204 to 200 for a Production_Version. The Happie_App is the only client of `PUT /api/housemates/version`.
- The local development version `1.0.0` is never reported, so task 4.9 needs a test setup with a Production_Version to see the modal.

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "2.1"] },
    { "id": 1, "tasks": ["1.2", "1.3", "1.4", "1.5", "1.6", "1.7", "1.8", "1.12", "2.2", "2.3", "4.1", "6.1"] },
    { "id": 2, "tasks": ["1.9", "1.10", "1.11"] },
    { "id": 3, "tasks": ["3"] },
    { "id": 4, "tasks": ["4.2", "4.3"] },
    { "id": 5, "tasks": ["4.4", "4.6", "4.7"] },
    { "id": 6, "tasks": ["4.5", "6.2"] },
    { "id": 7, "tasks": ["4.8", "4.9"] },
    { "id": 8, "tasks": ["5"] },
    { "id": 9, "tasks": ["7.1"] },
    { "id": 10, "tasks": ["7.2"] },
    { "id": 11, "tasks": ["7.3"] },
    { "id": 12, "tasks": ["8"] },
    { "id": 13, "tasks": ["9.1"] },
    { "id": 14, "tasks": ["9.2"] },
    { "id": 15, "tasks": ["9.3"] },
    { "id": 16, "tasks": ["9.4"] },
    { "id": 17, "tasks": ["9.5"] }
  ]
}
```
