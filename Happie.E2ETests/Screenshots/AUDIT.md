# Screenshot manifest audit (dark-mode task 11.1)

Scope: every `@page` in `Happie.Web/Pages/`, every component in `Happie.Web/Components/` and `Happie.Web/Layout/`, compared with `screenshot-manifest.json` (60 states) and the drivers in this folder. Audit only; nothing was changed in the manifest or the drivers. Task 11.2 adds the states.

Reading guide: "Reach" says how a driver gets there. "Data" says what must exist first. Dates assume the browser clock stays fixed at 2026-03-11 12:00 UTC (`ScreenshotDates.Today`), so the stats pages ask the API for these windows: 30 days = from 2026-02-09, 3 months = from 2025-12-11, 1 year = from 2025-03-11, timeline = 2026-01-01 to 2026-03-11.

## Why they were missing

The first manifest was written from the pages and modals named in the original dark-mode task: login, day plan, calendar, housemates, saved dishes, push help, and the open dialogs. The statistics and recipe pages were added to the app by other specs (dish statistics, housemate statistics, dish recipes, guest attendance) after that list was fixed, and no step compared the manifest with the `@page` list afterwards. Nothing fails when a page has no entry: the manifest test only checks that manifest ids and driver ids match each other, not that the manifest covers the UI. States were also chosen per functional step on the day plan (11 attendance, comment and dish variants) while whole pages and every data-dependent look (charts, empty versus filled, guest session) were never listed. Two more causes: the fixture seeds only long lists (25 saved dishes, 25 guests) and attendance dots, with no chef days, dish links or recipe content, so a chart page would have rendered empty even if it had been listed; and the capture runs only as the housemate session, so guest views were unreachable.

## Pages with no entry at all

| Page | Route |
|---|---|
| `HousemateStatsPage` | `/housemates/{Id}/stats` |
| `DishStatsPage` | `/saved-dishes/{Id}/stats` |
| `DishDetailsPage` | `/saved-dishes/{Id}` |
| `NotFound` | `/not-found` (also any unknown URL) |

Components that never appear in any state: `DonutChart`, `TimelineChart`, `CookRatioRing`, `TimeRangeSelector`, `SummaryPanel`, `IngredientsPanel`, `InstructionsPanel`. `LoadingDots` appears only inside the day plan loading state.

## Findings that change the plan for 11.2

1. **The stats pages have no error screen.** Both stats pages and `DishDetailsPage` catch every load failure, or a null response, and call `NavigateTo("/housemates")` or `NavigateTo("/saved-dishes")` with replace. An "error state" capture of a stats page would therefore show the list page that is already in the manifest. A failing range change (clicking 3 months) is swallowed and keeps the old numbers, so it has no distinct look either. Recommendation: do not add error states for the stats pages. Record this in the manifest description of the loading and populated states instead, or ask the user whether an error screen should be built.
2. **`DishDetailsPage` panels have no load error either.** `SummaryPanel`, `IngredientsPanel` and `InstructionsPanel` swallow load errors and render their empty state. Only a failed save (PUT 500) shows a visible error, inside the panel in edit mode.
3. **The data reset does not cover the stats dates.** `ScreenshotDataReset.RowKeyRanges` clears `2026-03-01..2026-04-01` and `2026-05-01..2026-08-01` only. Stats seed data back to 2025-11 needs a range such as `2025-10-01..2026-03-01`, or the second run per device sees leftovers.
4. **Seeded March data already feeds the 30-day window.** The calendar driver puts Alice and Bob "eating in" on 2026-03-02, 03, 05, 06, 09 (before today). Those days count in `daysEatingIn` and in the cook ratio of the stats pages. Seed stats data in the same order every run, and seed chef days on top of those days (or on different days) deliberately.
5. **Dish statistics cap at the server clock.** `DishStatisticsHandler` ignores dish days after `DateTime.UtcNow`, which the fixed browser clock does not control. All seed dates must be in the past of the real machine date (today 2026-12-25, so 2025-11 to 2026-03-10 is safe).
6. **Seeding needs new API helpers.** `HappieApiClient` can set attendance, create a saved dish and create a guest. It cannot set chef status (`PUT days/{date}/chef/{housemateId}` with `{ "isChef": true }`), link dishes (`PUT days/{date}/dish` with `savedDishIds`, `description`, `timezoneOffsetMinutes`), list saved dishes (to learn their ids for the routes), fill recipes (`PUT saved-dishes/{id}/summary|ingredients|instructions`, ingredient check), set guest chef status (`PUT days/{date}/guests/{guestId}/chef`), or create a guest with a password and log in as that guest (`POST guests` with a password, then `POST auth/login`).
7. **Named dishes change existing states.** Seeded dishes named like real dishes join the saved dish list shown by `saved-dishes-default`, `saved-dish-modal-*` and `confirm-modal-saved-dish`. They sort alphabetically among the 25 "E2E dish NN" entries. Either accept the changed pictures (re-take the `before` set) or give the stats dishes a name that sorts after "E2E dish 25" and note it.
8. **Stats pages read the housemate and dish names from other calls.** `HousemateStatsPage` calls `GET housemates` (then `GET guests` if not found) before the statistics. `DishStatsPage` reads the saved dish list from the cache. A hold or a stub for the statistics request alone does not stop the name lookup, which is fine, but a stub of `housemates` returning 500 redirects to `/housemates`.

## API data the stats pages need

Endpoints (all GET, query `from` and `to` as `yyyy-MM-dd`): `housemates/{id}/statistics`, `housemates/{id}/timeline`, `saved-dishes/{id}/statistics`, `saved-dishes/{id}/timeline`. Source: `Happie.Api/Functions/StatisticsFunction.cs`, `HousemateStatisticsHandler`, `DishStatisticsHandler`, `StatisticsPersonFilter`.

| Part | Rendered when | Data that makes it show |
|---|---|---|
| `HousemateStatsPage` summary grid (times cooked, days eating in, longest streak, busiest week) | `timesCooked > 0` in the selected range | Chef days (`IsChef`) in the range. Streak needs consecutive calendar days, so seed one run of 3 days. Busiest week needs 2 or more chef days in one Monday to Sunday week. Days eating in counts `EatingIn` records in the range, whether chef or not |
| `HousemateStatsPage` empty text | `timesCooked == 0` | A range without chef days for this housemate, for example 30 days when the last chef day is older, or a housemate that never cooked |
| `CookRatioRing` | `cookRatioEatingInDays > 0` | At least one `EatingIn` record in range. The arc fill is chef-and-eating-in days divided by eating-in days, so seed some chef days that are also eating-in days, and some eating-in days without chef. Zero chef days with eating-in days gives an empty arc at 0% |
| `DonutChart` (cooking share) on the housemate page | sum of `chefDayCount` over all persons > 0 | Chef days for at least two persons in range, so the donut has several colored segments and the current housemate is highlighted. A guest appears only when that guest has any attendance record in range. Alice and Bob have fixed colors (`#EF5350`, `#1E88E5`); guests get their own color |
| Top dishes list | `timesCooked > 0` and any dish link on a chef day in range | `DayPlanDishLinks` (a day's `savedDishIds`) on chef days, not soft-deleted. Counts distinct days per dish, top 10 |
| `TimelineChart` on the housemate page | any row (dish with a chef day, or "Other") | Chef days between 2026-01-01 and 2026-03-11 (initial window). One row per dish cooked by this housemate, and an "Other" row for chef days without any linked saved dish. Rows sort by all-time frequency |
| Expand button of the timeline (`MaxVisibleRows=5`) | more than 5 rows | 6 or more distinct rows for the housemate in the window, for example 5 dishes plus "Other" |
| Timeline scroll-back (`CanLoadMore`) | first chef day is before the window start | A chef day before 2026-01-01 (for example 2025-11-12). Without it the chart cannot load more and the floor equals the window start |
| Timeline empty text | no rows | Housemate without chef days at all |
| `TimeRangeSelector` | always when stats loaded | Four pills: 30 days (default), 3 months, 1 year, all time. A selected range reloads statistics and shows the `LoadingIndicator` overlay while the request runs |
| `DishStatsPage` header recipe icon variant | `HasContent` of the saved dish | Dish with recipe content shows lines in the book icon; empty recipe shows the plain book |
| `DishStatsPage` timeline | `allTimeTimesCooked > 0` | The dish linked on days up to today, with at least one housemate chef on those days. Rows are all housemates (always listed), plus guests that were chef on a day the dish was cooked. Dots sit on days where that person was chef on a dish day |
| `DishStatsPage` summary, 30 days, 3 months, 1 year | `timesCooked > 0` in range | Dish days inside the range. Four cells: times cooked in range, all-time, last cooked, first cooked. Last cooked shows "today", "yesterday", "N days ago" (30 days or fewer back, relative to the fixed clock) or a date |
| `DishStatsPage` summary, all time | range = all time | Same data. Layout switches to one big count with the two dates |
| `DishStatsPage` donut ("cooked by") | chef days sum > 0 on the dish days in range | Chef days of 2 or more persons on days the dish was served |
| `DishStatsPage` empty | `timesCooked == 0` | Dish with no day in range. With `allTimeTimesCooked == 0` the timeline is hidden as well (dish never served); with older dish days only, the timeline shows and the summary is empty |

### Minimal seed that renders every chart

- Saved dishes: 7 named dishes (A to G), one of them with a long name (30+ characters) to show label truncation, one never served (empty dish stats).
- Alice: 10 or more chef days from 2025-11-12 to 2026-03-09, including a run of 3 consecutive days and 2 days in one week, spread over 6 different dishes plus 2 days without a dish ("Other"), so the housemate timeline has 7 rows and the expand button, and scroll-back has data before 2026-01-01.
- Alice eating in on about 20 days in the last 30 days, of which 5 are chef days (cook ratio about 25%), plus eating-in days earlier so the 3 months and 1 year ranges differ.
- Bob: 5 chef days spread over 3 of the same dishes. A guest with a password (also used for the guest session): 2 chef days on one dish and attendance in range, so the donut and the dish timeline show a guest segment and row.
- One dish served 8 times over 4 months by Alice, Bob and the guest, with its first day before 2026-01-01 and its last day within 30 days of 2026-03-11 (or 40 days back, for the "N days ago" and "range empty" variants).
- A housemate who never cooked (create Charlie through `POST housemates`) for the empty housemate stats state. Creating Charlie changes the housemate list of other states, so delete the housemate after, or reuse a state day and accept it.

## Missing states, grouped by page

### HousemateStatsPage (`/housemates/{Id}/stats`)

- **housemate-stats-populated**: reach `/housemates/{AliceId}/stats` or tap the chart icon on a housemate row; data: the minimal seed above. Shows summary grid, cook ratio ring, donut, top dishes and a timeline with 5 rows and the expand button.
- **housemate-stats-timeline-expanded**: click the expand button in the timeline; data: 6 or more rows.
- **housemate-stats-timeline-long-label**: long-press (500 ms touch) a truncated label on the phone to show the full-label overlay; data: a dish name that is cut off.
- **housemate-stats-info-open**: click the info buttons of the cook ratio ring and the donut to open their explanation text; data: both charts rendered.
- **housemate-stats-range-3-months / -1-year / -all-time**: click the pill in `TimeRangeSelector`; data: chef days spread over several months, so the numbers differ per range. Capture one per pill, or at least all time and one short range.
- **housemate-stats-range-loading**: hold the statistics GET after clicking a pill so the `LoadingIndicator` overlay and the dimmed container show; no extra data.
- **housemate-stats-range-empty**: choose 30 days for a housemate whose last chef day is older, so the empty text shows while the timeline still has rows.
- **housemate-stats-empty**: housemate without any chef day (Charlie); shows the empty timeline message, the empty text, no ring and no donut.
- **housemate-stats-loading**: hold `housemates/{id}/statistics` and `housemates/{id}/timeline` (patterns need `\?.*` for the query string) while opening the page; shows `LoadingDots` after the page's delay class. No data needed.
- **housemate-stats-guest-person**: open the stats of a guest that cooked (statistics button on a guest row in the Guests section of the housemates page, or the donut label link); the page falls back to the guest list for the name. Optional.
- Error: not available (redirect, see finding 1).

### DishStatsPage (`/saved-dishes/{Id}/stats`)

- **dish-stats-populated-30-days**: from the saved dish list, the chart icon next to a dish, or `/saved-dishes/{id}/stats`; data: the dish served 8 times with several cooks. Four cells, timeline with housemate rows, donut "cooked by".
- **dish-stats-range-all-time**: click all time; single-count layout with two dates.
- **dish-stats-range-3-months / -1-year**: optional; same layout as 30 days with other numbers.
- **dish-stats-range-loading**: hold the statistics GET after clicking a pill.
- **dish-stats-range-empty**: 30 days for a dish whose last day is older than 30 days; timeline shows, summary says no data.
- **dish-stats-empty**: dish that was never served; timeline hidden, empty text only.
- **dish-stats-recipe-icon-with-content**: dish with recipe content (header icon with lines); can be part of the populated state if that dish has a recipe.
- **dish-stats-loading**: hold `saved-dishes/{id}/statistics` and `saved-dishes/{id}/timeline`.
- **dish-stats-timeline-scroll-back**: scroll the timeline to the left edge so older months load; data: first dish day before 2026-01-01. Optional; the picture differs from the populated state only by month labels.
- Error: not available (redirect).

### DishDetailsPage (`/saved-dishes/{Id}`)

Reach: `/saved-dishes/{id}`, the book icon in a saved dish row, or the dish name link; ids come from `GET saved-dishes`.

- **dish-details-empty**: dish without recipe; each panel shows its empty text and the edit pencil. No data.
- **dish-details-populated**: summary text, duration, servings, 6 or more ingredients with units, 4 or more instructions; data: `PUT saved-dishes/{id}/summary`, `/ingredients`, `/instructions`. Includes the servings stepper row (needs servings in the summary).
- **dish-details-ingredients-checked**: tick two ingredients (and the "check all" toggle label switches when more than half is ticked); data: populated recipe.
- **dish-details-servings-scaled**: press plus on the servings stepper so amounts scale; data: servings in the summary and amounts that scale to decimals.
- **dish-details-name-edit**: pencil next to the title opens the rename input with the confirm and discard icons.
- **dish-details-name-conflict**: rename to an existing dish name; the red alert under the header shows (409). Data: a second saved dish to clash with.
- **dish-details-summary-edit**: pencil in the summary panel; textarea with counter, duration and servings inputs.
- **dish-details-summary-save-error**: stub `PUT saved-dishes/{id}/summary` with 500 and confirm.
- **dish-details-ingredients-edit**: pencil in the ingredients panel; edit rows with amount, unit select and name, and the move and delete buttons (desktop) or overflow menu (phone).
- **dish-details-ingredients-save-error**: stub `PUT .../ingredients` with 500.
- **dish-details-ingredients-check-error**: stub `PUT .../ingredients/{id}/check` with 500 and tick one; the error text shows in read mode.
- **dish-details-instructions-edit**: pencil in the instructions panel; numbered textareas with counters.
- **dish-details-instructions-save-error**: stub `PUT .../instructions` with 500.
- **dish-details-loading**: hold `GET saved-dishes/{id}/summary`, `/ingredients` and `/instructions`; each panel shows `LoadingDots`. The page itself loads from the cache, so it is the panels that show loading.
- **dish-details-overflow-menu**: open the row menu in edit mode on the phone (the existing overflow menu state is on the housemates page only). Optional.
- Error: load errors look like the empty state (finding 2).

### NotFound (`/not-found`)

- **not-found-default**: go to `/not-found` or any unknown path, for example `/does-not-exist`, while logged in. The page is an unstyled heading and paragraph inside `MainLayout` (it also hard codes English and has no `PageTitle`; both are outside this audit). No data.
- **not-found-logged-out**: optional; the same unknown path without a session still renders `MainLayout`. Skip unless the user wants it.

### LoginPage

- Missing: **login-network-error** (stub `POST auth/login` as aborted; shows the network message), **login-offline-error** (go offline, submit; shows the requires-internet message), **login-submitting** (hold `POST auth/login`; button disabled), **login-no-housemates** (stub `auth/login` with an empty housemate list), **login-locale-nl** (click NL). Data: none. The three existing states cover default, wrong password and the housemate list.

### DayPlanPage

- Missing: **day-plan-no-data-offline** (cold cache offline: go offline before the first visit and open a day, shows the "no data offline" text); **day-plan-saved-dish-linked** (day with a dish linked to saved dishes: link icon, dish names as links; data: `savedDishIds` on `PUT days/{date}/dish`, also reachable via `SavedDishModal` confirm); **day-plan-dish-saved-mode** (edit mode with the saved-mode toggle active and the disabled input); **day-plan-dish-ghost-text** (type the start of a saved dish name; the autocomplete ghost text shows); **day-plan-dish-time-validation-error** (invalid dinner time message); **day-plan-chef-multiple** (two chefs) and **day-plan-comments-multiple** (several comments, own comment editing inline); **day-plan-nudge-sent** (success feedback after a nudge, if the app shows one); **day-plan-guest-chef** (guest row with the chef toggle active); **day-plan-guest-removed-confirm** (already covered by `confirm-modal-guest` from the housemates page only); **day-plan-past-day / future-day** (navigation to other days, date label variants "Yesterday", "Today", "Tomorrow", a far date; the existing states always use the first state date in May 2026 or today).
- Layout and banners that appear on every logged-in page and are not captured: **push enable banner** (`PushNotificationService.ShouldShowEnablePrompt`, enable and dismiss buttons) and **push denied banner** (link to the push help page). Headless Chromium reports `Notification.permission` as `default` or `denied` depending on the context; to force each, stub `Notification.permission` and the push manager in an init script.
- Data: none beyond the existing day states, except the saved-dish ones (existing saved dishes work).

### CalendarPage

- Missing: **calendar-loading** (hold `GET days?...`), **calendar-offline** (offline banner above the grid), **calendar-guest** for today and later days (see "Not reachable"; the past part is covered by `guest-calendar-past-attended`), **calendar-dense** (a month where every day has 2 or more dots; today 10 days have 1 or 2 dots), **calendar-selected-today-overlap** (selected and today on the same cell; check whether this occurs in `calendar-today`).

### HousematesPage

- Missing: **housemates-loading** (hold `GET housemates`), **housemates-guests-loading** and **housemates-guests-load-error** (hold or fail `GET guests`; the existing load error fails `housemates` only), **housemates-add-form-too-long / invalid** (disabled accept button; minor), **housemates-saving** (list dimmed while saving; hold a rename PATCH), **housemates-reorder** (move up or down in the overflow menu; same look as the menu state, skip), **housemates-guest-guest-view** (below), **housemates-switched-active** (tap another housemate so the active highlight moves; the existing states use Alice as active only), **housemates-guest-password-too-short** is in the manifest as `guest-password-modal-default`; **guest-password-modal-error** (stub `PUT guests/{id}/password` with 500; the dialog has an error banner).
- Guest session view (`ActiveHousemateService.IsGuest`): own row with the color button only, the other housemates read-only, no add button, no guests section. Entry points and data are listed under "Guest session".

### SavedDishesPage

- Missing: **saved-dishes-loading** (hold `GET saved-dishes`), **saved-dishes-suggestions** (suggestion chips: data is up to 5 free-text dish descriptions on days without saved-dish links and not equal to a saved dish; the day plan states leave "Lasagna with a green salad" on May 2026 days, so the chips may show in the existing pictures by accident depending on state order, which is not deterministic by design; seed two or three descriptions through `PUT days/{date}/dish` on purpose and stub or order the states), **saved-dishes-suggestion-promoted** (highlighted new row after tapping a chip), **saved-dishes-error-toast** (stub `POST saved-dishes` with 500 and add a dish: red toast; also stub 409 for "already exists"), **saved-dishes-offline-disabled-add** (the existing offline state shows the banner; check that the disabled add button is visible in it), **saved-dishes-cold-cache** (offline without cache: error plus toast).

### PushHelpPage (variants)

- The page has one fixed layout. Missing: **push-help-nl** (locale NL, long Dutch strings) and **push-help-guest** (guest session; the page declares `AllowGuests`). Task text mentions "variants"; there is no other variant in the code.

### Settings modal (`SettingsModal`, `ThemeSwitcher`, `LocaleSwitcher`)

- Existing: `settings-modal-default` only, in the theme of the set. Missing: **settings-modal-theme-system**, **-theme-light**, **-theme-dark** (the active pill differs in each; the set theme decides which one the existing picture shows, so a `system` set shows System and a `dark` set shows Dark, but the three are never side by side in one set), **settings-modal-locale-nl** (Dutch active, version line), **settings-modal-guest** (guest session). Reach: settings button, then click a theme pill (then the page re-themes while the dialog is open). No data. For "Settings modal on System": run the whole set with `HAPPIE_SCREENSHOT_THEME=system`, or add a state that clicks the System pill.

### Offline banner, sync toast, loading indicator

- Existing: one state each. Missing: **offline-banner-calendar / saved-dishes / housemates** (banner and its spacer on other pages; only `saved-dishes-offline` covers one page, and that also shows the page's own banner), **sync-toast-info** (the `sync-toast--info` CSS variant exists in `SyncToast.razor`; I did not find which action raises it, so check `SyncToastState` before adding it), **sync-toast-multiple** (two toasts stacked), **loading-indicator-phone-vs-desktop** (the indicator is in the mobile header and in the sidebar, each picture shows one; fine, no new state).

### Guest session (no state in any group today)

All driver code uses the housemate session. A guest session is created with `POST guests` using a password of at least 12 characters, then `POST auth/login` with that password (role `guest`). Missing guest views:

- **guest-day-plan-not-attending**: day plan with the join button below the list, no add-guest icon, dish edit pencil hidden, no history section, chef toggle disabled for housemates.
- **guest-day-plan-attending**: after joining, own row editable, guest status buttons.
- **guest-calendar**: calendar with earlier days greyed.
- **guest-housemates**: read-only list described above.
- **guest-navigation**: bottom nav and sidebar without the saved dishes entry (visible in every guest picture; no own state needed).
- **guest-redirect**: opening `/saved-dishes` as a guest redirects to today's day plan (no new look; skip).
- **guest-color-picker**: `ColorPickerModal` opened by the guest on the housemates page.
- Data: the guest with a password, one day plan with a dish and a few housemate statuses so the views are not empty.

### Components with visual states not yet captured

| Component | Missing look | Reach and data |
|---|---|---|
| `TimelineChart` | empty message, expanded, long-label overlay, load-more, row without a link (the "Other" row is not clickable) | See HousemateStatsPage; one stats state per look |
| `DonutChart` | info text open, a single-segment donut (one cook), highlighted segment (housemate page) versus no highlight (dish page) | Info button; chef days for one person only |
| `CookRatioRing` | 0%, 100%, info text open | Eating-in days with zero chef days, and a housemate who cooked every eating-in day |
| `TimeRangeSelector` | each pill active | One click per pill |
| `SummaryPanel`, `IngredientsPanel`, `InstructionsPanel` | empty, loading, read, edit, saving (dimmed), error | See DishDetailsPage |
| `OverflowMenu` | open on an ingredient row (phone) | DishDetailsPage edit mode on the phone |
| `DateNavigationPanel` | date label variants and the calendar link with `CenterText` | Day plan on today, yesterday, tomorrow and a far date; calendar header with the month text |
| `CalendarGrid` | disabled (greyed, non-clickable) cells | Guest session |
| `HousemateAvatar` | hover state and large size | Not reachable in a still picture; skip |
| `AttendanceToggle` | error toast variant `toast--error` | No `.razor` file renders `<AttendanceToggle>`; the day plan uses `AttendanceSection`, so the component looks like dead code. Needs no state unless it is still used somewhere I did not search (tests excluded) |
| `GuestSelectionModal` | guest already attending hidden, password hint states (too short is captured, valid is not), submitting | A guest already added to the day |
| `NudgeModal` | quick-message tab with a selected message, character counter at the limit (20); not read in this audit, check the component | Same entry as the existing nudge states |
| `SavedDishModal` | footer with 3 or more selections; not read in this audit, check the component for other looks | Same entry; the existing states use the 25 seeded dishes |
| `ConfirmModal` | none new beyond the three existing | none |
| `ModalShell` | error banner with a long message; footer divider | Covered through the modals above |
| `LocaleSwitcher`, `ThemeSwitcher` | see Settings modal | see above |
| `LoadingDots` | covered by loading states once those exist | none |
| `Sidebar`, `MobileHeader`, `MobileBottomNav` | active tab per page (stats pages keep the parent tab active), guest variant without saved dishes | Appears with the new page states |
| `GuestAwareRouteView` | no own look | none |

### Locale and theme coverage

Every state is captured in English only. The Dutch strings are longer in places and have caused wrapping risks (for example `Stats_CookRatio_Detail`, `PushHelp_*`). The set has no `HAPPIE_SCREENSHOT_LOCALE` option, so `locale` is hard coded to `en` in `HappieAppFixture.NewPageAsync` and the login init script. Adding a locale switch would double the set, so propose it as a separate, optional mode for the design set rather than for the full set.

## State count estimate for 11.2

New states: about 14 (HousemateStatsPage), 8 (DishStatsPage), 16 (DishDetailsPage), 1 to 2 (NotFound), 5 (LoginPage), 10 (DayPlanPage and banners), 4 (CalendarPage), 6 (HousematesPage), 6 (SavedDishesPage), 2 (PushHelpPage), 5 (Settings), 4 (connectivity), 7 (guest session). Roughly 90 states on top of the existing 60, and each is captured on two devices. A full run grows from about 4 to 5 minutes to roughly 10 to 12 minutes. This is the argument for the `design` mode of task 11.3: keep one picture per distinct look and leave the rest in the `full` set.

## Suggested order for 11.2

1. Extend `HappieApiClient` with chef, dish link, saved dish list, recipe, guest password and guest chef helpers (finding 6) and extend `ScreenshotDataReset` (finding 3).
2. Seed the stats data once per device before the first stats state, in a `ScreenshotStatsSeed` type next to `ScreenshotDataReset`, with fixed ids where the API allows it so row order stays the same.
3. Add the page groups in the order of value: stats pages, dish details, NotFound, guest session, then the smaller missing states.
4. Capture a filtered run per group with `HAPPIE_SCREENSHOT_STATES` and look at the pictures before the full run.

## Result of task 11.2

Added 61 states to the `full` manifest (appended at the end, so the days of the existing states did not change) and 41 of them to the `design` manifest. Seed data: `ScreenshotStatsSeed` (7 named dishes plus one never served, a recipe on "Spaghetti bolognese", the guest "Stats guest" with a password, chef days from 2025-11-12 to 2026-03-08). `ScreenshotDataReset` now also clears 2025-10-01 to 2026-03-01 and 2026-05-01 to 2028-01-01. The saved dishes and the guest stay in the database and appear in the saved dish and guest lists of the older states too.

### Decisions applied

- No error states for the stats pages and the details page (they redirect or show the empty state).
- The audit state `housemate-stats-range-empty` uses Bob, whose last chef day is older than 30 days. His 0% ring is `cook-ratio-ring-zero`, and the 100% ring is the guest.
- Charts only render inside the pages, so the populated, empty and loading looks of `DonutChart`, `TimelineChart` and `CookRatioRing` are the page states; the component entries add the looks that differ (single segment, info open, 0%, 100%, expanded, long label).

### Not reachable

| State | Reason |
|---|---|
| `saved-dishes-loading` | `_showDishesLoading` is never set to true in `SavedDishesPage`, so the page shows an empty list while loading. The loading dots code is dead. |
| `housemates-guests-loading` | The guest list is already filled from the cache when the page opens, so holding `GET guests` shows no loading dots. |
| `calendar-guest` (today and later) | The visible days of a guest follow the real server clock (today and later, plus attended past days) and the browser clock is fixed in March 2026. Any month that shows the real today changes with the date of the run. The past part is captured as `guest-calendar-past-attended`: March 2026 shows only 1 March, which the statistics seed lets the guest attend. Days after the fixed browser date but before the real date show without dots, because the client treats them as later days while the API leaves them out. |
| `guest-day-plan` of today | Same reason: the guest did not attend 2026-03-11, so its day plan is forbidden for a guest. The guest day plan states use 2027-06-01 instead, and `guest-day-plan-past-attended` shows the read-only past day 2026-03-01, which the guest attended. |
| `login-no-housemates` | A login with an empty housemate list shows the wrong password message; the "no housemates" text needs a stored pending list that the app never writes empty. |
| `sync-toast-info` | Not attempted: no action raises the info variant (see the audit above). |
| Remaining items of the audit list not in the manifest | Housemate stats expand of the "Other" row link, dish stats scroll-back, add form validation variants, `housemates-saving`, `saved-dishes-error-toast` and other minor looks were left out of this task. They add no new page or component look. |

## Result of task 13.1 (data identity)

Cause of the large `before` versus `light` differences (for example `confirm-modal-housemate` 25 percent on the phone): data and timing, not the UI.

- Data: the old `before` set came from a worktree run against a database that still held guests from manual use (Harry and Sjaak) and other leftovers, because the reset only cleared day rows in fixed date ranges and never removed persons or saved dishes. The guest list was therefore longer and ordered differently, so the blurred background of the modal showed other rows.
- Timing: the push banner appears after the first render, the lists show the cache before the API answer, the day plan refreshes its history and dish meta in the background, and the info texts open with a transition. A click or scroll before these settle lands on a different spot, so the same code gave different pictures (for example `cook-ratio-ring-info-open` 22 px higher, `confirm-modal-housemate` scrolled to the guests).

Fixes: every run empties the household in every table and seeds the baseline again (`ScreenshotDataReset.ResetHouseholdAsync`), the notification permission is fixed to `denied`, drivers wait for the push banner and for a quiet API, the capture waits for a quiet API, keeps the relative times replaced with an observer, and moves the pointer away, and `StatsActions.ScrollToAsync` waits for running transitions. `tools/screenshots/Test-ScreenshotDeterminism.ps1` compares two sets of the same code.
