# Requirements Document

## Introduction

Resizing the browser window across the 641px breakpoint closes the Settings dialog, or shows it in its initial view. The cause is in `MainLayout`: it renders `Sidebar` and `MobileHeader` at the same time and hides one of them with a CSS media query. Each of them contains its own `SettingsButton`, and each `SettingsButton` renders its own `SettingsModal` with its own open flag and current view. The dialog of the layout that becomes hidden disappears with its container (`display: none`), and the dialog of the other layout was never open.

This feature keeps one Settings dialog for the whole layout, so its open state and current view survive a switch between the mobile and the desktop layout. An audit of all other dialogs found that none of them is duplicated per layout (they are hosted by pages or by `SessionStartHost`, which are rendered once), so only the Settings dialog needs a change. The feature also adds a convention to the steering documents so that new layout-specific components do not repeat the problem.

## Glossary

- **Settings_Dialog**: The `SettingsModal` component, opened from the settings button.
- **Settings_Button**: The `SettingsButton` component, the gear icon button in the `Sidebar` and in the `MobileHeader`.
- **Settings_Host**: The new component that is rendered once in `MainLayout`, outside the layout-specific containers, and that renders the Settings_Dialog.
- **Settings_Dialog_State**: The new scoped service `SettingsDialogService` that holds whether the Settings_Dialog is open and on which view it opens.
- **Settings_View**: The view shown inside the Settings_Dialog: main settings, push menu, This device, Notification types, release notes or What's new.
- **Layout_Switch**: A change of the viewport width across the 641px breakpoint that swaps the visible layout between the Sidebar (desktop) and the MobileHeader (mobile).
- **Layout_Specific_Component**: A component that `MainLayout` renders in a container that a media query hides in one of the two layouts (`Sidebar`, `MobileHeader`, `MobileBottomNav`).
- **Steering_Documents**: The Markdown files in `.kiro/steering/`.

## Requirements

### Requirement 1: Settings dialog stays open across a layout switch

**User Story:** As a housemate, I want the Settings dialog to stay open when I resize my window between the mobile and the desktop layout, so that I do not lose my place.

#### Acceptance Criteria

1. WHILE the Settings_Dialog is open, WHEN a Layout_Switch occurs, THE Settings_Dialog SHALL remain open and visible.
2. WHILE the Settings_Dialog is closed, WHEN a Layout_Switch occurs, THE Settings_Dialog SHALL remain closed.
3. THE Settings_Host SHALL render exactly one Settings_Dialog for the whole layout.
4. THE Settings_Host SHALL be rendered outside every container that hides itself with a media query.
5. WHEN the Settings_Button in either layout is activated, THE Settings_Dialog SHALL open on the main settings view.

### Requirement 2: Settings view and view state are kept across a layout switch

**User Story:** As a housemate, I want the Settings dialog to keep showing the view I was on when I resize the window, so that I can continue reading the release notes or changing notification types.

#### Acceptance Criteria

1. WHILE the Settings_Dialog is open on a Settings_View, WHEN a Layout_Switch occurs, THE Settings_Dialog SHALL keep showing the same Settings_View.
2. WHILE the Settings_Dialog is open on the release notes view, WHEN a Layout_Switch occurs, THE Settings_Dialog SHALL keep the expanded and collapsed state of the release note details.
3. WHILE the Settings_Dialog is open on the Notification types view, WHEN a Layout_Switch occurs, THE Settings_Dialog SHALL keep the loaded notification preferences without reloading them.
4. WHILE the Settings_Dialog is open on the This device view, WHEN a Layout_Switch occurs, THE Settings_Dialog SHALL keep the push status that was loaded without reloading it.
5. WHILE the Settings_Dialog shows an error banner, WHEN a Layout_Switch occurs, THE Settings_Dialog SHALL keep showing the same error banner.

### Requirement 3: Opening the release notes from the sidebar

**User Story:** As a desktop housemate, I want the version link in the sidebar to keep opening the release notes, so that the move to a single dialog changes nothing for me.

#### Acceptance Criteria

1. WHEN the version link in the Sidebar is activated, THE Settings_Dialog SHALL open on the release notes view.
2. WHEN the Settings_Dialog is closed and opened again with the Settings_Button, THE Settings_Dialog SHALL open on the main settings view.
3. WHEN the Settings_Dialog is closed and the Settings_Button is activated, THE Settings_Dialog SHALL not show the release notes view from an earlier open.

### Requirement 4: Settings dialog state ownership

**User Story:** As a developer, I want one place that owns the Settings dialog state, so that layout components cannot create a second copy of it.

#### Acceptance Criteria

1. THE Settings_Dialog_State SHALL hold the open flag of the Settings_Dialog and whether it opens on the release notes view.
2. WHEN the Settings_Dialog_State changes, THE Settings_Host SHALL re-render.
3. THE Settings_Button SHALL render no Settings_Dialog of its own.
4. THE Settings_Button SHALL open the Settings_Dialog only through the Settings_Dialog_State.
5. WHEN the Settings_Dialog reports a close, THE Settings_Dialog_State SHALL set the open flag to false.

### Requirement 5: Other dialogs are not affected

**User Story:** As a developer, I want to know that no other dialog loses its state on a layout switch, so that I can trust the audit.

#### Acceptance Criteria

1. THE Happie.Web project SHALL render every dialog other than the Settings_Dialog from a page or from a component that is rendered once, not from a Layout_Specific_Component.
2. WHILE a dialog that a page hosts is open, WHEN a Layout_Switch occurs, THE dialog SHALL remain open on the same view.
3. WHILE the What's new view opened by `SessionStartHost` is open, WHEN a Layout_Switch occurs, THE Settings_Dialog SHALL keep showing the What's new view.

### Requirement 6: Steering documents

**User Story:** As the project owner, I want the steering documents to require layout-switch-safe dialogs, so that future work does not reintroduce the bug.

#### Acceptance Criteria

1. THE Steering_Documents SHALL state that a dialog must not be rendered inside a Layout_Specific_Component.
2. THE Steering_Documents SHALL state that the open flag and the current view of a dialog that several layouts can open must live in a service or in a host rendered once.
3. THE Steering_Documents SHALL state that a new dialog needs a test that switches the layout while the dialog is open.
4. THE Steering_Documents SHALL describe `SettingsButton`, `SettingsHost` and `SettingsDialogService` with their new roles.
5. THE Steering_Documents SHALL state that a component hidden by a media query still has its code running and its state kept, and that a state kept only in that component is lost to the user.
