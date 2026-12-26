# Implementation Plan: Dark Mode

## Overview

Implement dark mode in `Happie.Web` with design tokens, an early-applied theme script, a `ThemeService`, and a `ThemeSwitcher`. Then migrate component styles to tokens. Read `ui-conventions.md`, `i18n-conventions.md`, `testing-conventions.md`, and `bunit-testing.md` before touching the matching files.

## Tasks

- [x] 1. Add theme domain logic
  - [x] 1.1 Create `ThemePreference`, `EffectiveTheme`, and `ThemeResolver` in `Happie.Web/Theme/`
    - One type per file; `Resolve`, `Parse`, and `ToStorageValue` as in the design
    - _Requirements: 1.1, 1.2, 2.2, 2.3, 3.1, 3.3_
  - [x] 1.2 Write property test for effective theme resolution
    - **Property 1: Effective theme resolution**
    - **Validates: Requirements 3.1, 3.3**
  - [x] 1.3 Write property test for preference storage round trip
    - **Property 2: Preference storage round trip**
    - **Validates: Requirements 2.1, 2.2**
  - [x] 1.4 Write property test for invalid stored values
    - **Property 3: Invalid stored values fall back to System**
    - **Validates: Requirements 2.3, 8.1**

- [x] 2. Add browser theme application
  - [x] 2.1 Create `wwwroot/js/theme.js` with `happie.theme.apply`, the system `matchMedia` listener, and `try/catch` around storage access
    - Set `data-theme`, `data-bs-theme`, and the `theme-color` meta tag
    - _Requirements: 3.1, 3.2, 3.3, 4.1, 4.3, 4.4, 8.1_
  - [x] 2.2 Create `wwwroot/css/theme.css` with Light and Dark token sets, and update `index.html` to load `theme.css` and `theme.js` in `<head>` before `app.css`, with the `theme-color` and `color-scheme` meta tags
    - Light token values equal the literals they replace
    - _Requirements: 4.1, 4.3, 5.5, 5.8, 7.2_
  - [x] 2.3 Update the `#app` loading screen styles in `app.css` to use tokens
    - _Requirements: 4.2_

- [x] 3. Add `ThemeService` and register it
  - [x] 3.1 Create `ThemeService` in `Happie.Web/Services/`, store the preference under `localStorage["theme"]`, call `happie.theme.apply`, and handle read and write failures
    - _Requirements: 1.2, 1.5, 2.1, 2.2, 2.4, 2.5, 7.1, 8.1, 8.2_
  - [x] 3.2 Register `ThemeService` in `Program.cs` and call `InitializeAsync()` after `LocaleService.InitializeAsync()`
    - _Requirements: 2.2_
  - [x] 3.3 Write unit tests for `ThemeService`
    - Default System, write on selection, apply call, read failure, write failure, logout keeps the key
    - _Requirements: 1.2, 1.5, 2.1, 2.4, 2.5, 8.1, 8.2_

- [x] 4. Add `ThemeSwitcher`
  - [x] 4.1 Add localized keys to `AppStrings.resx` (Dutch) and `AppStrings.en.resx` (English) for the three options and their accessible names
    - _Requirements: 6.1, 6.2_
  - [x] 4.2 Create `ThemeSwitcher.razor` and `.razor.css` with `aria-label` and `aria-pressed`, styled with tokens
    - _Requirements: 1.3, 1.5, 1.6, 6.1, 6.2_
  - [x] 4.3 Create `SettingsModal.razor` on `ModalShell` with language, appearance, and version sections and a logout button in the footer, plus `SettingsButton.razor` (gear icon, owns the open flag)
    - Add the Settings keys to both `.resx` files and reuse the existing `Logout` key
    - _Requirements: 1.4, 9.3, 9.4, 9.5, 9.7, 9.8, 9.9_
  - [x] 4.4 Replace `LocaleSwitcher` with `SettingsButton` in `MobileHeader.razor`, and replace the version label and `LocaleSwitcher` with `SettingsButton` in `Sidebar.razor`
    - _Requirements: 9.1, 9.2_
  - [x] 4.5 Remove the version, logout button, `LogoutAsync`, and related styles and unused injections from `HousematesPage.razor` and its CSS
    - _Requirements: 9.6_
  - [x] 4.6 Register `ThemeService` in existing bUnit tests that render `MobileHeader` or `Sidebar`, and update `HousematesPage` tests that reference the version or logout button
    - _Requirements: 1.4, 9.6_
  - [x] 4.7 Write bUnit tests for `ThemeSwitcher`
    - Pressed state per preference, aria attributes, localized labels
    - _Requirements: 1.3, 1.6, 6.1, 6.2_
  - [x] 4.8 Write bUnit tests for `SettingsButton` and `SettingsModal`
    - Replaces locale switcher in both layouts, click opens the modal, modal content, logout calls `SessionService.LogoutAsync`, close keeps the page, accessible name, visible for guests
    - _Requirements: 9.1, 9.2, 9.3, 9.4, 9.5, 9.7, 9.8, 9.9_
  - [x] 4.9 Write a resource file test that the new keys exist and are non-empty in both languages
    - _Requirements: 6.1, 6.2, 9.7_

- [x] 5. Checkpoint
  - Ensure all tests pass, ask the user if questions arise.

- [x] 6. Migrate styles to tokens
  - [x] 6.1 Replace hard-coded colors in `app.css` and `Layout/*.razor.css` with tokens
    - _Requirements: 5.1, 5.3, 5.4, 5.5, 5.8_
  - [x] 6.2 Replace hard-coded colors in `Components/*.razor.css` (modal shell, confirm modal, attendance, calendar, comments, dish, history, nudge, pickers, banners, toasts, loading indicator)
    - _Requirements: 5.2, 5.3, 5.4, 5.5, 5.8_
  - [x] 6.3 Replace hard-coded colors in `Pages/*.razor.css`
    - _Requirements: 5.1, 5.5, 5.8_
  - [x] 6.4 Tune the Dark token values for contrast and add `--color-avatar-ring` if any housemate color is below 3:1
    - _Requirements: 5.6, 5.7_
  - [x] 6.5 Add a token rule to `.kiro/steering/ui-conventions.md`
    - _Requirements: 5.5_
  - [x] 6.6 Write a smoke test that scans CSS for color literals outside `theme.css` and an allowlist
    - _Requirements: 5.5_
  - [x] 6.7 Write a contrast unit test for Dark text and background token pairs and for `HousemateColors` against the Dark surface
    - _Requirements: 5.6, 5.7_

- [x] 7. End-to-end verification
  - [x] 7.1 Write Playwright tests in `Happie.E2ETests`
    - Emulated device scheme with System, switch without reload, persistence across reload, theme set before Blazor starts, `theme-color` updates, offline load, loading screen background
    - _Requirements: 3.2, 4.1, 4.2, 4.3, 4.4, 7.1_

- [x] 8. Final checkpoint
  - Ensure all tests pass, ask the user if questions arise.

- [x] 9. Screenshot review set (tasks 9.1 and 9.2 run first, before any other change)
  - [x] 9.1 Add a screenshot capture tool to `Happie.E2ETests` that takes a set label (`before`, `light`, or `dark`) and writes PNG files to `artifacts/dark-mode-screenshots/{label}/`
    - Run only on request: mark the tests with a `Screenshots` trait and skip them unless an environment variable is set, so the pipeline never runs them
    - Use the existing Playwright infrastructure and seeded data, a fixed date, and disabled animations so the three sets are comparable
    - Capture every page (LoginPage, DayPlanPage, CalendarPage, HousematesPage, SavedDishesPage, PushHelpPage) at the phone and desktop viewports
    - Also capture the open modals: NudgeModal, SavedDishModal, HousemateColorPicker (`ColorPickerModal`), `ConfirmModal`, `GuestSelectionModal`, and the Settings modal when it exists
    - Capture the different states of each page, not only its default view. Read each page and component to list its states, and keep that list in a manifest file in the E2E project so all three sets use the same list
    - Include at least these states: LoginPage password error and the housemate selection step; DayPlanPage with each attendance status (eating in, not eating in, unknown), the chef toggle active, a comment in edit mode with its input field open, a comment validation or save error, the dish panel in edit mode, the dinner time editor, the history section expanded, an empty day, and a day with guests; CalendarPage with a selected day and today; HousematesPage with the add, rename, and remove forms open and the guests section; SavedDishesPage with the add and rename inputs open, an empty list, and a delete confirmation; PushHelpPage; and the `OfflineBanner`, `SyncToast`, and `LoadingIndicator` visible
    - Reach each state by driving the UI (clicks and typing) in the test, and fail the capture run with a clear message if a listed state cannot be reached
    - Name files `{page-or-modal}-{state}-{phone|desktop}.png` so the same name matches across sets
    - For the `dark` set, apply the Dark preference through `localStorage` before the page loads
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.8_
  - [x] 9.2 Run the tool with label `before` on the unchanged app and keep the files in `artifacts/dark-mode-screenshots/before/`
    - The `artifacts/` folder is ignored by Git, so the screenshots stay local
    - _Requirements: 5.8_
  - [x] 9.3 After the implementation is done, run the tool with labels `light` and `dark`
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.8_
  - [x] 9.4 Generate `artifacts/dark-mode-screenshots/index.html` showing before, light, and dark side by side for every page, state, modal, and viewport, grouped by page, then give the user the link and the list of merged colors for approval
    - Revert any merge the user rejects by changing the token value
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.8_

- [x] 10. Review feedback round 1 (the `dark` set as it was before this round is saved in `artifacts/dark-mode-screenshots/dark-round1/`)
  - [x] 10.1 Remove `--color-avatar-ring` completely: the token, every use (HousemateAvatar border color, calendar dot, donut legend swatch, nudge dot, timeline dot, LoginPage avatar, HousemateColorPicker, ColorPickerModal swatches), and the ring branch of the contrast test in `DarkThemeContrastTests`
    - Housemate colors below 3:1 on the Dark surface are accepted; the contrast test then no longer asserts that check for housemate colors
    - Keep the 2px transparent border on `HousemateAvatar` only if it is needed for layout and the hover outline
    - _Requirements: 5.7_
  - [x] 10.2 Find and fix the grey bars behind subtitle text in Dark
    - Seen under the dish name on the day plan, in the history next to the housemate name on the day plan, and above the "HAPPIE" tagline in the sidebar
    - Inspect `artifacts/dark-mode-screenshots/dark/` (and `light/`) to find the exact elements, find the token or background that causes the bar, and fix it so the text sits directly on the surrounding surface in Dark and Light
    - Check other places that use the same token for a similar mistake
    - _Requirements: 5.2, 5.6_
  - [x] 10.3 Restyle `SettingsModal`: make the language and appearance options look like buttons (visible border or filled background, clear selected state) instead of links, and remove the "About" title so only the version is shown
    - Remove the unused `Settings_About` key from both `.resx` files and from the key list in `AppStringsThemeKeysTests`, and update the bUnit tests
    - _Requirements: 9.3, 9.4_
  - [x] 10.4 Fix the stacking bug seen in `light` and `dark` `settings-modal-default-desktop.png`, where the Settings modal and the day plan page show together
    - Check those two screenshots first, find the cause (z-index, stacking context from the sidebar, or the screenshot driver), fix it in the app if it is an app bug, and add a Playwright test that the modal is on top and the page behind is covered by the overlay on desktop and phone
    - _Requirements: 9.3_
  - [x] 10.5 Make the screenshot comparison reusable for future features
    - Make the capture tool take any set label (not only `before`, `light`, `dark`), a theme option, and optional state filters, and keep output under `artifacts/screenshots/{feature}/{label}/` with a configurable root, while keeping the dark-mode folder working
    - Make the index generator a script in the repo (for example `tools/screenshots/`) that takes a feature name and two or more set labels and writes a side-by-side `index.html`
    - Add a steering file `.kiro/steering/screenshot-comparison.md` that explains when and how to use it (capture `before` before starting UI work, capture `after`, open the index, ask for approval) and a row for it in the Steering File Index in `.kiro/steering/project-context.md` if that file exists in the repo; otherwise tell the user what to add to the project-context rule
    - Update the manifest rule so a new page, state, or modal gets a manifest entry
    - Document the commands in the steering file
    - _Requirements: 5.8_
  - [x] 10.6 Capture the new `dark` set and generate a comparison page of `dark-round1` (before) versus `dark` (after) at `artifacts/dark-mode-screenshots/index-round1.html`
    - Run the tool with label `dark` again (the old `dark` folder is already saved as `dark-round1`), and confirm the file count
    - Open the page for the user and list the visible differences
    - _Requirements: 5.8_

- [x] 11. Review feedback round 2 (the user keeps the Settings buttons and the removal of the avatar, dot, and color picker outlines; no work needed there)
  - [x] 11.1 Audit the screenshot manifest for missing pages, components, and states
    - Compare every `@page` route in `Happie.Web/Pages/` and every component in `Happie.Web/Components/` with `Happie.E2ETests/Screenshots/screenshot-manifest.json` and the drivers
    - Known gap: `HousemateStatsPage` (`/housemates/{Id}/stats`), `DishStatsPage` (`/saved-dishes/{Id}/stats`), `DishDetailsPage` (`/saved-dishes/{Id}`), and `NotFound` (`/not-found`) are missing, including their graphs and charts (`DonutChart`, `TimelineChart`, `CookRatioRing`, and any other chart or stat component)
    - Also check which other states of existing pages are missing (for example empty, loading, error, and populated states of the new pages, the guest session views, `HousematesPage` guest view, `PushHelpPage` variants, `OfflineBanner`, toasts, the Settings modal on `System`, and any component with visual states not yet captured)
    - Write the audit result (what was missing and why: the first manifest was built from the pages and modals listed in the original task) to `Happie.E2ETests/Screenshots/README.md` or the steering file, and report it to the user
  - [x] 11.2 Add the missing pages and states to the manifest and drivers
    - Seed enough data (attendance, cooks, dishes, history over several weeks) so the stats pages show real charts, and capture each stats page in its populated, empty, loading, and error states, on phone and desktop
    - Keep the capture deterministic (fixed date, fixed data, animations off)
  - [x] 11.3 Add two capture modes with their own manifest files, and design the mode mechanism so new modes can be added later
    - Mode `full`: every state, using `screenshot-manifest.json` as today
    - Mode `design`: only the states that look different from each other (one representative per distinct look: page default view, each distinct modal, each visually different component state such as loaded, empty, error, and loading, but not one entry per functional step such as every attendance button press), using a new `screenshot-manifest.design.json` next to the full manifest
    - Select the mode with `HAPPIE_SCREENSHOT_MODE` (`full` or `design`). If it is not set, the tool fails with a message listing the available modes instead of choosing one
    - Implement modes through a small registry (one type per file, for example `ScreenshotMode` with a name, a manifest file name, and a description, and a `ScreenshotModes` list) so a new mode is one registry entry and one manifest file, with no changes to the capture logic
    - Every state in the design manifest must also exist in the full manifest (same id, same driver); add a unit or E2E-project test that checks this and that every manifest id has a driver
    - `New-ScreenshotIndex.ps1` accepts `-Mode` and only shows the states in that mode's manifest
  - [x] 11.4 Add a completeness check so the manifests cannot silently fall behind the UI
    - A test (no browser needed, in `Happie.Web.Tests` or `Happie.E2ETests`) that fails when a `@page` route in `Happie.Web/Pages/` or a modal component built on `ModalShell` has no entry in the `full` manifest, with a clear message to add the state to both manifests
    - An explicit allowlist (with a reason per entry) for pages and components that are intentionally excluded
  - [x] 11.5 Update the steering files so the agent always asks which mode to use and keeps both manifests up to date
    - In `.kiro/steering/screenshot-comparison.md`: before taking screenshots, always ask the user which mode they want (`full`: every state, or `design`: only states that differ) and list the available modes from the registry (so a future mode shows up); do not choose a mode without asking; document `HAPPIE_SCREENSHOT_MODE`, the two manifest files, how to add a new mode, and that any UI change (new page, new modal, new component state, changed look) must add or update entries in both manifests in the same change
    - Add the same rule in `.kiro/steering/ui-conventions.md` (short, pointing to `screenshot-comparison.md`), and a mention in the Steering File Index row of `.kiro/steering/project-context.md`; also add the routes and key components guidance there if they lack a note that new pages and modals need manifest entries (the Pages and Key Components maintenance comments)
  - [x] 11.6 Capture before, light, and dark for the states that were missing, and give the user a comparison page
    - `before` must show the app without the dark-mode work: create a temporary `git worktree` of `main` (or the commit before the dark-mode changes), copy the current `Happie.E2ETests/Screenshots` capture tool and the E2E fixtures it needs into it, run the capture with `HAPPIE_SCREENSHOT_LABEL=before` and `HAPPIE_SCREENSHOT_STATES` limited to the new states, write the PNGs to `artifacts/dark-mode-screenshots/before/`, then remove the worktree. If the baseline cannot host the tool, report why and ask the user
    - Run `light` and `dark` for the same states on the current code (mode `full`)
    - Generate `artifacts/dark-mode-screenshots/index-missing-states.html` for `before,light,dark` limited to the new states, open it for the user, and also regenerate the main `index.html` so it includes the new states
    - Report visible problems in Dark on the new pages and charts (for example chart colors, gradients, SVG fills with low contrast) and fix them if they are clear token mistakes; list anything that needs a decision
    - Keep the 'design' manifest in sync for the new states
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 5.8_

- [x] 12. More screenshot modes (the mode mechanism from task 11.3 stays: one registry entry per mode)
  - [x] 12.1 Add mode `changed`: captures every state, then shows only the states whose images differ between the compared sets
    - Capture uses the `full` manifest (so every state is taken for each label, for example `before` and `after`); the difference is applied when the index is generated
    - Extend the registry so a mode can declare how it selects states: from a manifest file (`full`, `design`), from the ids in `HAPPIE_SCREENSHOT_STATES` (task 12.2), or by comparing sets (`changed`). Keep the registry free of capture logic
    - `tools/screenshots/New-ScreenshotIndex.ps1 -Mode changed -Labels before,after` compares the PNGs of the first label (the baseline) with each later label and lists only the states where at least one viewport differs, grouped by page, with a note on how many states were unchanged and which were identical. A state counts as different when more than a small share of pixels differ (default 0.1 percent of pixels, with a per-channel tolerance for anti-aliasing; both configurable by parameters). States that exist in only one set are shown and marked as new or removed
    - Pixel comparison must be reliable in PowerShell: use `System.Drawing` or an existing tool in the repo, or a small .NET console tool under `tools/screenshots/` if that is more reliable; pick whatever works on the current machine, and document the choice. Verify it with the existing `before`, `light` and `dark` sets and the `dark-round1` and `dark` sets: the result must list the states that visibly differ (for example the settings modal, history bars, ring changes) and skip identical ones
    - Make the index show the changed pixels clearly, for example a fourth column with a diff image (changed pixels highlighted) for each shown state
    - Add the mode to the consistency tests and the steering files, with the selection criteria (what counts as different) and the full capture time note: the mode needs a full capture per label, which takes 10 to 12 minutes per label
  - [x] 12.2 Add mode `focused`: captures only the one or few states the user or agent names, to verify a new or changed feature quickly
    - The mode needs `HAPPIE_SCREENSHOT_STATES` (state ids or id prefixes, comma separated) and fails with a clear message listing the available ids if it is empty or matches nothing; it has no manifest of its own and selects from the `full` manifest
    - Support an optional `HAPPIE_SCREENSHOT_VIEWPORTS` (`phone`, `desktop`, or both) so a check can cover only one viewport, and an optional `HAPPIE_SCREENSHOT_THEME` as before
    - `New-ScreenshotIndex.ps1 -Mode focused -Labels ... -StatePrefix ...` shows only those states; a short run (a few states) must finish in about a minute, so check that the capture does not seed more than the selected states need (seed lazily or only the data of the selected states if the current seeding is expensive; report if this is not possible without large changes)
    - Add the mode to the consistency tests and the steering files, including the rule that the agent uses it after implementing or changing a UI feature to check its own work, and when the user asks to verify some UI change; the agent still asks the user which mode to use for review captures, but for its own verification during implementation it may use `focused` without asking
  - [x] 12.3 Update the steering files and the mode list
    - `.kiro/steering/screenshot-comparison.md`: list all four modes (`full`, `design`, `changed`, `focused`) in the question the agent asks the user, with a one-line description of each and when to pick it (full: check every feature looks right; design: compare the look; changed: only what differs between before and after; focused: one or a few states to verify a change), and the capture time per mode
    - Keep the rule that new modes are added through the registry; update the 'Adding a new mode' section for the new selection kinds
    - Make sure `project-context.md` and `ui-conventions.md` pointers still read correctly

- [x] 13. Review feedback round 3
  - [x] 13.1 Make before and after captures use identical data, so differences come only from the UI
    - Every capture run (any label, any mode) resets and seeds the test household to the same deterministic state before capturing, including the stats seed, saved dishes, guests, and recipe data, even when the selected states do not need all of it, unless a state filter is active and the data of the selected states can be seeded alone without changing what those states show
    - The `before` capture on a baseline worktree uses the same capture project and the same seed code as `after`, so the data is identical. Document in the steering file that the baseline worktree must get a copy of the current `Happie.E2ETests` capture project (as done in 11.6) and that data-changing features (a new field, a changed seed) need the seed extended in both
    - Check where the data of earlier runs leaks into later ones (leftover guests such as Harry and Sjaak, extra saved dishes, rows outside the reset date ranges) and make the reset remove them, for example by clearing the test household's tables completely before seeding
    - Add a determinism check: capture a small set of states twice with the same label on the same code and assert the two sets are pixel-identical within tolerance (a test in the E2E project that runs only with the screenshot environment variable, or a documented script step), and fix the nondeterminism it finds (for example relative times, random ids, animations, ordering)
    - Investigate why `before` and `light` differed so much for states such as `confirm-modal-housemate` (24 percent on phone): determine whether it is data (the before set came from a worktree run with different seed data), timing, or a real UI change, and report the cause; if it was data, recapture the `before` set for all 121 states in a worktree with the same seed so the `changed` comparison is clean
    - Update `.kiro/steering/screenshot-comparison.md` with the seeding rule
  - [x] 13.2 Replace mode `changed` by an index filter that is on by default
    - Remove `changed` from the mode registry (`ScreenshotModes.cs`, the selection kind `CompareSets`, the consistency tests, and the steering text), because it does not change what is captured
    - `New-ScreenshotIndex.ps1` with two or more labels computes the pixel differences between the first label (baseline) and each later label while generating the index and writes the result into the page; the page gets a toggle "Only show changed states" that is on by default and hides the states that are identical or below the threshold (with a count of hidden states and, when toggled off, all states shown; states that exist in only one set stay visible and are marked new or removed); a second toggle shows or hides the diff column. The toggle works with plain JavaScript in the generated file, with no server
    - Keep `-ThresholdPercent` and `-Tolerance` parameters and add `-SkipDiff` to skip the pixel comparison (about 50 seconds for 121 states) when the user does not need the filter; with `-SkipDiff` the page shows every state and the toggle is disabled
    - Regenerate `artifacts/dark-mode-screenshots/index.html` and `index-changed-test.html` equivalents to verify the toggle works, and remove the old `index-changed-test.html`
    - Update `.kiro/steering/screenshot-comparison.md`, `project-context.md`, and `ui-conventions.md` mentions: the modes are `full`, `design` and `focused`; the changed-only view is a toggle on the index page
  - [x] 13.3 Style the login page errors as errors instead of plain text
    - Errors such as "Something went wrong. Please try again." and "This action requires an internet connection." on `LoginPage` currently look like plain body text. Show them with the existing warning or error styling of the app (check how other pages show errors, for example the `ModalShell` error banner and the banner tokens in `theme.css`), choose error styling for failed requests and warning styling for the offline message, use tokens only, and keep the wrong-password message styled as it is if it already has error styling
    - Update or add bUnit tests for the login page error markup and class, and check Light and Dark contrast of the colors used
    - Add the changed states to the screenshot manifests if the look of a state changes (login error variants already exist: `login-network-error`, `login-offline-error`, `login-password-error`)
    - _Requirements: 5.2, 5.6_
  - [x] 13.4 Check that the steering files match the final behavior of tasks 13.1 to 13.3 and fix any mismatch

## Task Dependency Graph

```json
{
"waves": [
  { "id": 0, "tasks": ["9.1"] },
  { "id": 1, "tasks": ["9.2"] },
  { "id": 2, "tasks": ["1.1", "2.1", "4.1"] },
  { "id": 3, "tasks": ["1.2", "1.3", "1.4", "2.2", "3.1"] },
  { "id": 4, "tasks": ["2.3", "3.2", "3.3", "4.2", "4.9"] },
  { "id": 5, "tasks": ["4.3", "4.7"] },
  { "id": 6, "tasks": ["4.4", "4.5", "4.8"] },
  { "id": 7, "tasks": ["4.6"] },
  { "id": 8, "tasks": ["5"] },
  { "id": 9, "tasks": ["6.1", "6.2", "6.3"] },
  { "id": 10, "tasks": ["6.4", "6.5", "6.6"] },
  { "id": 11, "tasks": ["6.7", "7.1", "9.3"] },
  { "id": 12, "tasks": ["9.4"] },
  { "id": 13, "tasks": ["8"] },
  { "id": 14, "tasks": ["10.1", "10.2", "10.3", "10.4"] },
  { "id": 15, "tasks": ["10.5"] },
  { "id": 16, "tasks": ["10.6"] },
  { "id": 17, "tasks": ["11.1"] },
  { "id": 18, "tasks": ["11.2", "11.3"] },
  { "id": 19, "tasks": ["11.4", "11.5"] },
  { "id": 20, "tasks": ["11.6"] },
  { "id": 21, "tasks": ["12.1"] },
  { "id": 22, "tasks": ["12.2"] },
  { "id": 23, "tasks": ["12.3"] },
  { "id": 24, "tasks": ["13.1", "13.3"] },
  { "id": 25, "tasks": ["13.2"] },
  { "id": 26, "tasks": ["13.4"] }
]
}
```

## Notes

- Tasks marked with `*` are optional tests and can be skipped for a faster first version.
- Read the matching steering file before editing: `ui-conventions.md` for `.razor` and CSS, `i18n-conventions.md` for `.resx`, `testing-conventions.md` and `bunit-testing.md` for tests.
- New `.cs` files follow the project rules: one type per file, CRLF line endings, no trailing whitespace.
- Color merges follow the policy in `design.md`. Task 9.4 gives the user a before, light, and dark screenshot comparison for approval. Tasks 9.1 and 9.2 must run first, so the `before` screenshots show the unchanged app.
- Property tests use FsCheck with at least 100 iterations and reference the design property they validate.
