---
inclusion: fileMatch
fileMatchPattern: "**/Handlers/**,**/Functions/**,**/Domain/**,**/*.razor,**/Contracts/**"
---

# Happie — Domain Rules & Constraints

## Multi-Household Data Scoping

- Every entity (Housemate, AttendanceRecord, DishRecord, Comment, DayHistory, PushSubscription) is scoped to a `HouseholdId` (Guid)
- All queries MUST filter by `HouseholdId`; never return data across household boundaries
- Household creation and password management are out of scope for the app UI — an administrator inserts records directly in the database
- The app MUST NOT expose any UI for creating, modifying, or deleting Households or Household_Passwords

## Authentication & Session

- Authentication is household-level: the user enters a shared household password, not a personal one
- A successful login returns a JWT scoped to the matched `HouseholdId`
- The `ActiveHousemateId` is stored separately from the JWT and sent as `X-Housemate-Id` on every request
- All write operations (attendance, dish, comment, nudge) are attributed to the `ActiveHousemateId`
- Every resulting `DayHistory` entry must record the acting housemate's ID

## Housemate Lifecycle

- Adding a housemate requires only a name (no password)
- Housemate names may be duplicated within a household; colors may not
- When removing a housemate:
  - No linked attendance records or comments → hard delete (removed from all listings)
  - At least one linked attendance record or comment → soft delete (`IsDeleted = true`)
- Soft-deleted housemates MUST NOT appear in the active housemate list or in new Day_Plans
- Wherever a soft-deleted housemate's historical data appears, their display name MUST be rendered as `"Name (deleted)"`

## Housemate Colors

- Colors are chosen from a predefined palette of exactly 30 hex values (defined in `HousemateColors.Palette`)
- All `Housemate_Color` values within a household MUST be unique among active housemates
- When adding a new housemate, auto-assign the first palette color not already in use
- Attempting to assign a color already in use MUST be rejected with HTTP 409 `COLOR_CONFLICT`
- Housemate color is used as the visual identity of a housemate throughout the entire app

## Attendance

- Three valid statuses: `Unknown`, `EatingIn`, `NotEatingIn`
- Any housemate may change the attendance status of any other housemate for any day
- Setting attendance is always an overwrite (last write wins)
- The day plan response MUST include an attendance entry for every active (non-deleted) housemate

## Dishes

- A day plan can have zero or more linked saved dishes (many-to-many via `DayPlanDishLinks`)
- Saved dishes are reusable descriptions managed at the household level (`SavedDishes` table)
- Each saved dish has a description (max 100 characters, trimmed) and can be soft-deleted
- Linking/unlinking dishes to a day is a full replacement (client sends the complete list of `savedDishIds`)
- `DayPlanDishLink` records store a `SortOrder` (0-based) representing the order dishes were selected
- The free-text dish description on `DishRecords` remains for backward compatibility and custom one-off text
- Max 100 characters for dish description, trimmed — enforced on both client and server
- Saving is attributed to the active housemate in `DishRecords.LastChangedByHousemateId`

## Saved Dishes

- Managed on the `SavedDishesPage` — add, rename, delete
- Saved dish names must be unique within a household (case-insensitive comparison)
- Deleting a saved dish that is linked to day plans → soft delete (`IsDeleted = true`)
- Soft-deleted saved dishes do NOT appear in the selection modal but remain visible on historical day plans

## Public Dishes

### Publishing and families

- A saved dish has `IsPublic` (default false). Only an active dish can be published; publishing a deleted dish is rejected with HTTP 422 `VALIDATION_ERROR`. Unpublishing a deleted dish is allowed
- A `Dish_Family` is a set of saved dishes that share a `DishFamilyId`. All members are equal variants, there is no special original. `CopiedFromDishId` is provenance only and MUST NOT drive visibility or comparison
- Publishing a dish without a family assigns it a new `DishFamilyId` and `DishFamilyJoinedAt`. A plain create never produces a family
- The first copy or duplicate of a dish without a family assigns one new `DishFamilyId` to both the source and the new dish. Later copies and duplicates reuse the family of the source
- The family link is never cleared: unpublishing, soft delete, and undelete keep it. A household MAY hold several dishes in the same family, so no code, index, or API may assume one dish per family per household
- `DishFamilyJoinedAt` gives the stable "Version A/B" order. It is set when a dish joins a family
- A **visible variant** has `IsPublic` true and `IsDeleted` false. Every other family member is a **hidden variant**. A hidden variant keeps its link and returns as a visible variant when it is published or undeleted again. Visibility applies equally to the public list, the variant picker, the preview, and the compare modal
- Changes never propagate between variants. Copy, duplicate, take over, and replace leave every other variant unchanged

### Copy, duplicate, and replace

- **Copy** creates a dish in the receiving household from a visible variant of another household. The new dish gets the description and recipe content (summary, duration, servings, ingredients, instructions) of the source, new IDs for ingredients and instructions, no ingredient checks, `IsPublic = true`, the family of the source, and `CopiedFromDishId` set. Existing day plan dish records that match the description are linked, as for a new saved dish
- **Duplicate** creates a dish in the same household from an active dish. Defaults: `IsPublic = false`, the family of the source (assigned to both when missing), `CopiedFromDishId` set, new IDs, no checks. The description is prompted and prefilled with the source description
- **Replace** sets the content of an own dish to the content of a variant group of another household as a normal edit. **Take over** applies one difference through the existing edit endpoints. Neither changes `IsPublic` or the compared variant
- A variant group is addressed by `familyId` and `contentHash`, never by the dish ID or household ID of another household
- A copy, duplicate, or replace that would give a dish the description of another dish of the household (active or deleted, case-insensitive after trimming) fails with HTTP 409 `DISH_ALREADY_EXISTS` and writes nothing. The client then asks for a different description. Duplicate also fails with 422 `VALIDATION_ERROR` when the trimmed description is empty or longer than 100 characters
- A source that is not a visible variant of another household, or a group whose content hash no longer matches, returns 404 `NOT_FOUND`
- Publish, duplicate, and compare live on the `DishDetailsPage`, not on the `SavedDishesPage` rows (which keep only Edit, Statistics, and Delete). Publishing is a "Share with other households" switch (`role="switch"`) without a help line. Toggling the switch saves directly in both directions, with no confirmation; a failure shows an error line. Rename, Duplicate, and Compare sit in a `⋯` `OverflowMenu` in the title panel (there is no separate action row); the menu items keep their icons, and Compare (arrow-left-right icon) appears only when the dish has differing variants. The `⋯` button looks the same in every case. A successful duplicate navigates to the details page of the new dish. Only one dialog is open at a time
- The compare menu item shows only when `HasDifferingVariants` is true: the dish has a family and a visible variant of another household has a different content hash. Variants of the same household are never compared with each other

### Index tables

- `PublicDishFamilies` and `PublicDishVariants` are **derived data**. The household tables stay the source of truth, and the `SavedDishes` table is never queried across households
- A variant row exists exactly for each dish that has a family, is public, and is not deleted. A family row exists exactly while its family has at least one variant row. The household count is derived from the distinct households in the variants partition, never from a counter
- Handlers write the source data first and then call `IPublicDishIndexUpdater.RefreshVariantAsync(householdId, savedDishId, cancellationToken)` after every change to `IsPublic`, `IsDeleted`, the description, or the recipe content (summary, ingredients, instructions). Ingredient checks do not refresh the index. The refresh is idempotent and a no-op for a dish without a family
- The content hash is a SHA-256 over the description and recipe content, ordered. It excludes IDs and ingredient checks. Grouping and the `HasDifferingVariants` check compare hashes and never load recipe content of other variants
- When a refresh fails, the exception propagates and the source data stays intact. A retry or any later change to the family repairs the index

### Privacy and access

- Responses to other households MUST NOT contain household names, `HouseholdId`, the `SavedDishId` of another household's variant, the `DishFamilyId` of a hidden variant, or ingredient checks. Only the content, the household count, and the last-changed date are exposed
- Public dish endpoints and the `PublicDishesPage` are closed to guest sessions: no `AllowGuests` policy and no `[AllowGuests]` attribute. A guest request returns 403 `FORBIDDEN`
- The public list contains only families in which the household has no active dish

### Offline

- Public dish data is never cached in IndexedDB. Only the saved dishes list (with `isPublic` and `hasDifferingVariants`) stays in the cache
- Offline, the `PublicDishesPanel` is hidden and the share switch, duplicate, compare, preview, copy, take over, and replace are disabled with the existing "requires internet" message

## Comments

- Exactly one comment slot per housemate per day (upsert semantics on PUT)
- Max 200 characters, trimmed — enforced on both client and server
- DELETE removes the slot entirely; there is no "empty comment" state

## Nudges (manual push reminders)

- The NudgeModal shows all housemates in the household (excluding the active housemate) as recipient chips
- Housemates whose `Attendance_Status` is `Unknown` are pre-selected by default; others are shown but not selected
- The sender can select/deselect any recipient before sending
- The notification payload MUST include the sender's name and the target date
- `predefinedMessageKey` and `message` are mutually exclusive; exactly one must be set
- Custom message max 20 characters, trimmed
- Predefined message keys are resolved server-side in the recipient's stored locale
- Push delivery failure for one recipient MUST NOT prevent delivery to others; failures are reported back to the sender
- A predefined message counts as the `NudgeStandard` type, a custom message as `NudgeCustom`. A recipient is skipped when they have no subscription (`PUSH_NOT_ENABLED`, which wins) or have the type disabled (`TYPE_DISABLED`)
- Skipped recipients are returned in `NudgeResponse.Skipped` (`NudgeSkippedDto` with the recipient id and a reason code from `NudgeSkipReasons`). The client picks the localized reason text from the code. When `Skipped` is not empty, `NudgeModal` stays open and shows a result view (skipped names with reason, received names, a hint to ask the recipient to turn nudges on under Settings, Push notifications); otherwise it closes
- A recipient counts as failed only when delivery to every device of that person fails

## Automatic Push Notifications (on Day_Plan changes)

- Triggered automatically when any Day_Plan field (attendance, dish, dinner time, comment, chef, guests) changes for today or a later date. `DayHandler` gates on "today or later"; `PushHandler` applies each recipient's date scope. Dinner time changes follow the same rule, with no time window and no client timezone offset. Removing the dish (`DELETE /dish`) and chef changes (housemate and guest) notify too
- "Today" for these checks and for the Today/Tomorrow prefix is the date in the household time zone (`HouseholdClock.GetToday()`, Europe/Amsterdam), not the UTC date. Every server-side "today" uses it, also the earliest guest date (`GuestSessionGuard.GetEarliestGuestDate`, today without a grace day) and the "up to today" cap in dish statistics
- Clearing only the dinner time never notifies. When the dish changes in the same save, the notification covers the dish only
- `NotificationTypeResolver` maps the history translation key to its `NotificationType` list. `HistoryDishAndDinnerTimeSet` maps to `Dish` and `DinnerTime`. An unmapped key throws `InvalidOperationException`, so a new key needs a mapping
- Recipients: every person with at least one subscription EXCEPT the one who made the change, who has at least one resolved type enabled with the date inside that type's `DateScope` (`DateScopeEvaluator.IsInScope`)
- `DateScope.TodayAndTomorrow` (default) covers today and tomorrow; `TodayAndFuture` covers today and every later date. Past dates are never in scope
- Each recipient gets one message per device, rendered in that device's stored locale
- Payload MUST include: actor name, affected date, description of what changed
- Push delivery failure MUST be logged server-side but MUST NOT interrupt or roll back the save operation

## Notification Preferences

- Preferences are per person (housemate or guest), not per device, and survive re-subscribing and new devices
- `NotificationType` values: `NudgeStandard`, `NudgeCustom`, `Attendance`, `Dish`, `DinnerTime`, `Comment`, `Chef`, `Guests`. Values are stored as integers; only append new members
- Only deviations from the default are stored: disabled types and types using `TodayAndFuture`. A person without a record, or a new type, is enabled with `TodayAndTomorrow`
- Nudge types carry no `DateScope`; automatic types always do
- `GET /api/push/preferences` returns one entry per type with defaults filled in. `PUT /api/push/preferences` merges the listed types and leaves the others unchanged. It returns 422 `VALIDATION_ERROR` for a duplicate type, a scope on a nudge type, or a missing scope on an automatic type
- Both endpoints use the signed-in person from `FunctionContext.Items`, never a route id, and declare `AllowGuests`
- Deleting a housemate or guest (hard and soft delete) also deletes their preferences row

## Push Subscription Management

- Subscriptions are registered via `POST /api/push/subscribe` after the user grants browser permission
- A person has one subscription per device (endpoint). Subscribing adds the device and keeps the person's other devices (upsert by endpoint)
- One endpoint belongs to one person. When another person registers the same endpoint, the row changes owner
- Rows written before the multi-device change (row key is a person id) are still read and are replaced when their device registers again
- "Turn off on this device" (`PushNotificationService.DisableAsync`) sets the local `pushOptOut:{personId}` flag in `localStorage` and unsubscribes only that device. While the flag is set for the active person, the app does not subscribe silently on start or on a person switch. `EnableAsync` clears the flag
- The push settings are split into a "This device" view (`PushDeviceView`) and a "Notification types" view (`PushTypesView`), both opened from a menu in `SettingsModal`. The types view shows a warning with a link to the device view when push is not enabled on this device. Both views read the device state through `PushNotificationService.GetStatusAsync` (`PushStatus`: `Unsupported`, `Denied`, `NotEnabled`, `Enabled`). Preferences belong to the person, so the toggles do not depend on the status; they are disabled only while offline or saving. The date scope control of a type is hidden while the type is off
- `PushDispatcher` sends to every device of a person, continues after a failure, and deletes a subscription when the push service answers 404 or 410
- The subscription record stores the housemate's locale for server-side message rendering
- When the browser issues a new subscription (key rotation), the client MUST re-register it
- When a session ends (logout, switching household, expired token), the client MUST unsubscribe the browser, clear the Service Worker's stored push credentials, and call `POST /api/push/unsubscribe` with the endpoint. The server deletes the record only when the endpoint matches, so another device of the same housemate keeps its subscription. `SessionService.ClearSessionTokensAsync` does this through `PushNotificationService.UnsubscribeAsync`
- Deleting a housemate or a guest (hard and soft delete) MUST also delete all of that person's push subscription records (`DeleteAllByPersonAsync`)

## Offline Behavior

- The Service Worker caches the most recently loaded Day_Plans for offline access
- While offline, the UI MUST show the `OfflineBanner` to indicate data may be stale
- Mutations made offline are queued locally and replayed against the backend when connectivity is restored
- Failed sync items are retried with exponential backoff; persistent failures are surfaced to the user

## Optimistic UI & Error Handling

- Attendance, dish, and comment saves use optimistic UI: apply the change immediately, roll back to the previous value if the API call fails
- All API failures surface a toast notification with the error message
- Validation is enforced on both client and server for all field length rules

## Validation Rules

| Field | Rule |
|---|---|
| Dish | Max 100 characters, trimmed |
| Comment | Max 200 characters, trimmed |
| Nudge custom message | Max 20 characters, trimmed |
| Housemate name | 1–50 characters, trimmed, not empty |
| Housemate color | Must be a value from `HousemateColors.Palette` |

## Calendar View

- The CalendarPage is read-only; attendance can only be changed from the DayPlanPage
- Each calendar cell shows the `Housemate_Color` dots of housemates with `EatingIn` status on that day
- A day with no `EatingIn` housemates shows no color indicators
- Tapping a day in the CalendarPage navigates to the DayPlanPage for that day

## What is Explicitly Out of Scope

- No UI for household creation, deletion, or password management
- No per-housemate passwords or individual account management
- No multi-region or high-availability infrastructure (Azure Table Storage free tier is sufficient)
