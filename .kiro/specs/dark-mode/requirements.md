# Requirements Document

## Introduction

Happie currently renders only in a light color scheme. This feature adds a dark mode. By default the app follows the device color scheme. Users can override this with an explicit Light or Dark choice, which is remembered on the device. The preference is a client-side setting only and requires no backend change.

## Glossary

- **Happie_Web**: The Blazor WebAssembly PWA client.
- **Theme_Preference**: The user's choice, one of `System`, `Light`, or `Dark`. The default is `System`.
- **Effective_Theme**: The color scheme actually applied, either `Light` or `Dark`. It equals the Theme_Preference unless the Theme_Preference is `System`, in which case it equals the Device_Color_Scheme.
- **Device_Color_Scheme**: The color scheme reported by the browser through the `prefers-color-scheme` media query.
- **Theme_Switcher**: A UI control that lets the user choose a Theme_Preference.
- **Theme_Service**: The Happie_Web service that stores, loads, and applies the Theme_Preference.
- **Local_Storage**: The browser `localStorage` of the device.
- **Locale_Switcher**: The existing `LocaleSwitcher` component.
- **Settings_Button**: An icon button (gear) that opens the Settings_Modal.
- **Settings_Modal**: A modal built on `ModalShell` that groups the Locale_Switcher, the Theme_Switcher, the app version, and the logout button.
- **Mobile_Header**: The existing `MobileHeader` layout component.
- **Sidebar**: The existing `Sidebar` layout component, shown on desktop.
- **Housemates_Page**: The existing `HousematesPage`.
- **Housemate_Color**: A color from the housemate palette (`HousemateColors`), shown in avatars, calendar dots, and attendance indicators.

## Requirements

### Requirement 1: Theme preference selection

**User Story:** As a housemate, I want to choose between System, Light, and Dark, so that the app matches how I prefer to read it.

#### Acceptance Criteria

1. THE Happie_Web SHALL offer the Theme_Preference values `System`, `Light`, and `Dark`.
2. WHERE no Theme_Preference has been stored, THE Theme_Service SHALL use `System` as the Theme_Preference.
3. THE Theme_Switcher SHALL show which Theme_Preference is currently selected.
4. THE Theme_Switcher SHALL be available in the Settings_Modal.
5. WHEN the user selects a Theme_Preference in the Theme_Switcher, THE Theme_Service SHALL apply the resulting Effective_Theme without a page reload.
6. THE Theme_Switcher SHALL expose each option with an accessible name and pressed state.

### Requirement 2: Persistence

**User Story:** As a housemate, I want my choice remembered, so that I do not have to set it again on every visit.

#### Acceptance Criteria

1. WHEN the user selects a Theme_Preference, THE Theme_Service SHALL store it in Local_Storage.
2. WHEN Happie_Web starts, THE Theme_Service SHALL load the stored Theme_Preference from Local_Storage.
3. IF the stored Theme_Preference is not one of `System`, `Light`, or `Dark`, THEN THE Theme_Service SHALL use `System` as the Theme_Preference.
4. THE Theme_Service SHALL keep the Theme_Preference independent of the logged-in household, the active housemate, and guest sessions.
5. WHEN the user logs out, THE Theme_Service SHALL keep the stored Theme_Preference.

### Requirement 3: Following the device color scheme

**User Story:** As a housemate, I want the app to follow my phone's setting automatically, so that it switches with my device at night.

#### Acceptance Criteria

1. WHILE the Theme_Preference is `System`, THE Theme_Service SHALL set the Effective_Theme to the Device_Color_Scheme.
2. WHILE the Theme_Preference is `System` and the Device_Color_Scheme changes, THE Theme_Service SHALL update the Effective_Theme without a page reload.
3. WHILE the Theme_Preference is `Light` or `Dark`, THE Theme_Service SHALL ignore changes of the Device_Color_Scheme.

### Requirement 4: No flash of the wrong theme at startup

**User Story:** As a housemate, I want the app to open directly in my theme, so that a dark screen does not flash white first.

#### Acceptance Criteria

1. WHEN the page loads, THE Happie_Web SHALL apply the Effective_Theme before the Blazor runtime has started.
2. WHILE the Blazor runtime is loading, THE Happie_Web SHALL show a loading screen that uses the Effective_Theme background color.
3. THE Happie_Web SHALL set the browser `theme-color` metadata to the background color of the Effective_Theme.
4. WHEN the Effective_Theme changes, THE Happie_Web SHALL update the browser `theme-color` metadata to match.

### Requirement 5: Dark color palette coverage

**User Story:** As a housemate, I want every screen to be readable in dark mode, so that no part of the app stays bright or unreadable.

#### Acceptance Criteria

1. WHILE the Effective_Theme is `Dark`, THE Happie_Web SHALL render the pages listed in the project context (LoginPage, DayPlanPage, CalendarPage, HousematesPage, SavedDishesPage, PushHelpPage) with dark backgrounds and light text.
2. WHILE the Effective_Theme is `Dark`, THE Happie_Web SHALL render every modal built on `ModalShell`, including `ConfirmModal`, with dark surfaces and light text.
3. WHILE the Effective_Theme is `Dark`, THE Happie_Web SHALL render the sidebar, the mobile header, the `OfflineBanner`, the `SyncToast`, and the `LoadingIndicator` with dark-appropriate colors.
4. WHILE the Effective_Theme is `Dark`, THE Happie_Web SHALL render form inputs, buttons, and focus outlines with dark-appropriate colors.
5. THE Happie_Web SHALL define theme colors as shared CSS custom properties, so that component styles read their colors from those properties instead of hard-coded values.
6. WHILE the Effective_Theme is `Dark`, THE Happie_Web SHALL keep text and its background at a contrast ratio of at least 4.5:1 for normal text.
7. WHILE the Effective_Theme is `Dark`, THE Happie_Web SHALL show each Housemate_Color as chosen, without an outline or any other adjustment.
8. THE Happie_Web SHALL render the Light theme identically to the current appearance.

### Requirement 6: Localization

**User Story:** As a Dutch or English speaking housemate, I want the theme controls in my language, so that I understand them.

#### Acceptance Criteria

1. THE Theme_Switcher SHALL show its labels in the active locale, Dutch or English.
2. THE Theme_Switcher SHALL provide an accessible name in the active locale for each option.

### Requirement 7: Offline and PWA behavior

**User Story:** As a housemate using the installed PWA, I want dark mode to work offline, so that the theme is consistent without a network.

#### Acceptance Criteria

1. WHILE the device is offline, THE Theme_Service SHALL load and apply the Theme_Preference without a network request.
2. THE Happie_Web SHALL include all theme styles and scripts in the offline-cached assets.
3. THE manifest SHALL keep its existing `theme_color` and `background_color` values.

### Requirement 8: Resilience

**User Story:** As a housemate, I want the app to keep working when storage is unavailable, so that a blocked setting does not break the app.

#### Acceptance Criteria

1. IF Local_Storage cannot be read, THEN THE Theme_Service SHALL use `System` as the Theme_Preference.
2. IF Local_Storage cannot be written, THEN THE Theme_Service SHALL still apply the selected Effective_Theme for the current session.

### Requirement 9: Settings modal

**User Story:** As a housemate, I want one settings entry point, so that the header and sidebar stay uncluttered and all app settings are in one place.

#### Acceptance Criteria

1. THE Mobile_Header SHALL show the Settings_Button in place of the Locale_Switcher.
2. THE Sidebar SHALL show the Settings_Button in place of the app version and the Locale_Switcher.
3. WHEN the user activates the Settings_Button, THE Happie_Web SHALL open the Settings_Modal.
4. THE Settings_Modal SHALL contain the Locale_Switcher, the Theme_Switcher, the app version, and a logout button.
5. WHEN the user activates the logout button in the Settings_Modal, THE Happie_Web SHALL end the session in the same way as the current logout button on the Housemates_Page.
6. THE Housemates_Page SHALL NOT show the app version or a logout button.
7. THE Settings_Button SHALL have an accessible name in the active locale.
8. WHILE the session is a guest session, THE Happie_Web SHALL show the Settings_Button and the Settings_Modal.
9. WHEN the user closes the Settings_Modal, THE Happie_Web SHALL keep the current page and its state.
