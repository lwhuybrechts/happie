# Happie — Project Context

## What is Happie

Happie is a Progressive Web App (PWA) for households to coordinate dinner attendance. Housemates indicate per day whether they are eating in, fill in the planned dish, add comments, and send push notification reminders (Nudges) to each other.

## Tech Stack

- **Frontend**: Blazor WebAssembly PWA (.NET 10), hosted on Azure Static Web Apps
- **Backend**: Azure Functions (isolated worker, .NET 10)
- **Database**: Azure Table Storage
- **Secrets**: Azure Key Vault — accessed via `DefaultAzureCredential` (Managed Identity in Azure, `az login` for local dev)
- **Push notifications**: VAPID Web Push protocol
- **Testing**: xUnit (unit tests), FsCheck (property-based tests)
- **Languages**: C# throughout; all source code, identifiers, and comments are in English

## Secrets Management

All secrets are stored in Azure Key Vault. The Functions app loads them at startup via `Azure.Extensions.AspNetCore.Configuration.Secrets` using `DefaultAzureCredential`. Never commit secret values to source control.

| Secret name | Description |
|---|---|
| `JwtSigningKey` | HMAC key used to sign and verify session JWTs |
| `TableStorageConnectionString` | Connection string for Azure Table Storage |
| `VapidPublicKey` | VAPID public key for Web Push |
| `VapidPrivateKey` | VAPID private key for Web Push |
| `Sentry--Dsn` | Sentry DSN for server-side error monitoring, read as `Sentry:Dsn`. Optional: Sentry stays off without it |

For local development, set `KeyVaultUri` in `local.settings.json` and authenticate via `az login`.

## Project Structure

- All API calls from the client go through the Static Web Apps built-in proxy at `/api/*`
- Azure Functions read/write Azure Table Storage
- Push notifications are dispatched from Azure Functions
- The Service Worker handles offline caching and queues mutations when offline

## Pages and Routes

<!-- MAINTENANCE: when adding a new page, add a row to this table and add its states to both screenshot manifests (see screenshot-comparison.md). -->

| Page | Route | Description |
|---|---|---|
| LoginPage | `/` | Password entry and housemate selection |
| DayPlanPage | `/day/{date}` | Full day plan: attendance, dishes, comments, nudge, history |
| CalendarPage | `/calendar` | Calendar overview with color indicators |
| HousematesPage | `/housemates` | Housemate management (add, rename, remove, color) |
| SavedDishesPage | `/saved-dishes` | Manage reusable saved dishes (add, rename, delete) |
| PushHelpPage | `/push-help` | Help page explaining how to enable push notifications |
| PublicDishesPage | `/public-dishes` | All public dishes the household does not have yet, with search and paging through an opaque page token. Not open to guests (no `[AllowGuests]`) |

Pages are closed to guest sessions by default. A page that guests may open declares `@attribute [AllowGuests]` (see `AllowGuestsAttribute`); `GuestAwareRouteView` redirects guests away from every other page. Currently opted in: `LoginPage`, `DayPlanPage`, `CalendarPage`, `HousematesPage` (read-only, own color only for guests), `PushHelpPage`. A new page gets the attribute only when the guest-attendance design grants guests access, and the backend functions it calls must declare the `AllowGuests` policy too.

The browser tab title MUST always be **Happie** on every page. Use `<PageTitle>Happie</PageTitle>` — do not append page-specific text or localized strings.

## Key Components

<!-- MAINTENANCE: when adding a new reusable component, add a row to this table. A new modal or visual state also needs entries in both screenshot manifests (see screenshot-comparison.md). -->

| Component | Description |
|---|---|
| `AttendanceToggle` | Three-state toggle (eating in / not eating in / unknown) per housemate |
| `DishPanel` | Displays the day's dinner time, free-text dish description, and linked saved dishes with add/remove controls |
| `SavedDishModal` | Multi-select modal for linking saved dishes to a day plan |
| `CommentEditor` | Inline editable field for a housemate's comment slot, max 200 chars |
| `NudgeModal` | Modal for selecting recipients and optional message (max 20 chars) |
| `CalendarGrid` | Month grid with color dot indicators per day |
| `HistorySection` | Audit log of changes for a given day, shown in reverse-chronological order |
| `HousemateColorPicker` | Predefined palette of up to 30 colors |
| `ColorPickerModal` | Modal wrapper for housemate color selection |
| `DateNavigationPanel` | Swipeable date navigation with today/yesterday shortcuts |
| `OfflineBanner` | Shown when the app detects no network connectivity |
| `SyncToast` | Toast notification showing offline sync status and failures |
| `LoadingIndicator` | Spinner shown during background API operations |
| `LocaleSwitcher` | Language toggle between Dutch and English |
| `ThemeSwitcher` | Theme toggle between System, Light, and Dark; applies the choice without a reload through `ThemeService` |
| `SettingsButton` | Gear icon button with `aria-haspopup="dialog"` that is a plain button: it opens the dialog through `SettingsDialogService.Open()` and renders no dialog; replaces the locale switcher in the header and sidebar |
| `SettingsHost` | Rendered once in `MainLayout`, outside the layout containers (sidebar, mobile header, bottom nav), so a layout switch at the 641px breakpoint never hides or recreates the dialog. Subscribes to `SettingsDialogService.OnChanged` and renders the only layout-owned `SettingsModal` with `IsOpen`, `ShowReleaseNotesOnOpen` and `OnClose` bound to the service |
| `SettingsDialogService` | Scoped service (`Happie.Web/Services/`) holding `IsOpen` and `ShowReleaseNotesOnOpen`, with `Open()`, `OpenReleaseNotes()`, `Close()` and an `OnChanged` event raised only when a value changed. Not a component. `SettingsButton` and `Sidebar` call it, `SettingsHost` listens to it |
| `SettingsModal` | Settings dialog (rendered once by `SettingsHost`) on `ModalShell` with Language (`LocaleSwitcher`), Appearance (`ThemeSwitcher`) and "More settings" (the Push notifications entry) sections, and a footer with the app version as a `VersionLink` (left, visible on every layout) and a logout button (right). There is no About section. The modal can switch to a release notes view (`ReleaseNotesView`) with a back arrow in the header and no logout button. `ShowReleaseNotesOnOpen` opens it directly on that view. `WhatsNewSinceVersion` (set by `SessionStartHost`, takes precedence over `ShowReleaseNotesOnOpen`) opens it on the What's new view: title "What's new", no back arrow, `ReleaseNotesView` with `NewSinceVersion`, and a footer with a layout-specific hint where to find the release notes (CSS media query at 641px) and a close button instead of the logout button. The main view also has a "Push notifications" button that opens a push menu view (`SettingsModalView.PushSettings`): back arrow to the main view, title "Push notifications", no footer (so no logout button), and two `settings-modal__entry` buttons with a short description each: "This device" (`PushDevice`, body `PushDeviceView`) and "Notification types" (`PushTypes`, body `PushTypesView`). Both sub views have a back arrow to the menu, no footer, `OnErrorChanged` bound to the `ModalShell` error banner, and for the device view `OnNavigated` closing the modal when the help link is followed |
| `PushDeviceView` | Push status of this device inside `SettingsModal`. Shows the status from `PushNotificationService.GetStatusAsync` (`Unsupported`, `Denied`, `NotEnabled`, `Enabled`), an "Enable push notifications" button or a "Turn off on this device" action (both disabled while offline, with an offline notice), and a link to `/push-help` for `Unsupported` and `Denied`. Parameters: `OnErrorChanged` (`EventCallback<string?>`, when bound the host shows the error, otherwise the view shows it inline) and `OnNavigated` (`EventCallback`, raised when the help link is followed). Open to guest sessions |
| `PushTypesView` | Notification types inside `SettingsModal`: one `NotificationTypeRow` per type loaded through `NotificationPreferencesService`. Toggles stay enabled whatever the device status (the preferences belong to the person) and are disabled only while offline or saving; when push is not enabled on this device a warning (banner colors) contains a "This device" link button that opens the This device view through the `OnOpenDevice` parameter. Last known values stay visible offline (an offline notice replaces the list when nothing was loaded). A failed save reverts the toggle and reports the error. Parameters: `OnErrorChanged`, `OnOpenDevice`. Open to guest sessions |
| `NotificationTypeRow` | One row of `PushTypesView`: type name, description, `role="switch"` toggle, and for automatic types that are turned on a date scope segmented control (radio group: today and tomorrow, or today and future days) centered under the description without a visible label (accessible name through `aria-label`; options "Today and tomorrow" and "Today and future days"). The control is hidden while the type is off |
| `VersionLink` | `v{version}` button styled as a text link (`aria-label` "Open release notes"). Parameter `OnClick`. Used by the `SettingsModal` footer and `Sidebar` |
| `ReleaseNotesView` | List of released versions with date and notes in the active language, loaded through `ReleaseNotesService` from `release-notes.json`. Shown inside `SettingsModal` (release notes view and What's new view), with loading, error and empty states. A note with details renders as a Details_Toggle button (`aria-expanded`, chevron) that expands the plain-text details below it; all toggles start collapsed. The optional parameter `NewSinceVersion` (`string?`) switches to New_Entries mode: only entries newer than that version show, with their details expanded, and a "Show previous versions" button reveals the older entries collapsed |
| `SessionStartHost` | Rendered once in `MainLayout`. On the first render of an app lifecycle with a signed-in housemate it calls `VersionTracker.ReportVersionAsync()` (the version report no longer runs from `LoginPage`), and for non-guest sessions it runs `WhatsNewService.CheckAsync()` and opens `SettingsModal` with `WhatsNewSinceVersion` when the check returns a previous version |
| `HousemateAvatar` | Colored circle with housemate initial |
| `GuestSelectionModal` | Day plan modal listing the household's guests that do not attend yet, plus a form to create a new guest (name, optional password of at least 12 characters) and add them to the day |
| `ModalShell` | Shared dialog frame used by every modal: overlay, dialog semantics, header with close button, scrollable body, error banner, footer slot, scroll lock, and the shared `modal-btn` button classes. Build every new dialog on it (see `ui-conventions.md`) |
| `ConfirmModal` | Reusable confirmation dialog (title, message, cancel and danger confirm buttons) built on `ModalShell`. The parent renders it only while the confirmation is open |
| `PublicDishesPanel` | Panel on the SavedDishesPage, below the suggestions panel. Shows at most 5 public dish families the household does not have yet, with a "Show all" link to `/public-dishes` when more exist. Hidden when empty or offline, shows `LoadingDots` after a delay, and hosts a `PublicDishCopyFlow` |
| `PublicDishEntry` | One public dish family as a button: representative description and "Used by N households". Shared by `PublicDishesPanel` and `PublicDishesPage` |
| `PublicDishCopyFlow` | Copy flow for a public dish family, rendered once by its host and started with `StartAsync(familyId)`. Opens `DishPreviewModal` for one version or `DishVariantPicker` for several, asks for a new description on a `DISH_ALREADY_EXISTS` conflict, and reports the copied dish through `OnCopied` |
| `DishVariantPicker` | Modal on `ModalShell` with one card per variant group ("Used by N households", "Most used", "Version A/B", last-changed date, word-level differences against the preselected card). Runs in copy or compare mode |
| `DishPreviewModal` | Read-only modal on `ModalShell` showing the content of one variant group (summary, duration, servings, ingredients, instructions), household count and date, with "Copy this version" and cancel. Shows the "you already have a version" hint |
| `DishCompareModal` | Wide modal on `ModalShell` that shows the own version beside a variant group (side by side without color bars on wide screens, one list with ours/theirs color bars and a legend on narrow screens) with word-level highlighting, a "take over" button per difference, "Replace our version" behind a `ConfirmModal`, and "Save as new dish", which asks for a description and copies their version as a new dish |
| `DishCompareFlow` | Compare flow for an own saved dish, hosted by `DishDetailsPage` (the Compare item, with an arrow-left-right icon, sits in the `⋯` `OverflowMenu` of the title panel next to Rename and Duplicate), rendered once by its host and started with `StartAsync(savedDishId)`. Opens `DishCompareModal` for one differing group or `DishVariantPicker` in compare mode for several, and reports the remaining differences through `OnChanged` |
| `OverflowMenu` | `⋯` dropdown menu. Defaults to Move up, Move down, optional Change password and Delete (housemates, ingredient rows); `ShowDelete="false"` hides Delete, `Items` (a `RenderFragment<Func<Task>>` whose argument closes the menu) adds custom `overflow-menu__item` buttons, `AriaLabel` overrides the trigger label. Used by `DishDetailsPage` for Rename, Duplicate and Compare |
| `Sidebar` (layout note) | The bottom row shows `HousemateAvatar`, then the `VersionLink`, then the `SettingsButton`. The version link calls `SettingsDialogService.OpenReleaseNotes()`, which opens `SettingsModal` on the release notes view. `MobileHeader` has no version link |
| `GuestAwareRouteView` | Replaces `RouteView` in `App.razor`; redirects guest sessions to today's day plan unless the page declares `[AllowGuests]` |

## API Conventions

All endpoints require:
- `Authorization: Bearer <jwt>`
- `X-Housemate-Id: <guid>`

Error responses follow this shape:
```json
{ "error": "Human-readable message", "code": "MACHINE_READABLE_CODE" }
```

The response body is typed as `ApiErrorResponse(string Error, string Code)` with `[JsonPropertyName]` attributes for lowercase wire format. Error codes are defined as constants in `ApiErrorCodes`:

| Code | Status | Meaning |
|---|---|---|
| `UNAUTHORIZED` | 401 | Missing or invalid credentials |
| `FORBIDDEN` | 403 | Authenticated but not permitted |
| `NOT_FOUND` | 404 | Resource does not exist |
| `VALIDATION_ERROR` | 422 | Request payload failed validation |
| `COLOR_CONFLICT` | 409 | Requested housemate color already in use |
| `BAD_REQUEST` | 400 | Malformed or missing request body |

Unhandled enum values in switch expressions throw `InvalidOperationException` rather than returning a 500 response.

`GET /api/push/preferences` returns `NotificationPreferencesResponse` (one `NotificationTypePreferenceDto` per `NotificationType`, defaults filled in) and `PUT /api/push/preferences` takes `UpdateNotificationPreferencesRequest`, merges the listed types and returns the full response. Both act on the signed-in person (no route id) and declare `AllowGuests`. `POST /api/days/{date}/nudge` returns `NudgeResponse` with `failures` and `skipped` (`NudgeSkippedDto`, reason `PUSH_NOT_ENABLED` or `TYPE_DISABLED`). The client side is `NotificationPreferencesService`; the server side `NotificationPreferencesHandler`, `PushDispatcher`, `NotificationTypeResolver` and `DateScopeEvaluator`. No new page: the push settings are a view inside `SettingsModal`.

`PUT /api/housemates/version` returns status 200 with `ReportVersionResponse` (`previousVersion`, the version stored before this report overwrites it, or null) for a Production_Version, and 204 without a body for `1.0.0`.

## Authentication Flow

1. User enters the household password → `POST /api/auth/login`
2. Server returns a signed JWT scoped to the matched `HouseholdId`
3. JWT stored in `localStorage`, sent as `Bearer` token on all requests
4. `ActiveHousemateId` stored separately in `localStorage`, sent as `X-Housemate-Id`
5. On return visits the stored JWT is validated; if still valid the user skips the password screen
6. The API validates the token with ASP.NET Core JwtBearer and checks access with authorization policies per function (see `api-conventions.md`)

## Running Locally

When asked to start the app or run locally, ALWAYS read `.kiro/steering/local-dev.md` first and follow the instructions there. That file contains the full startup procedure, ports, seeding, and troubleshooting details.

## Mandatory steering lookup (MUST follow)

Steering files marked "Loaded when" below are only loaded automatically when a matching file is already open or in context. Creating a new file does not load them. **Before creating or editing any file in a row's scope, read that row's steering file first** (with `read_file`), even when it looks already loaded. In particular:

- Before writing or changing any test (`Happie.*Tests*/`): read `testing-conventions.md` (Arrange/Act/Assert comments, helpers at the bottom, naming).
- Before writing or changing handlers, functions, or domain code: read `api-conventions.md` and `domain-rules.md`.
- Before running tests for a change that touches repositories, handlers, or `Program.cs`: read `testing-conventions.md` for the Azurite and integration test rules.
- Before the first code change of any frontend work that alters how the UI looks or could alter it (new or changed page, modal, component, visual state, including a read-only or hidden-controls state, and refactors that should change nothing visible): read `screenshot-comparison.md` and ask the user, with `user_input`, for the screenshot mode (`full`, `design`, `focused`, `skip`) and whether `before` screenshots are needed. Never skip the question because the look is not supposed to change or because no `.razor` or `Happie.E2ETests` file is open yet. When writing a spec, ask during the spec and add dedicated before and after screenshot tasks to `tasks.md`; tasks and sub-agents themselves make no review screenshots unless a task explicitly asks for it (see "Screenshots in specs and tasks"). At the end hand over the full path of `index.html`.

After finishing, check the new or changed files against the steering file again, not only against the surrounding code. Existing code in the repository can deviate from the conventions and is not a reference.

## Steering File Index

<!-- MAINTENANCE: when adding a new steering file, add a row to this table. -->

Additional conventions are loaded automatically when working on relevant files. When you need guidance on a topic without a matching file in context, read the relevant steering file:

| File | Topic | Loaded when |
|---|---|---|
| `api-conventions.md` | Functions, request validation, options pattern | Editing `Happie.Api/` or `Happie.Shared/` |
| `entity-conventions.md` | Entities, repositories, mappers, enum storage | Editing `Infrastructure/` or `Happie.Shared/Domain/` |
| `testing-conventions.md` | xUnit, FsCheck, Playwright end-to-end tests, test naming, assertions | Editing `*Tests*/` |
| `bunit-testing.md` | bUnit component test patterns | Editing `Happie.Web.Tests/` |
| `ui-conventions.md` | Blazor patterns, modals, CSS | Editing `.razor` / `Happie.Web/` |
| `i18n-conventions.md` | Localization, resx files, SharedStringResolver | Editing `.resx` / `.razor` / API / Shared |
| `offline-cache-conventions.md` | IndexedDB cache, CachedApiClient, sync | Editing `Caching/` / `cacheDb` |
| `domain-rules.md` | Business rules, validation, entity lifecycles | Editing Handlers / Functions / Domain / Components |
| `local-dev.md` | Full local dev setup, seeding, prerequisites | Starting the app or running locally |
| `infrastructure.md` | Azure resources, Bicep, deployment | Manual (`#infrastructure`) |
| `lan-testing.md` | iPhone LAN testing setup | Manual (`#lan-testing`) |
| `screenshot-comparison.md` | Before/after screenshot sets and side-by-side index for UI changes; at the start of the work, before the first code change, always ask the user for the mode (`full`, `design`, `focused` or `skip`; the changed-only view is a toggle on the index page; the agent may use `focused` unasked to verify its own work) and whether `before` screenshots are needed (if so, capture them before changing code); at the end always hand over the full path of the `index.html`; keep both manifests current | Editing `Happie.E2ETests/Screenshots/` or `tools/screenshots/`; read it before any change that alters how the UI looks |
| `release-notes.md` | Writing rules and proposal flow for `release-notes.json`; read before every merge into `main` and every commit directly to `main` | Editing `release-notes.json` or `ReleaseNotes/`; read it before any merge into or commit to `main` |
| `loading-strategy.md` | Loading indicators and loading state conventions | Editing `.razor` / `Happie.Web/` |
