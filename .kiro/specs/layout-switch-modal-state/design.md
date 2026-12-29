# Design Document

## Overview

`MainLayout` renders `Sidebar` and `MobileHeader` side by side and hides one with a media query (`MainLayout.razor.css`, breakpoint 641px). Both contain a `SettingsButton`, and each `SettingsButton` renders its own `SettingsModal`. The `ModalShell` overlay is `position: fixed`, but it is a DOM descendant of the hidden container, so `display: none` hides it. The two `SettingsModal` instances also have separate `_view`, so the other layout never shows the view the user was on.

Key decisions:

- Move the dialog out of the layout-specific components. A new `SettingsHost` is rendered once in `MainLayout`, next to `SessionStartHost`. It renders the only layout-owned `SettingsModal`.
- Hold the open flag and the open-on-release-notes flag in a new scoped service, `SettingsDialogService`. `SettingsButton` and `Sidebar` call the service. Blazor WebAssembly scoped services live as long as the app, so every layout sees the same state.
- Keep `_view` inside `SettingsModal`. Because there is now one instance that is never removed during a layout switch, the view, the loaded views (`PushTypesView`, `PushDeviceView`, `ReleaseNotesView`) and the error banner survive without more state.
- Alternative rejected: render the layouts conditionally from a JavaScript viewport listener. This would recreate every page-level component on a switch and lose more state, so it is worse.
- Audit result: `ColorPickerModal`, `GuestSelectionModal`, `NudgeModal`, `SavedDishModal`, `DishPreviewModal`, `DishVariantPicker`, `DishCompareModal`, `ConfirmModal`, `PublicDishCopyFlow`, `DishCompareFlow` and the inline `ModalShell` uses in `HousematesPage` and `DishDetailsPage` are all hosted by pages, which are rendered once inside `<main>`. No page renders separate mobile and desktop copies (a search for viewport checks found only CSS and the What's new hint, which uses two paragraphs inside one dialog). `SessionStartHost` is in `MainLayout` outside the hidden containers. Only the `SettingsModal` in `SettingsButton` is affected.

## Architecture

```mermaid
flowchart TD
    ML[MainLayout]
    ML --> SC[sidebar-container: hidden below 641px]
    ML --> MC[mobile-header-container: hidden from 641px]
    ML --> SH[SettingsHost: always rendered]
    ML --> SSH[SessionStartHost]
    SC --> SB[Sidebar] --> SBB[SettingsButton]
    SC --> VL[VersionLink]
    MC --> MH[MobileHeader] --> MHB[SettingsButton]
    SBB -->|Open| SDS[(SettingsDialogService)]
    MHB -->|Open| SDS
    VL -->|OpenReleaseNotes| SDS
    SDS -->|OnChanged| SH
    SH --> SM[SettingsModal]
```

## Components and Interfaces

### SettingsDialogService (new, `Happie.Web/Services/`)

```csharp
public class SettingsDialogService
{
    public bool IsOpen { get; private set; }

    public bool ShowReleaseNotesOnOpen { get; private set; }

    public event Action? OnChanged;

    public void Open();

    public void OpenReleaseNotes();

    public void Close();
}
```

- `Open()` sets `ShowReleaseNotesOnOpen = false` and `IsOpen = true`.
- `OpenReleaseNotes()` sets `ShowReleaseNotesOnOpen = true` and `IsOpen = true`.
- `Close()` sets `IsOpen = false`.
- Each method raises `OnChanged` only when a value changed. Registered as scoped in `Program.cs` next to the other `Happie.Web.Services` registrations.

### SettingsHost (new, `Happie.Web/Components/`)

Injects `SettingsDialogService`, subscribes to `OnChanged` in `OnInitialized` (re-render with `InvokeAsync(StateHasChanged)`), unsubscribes in `Dispose`. Renders `<SettingsModal IsOpen="Service.IsOpen" ShowReleaseNotesOnOpen="Service.ShowReleaseNotesOnOpen" OnClose="Service.Close" />`. `MainLayout` renders it once, outside the three layout containers.

### SettingsButton (changed)

Keeps only the gear button. `Open()` calls `SettingsDialogService.Open()`. The `SettingsModal`, `_isOpen`, `_showReleaseNotesOnOpen` and the public `OpenReleaseNotes()` are removed. The markup of the button, class and `aria-label` stay the same, so the E2E selectors (`button[aria-label='Open settings']:visible`, `button[aria-haspopup='dialog']`) keep working.

### Sidebar (changed)

The `@ref` to `SettingsButton` is removed. `OpenReleaseNotes` calls `SettingsDialogService.OpenReleaseNotes()`.

### SettingsModal and SessionStartHost (unchanged)

`SettingsModal` already resets its view only on a closed-to-open transition (`_wasOpen`), so the existing code works with one instance. `SessionStartHost` keeps its own `SettingsModal` for What's new. It is rendered once in `MainLayout`, so it survives a layout switch (5.3). It opens at session start before the user can use the settings button; the two dialogs cannot be opened together in practice, and unifying them is out of scope.

### Steering changes

- `ui-conventions.md`: new section "Layout switch safety (MUST follow)" with the rules of requirement 6.
- `project-context.md`: update the rows `SettingsButton`, `SettingsModal` (rendered by `SettingsHost`), the `Sidebar` layout note, and add rows `SettingsHost` and `SettingsDialogService` (the latter in the component table with a note, as it is a service).
- `bunit-testing.md` and `testing-conventions.md`: one bullet each that a dialog opened from a layout needs a test for the layout switch (bUnit for the state, Playwright for the viewport resize).
- `screenshot-comparison.md`: not changed. The look does not change; the screenshot question is still asked before UI changes, and for this fix `skip` or `focused` applies.

## Data Models

No persisted data. The service holds two booleans in memory.

## Error Handling

`SettingsModal` keeps its own `_pushError` and the `ModalShell` error banner, which survive because the instance is not recreated. The service has no failure paths. `OnChanged` handlers run on the renderer; `SettingsHost` marshals through `InvokeAsync`.

## Testing Strategy

Property-based testing does not fit: the behavior is UI state wiring with no input domain worth generating. Use example tests.

| Requirement | Test |
|---|---|
| 4.1, 4.5, 3.2, 3.3 | xUnit tests for `SettingsDialogService` (`Open`, `OpenReleaseNotes`, `Close`, event raised only on change, release notes flag reset by `Open`). |
| 1.3, 1.5, 4.2, 4.3, 4.4 | bUnit: `SettingsButton` renders no dialog and calls the service. `SettingsHost` renders one `SettingsModal` and re-renders on `OnChanged`. |
| 3.1 | bUnit: `Sidebar` version link opens the dialog on the release notes view. |
| 1.1, 1.2, 1.4, 2.1 to 2.5, 5.2, 5.3 | Playwright in `Happie.E2ETests`: open the dialog at a desktop viewport, resize to mobile and back, assert the dialog is visible each time. Repeat on the release notes view and the Notification types view (assert no second request for preferences). Open a day plan dialog (for example `NudgeModal`) and resize, assert it stays. |
| 5.1 | A bUnit or reflection-free review check: a test that renders `Sidebar`, `MobileHeader` and `MobileBottomNav` and asserts no `[role="dialog"]` exists in their markup while the dialog is open. |
| 6.1 to 6.5 | Review of the changed Markdown files. |

## Requirements Coverage

1.1 to 1.5: `SettingsHost`, `SettingsDialogService`, `MainLayout`. 2.1 to 2.5: single `SettingsModal` instance. 3.1 to 3.3: `Sidebar`, service. 4.1 to 4.5: service, `SettingsButton`, `SettingsHost`. 5.1 to 5.3: audit, E2E test. 6.1 to 6.5: steering changes.
