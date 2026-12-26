# Design Document

## Overview

Dark mode is a client-only feature in `Happie.Web`. A `data-theme="light|dark"` attribute on `<html>` selects a set of CSS custom properties (design tokens). Every component stylesheet reads colors from those tokens. The Theme_Preference (`System`, `Light`, `Dark`) is stored in `localStorage` under the key `theme`.

Key decisions:

1. **Inline script in `<head>` applies the theme.** A small synchronous script in `index.html` reads `localStorage`, resolves the Effective_Theme, sets `data-theme` and the `theme-color` meta tag before first paint and before Blazor loads (Requirement 4). This avoids a flash of the wrong theme.
2. **JavaScript owns applying the theme, C# owns the preference.** `window.happie.theme` (in a new `wwwroot/js/theme.js`, loaded in `<head>`) exposes `apply(preference)` and `watchSystem()`. The C# `ThemeService` stores the preference and calls `apply`. One resolution rule exists in JS for the browser and one pure C# `ThemeResolver` for unit and property testing. Both implement the same two-line rule, and an E2E test covers the JS version.
3. **No page reload.** Unlike the locale switch, a theme change only swaps the attribute, so no `forceLoad` is needed (Requirement 1.5).
4. **Tokens, not a duplicated dark stylesheet.** Hard-coded colors in `app.css` and the scoped `*.razor.css` files are replaced with `var(--color-*)`. The Light token values equal the literals they replace, so the Light theme looks unchanged (Requirement 5.8).
5. **Bootstrap follows too.** Bootstrap 5.3 supports `data-bs-theme`. `theme.js` sets `data-bs-theme` together with `data-theme`, so Bootstrap-styled inputs and text follow the theme.
6. **Preference is device-level.** The key is not tied to a household or housemate and is not removed on logout (Requirements 2.4, 2.5). Logout code removes specific keys only (see `index.html`), so no change is needed there.

## Architecture

```mermaid
flowchart TD
    A[index.html head script] -->|reads localStorage 'theme'| B[happie.theme.apply]
    B -->|sets data-theme, data-bs-theme, meta theme-color| C[DOM]
    D[matchMedia prefers-color-scheme] -->|change event, only when System| B
    E[ThemeSwitcher.razor] -->|SetPreferenceAsync| F[ThemeService]
    F -->|localStorage.setItem| G[(localStorage)]
    F -->|JS apply| B
    H[Component .razor.css] -->|var --color-*| C
```

Startup order:

1. `<head>` loads `theme.css` and `theme.js`. `theme.js` immediately runs `apply(stored preference)`.
2. Blazor starts. `Program.cs` calls `ThemeService.InitializeAsync()` after `LocaleService.InitializeAsync()`. It reads the stored preference so the switcher shows the right selection. It does not need to re-apply.

## Components and Interfaces

### New files

| File | Purpose |
|---|---|
| `Happie.Web/Theme/ThemePreference.cs` | Enum `System`, `Light`, `Dark`. |
| `Happie.Web/Theme/EffectiveTheme.cs` | Enum `Light`, `Dark`. |
| `Happie.Web/Theme/ThemeResolver.cs` | Static pure functions (below). |
| `Happie.Web/Services/ThemeService.cs` | Scoped service: current preference, persistence, JS apply, `PreferenceChanged` event. |
| `Happie.Web/Components/ThemeSwitcher.razor` and `.razor.css` | Three-option control (System, Light, Dark), modeled on `LocaleSwitcher`. |
| `Happie.Web/Components/SettingsModal.razor` and `.razor.css` | Dialog built on `ModalShell` containing `LocaleSwitcher`, `ThemeSwitcher`, the app version, and the logout button. |
| `Happie.Web/Components/SettingsButton.razor` and `.razor.css` | Gear icon button that owns an `IsOpen` flag and renders `SettingsModal`. Used by both layouts. |
| `Happie.Web/wwwroot/css/theme.css` | Token definitions for `:root[data-theme="light"]` and `:root[data-theme="dark"]`, plus the loading screen styles. |
| `Happie.Web/wwwroot/js/theme.js` | `happie.theme.apply`, `happie.theme.watchSystem`, and the startup call. |

### Interfaces

```csharp
public static class ThemeResolver
{
    // Maps a preference and the device scheme to the theme to render.
    public static EffectiveTheme Resolve(ThemePreference preference, EffectiveTheme deviceScheme);

    // Parses a stored value. Null, empty, or unknown values yield System.
    public static ThemePreference Parse(string? storedValue);

    // Returns the localStorage value: "system", "light", or "dark".
    public static string ToStorageValue(ThemePreference preference);
}

public class ThemeService
{
    public ThemePreference CurrentPreference { get; }
    public event Action? PreferenceChanged;
    public Task InitializeAsync();
    public Task SetPreferenceAsync(ThemePreference preference);
}
```

`SetPreferenceAsync` first updates `CurrentPreference` and calls `happie.theme.apply`, then tries to write `localStorage`. A write failure is caught and logged, so the theme still applies for the session (Requirement 8.2). `InitializeAsync` catches read failures and falls back to `System` (Requirement 8.1).

### JavaScript contract (`theme.js`)

- `happie.theme.apply(preference)`: resolves with `matchMedia('(prefers-color-scheme: dark)')`, sets `document.documentElement.dataset.theme` and `data-bs-theme`, and sets `<meta name="theme-color">` to the token `--color-bg`.
- A single `matchMedia` `change` listener is registered at load. It re-applies only while the stored preference is `system` (Requirements 3.2, 3.3).
- All `localStorage` access is wrapped in `try/catch` and falls back to `system`.

### Layout integration

The header and sidebar get a single `SettingsButton` instead of the language switcher, so the layouts stay uncluttered (Requirement 9).

- **`MobileHeader.razor`:** `LocaleSwitcher` is replaced by `SettingsButton`, placed left of the avatar (Requirement 9.1).
- **`Sidebar.razor`:** the version label and `LocaleSwitcher` in `sidebar__bottom-row` are replaced by `SettingsButton`. On desktop the button shows the gear icon with a "Settings" label, styled like a nav item, because the sidebar has room for a label (Requirement 9.2). The avatar stays.
- **`SettingsButton`:** keeps an `_isOpen` flag, renders `SettingsModal` with `IsOpen="_isOpen"`, and has an `aria-label` and `aria-haspopup="dialog"` (Requirements 9.3, 9.7).
- **`SettingsModal`:** uses `ModalShell` with the title "Settings". The body has three sections: Language (`LocaleSwitcher`), Appearance (`ThemeSwitcher`), and About (version from `IConfiguration["AppVersion"]`). The footer has the logout button, styled with the `modal-btn--danger` class, which calls `SessionService.LogoutAsync()` (Requirements 9.4, 9.5). `OnClose` sets the flag to false and leaves the page untouched (Requirement 9.9).
- **Language change:** `LocaleSwitcher` still reloads the page after saving the locale. The modal closes as a result of the reload.
- **`HousematesPage.razor`:** the `housemates-page__footer-row` (version and logout button), its `LogoutAsync` method, its styles, and its now-unused injections are removed (Requirement 9.6). The page keeps its `SessionService` use for the 401 and self-delete paths.
- **Guests:** the modal has no guest-specific content, so it shows for guests too (Requirement 9.8). `SettingsButton` is a layout component and needs no `[AllowGuests]` attribute.

Labels come from `IStringLocalizer<AppStrings>` with new keys added to `AppStrings.resx` (Dutch) and `AppStrings.en.resx` (English). Existing keys such as `Logout` are reused. Each theme button has an `aria-label` and `aria-pressed`, as in `LocaleSwitcher` (Requirements 1.3, 1.6, 6).

### Loading screen and meta tags

- `index.html` gets `<meta name="theme-color" content="#ffffff">` (updated by `theme.js`) and `<meta name="color-scheme" content="light dark">`.
- `#app` loading styles in `app.css` use `--color-bg`, `--color-text`, and `--color-loading-track` so the splash screen matches the theme (Requirement 4.2).
- `manifest.webmanifest` stays unchanged (Requirement 7.3).

### Offline

`theme.css` and `theme.js` live under `wwwroot`, so the existing service worker asset manifest includes them (Requirement 7.2). Applying the theme uses only `localStorage` and `matchMedia`, so it works offline (Requirement 7.1).

### Token migration

1. Define tokens, grouped by role: `--color-bg`, `--color-surface`, `--color-border`, `--color-text`, `--color-text-muted`, `--color-text-subtle`, `--color-primary` (green `#4CAF50`), `--color-primary-hover`, `--color-primary-tint`, `--color-danger`, `--color-danger-bg`, `--color-warning`, `--color-chef`, `--color-overlay`, `--color-shadow`.
2. In Light, each token equals the literal it replaces. Where several near-identical literals exist (`#333333`, `#111827`, `#1a1a2e`), the migration maps each to the nearest role token and the Light value is kept exact by adding a role token only when the values truly differ.
3. In Dark, text and background pairs meet 4.5:1 (Requirement 5.6). Status colors (green, yellow, red, blue) are lightened or kept bright enough against dark surfaces for 3:1 as graphical objects.
4. Replace literals in `app.css` and every scoped `.razor.css` under `Happie.Web/Components`, `Layout`, and `Pages`. Inline `style=` colors in `.razor` files (such as the `#888888` fallback) are housemate-specific data and stay as they are.
5. Housemate colors come from the `HousemateColors` palette and stay unchanged. They are shown as chosen in both themes, without an outline (Requirement 5.7), because palette values are stored data. Colors below 3:1 on the dark surface are accepted.
6. **Merge policy: keep the look.** The Light theme must keep its current look and feel, so colors are merged conservatively and decided per place:
   - Merge only exact duplicates written differently (`#fff` and `#ffffff`, `#333` and `#333333`, `#666` and `#666666`, `#555` and `#555555`, `#ccc` and `#cccccc`, `#aaa` and `#aaaaaa`).
   - Merge colors that are visually indistinguishable in context (a few RGB steps apart, same role), such as the neutral greys used for the same kind of border or divider.
   - Keep separate any color that carries identity or meaning: the brand green and its hover and tint, the attendance colors (green, yellow, red), the chef blue, the indigo accent, the blue-grey section labels (`#78909c`), the info and warning banners, and any gradient or one-off brand color. Several of these need their own Dark variant anyway.
   - When unsure, keep the color as its own token rather than merge it. Extra tokens cost little and a visible change in Light costs more.
   - Tokens are named by role (`--color-text-muted`), and a role may map to more than one token when places need different shades.
   - Before any change, capture a `before` screenshot set of the unchanged app (every page with its distinct states, and key modals, at phone and desktop sizes). After the implementation, capture `light` and `dark` sets with the same tool. The user reviews the three sets side by side and decides whether any merge should be reverted.
   - The migration records each merge decision in a short table in `theme.css` comments or a migration note, so a merge can be undone by changing one token value.
7. Add a note to `.kiro/steering/ui-conventions.md`: new CSS must use the tokens and not hard-coded colors.

## Data Models

| Item | Storage | Values |
|---|---|---|
| Theme_Preference | `localStorage["theme"]` | `"system"`, `"light"`, `"dark"` (absent means `system`) |
| Effective_Theme | `data-theme` attribute on `<html>` | `"light"`, `"dark"` |

No backend, table, or contract change.

## Error Handling

| Situation | Behavior | Requirement |
|---|---|---|
| `localStorage` read throws or is blocked | Use `System`. | 8.1 |
| Stored value is unknown | Use `System`. | 2.3 |
| `localStorage` write throws | Apply theme for the session, log a warning, do not show an error. | 8.2 |
| `matchMedia` unavailable | Treat device scheme as Light. | 3.1 |

## Testing Strategy

| Area | Test type | Covers |
|---|---|---|
| `ThemeResolver` | FsCheck property tests (3 properties below), 100+ iterations | 2.2, 2.3, 3.1, 3.3 |
| `ThemeService` | xUnit with a mocked `IJSRuntime`: default is System, `SetPreferenceAsync` writes `theme` and calls `apply`, read and write exceptions, logout keeps key | 1.2, 1.5, 2.1, 2.4, 2.5, 8.1, 8.2 |
| `ThemeSwitcher` | bUnit: one option pressed per preference, aria attributes, localized labels | 1.3, 1.6, 6.1, 6.2 |
| `SettingsButton` and `SettingsModal` | bUnit: button replaces locale switcher in `MobileHeader` and `Sidebar`, click opens the modal, modal contains locale switcher, theme switcher, version and logout, logout calls `SessionService.LogoutAsync`, close keeps the page, accessible name, shown for guests | 1.4, 9.1 to 9.5, 9.7 to 9.9 |
| `HousematesPage` | bUnit: version and logout button are absent; update existing tests that reference them | 9.6 |
| Resource files | Unit test: new keys exist and are non-empty in both `AppStrings.resx` and `AppStrings.en.resx` | 6.1, 6.2 |
| Token coverage | Smoke test: scan `.css` and `.razor.css` files for color literals outside `theme.css` and an explicit allowlist | 5.5 |
| Contrast | Unit test: compute WCAG contrast for each Dark text/background token pair (4.5:1) | 5.6 |
| Browser behavior | Playwright (`Happie.E2ETests`): emulated `prefers-color-scheme` with System, switching without reload, preference survives reload, theme set before Blazor starts, `theme-color` meta updates, offline load, loading screen background | 3.2, 4.1 to 4.4, 7.1 |
| Visual coverage | Manual review of three Playwright screenshot sets (`before`, `light`, `dark`) of every page, its distinct states (for example edit mode with open input fields, error messages, empty lists, expanded sections), and key modals at phone and desktop sizes. A manifest lists the states so all sets match. They are stored in `artifacts/dark-mode-screenshots/{set}/` (ignored by Git) with a side-by-side `index.html`. The capture tests carry a `Screenshots` trait and run only on request. | 5.1 to 5.4, 5.8 |
| Existing bUnit tests | Tests that render `MobileHeader` or `Sidebar` must register `ThemeService`. Add it to their service setup or a shared helper. | 1.4, 9 |

Property-based testing applies only to `ThemeResolver`. UI rendering, CSS, and browser wiring use the example, smoke, and E2E tests above.

## Correctness Properties

*A property is a characteristic that holds for all valid inputs. Properties link the requirements to automated checks.*

### Property 1: Effective theme resolution

*For any* Theme_Preference and any Device_Color_Scheme, `ThemeResolver.Resolve` returns the Device_Color_Scheme when the preference is `System`, and the matching theme (`Light` gives Light, `Dark` gives Dark) otherwise, regardless of the device scheme.

**Validates: Requirements 3.1, 3.3**

### Property 2: Preference storage round trip

*For any* Theme_Preference `p`, `ThemeResolver.Parse(ThemeResolver.ToStorageValue(p))` equals `p`.

**Validates: Requirements 2.1, 2.2**

### Property 3: Invalid stored values fall back to System

*For any* string that is not `"system"`, `"light"`, or `"dark"` (including null, empty, and arbitrary text), `ThemeResolver.Parse` returns `System`.

**Validates: Requirements 2.3, 8.1**

Test library: FsCheck 3.1+ with xUnit, at least 100 iterations per property, one test per property, in `Happie.Web.Tests/Theme/ThemeResolverPropertyTests.cs`. Each test carries a tag comment `Feature: dark-mode, Property N: <title>`.
