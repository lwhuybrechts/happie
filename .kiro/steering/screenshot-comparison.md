---
inclusion: fileMatch
fileMatchPattern: "Happie.E2ETests/Screenshots/**,tools/screenshots/**"
---

# Happie — Screenshot Comparison

A capture tool takes a screenshot of every page, state and modal on a phone (390×844) and a desktop (1280×800) viewport. A script puts the sets side by side in one `index.html`, so the user can review how a change looks.

## Modes and manifests

`HAPPIE_SCREENSHOT_MODE` selects the mode. It has no default: without it the capture fails and lists the modes. Modes live in `ScreenshotModes.cs`, which declares a selection kind per mode (`ScreenshotSelection`). The capture and `New-ScreenshotIndex.ps1` apply the kind.

| Mode | Captures | States selected by | Index shows | Capture time | Pick it to |
|---|---|---|---|---|---|
| `full` | Every state | `FromManifest`: `screenshot-manifest.json` | Every state | 10 to 12 min per label | Check that every feature looks right |
| `design` | One representative state per distinct look | `FromManifest`: `screenshot-manifest.design.json` | Every captured state | About 5 min per label | Compare the look, not the function |
| `focused` | Only the named states | `FromStateIds`: ids or id prefixes in `HAPPIE_SCREENSHOT_STATES`, from the `full` manifest | Only the named states (`-StatePrefix`) | About 10 s for one or two states with the app running, about 1 min from a cold start | Verify one or a few states of a change |

### Changed-only view of the index

The modes decide what is captured. Which states the page shows is not a mode: with two or more labels, `New-ScreenshotIndex.ps1` compares the first label (the baseline) with each later label while it generates the page, and the page has a toggle "Only show changed states" that is on by default.

- A state counts as different when, for at least one viewport and one later label, more than `-ThresholdPercent` (default 0.1) percent of the pixels differ by more than `-Tolerance` (default 8) on a colour channel. A state whose image exists in only one set stays visible and is marked new or removed.
- Dialog-only comparison: when a state has an open dialog (exactly one `.modal-shell`), the capture writes a sidecar `{state-id}-{phone|desktop}.json` next to the PNG with the dialog box in device pixels (`{"X":..,"Y":..,"Width":..,"Height":..}`, multiplied by the device scale factor). When a full image differs, both sets have a sidecar and the boxes are equal, the script compares only that rectangle. If no pixel inside it differs (tolerance as above), the status is `background-only`: a different (blurred) background behind an identical dialog. The toggle treats `background-only` like unchanged (hidden by default), the page shows a small "background differs" label when the state is visible, and the summary counts it separately. The full images and the diff stay in the page. With boxes that differ in position or size, or when one side has no sidecar (sets from before this feature), the full-image result stands. **Background-only differences still need to be reported** when they look unrelated to the change (for example a different list or a moved element behind the dialog), because the page hides them by default; use `-Verbose` or switch the toggle off to see them.
- The toggle hides the identical, below-threshold and background-only states and shows how many are hidden. Page headings and navigation links disappear when all their states are hidden. Switching it off shows every state. The second toggle, "Show diff column", shows or hides the diff image (changed pixels red over a faded baseline) next to each later set. Both toggles are plain JavaScript in the generated file, so the page needs no server. The result per state is in the `data-status` and `data-diff` attributes.
- `-SkipDiff` skips the comparison (about 50 s for 121 states per later label, in Windows PowerShell 5.1): the page then shows every state and the toggles are disabled. A single label also has no comparison.
- The comparison is `tools/screenshots/ScreenshotDiff.cs`, compiled by the script with `Add-Type` (System.Drawing and `LockBits`). Add `-Verbose` for the percentage per state.
- Capture `before` and `after` with the same mode (normally `full`) so the sets hold the same states. Pass the labels as a PowerShell array (`-Labels before,after`) and call the script in the session (`./tools/...`), not with `powershell -File`, which passes the list as one string.

### Mode `focused`

Captures only the states named in `HAPPIE_SCREENSHOT_STATES` (state ids or id prefixes, comma separated), selected from the `full` manifest. The variable is required: without it, or when nothing matches, the capture fails and lists the available ids. `HAPPIE_SCREENSHOT_VIEWPORTS` (`phone`, `desktop` or `both`, default `both`) limits the capture to one viewport. A focused run keeps the other files of the set. It still resets and seeds the whole household (see "Data identity"), which adds a few seconds.

For its own verification during implementation (after implementing or changing a UI feature, or when the user asks to verify a UI change) the agent uses `focused` without asking. Review captures for the user still follow the rule below.

```powershell
$env:HAPPIE_SCREENSHOT_LABEL = "after"
$env:HAPPIE_SCREENSHOT_MODE = "focused"
$env:HAPPIE_SCREENSHOT_FEATURE = "my-feature"
$env:HAPPIE_SCREENSHOT_STATES = "settings-modal-default,dish-stats-populated"
$env:HAPPIE_SCREENSHOT_VIEWPORTS = "desktop"
dotnet test --project Happie.E2ETests --filter-trait "Category=Screenshots"
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature my-feature -Labels before,after -Mode focused -StatePrefix settings-modal-default,dish-stats-populated
```

Selection criteria of the `design` manifest (the user compares the design, not the function):

- Keep each page's default view, each distinct modal, and one populated, empty, error and loading variant per page.
- Keep one attendance state that shows all three status looks (`day-plan-attendance-row-expanded`).
- Drop functional-step variants that look like another kept state: edit versus saved forms, further error toasts and banners of the same look, attendance sets that match the kept one, and filled variants of a form.
- Every state in a non-full manifest exists in the `full` manifest with the same id and values (a test checks this). A state keeps the day it has in the `full` manifest, so it looks the same in every mode.

### Always ask for the mode (MUST follow)

Before taking screenshots for the user to review, ask which mode to use (`user_input`) and list all modes with the "Pick it to" text and capture time from the table: `full`, `design`, `focused`, plus the option `skip`: "No screenshots for this change; pick it for small changes that aren't worth the wait". Mention that the index page can hide unchanged states with a toggle, so the user does not need to choose a mode for that. Never pick a mode yourself, never assume a default, and do not reuse an earlier answer for a new capture. Report the chosen mode with the result.

In the same question, also ask whether `before` screenshots are needed ("Compare with the unchanged app (before and after), or only show the result (after only)?"), because sometimes they are and sometimes they are not. Never assume either answer. Ask both things **at the start of the work, before the first code change**, not at the end: a `before` set can only be captured on the unchanged app. If the answer is "before needed", capture the `before` set first (see "Data identity" for the baseline worktree) and only then start changing code. Report the answers with the result.

### Screenshots in specs and tasks (MUST follow)

The user reviews screenshots once, at the end of the whole job, never per task.

- **Creating a spec** (requirements, design or tasks of a feature or refactor that touches the frontend): ask the mode and the before question while writing the spec, using the same question as above. When the answer is not `skip`, put the screenshot work in `tasks.md` as dedicated tasks: a first task "Capture the `before` screenshots" (only when before is wanted, placed ahead of every code task, so it runs on the unchanged app) and a last task "Capture the `after` screenshots, generate the index and hand over its path" (after the final checkpoint). Write the chosen mode, the feature name and the state ids (for `focused`) in those tasks. Every other task states that it makes no review screenshots.
- **Executing a spec**: the orchestrator does not ask again, and does not dispatch the first task before the before task exists in the list when the spec says so. It passes this instruction to every sub-agent: "Do not capture review screenshots in this task. Only the dedicated screenshot tasks do that." Sub-agents may use `focused` for their own verification only when the task asks for it or a visual defect needs checking, and never hand those pictures over.
- **Separate changes or tasks outside a spec** (a single task, a quick fix, one task run from a list): ask the user whether they want screenshots (the mode and before question above) before the first code change. Do not assume yes or no.
- **Running all tasks of a spec that has no screenshot tasks and touches the frontend**: ask once before the first dispatch whether the user wants screenshots. If yes, capture `before` first, and capture `after` plus the index after the last task. Sub-agents make none.

The earlier rule that `focused` may be used unasked for the agent's own verification still holds for direct work, but it is not a review set and is not handed over. Read the capture modes from `ScreenshotModes.All`, so a new mode shows up in the question, and always add `skip` to that list: it is an answer to the question, not a capture mode, and is not in `ScreenshotModes.cs`.

When the user picks `skip`, make no review capture (no `before`/`after` sets, no index) and say in the report that screenshots were skipped at the user's request. The approval step of the workflow then does not apply. Exception: for your own verification during implementation you may use `focused` without asking; when you do that after `skip`, say so in the report and do not hand the pictures over as a review set.

### Adding a new mode

1. Add an entry to `ScreenshotModes.cs` (name, selection kind, and the manifest file name for `FromManifest`) so it appears in `ScreenshotModes.All`. A new selection kind also needs handling in the capture and in `New-ScreenshotIndex.ps1`.
2. For `FromManifest`, add the manifest file `screenshot-manifest.{mode}.json` in `Happie.E2ETests/Screenshots/`. Every state in it exists in `full` with the same id and values. Modes with kind `FromStateIds` need no manifest.
3. Write the selection criteria next to the `design` criteria, and add a row to the table above.
4. For a new manifest, add it to the "both manifests" rule below: every UI change updates every manifest in which the state belongs.

## When to use it

Use it for every change that alters how the UI looks: new or restyled pages, modals, components, themes, colors, spacing, layout. Also use it for a frontend refactor that should change nothing visible (moved state, split or merged components, changed layout structure, service extraction): the before and after sets confirm that the look is identical, and the index reports 0 changed states. A refactor is not a reason to skip screenshots, and the agent does not decide on its own that "the look does not change". Skip it only for changes that do not touch the frontend at all (API, shared contracts, tests, documentation).

## Workflow

0. Ask the user for the mode and whether `before` screenshots are needed (see "Always ask for the mode"). In a spec this happens while writing the spec, and steps 1 to 4 become dedicated tasks (see "Screenshots in specs and tasks").
1. **Before starting any UI change**, when the user wants a comparison, capture the `before` set on the unchanged app. Do not change code first.
2. Implement the change.
3. Capture the `after` set with the same feature name and mode. Capturing only the states you added or changed is not enough unless the user chose `focused`.
4. Generate the index (`index.html`). This is the deliverable: a run that ends without it is not finished. With "after only", pass a single label.
5. **At the end of the whole job, hand the user the full path of the index HTML file**, even when the work ran as many tasks through sub-agents (the orchestrator does this in its final report). List the visible differences and ask for approval. Do not report the task as done before the user approves.

When the user chose `skip` (see "Always ask for the mode"), steps 1 to 5 do not apply.

Your own verification captures (`focused`, see above) are not the review set: they do not replace this hand-over unless the user chose `focused` for the review.

Capture times per mode are in the table. Start long captures early and do other work meanwhile where possible. For a fix to one state, use `focused`.

## Commands

The capture runs through `dotnet test` and is skipped unless `HAPPIE_SCREENSHOT_LABEL` is set. The pipeline never sets it.

```powershell
$env:HAPPIE_SCREENSHOT_LABEL = "before"
$env:HAPPIE_SCREENSHOT_MODE = "design"
$env:HAPPIE_SCREENSHOT_FEATURE = "my-feature"
dotnet test --project Happie.E2ETests --filter-trait "Category=Screenshots"
```

| Variable | Meaning | Default |
|---|---|---|
| `HAPPIE_SCREENSHOT_LABEL` | Name of the set (letters, digits, `.`, `_`, `-`). Required. | none |
| `HAPPIE_SCREENSHOT_MODE` | `full`, `design` or `focused`. Required. | none |
| `HAPPIE_SCREENSHOT_THEME` | `light`, `dark` or `system`. `system` stores no preference and emulates a dark device. | `dark` for label `dark`, otherwise `light` |
| `HAPPIE_SCREENSHOT_FEATURE` | Feature name, which decides the folder. | `dark-mode` |
| `HAPPIE_SCREENSHOT_STATES` | Comma separated state ids or id prefixes, for example `day-plan-history,login`. Required by mode `focused`, optional in the other modes, where it limits the run. A filtered run keeps the other files of the set. | all states of the mode |
| `HAPPIE_SCREENSHOT_VIEWPORTS` | `phone`, `desktop` or `both`. A single viewport counts as a filtered run. | `both` |

Clear the variables afterwards (`Remove-Item Env:HAPPIE_SCREENSHOT_*`), because they stay set in the terminal session.

Generate the index (PowerShell):

```powershell
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature my-feature -Labels before,after -Mode design
./tools/screenshots/New-ScreenshotIndex.ps1 -Feature dark-mode -Labels dark-round1,dark -OutputName index-round1.html
```

The script reads the manifest, groups states by page, shows phone and desktop rows with one column per label, and prints a "no image" placeholder where a file is missing. `-OutputName` defaults to `index.html`. `-StatePrefix a,b` keeps only states whose id starts with one of the prefixes, and `-SkipFirst n` skips the first n manifest entries (new states are appended at the end, so `-SkipFirst 60` shows the states added after the first 60). Both filters are for a smaller index, for example `-OutputName index-missing-states.html`.

## Data identity (MUST follow)

A difference between two sets must come from the UI only, so every set sees the same data.

- Every capture run, whatever the label, mode or state filter, first deletes every row of the test household in every table (`ScreenshotDataReset.ResetHouseholdAsync`: housemates, guests, saved dishes, recipes, all day data) and seeds the baseline again: Alice, Bob, 25 saved dishes, 25 guests, then the statistics seed (named dishes, recipe, "Stats guest", chef days). A state filter does not skip any of this, because the lists of every state contain these rows. Leftovers of earlier runs or manual use of the local database (extra guests, extra dishes, rows outside the date ranges) therefore never reach a set.
- The `before` set is captured on a baseline worktree of the commit without the change (`git worktree add --detach ../Happie-baseline HEAD`). Replace its `Happie.E2ETests` folder with a copy of the current one (without `bin` and `obj`) and copy `Happie.Api/local.settings.json` into it, so the baseline uses the same capture project and the same seed code. Run the capture there with the same mode and feature, copy the PNGs to the main `artifacts/` folder, then `git worktree remove --force` the worktree and `git worktree prune`.
- A feature that changes data (a new field, a new entity, a changed seed) extends the seed in the current `Happie.E2ETests` project. Because the baseline gets a copy of that project, both sets get the new seed. If the baseline API cannot store the new data, the seed step must tolerate it.
- Check determinism after changing the capture or seed code: capture the same few states twice with two labels on the same code and run `tools/screenshots/Test-ScreenshotDeterminism.ps1 -Feature my-feature -LabelA a -LabelB b` (`-Feature` defaults to `dark-mode`, `-Tolerance` to 0). It compares every PNG of label A with label B, exits with code 1 when any image differs or is missing, and must report zero differing images.
- Differences between `before` and `after` that look unrelated to the change are a finding, not noise: the reset guarantees identical data, so the capture agent MUST report every visible difference that has no link to the change (a moved element, a different list, other text, a scroll position that differs) with the state id, and look for its cause before it hands over the index.

## Where files go

`artifacts/{feature}-screenshots/{label}/{state-id}-{phone|desktop}.png`, and the index next to the label folders. The `artifacts/` folder is git-ignored, so nothing is committed. A full run deletes the existing label folder first. Pictures of states that failed go to `{label}/failed/`.

Relative times ("5 min ago") are replaced by a fixed text before each capture (a mutation observer keeps them replaced when the page renders again), and the clock is fixed, so two sets of unchanged code look identical. Before each capture `ScreenshotSession.CaptureAsync` also waits until no API request has run for 400 ms (at most 3 s, so loading states with a held request still finish) and moves the pointer to the top left corner, so no hover style depends on timing. The notification permission is fixed to `denied` for every state, and drivers that click or scroll wait for the push banner first (`WaitForPushBannerAsync`), because the banner moves the page down after the first render. A new driver that scrolls after opening something waits for the transition to end (see `StatsActions.ScrollToAsync`).

## Adding a page, state or modal

The manifests `screenshot-manifest.json` and `screenshot-manifest.design.json` are the lists of states. A test checks that the manifest and the drivers match, and fails the capture when they differ.

**Every change that adds or changes UI** (new page, new modal, new component, new visual state, changed look) MUST add or update entries in both manifests in the same change: always in `full`, and also in `design` when the state looks different from the states already kept there. `ScreenshotManifestCompletenessTests` (next to `ScreenshotManifestConsistencyTests` in `Happie.E2ETests`) fails when a `@page` route or a `ModalShell` modal has no entry in `full`. Other new states and components are not detected, so add them yourself. Intentional exclusions go on the allowlist in that test, with a reason.

1. Add an entry to the manifest: `id` (kebab-case), `page` (the page or component name, used for grouping), `description`, and `"loggedIn": false` only for states before login. Add `"optional": true` for states that may be unreachable.
2. Add a driver for the id to the matching `*ScreenshotStates.cs` file (for example `DayPlanScreenshotStates`, `ModalScreenshotStates`). A new page group gets its own `*ScreenshotStates` class with a `Drivers` dictionary, listed in `ScreenshotStateRegistry`. The driver reaches the state through the `ScreenshotSession` helpers (`GotoDayPlanAsync`, `InActivePanel`, `WaitForDialogAsync`) and does not capture itself.
3. Include every new modal: the Settings modal, confirmation dialogs and every other dialog get a state each, with an open state and, where it differs, an error or filled state.
4. Capture a filtered run to check the new state before the full run.

## Rules

- Use a new feature name per feature, so sets of different features never overwrite each other.
- Do not mask the page. Make dynamic content deterministic instead.
- Look at the pictures yourself before you hand over the index.
