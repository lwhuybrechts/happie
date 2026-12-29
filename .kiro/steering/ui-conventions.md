---
inclusion: fileMatch
fileMatchPattern: "**/*.razor,**/*.razor.css,**/Happie.Web/**"
---

# Happie — UI & Blazor Conventions

## Blazor WebAssembly Patterns

### Locale switching — forceLoad pattern

Blazor WASM's `ResourceManager` caches satellite assemblies per culture and cannot switch them mid-session. The only reliable way to change the active locale at runtime is to persist the choice and reload the page.

**Pattern:**
1. Persist the new locale via `LocaleService.SetLocaleAsync(locale)` (writes to `localStorage`)
2. Call `NavigationManager.NavigateTo(NavigationManager.Uri, forceLoad: true)` to reload
3. On startup, `Program.cs` reads the stored locale via `LocaleService.InitializeAsync()` and sets `CultureInfo.DefaultThreadCurrentCulture` / `DefaultThreadCurrentUICulture` before rendering

**Preserving component state across reload:**
If the page has in-memory state that must survive the reload (e.g., a list fetched from the API), store it in `sessionStorage` before the reload and read it back in `OnInitializedAsync`. Clean up `sessionStorage` once the state is no longer needed.

### CSS isolation — `::deep` for child component elements

Blazor's scoped CSS adds a unique attribute to elements rendered directly by the component, but NOT to elements rendered by child Blazor components (e.g., `<InputText>` renders an `<input>`). To style those inner elements, use the `::deep` combinator in the scoped `.razor.css` file.

### Login page auto-redirect guard

The login page (`/`) checks for an existing session on load. It MUST only redirect to the day plan if **both** conditions are met:
- `jwt` exists in `localStorage` (user has authenticated)
- `activeHousemateId` exists in `localStorage` (user has selected a housemate)

If only the JWT exists (e.g., user is on the housemate selection step and reloads), the page MUST show the housemate selection view, not redirect.

---

## Colors: use design tokens (MUST follow)

All colors come from the design tokens in `Happie.Web/wwwroot/css/theme.css`, so Light and Dark themes both work. New CSS (in `app.css`, any `.razor.css`, or inline styles) MUST use `var(--color-*)` and MUST NOT contain hard-coded colors (hex, `rgb()`, `rgba()`, `hsl()`, or named colors).

```css
/* ✅ GOOD: token. */
.my-card {
    background: var(--color-surface);
    color: var(--color-text);
}

/* ❌ BAD: hard-coded color, unreadable in Dark. */
.my-card {
    background: #ffffff;
    color: #333;
}
```

**Adding a token:**
1. Reuse an existing token when its role fits. Do not add a near-duplicate shade.
2. Otherwise add the token to both the Light block (`:root, :root[data-theme="light"]`) and the Dark block (`:root[data-theme="dark"]`) in `theme.css`. A token missing from one block breaks that theme.
3. Name it by role (`--color-text-muted`, `--color-border`), not by appearance (`--color-light-gray`).
4. Check that the Dark value has enough contrast against its background (4.5:1 for text).

**Exception:** housemate data colors (the `HousemateColors` palette, applied as inline styles for avatars, calendar dots and the color picker) are user data, not theme colors. They stay as literals and are not tokens.

A smoke test scans `.css` and `.razor.css` files for color literals outside `theme.css` and an explicit allowlist, and fails on a new literal. Do not add to the allowlist to get around it, except for data colors as described above.

---

## Modals: use `ModalShell` (MUST follow)

Every dialog in the app is built on the `ModalShell` component (`Happie.Web/Components/ModalShell.razor`). Do not write your own overlay, dialog element, close button, scroll lock or z-index handling. The shell provides all of that, so the z-index, swipe guard, scroll lock and scrollable body rules below are already satisfied when you use it.

| Parameter | Purpose |
|---|---|
| `IsOpen` | Shows the dialog. Background scroll is locked while it is true and restored when it turns false or the component is disposed. |
| `Title` | Heading, linked to the dialog through `aria-labelledby`. |
| `IsAlert` | Uses `role="alertdialog"` for decisions such as confirmations. |
| `IsWide` | Widens the dialog to 880 pixels on large screens for side-by-side content (default false). Small screens keep the 90% width. Used by `DishCompareModal`. |
| `ShowCloseButton` | Shows the header close button (default true). |
| `ErrorMessage` | Shows an alert banner between body and footer when not empty. |
| `TitlePrefix` / `TitleSuffix` | Extra header content before or after the title (icon, help link). |
| `ChildContent` | The scrollable body. Wrap it in your own element to style the content. |
| `Footer` | Content pinned below the body. Pass it only when there is something to show. Use the shared `modal-actions` and `modal-btn` classes (`--cancel`, `--primary`, `--danger`) for buttons. |
| `ShowFooterDivider` | Draws a line above the footer (default false). Use it only when a long list scrolls behind the footer, as in `SavedDishModal`. |
| `OnClose` | Invoked by the close button and a backdrop tap. |

For a yes/no decision use `ConfirmModal`, which wraps `ModalShell`. Components that keep their own `_isOpen` flag (open through a public `Open()` method) bind it to `IsOpen`. Components that a parent renders conditionally pass `IsOpen="true"`.

---

## Modal z-index Conventions (MUST follow)

The mobile header (`.mobile-header`) and bottom nav (`.bottom-nav`) use `position: fixed` with `z-index: 1000`. All modal overlays and dialogs MUST use higher z-index values so they render above the header and bottom nav on mobile.

| Element | z-index |
|---|---|
| Mobile header / bottom nav | `1000` |
| Modal overlay (`__overlay`) | `1100` |
| Modal dialog | `1101` |

```css
/* ✅ GOOD: modal overlay and dialog above mobile chrome. */
.my-modal__overlay {
    position: fixed;
    inset: 0;
    z-index: 1100;
}

.my-modal {
    position: fixed;
    z-index: 1101;
}
```

```css
/* ❌ BAD: same z-index as header/nav — modal renders behind them on mobile. */
.my-modal__overlay {
    z-index: 1000;
}

.my-modal {
    z-index: 1001;
}
```

### Swipe navigation and modals

Pages that register `happie.registerSwipe` set `will-change: transform` on the swipe element during touch interactions. This creates a new containing block that traps `position: fixed` children (modals) inside the element instead of positioning them relative to the viewport.

The swipe handler in `index.html` guards against this by ignoring touches that originate inside a modal:

```javascript
if (e.target.closest('[role="dialog"], [role="alertdialog"], .modal-shell__overlay')) return;
```

When adding a new modal that can appear on a swipe-enabled page, ensure:
1. The modal is built on `ModalShell`, whose dialog has `role="dialog"` or `role="alertdialog"` and whose overlay uses `.modal-shell__overlay`. Both are already covered by the `closest()` checks in `index.html` and `wwwroot/js/swipeCarousel.js`.
2. Only a modal that does not use `ModalShell` needs its overlay class added to the selectors in those two files. Prefer using `ModalShell` instead.

### Scroll Lock (MUST follow)

All modals MUST apply `overflow: hidden` to `document.body` while open to prevent background page scrolling behind the overlay. This applies universally to ALL modals (Multi_Select_Modal, NudgeModal, HousemateColorPicker, and any future modals).

- Apply `overflow: hidden` to `document.body` when the modal opens.
- Restore the previous scroll behavior on close (confirm, dismiss, or backdrop tap).
- Never leave `overflow: hidden` on the body after a modal is closed.

```csharp
// ✅ GOOD: Blazor JSInterop approach for scroll lock.

// On modal open:
await JS.InvokeVoidAsync("eval", "document.body.style.overflow = 'hidden'");

// On modal close (confirm, dismiss, or backdrop tap):
await JS.InvokeVoidAsync("eval", "document.body.style.overflow = ''");
```

### Scrollable Modal Content (MUST follow)

When modal content exceeds the available vertical space, the modal body MUST be independently scrollable. The modal header and footer MUST remain fixed (not scroll with the content). Page scrolling MUST be contained within the modal — the page itself does not scroll.

- Use `overflow-y: auto` on the modal body to enable scrolling only when needed.
- Use `flex: 1` and `min-height: 0` so the body shrinks within the flex layout and activates overflow.
- The modal container should use `display: flex; flex-direction: column` with a constrained height (e.g., `max-height: 80vh`).

```css
/* ✅ GOOD: independently scrollable modal body with fixed header/footer. */
.my-modal {
    display: flex;
    flex-direction: column;
    max-height: 80vh;
}

.my-modal__header {
    flex-shrink: 0;
}

.my-modal__body {
    overflow-y: auto;
    flex: 1;
    min-height: 0;
}

.my-modal__footer {
    flex-shrink: 0;
}
```

```css
/* ❌ BAD: entire modal scrolls, footer disappears off-screen. */
.my-modal {
    overflow-y: auto;
}
```



## Layout switch safety (MUST follow)

`MainLayout` renders `Sidebar`, `MobileHeader` and `MobileBottomNav` at the same time and hides some of them with a media query (breakpoint 641px). Resizing the window across the breakpoint swaps the visible layout.

- **A component hidden by a media query still runs.** Its code executes and its state is kept, but the user cannot see it. A dialog rendered inside it is hidden together with its container (`display: none`, even when the overlay is `position: fixed`). State that only that component holds (an open flag, the current view, loaded data, an error banner) is lost to the user on a layout switch.
- **Never render a dialog inside a layout-specific component** (`Sidebar`, `MobileHeader`, `MobileBottomNav`, or any component they contain). This includes `ModalShell` and every component built on it.
- **A dialog that several layouts can open keeps its open flag and its current view in a service or in a host rendered once.** The host sits in `MainLayout` outside every container that a media query hides. The layout components only call the service. Example: `SettingsButton` and `Sidebar` call `SettingsDialogService`, and `SettingsHost` renders the only layout-owned `SettingsModal`.
- A dialog hosted by a page is fine, because a page is rendered once inside `<main>`. Do not render separate mobile and desktop copies of a page.
- **A new dialog needs a layout switch test.** Open the dialog, switch the layout across the 641px breakpoint (bUnit for the state wiring, Playwright for the viewport resize), and assert the dialog is still open on the same view.

---

## Screenshot manifests (MUST follow)

Every change that adds or changes UI (new page, new modal, new component, new visual state, changed look) MUST add or update entries in both screenshot manifests (`full`, and `design` when the state looks different) in the same change. Before taking screenshots for review, always ask the user which mode to use (`full`, `design` or `focused`); for your own verification you may use `focused` without asking. The index page hides unchanged states with a toggle, so no separate mode is needed. See `screenshot-comparison.md` for the details.
