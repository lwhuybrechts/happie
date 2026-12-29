# Implementation Plan

Before the first code change, read `ui-conventions.md`, `coding-conventions.md` (CRLF for new files, one type per file) and `testing-conventions.md`. The look of the app does not change, so ask the user for the screenshot mode only if a visual change shows up.

- [x] 1. Add the shared Settings dialog state
  - [x] 1.1 Create `SettingsDialogService` in `Happie.Web/Services/` with `IsOpen`, `ShowReleaseNotesOnOpen`, `OnChanged`, `Open()`, `OpenReleaseNotes()` and `Close()`, raising `OnChanged` only on a change
    - Register it as scoped in `Program.cs`.
    - _Requirements: 3.2, 3.3, 4.1, 4.5_
  - [x] 1.2 Write xUnit tests for `SettingsDialogService`
    - Cover open, open on release notes, close, release notes flag reset by `Open()`, and the event raised only on change.
    - _Requirements: 3.2, 3.3, 4.1, 4.5_

- [x] 2. Render one Settings dialog in the layout
  - [x] 2.1 Create `SettingsHost` in `Happie.Web/Components/` that subscribes to the service and renders the single `SettingsModal`
    - Unsubscribe in `Dispose` and re-render through `InvokeAsync(StateHasChanged)`.
    - _Requirements: 1.3, 4.2_
  - [x] 2.2 Render `SettingsHost` once in `MainLayout.razor`, outside the sidebar, mobile header and bottom nav containers
    - _Requirements: 1.1, 1.2, 1.4_
  - [x] 2.3 Change `SettingsButton` to a plain button that calls `SettingsDialogService.Open()`, and remove its `SettingsModal`, state fields and `OpenReleaseNotes()`
    - _Requirements: 1.5, 4.3, 4.4_
  - [x] 2.4 Change `Sidebar` to call `SettingsDialogService.OpenReleaseNotes()` and remove the `SettingsButton` `@ref`
    - _Requirements: 3.1_

- [x] 3. Update existing tests and add component tests
  - [x] 3.1 Update the existing bUnit tests for `SettingsButton`, `Sidebar` and `MainLayout` to register `SettingsDialogService`
    - Search `Happie.Web.Tests` for `SettingsButton` and `SettingsModal` usages first.
    - _Requirements: 4.3, 4.4_
  - [x] 3.2 Write bUnit tests for `SettingsButton`, `SettingsHost` and `Sidebar`
    - Button renders no dialog and calls the service. Host renders one dialog and re-renders on a change. The sidebar version link opens the release notes view. No `[role="dialog"]` inside `Sidebar`, `MobileHeader` or `MobileBottomNav`.
    - _Requirements: 1.3, 1.5, 3.1, 4.2, 4.3, 4.4, 5.1_

- [x] 4. Checkpoint
  - Build the solution and run the unit and bUnit tests. Ask the user if questions arise.

- [x] 5. Add the end-to-end layout switch test
  - [x] 5.1 Write Playwright tests in `Happie.E2ETests` that resize the viewport across 641px with the dialog open
    - Cover the main settings view, the release notes view with an expanded note, the Notification types view (no second preferences request), and a day plan dialog such as `NudgeModal`.
    - _Requirements: 1.1, 2.1, 2.2, 2.3, 2.4, 2.5, 5.2, 5.3_

- [x] 6. Update the steering documents
  - [x] 6.1 Add the section "Layout switch safety (MUST follow)" to `ui-conventions.md`
    - Rules: no dialog inside a layout-specific component; state of a dialog that several layouts can open lives in a service or a host rendered once; hidden components keep their state but the user cannot see it; new dialogs need a layout switch test.
    - _Requirements: 6.1, 6.2, 6.3, 6.5_
  - [x] 6.2 Update `project-context.md`
    - Change the `SettingsButton`, `SettingsModal` and `Sidebar` rows, and add rows for `SettingsHost` and `SettingsDialogService`.
    - _Requirements: 6.4_
  - [x] 6.3 Add a layout switch test bullet to `bunit-testing.md` and `testing-conventions.md`
    - _Requirements: 6.3_

- [x] 7. Final checkpoint
  - Run `git diff --check main`, re-read the new `.cs` and `.razor` files for blank lines between members and CRLF endings, and ask the user if questions arise.

## Task Dependency Graph

```json
{
"waves": [
  { "id": 0, "tasks": ["1.1", "6.1", "6.3"] },
  { "id": 1, "tasks": ["1.2", "2.1", "6.2"] },
  { "id": 2, "tasks": ["2.2", "2.3", "2.4"] },
  { "id": 3, "tasks": ["3.1"] },
  { "id": 4, "tasks": ["3.2", "5.1"] },
  { "id": 5, "tasks": ["4"] },
  { "id": 6, "tasks": ["7"] }
]
}
```
