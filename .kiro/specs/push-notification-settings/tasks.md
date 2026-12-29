# Implementation Plan: Push Notification Settings

## Overview

The work goes from shared types, through the preferences and multi-device subscription backend, to the notification logic, the client services, and the UI. Before writing or changing tests, handlers, functions, or domain code, read the matching steering files (`testing-conventions.md`, `api-conventions.md`, `domain-rules.md`, `entity-conventions.md`). Follow the coding conventions: one type per file, CRLF line endings for new `.cs` files, comments on their own line ending with a period. Property tests use FsCheck with at least 100 iterations and the tag `// Feature: push-notification-settings, Property {N}: {text}`.

## Notes

- Tasks marked with `*` are optional property tests. The unit and bUnit tests are not optional.
- The UI tasks wait for the screenshot mode choice described in task 8.2.

## Tasks

- [x] 1. Add shared types and contracts
  - [x] 1.1 Add the `NotificationType` and `DateScope` enums to `Happie.Shared/Domain`
    - `NotificationType`: `NudgeStandard = 0`, `NudgeCustom = 1`, `Attendance = 2`, `Dish = 3`, `DinnerTime = 4`, `Comment = 5`, `Chef = 6`, `Guests = 7`
    - `DateScope`: `TodayAndTomorrow = 0`, `TodayAndFuture = 1`
    - _Requirements: 3.1, 4.1_
  - [x] 1.2 Add the contract types to `Happie.Shared/Contracts`
    - `NotificationTypePreferenceDto`, `NotificationPreferencesResponse`, `UpdateNotificationPreferencesRequest` (with `[ValidEnum]` on the type), `NudgeSkippedDto`, and the `NudgeSkipReasons` constants
    - Extend `NudgeResponse` with `Skipped` (default empty) and `NudgeResult` in `Happie.Api/Results` with a skipped list
    - _Requirements: 3.4, 8.8, 8.9_

- [x] 2. Build the notification preferences backend
  - [x] 2.1 Add the preferences domain logic
    - `NotificationPreferences` record (`IsEnabled`, `GetDateScope`, `CreateDefault`), `DateScopeEvaluator.IsInScope`, and `NotificationTypeResolver` with the mapping table from the design, throwing `InvalidOperationException` for an unmapped key
    - _Requirements: 3.2, 3.7, 4.2, 4.6, 7.1, 7.2_
  - [x] 2.2 Write property tests for date scope and defaults
    - **Property 1: Date scope evaluation**
    - **Property 2: Preference defaults**
    - **Validates: Requirements 3.2, 3.7, 4.2, 4.6, 7.4**
  - [x] 2.3 Add the preferences storage layer
    - `NotificationPreferencesEntity`, `INotificationPreferencesMapper` and implementation (ignore unknown type numbers), `INotificationPreferencesRepository` and implementation for table `NotificationPreferences`, and the registrations in `Program.cs`
    - _Requirements: 3.6_
  - [x] 2.4 Write the property test for the storage round trip
    - **Property 3: Preferences storage round trip**
    - **Validates: Requirements 3.6**
  - [x] 2.5 Add the preferences handler and function
    - `INotificationPreferencesHandler` and implementation with `GetAsync` and merge-based `UpdateAsync` (return null on duplicate types, a scope on a nudge type, or a missing scope on an automatic type)
    - `NotificationPreferencesFunction` with `GET` and `PUT` on `push/preferences`, policy `AllowGuests`, identity from `FunctionContext.Items`, invalid update mapped to `VALIDATION_ERROR`
    - Register the handler in `Program.cs`
    - _Requirements: 3.3, 3.4, 3.10, 3.11, 4.3, 10.2, 10.4_
  - [x] 2.6 Write the property test for the update merge
    - **Property 4: Preferences update merge**
    - **Validates: Requirements 3.4, 4.3**
  - [x] 2.7 Write unit tests for the resolver, handler, and function
    - Resolver: every history key sent by `DayHandler` maps to the expected types, unknown key throws
    - Handler: validation failures and merge results
    - Function: `AllowGuests` attribute, identity taken from the context, 422 on invalid update
    - _Requirements: 3.10, 3.11, 7.1, 7.2, 10.2_

- [x] 3. Support multiple devices per person
  - [x] 3.1 Rework the subscription storage layer
    - `PushSubscriptionEntity` keyed by the SHA-256 hex hash of the endpoint with a `PersonId` property, mapper fallback to the row key for legacy rows, and the new `IPushSubscriptionRepository` (`GetAllAsync`, `GetByPersonAsync`, `UpsertAsync`, `DeleteByEndpointAsync`, `DeleteAllByPersonAsync`)
    - `UpsertAsync` overwrites another person's row on the same endpoint and removes legacy rows with the same endpoint; `DeleteByEndpointAsync` deletes only the owner's row
    - _Requirements: 5.1, 5.2, 5.3, 5.4, 6.1, 6.2_
  - [x] 3.2 Update `GuestHandler` and `HousemateHandler`
    - Use `DeleteAllByPersonAsync` and also delete the person's notification preferences on hard and soft delete
    - Update the existing handler tests
    - _Requirements: 5.5, 10.5, 10.6_
  - [x] 3.3 Write the subscription registry property test and the Azurite integration test
    - **Property 5: Subscription registry equals the reference model**
    - Integration test with legacy and new rows against Azurite, following the Azurite rules in `testing-conventions.md`
    - **Validates: Requirements 5.1, 5.2, 5.3, 5.4, 6.1, 6.2**
  - [x] 3.4 Add `IPushDispatcher` and `PushDispatcher` in `Happie.Api/Services`
    - Send to every subscription of one person, continue after a failure, delete subscriptions when the push service answers 404 or 410, and report whether at least one device succeeded
    - Register in `Program.cs`
    - _Requirements: 5.8, 5.9, 5.10, 8.6, 8.7_
  - [x] 3.5 Write the property test for delivery fan-out
    - **Property 6: Delivery fan-out and resilience**
    - **Validates: Requirements 5.8, 5.9, 8.6, 8.7**

- [x] 4. Checkpoint: backend foundations
  - Build the solution and run all tests. Ask the user if questions arise.

- [x] 5. Apply preferences to push delivery
  - [x] 5.1 Update `PushHandler.SubscribeAsync` and `UnsubscribeAsync`
    - Subscribe becomes a plain upsert, unsubscribe uses `DeleteByEndpointAsync`
    - Update `IPushHandler` documentation comments
    - _Requirements: 5.2, 5.3, 5.4, 5.6_
  - [x] 5.2 Update `PushHandler.NudgeAsync`
    - Classify `NudgeStandard` or `NudgeCustom`, skip recipients without a subscription (`PUSH_NOT_ENABLED`, which wins over `TYPE_DISABLED`) and with the type disabled (`TYPE_DISABLED`), dispatch through `IPushDispatcher` with the body built in each device's locale, and fill `Skipped` and `Failures` in the result
    - Update `PushFunction` to return `Skipped` in `NudgeResponse`
    - _Requirements: 8.1, 8.2, 8.3, 8.4, 8.5, 8.6, 8.7, 8.8_
  - [x] 5.3 Update `SendAutoNotificationsAsync` and `DayHandler`
    - Resolve types from the translation key, select recipients (not the actor, at least one subscription, at least one resolved type enabled with the date in that type's scope), and dispatch to every device
    - Replace the `IsTodayOrTomorrow` gates in `DayHandler` by a "today or later" check and keep the dinner time window rule unchanged
    - _Requirements: 3.6, 4.6, 7.3, 7.4, 7.5, 7.6, 7.7, 7.8_
  - [x] 5.4 Write the property test for automatic notification recipients
    - **Property 7: Automatic notification recipients**
    - **Validates: Requirements 3.6, 7.3, 7.4, 7.5, 7.6**
  - [x] 5.5 Write the property test for the nudge outcome
    - **Property 8: Nudge outcome partition**
    - **Validates: Requirements 8.1, 8.2, 8.3, 8.4, 8.5**
  - [x] 5.6 Update and add unit tests for `PushHandler` and `DayHandler`
    - Gone subscription is deleted, delivery failure does not interrupt a save, future dates reach `PushHandler`, the existing dinner time window tests still pass
    - _Requirements: 5.10, 7.7, 7.8_

- [x] 6. Checkpoint: server complete
  - Build the solution and run all tests. Ask the user if questions arise.

- [x] 7. Add the client services
  - [x] 7.1 Extend the push service and JavaScript interop
    - Add `happie.getPushEndpoint()` to `index.html`, the `PushStatus` enum, `GetStatusAsync`, `EnableAsync`, and `DisableAsync` on `PushNotificationService`
    - Add the per-person opt-out flag (`pushOptOut:{personId}`) and respect it in `CheckPermissionStateAsync` and `ReRegisterSubscriptionAsync`
    - _Requirements: 2.1, 2.3, 2.7, 2.8, 2.10, 5.6, 6.3_
  - [x] 7.2 Add `NotificationPreferencesService`
    - Scoped service using `HttpClient` for `GET` and `PUT push/preferences`, keeping the last loaded preferences in memory, and register it in `Program.cs`
    - _Requirements: 3.3, 3.4, 3.5, 4.3_
  - [x] 7.3 Write unit tests for the client services
    - Status table, enable and decline paths, disable, opt-out flag, and the preferences load and save paths with a mocked JS runtime and HTTP handler
    - _Requirements: 2.1, 2.3, 2.7, 2.8, 2.10, 3.3, 3.4, 3.5_

- [x] 8. Build the UI
  - [x] 8.1 Add the localized strings
    - Dutch in `AppStrings.resx` and English in `AppStrings.en.resx`: settings entry, view title, status texts, type names and descriptions, scope labels, offline notice, errors, and the nudge result texts
    - _Requirements: 9.7_
  - [x] 8.2 Add `NotificationTypeRow` and `PushSettingsView`
    - Before the first UI change, read `screenshot-comparison.md` and ask the user for the screenshot mode and whether `before` screenshots are needed
    - Follow `ui-conventions.md`, `i18n-conventions.md`, and `loading-strategy.md`
    - Status block per state, enable and turn-off actions, switch toggles, scope select for automatic types, disabled states (push not enabled, offline, type off), offline notice when nothing is loaded, revert and error on a failed save, link to `/push-help` for `Unsupported` and `Denied`
    - _Requirements: 2.2, 2.4, 2.5, 2.6, 2.9, 2.11, 3.1, 3.5, 3.8, 3.9, 4.1, 4.4, 4.5, 9.8, 10.1_
  - [x] 8.3 Integrate the view into `SettingsModal`
    - Add the `PushSettings` member to `SettingsModalView`, a "Push notifications" entry in the main view, and the back button, title, and footer handling (no logout button)
    - _Requirements: 1.1, 1.2, 1.3, 1.4_
  - [x] 8.4 Add the result view to `NudgeModal`
    - Read the `NudgeResponse`, stay open when `Skipped` is not empty, show skipped names with the reason message, received names, the suggestion to ask the recipient to turn nudges on, and a close button; close as before otherwise
    - _Requirements: 9.1, 9.2, 9.3, 9.4, 9.5, 9.6_
  - [x] 8.5 Write bUnit tests for the UI
    - Follow `bunit-testing.md`
    - `SettingsModal` entry and navigation, `PushSettingsView` states, toggles, and guest session, `NudgeModal` result view, and a test that every new resource key exists in both resx files
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 2.2, 2.5, 2.6, 3.8, 3.9, 4.5, 9.1, 9.2, 9.3, 9.4, 9.5, 9.6, 9.7, 10.1_
  - [x] 8.6 Update both screenshot manifests
    - Add the push settings view states (not enabled, enabled, denied, unsupported, offline) and the nudge result view, then generate the comparison set in the chosen mode and hand over the full path of `index.html`
    - _Requirements: 2.2, 2.5, 2.6, 9.1_

- [x] 9. Update documentation and release notes
  - [x] 9.1 Update steering and design documents
    - `domain-rules.md` (subscription management, automatic notification rule, nudge feedback), `entity-conventions.md` (key patterns, repository and mapper tables), `project-context.md` (components and endpoints), and the guest-accessible endpoints list in the guest-attendance design
    - _Requirements: 5.1, 7.3, 8.3_
  - [x] 9.2 Add the release notes entry
    - Read `release-notes.md` first and follow its proposal flow
    - _Requirements: 3.1_

- [x] 10. Final checkpoint
  - Build the solution, run all tests, and check `git diff --check main`. Ask the user if questions arise.

- [x] 11. Follow-up changes after review
  - Screenshot decision of the user for this follow-up (do not ask again): mode `focused`, `before` and `after` sets, feature name `push-notification-settings-followup`, states: `settings-modal-default`, `push-settings`, `push-settings-*`, `nudge-modal-result`, and the new states of tasks 11.3 and 11.4
  - [x] 11.1 Capture the `before` set
    - Before any code change of this task group, capture the `before` set (label `before`, mode `focused`) of the current app state, which is the baseline for this follow-up (the working copy is the baseline, so no worktree is needed unless the tree has changed)
    - Read `screenshot-comparison.md` first
  - [x] 11.2 Move the version link to the footer and add a subtitle to the push entry
    - In `SettingsModal`, show the `VersionLink` (`v{version}`, mobile layout only, as before) left-aligned in the footer instead of in the About section body; keep the logout button on the right and the existing release notes behavior; if the About section becomes empty, remove it
    - Give the "Push notifications" entry a section subtitle styled like LANGUAGE and APPEARANCE, named "More settings" (Dutch "Meer instellingen"); add resx keys in both files
    - Update existing bUnit tests and the `VersionLink` and `SettingsModal` rows in `project-context.md`
  - [x] 11.3 Split the push view into two views
    - In `SettingsModal`, clicking "Push notifications" opens a menu view with two entries: one for this device (status, enable, turn off, help link) and one for notification types (toggles and scope selects); each opens its own view with back button to the menu, and the main back button on the menu returns to the main view
    - Split `PushSettingsView` into two components (device view and types view) sharing the loading, offline, and error handling through the existing services; keep `OnErrorChanged` and `OnNavigated` behavior; the types view still shows its controls disabled when push is not enabled on this device, with a short hint pointing to the device view
    - Add resx keys (Dutch and English) for the menu entries, titles, and hint; add `SettingsModalView` members
    - Update bUnit tests, both screenshot manifests and drivers (menu, device view states, types view states), and the component tables in `project-context.md`
    - _Requirements: 1.1, 1.2, 1.3, 1.4, 2.2, 2.5, 2.6, 3.8, 3.9, 4.5_
  - [x] 11.4 Seed more data and capture the partial nudge result
    - Extend the screenshot seed in `Happie.E2ETests` so the day used by `nudge-modal-result-partial` has a second attendee who can receive the nudge (and push-subscribed per the driver stubbing), remove `"optional": true` from that state in both manifests where it appears, and make the driver reach it deterministically
    - Capture it in the `focused` run and look at the picture
    - Check that determinism holds (`Test-ScreenshotDeterminism.ps1`) after the seed change
  - [x] 11.5 Use ExpectedObjects again in the new tests
    - Find the cause of the `ExpectedObjects` mismatches on `NotificationPreferencesResponse`, `NudgeResult`, and similar objects (suspect: nullable `DateScope`, read-only collections, or record equality) and replace the `Assert.Equal` workarounds in the tests of this spec with `ToExpectedObject().ShouldEqual(...)` or `ShouldMatch(...)` where steering prefers it
    - If it keeps failing, keep the workaround, and report the exact cause and the failing types in the final report
    - Read `testing-conventions.md` first
  - [x] 11.6 Reduce the tests of this spec to one assert each
    - Split tests with two or more asserts in `PushNotificationServiceTests`, `NotificationPreferencesServiceTests`, and the other tests added for this spec (property tests keep their combined invariant) into one-assert tests, or use a single `ExpectedObjects` comparison; keep helpers at the bottom
    - Read `testing-conventions.md` first
  - [x] 11.7 Personalize the suggestion in the nudge result view
    - When the "Nudge not sent" view (`NudgeModal`) is about exactly one skipped recipient, replace the generic suggestion with a text that names them, for example "Ask Bob to turn on nudges under Settings > Push notifications" (Dutch equivalent); keep the generic suggestion for several skipped recipients
    - Add resx keys in both files (placeholder for the name), update the bUnit tests with a one-recipient and a several-recipients case, and the `nudge-modal-result-*` screenshot states stay the same ids
    - Read `i18n-conventions.md` and `ui-conventions.md` first
  - [x] 11.8 Final checkpoint for the follow-up
    - Build the solution, run all tests (including Azurite integration tests and manifest tests), check `git diff --check main` and CRLF of new files, capture the `after` set in mode `focused`, generate the index with labels `before,after`, review the pictures, report unrelated differences, and hand over the full path of `index.html`; re-seed the local DB afterwards

- [x] 12. Remove the redundant types heading
  - [x] 12.1 Remove the "which notifications do you want to receive" subtitle from the types view
    - In `PushTypesView`, remove the heading (resx key `PushSettings_TypesHeading`) that is redundant now that the types have their own view; remove the key from both resx files if nothing else uses it, and from the key test
    - Update bUnit tests, and refresh the `after` set of the states `push-settings-types-*` in `push-notification-settings-followup` (mode `focused`) and regenerate the index with labels `before,after`
    - Read `ui-conventions.md`, `i18n-conventions.md`, and `screenshot-comparison.md` first

- [x] 13. Second round of review changes
  - Screenshot decision of the user for this round (do not ask again): mode `focused`, `before` and `after` sets, feature name `push-notification-settings-followup2`, states: `push-settings-types`, `push-settings-menu`
  - [x] 13.1 Capture the `before` set
    - Before any code change of this task group, capture the `before` set (label `before`, mode `focused`, prefixes `push-settings-types,push-settings-menu`, both viewports) of the current app
    - Read `screenshot-comparison.md` first
  - [x] 13.2 Rework the types view
    - Notification types are per person, so do not disable the toggles and scope controls when push is not enabled on this device (still disabled while offline and while a save runs); keep the hint pointing to "This device" but style it as a warning, like the existing warning or notice components in the app (look at how the push banner, `OfflineBanner`, and the other notices are styled and reuse that style or component)
    - Add a "Turn all on" / "Turn all off" button below the warning that switches every type on or off in one save (label depends on the current state: all on shows "Turn all off", otherwise "Turn all on"); keep the revert-on-failure behavior, and disable it while offline or saving
    - Hide the "for which days" control of a type while that type is off
    - Choose the best control for the two date scope options: evaluate a dropdown versus an inline segmented control or radio pair, with "For which days" as plain left-aligned text and the two options on the right; use the better looking and more accessible option (keep the dropdown only if it is clearly better) and report the choice and why; follow `ui-conventions.md`, keep the mobile layout working
    - Update `requirements.md` and `design.md` for the changed behavior (toggles no longer depend on device status, warning, turn-all button, hidden scope), new resx keys in both languages, bUnit tests (one assert each, `ExpectedObjects` where the steering prefers it), both screenshot manifests and drivers for new or changed states, and the component rows in `project-context.md` and `domain-rules.md`
    - _Requirements: 3.8, 3.9, 4.1, 4.4, 4.5_
  - [x] 13.3 Adjust the type texts and order
    - Check whether the Attendance type also covers attendance changes of a guest (check the history keys and handler paths in `DayHandler` and `NotificationTypeResolver`); if it does, change the description in both languages so it says so (for example "Someone changes the attendance of a housemate or guest."), otherwise report what guest attendance changes map to and propose a fix
    - Show the Chef type directly below the Attendance type in the types view (change the display order only; do not change the enum values, the stored data, or the API contract unless the response order is what the view uses, then change that order everywhere consistently, including tests and the resolver documentation)
    - Update tests and docs that mention the order or the text
  - [x] 13.4 Final checkpoint for round two
    - Build the solution, run all tests (including Azurite integration tests and manifest tests), check `git diff --check main` and CRLF of new files, capture the `after` set in mode `focused` (label `after`, same prefixes), generate the index with labels `before,after`, review the pictures (all types states in phone and desktop, including one with a type off and the warning), report unrelated differences, and hand over the full path of `index.html`; re-seed the local DB afterwards

- [x] 14. Third round of review changes
  - Screenshot decision of the user for this round (do not ask again): mode `focused`, `before` and `after` sets, feature name `push-notification-settings-followup3`, states: `push-settings-types`
  - [x] 14.1 Capture the `before` set
    - Before any code change of this task group, capture the `before` set (label `before`, mode `focused`, prefix `push-settings-types`, both viewports); read `screenshot-comparison.md` first
  - [x] 14.2 Remove the turn-all button and adjust the warning
    - Remove the "Turn all on / off" button, its logic, resx keys, tests, manifest descriptions, and the mentions in `requirements.md` (3.12), `design.md`, `domain-rules.md`, and `project-context.md`
    - Remove ", so you will not receive notifications here" from the warning text in both languages, and make "This device" in the warning a link (button styled as a text link) that opens the "This device" view of the settings modal (the types view needs a callback parameter, for example `OnOpenDevice`, that `SettingsModal` handles by switching to `SettingsModalView.PushDevice`); keep it accessible and add bUnit tests
    - _Requirements: 3.8, 3.12_
  - [x] 14.3 Rework the scope pills
    - Try the pills without the "For which days" label (keep an accessible name through `aria-label` or a visually hidden label on the radio group) and with the pills centered, and compare with the current layout in screenshots; choose and report whether the pills convey enough context on their own and whether centered looks better; if the pills alone are unclear, keep the label and say so
    - Change the label of the future scope option to "Today and future days" (Dutch "Vandaag en toekomstige dagen"), and check that both pills fit on a phone width, wrapping cleanly if not
    - Update bUnit tests, the manifest descriptions, `requirements.md` and `design.md` where they mention the label or the option text
    - _Requirements: 4.1, 4.4, 4.7_
  - [x] 14.4 Final checkpoint for round three
    - Build the solution, run all tests (including Azurite integration tests and manifest tests), check `git diff --check main` and CRLF of new files, capture the `after` set (label `after`, mode `focused`, prefix `push-settings-types`), generate the index with labels `before,after`, review the pictures, report unrelated differences, and hand over the full path of `index.html`; re-seed the local DB afterwards

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1"] },
    { "id": 1, "tasks": ["1.2", "2.1", "3.1", "7.1", "8.1"] },
    { "id": 2, "tasks": ["2.2", "2.3", "3.3", "3.4", "7.2", "8.4"] },
    { "id": 3, "tasks": ["2.4", "2.5", "3.2", "3.5", "7.3", "8.2"] },
    { "id": 4, "tasks": ["2.6", "2.7", "8.3"] },
    { "id": 5, "tasks": ["4", "8.5", "8.6"] },
    { "id": 6, "tasks": ["5.1"] },
    { "id": 7, "tasks": ["5.2"] },
    { "id": 8, "tasks": ["5.3"] },
    { "id": 9, "tasks": ["5.4", "5.5", "5.6"] },
    { "id": 10, "tasks": ["6"] },
    { "id": 11, "tasks": ["9.1", "9.2"] },
    { "id": 12, "tasks": ["10"] },
    { "id": 13, "tasks": ["11.1"] },
    { "id": 14, "tasks": ["11.2"] },
    { "id": 15, "tasks": ["11.3"] },
    { "id": 16, "tasks": ["11.4"] },
    { "id": 17, "tasks": ["11.5"] },
    { "id": 18, "tasks": ["11.6"] },
    { "id": 19, "tasks": ["11.7"] },
    { "id": 20, "tasks": ["11.8"] },
    { "id": 21, "tasks": ["12.1"] },
    { "id": 22, "tasks": ["13.1"] },
    { "id": 23, "tasks": ["13.2"] },
    { "id": 24, "tasks": ["13.3"] },
    { "id": 25, "tasks": ["13.4"] },
    { "id": 26, "tasks": ["14.1"] },
    { "id": 27, "tasks": ["14.2"] },
    { "id": 28, "tasks": ["14.3"] },
    { "id": 29, "tasks": ["14.4"] }
  ]
}
```
