# Design Document

## Overview

This feature adds a push notification settings view to the settings modal and changes the server so that push works per device while preferences work per person.

Key decisions:

1. **Device registrations and preferences are separate data.** A Device_Subscription is one row per endpoint. Notification_Preferences are one row per person. Preferences survive re-subscribing, new phones, and reinstalls.
2. **Preferences store only deviations from the default.** The record holds the disabled types and the types that use the Today_And_Future scope. A new Notification_Type or a person without a record is therefore enabled with Today_And_Tomorrow without any migration (requirements 3.2, 3.7, 4.2).
3. **The server decides who receives a notification.** The server applies type, date scope, and device fan-out. This is the only place that can see other people's preferences, and it is where nudge feedback comes from.
4. **Subscription rows are keyed by the endpoint hash, with a lazy migration.** The row key changes from `{PersonId}` to the hash of the endpoint, so the table itself guarantees that one endpoint belongs to one person. Both formats are read. A legacy row is replaced when its device registers again, which the app already does on every start.
5. **"Turn off on this device" is remembered on the device.** A local opt-out flag keeps the app from silently re-subscribing on the next start. Without it, the existing start-up logic would subscribe again whenever the browser permission is granted.
6. **Nudge feedback comes from the nudge response.** `NudgeResponse` gets a `Skipped` list with a reason code per recipient. The client turns the codes into localized messages.

## Architecture

```mermaid
flowchart LR
    subgraph Client[Happie.Web]
        SM[SettingsModal] --> PSV[PushSettingsView]
        PSV --> PNS[PushNotificationService]
        PSV --> NPS[NotificationPreferencesService]
        NM[NudgeModal]
    end
    subgraph Api[Happie.Api]
        PF[PushFunction]
        NPF[NotificationPreferencesFunction]
        PH[PushHandler]
        NPH[NotificationPreferencesHandler]
        PD[PushDispatcher]
        DH[DayHandler]
    end
    subgraph Storage[Table Storage]
        PS[(PushSubscriptions)]
        NP[(NotificationPreferences)]
    end
    PNS -->|subscribe, unsubscribe| PF
    NPS -->|GET, PUT preferences| NPF
    NM -->|nudge| PF
    PF --> PH
    NPF --> NPH
    DH -->|SendAutoNotificationsAsync| PH
    PH --> PD
    PH --> PS
    PH --> NP
    PD --> PS
    NPH --> NP
```

### Nudge flow

```mermaid
sequenceDiagram
    participant S as Sender (NudgeModal)
    participant F as PushFunction
    participant H as PushHandler
    participant D as PushDispatcher
    S->>F: POST days/{date}/nudge
    F->>H: NudgeAsync
    H->>H: Classify Nudge_Standard or Nudge_Custom
    H->>H: Load all subscriptions and preferences of the household
    loop each recipient
        alt no subscription
            H->>H: Skipped PUSH_NOT_ENABLED
        else type disabled
            H->>H: Skipped TYPE_DISABLED
        else
            H->>D: send to every device of the recipient
            D-->>H: all devices failed, or at least one succeeded
        end
    end
    H-->>F: NudgeResult (Failures, Skipped)
    F-->>S: 200 NudgeResponse
    S->>S: Show result view when Skipped is not empty
```

### Automatic notification flow

`DayHandler` currently calls `SendAutoNotificationsAsync` only when the date is today or tomorrow. It now calls it for today and every later date, and `PushHandler` applies the Date_Scope per recipient. The existing 6-hour window for dinner time changes stays in `DayHandler` (requirement 7.8).

```mermaid
flowchart TD
    A[SendAutoNotificationsAsync] --> B[Resolve types from translation key]
    B --> C[For each person with a subscription, except the actor]
    C --> D{Any resolved type enabled and date in that type's scope?}
    D -- no --> E[Skip person]
    D -- yes --> F[Send to every device of the person]
```

## Components and Interfaces

### Shared (`Happie.Shared`)

| Type | Namespace | Purpose |
|---|---|---|
| `NotificationType` enum | `Happie.Shared.Domain` | `NudgeStandard = 0`, `NudgeCustom = 1`, `Attendance = 2`, `Dish = 3`, `DinnerTime = 4`, `Comment = 5`, `Chef = 6`, `Guests = 7`. Stored as integers, so new members are only appended. |
| `DateScope` enum | `Happie.Shared.Domain` | `TodayAndTomorrow = 0`, `TodayAndFuture = 1`. |
| `NotificationTypePreferenceDto` | `Happie.Shared.Contracts` | `NotificationType Type`, `bool Enabled`, `DateScope? DateScope`. `DateScope` is null for nudge types. |
| `NotificationPreferencesResponse` | `Happie.Shared.Contracts` | `IReadOnlyList<NotificationTypePreferenceDto> Types`, always one entry per type. |
| `UpdateNotificationPreferencesRequest` | `Happie.Shared.Contracts` | `IReadOnlyList<NotificationTypePreferenceDto> Types`, with `[ValidEnum]` on the type. |
| `NudgeSkippedDto` | `Happie.Shared.Contracts` | `Guid RecipientHousemateId`, `string Reason`. |
| `NudgeSkipReasons` | `Happie.Shared.Contracts` | Constants `PushNotEnabled = "PUSH_NOT_ENABLED"` and `TypeDisabled = "TYPE_DISABLED"` (requirement 8.9). |
| `NudgeResponse` | `Happie.Shared.Contracts` | Gets `IReadOnlyList<NudgeSkippedDto> Skipped` next to `Failures`. |

### API endpoints

| Method and route | Function | Policy | Behavior |
|---|---|---|---|
| `GET /api/push/preferences` | `NotificationPreferencesFunction` | `AllowGuests` | Returns the preferences of the signed-in person, with defaults filled in. |
| `PUT /api/push/preferences` | `NotificationPreferencesFunction` | `AllowGuests` | Applies the listed types and returns the full preferences. Types that are not listed stay unchanged. |
| `POST /api/push/subscribe` | `PushFunction` | `AllowGuests` | Unchanged route. Now adds a device instead of replacing the person's subscription. |
| `POST /api/push/unsubscribe` | `PushFunction` | `AllowGuests` | Unchanged route. Deletes only the row with the matching endpoint. |
| `POST /api/days/{date}/nudge` | `PushFunction` | `AllowGuests` | Response gains `skipped`. |

The preferences routes take no person id. The person is always the signed-in identity from `FunctionContext.Items`, so another person's preferences cannot be addressed (requirements 3.11, 10.4). The update is a merge, so an older cached client that does not know a new type does not break (requirement 3.4).

Validation in `NotificationPreferencesHandler.UpdateAsync`, which returns null (mapped to `VALIDATION_ERROR` 422) when:
- a type appears twice,
- a nudge type carries a `DateScope`,
- an automatic type has no `DateScope`.

### API internals

| Component | Location | Responsibility |
|---|---|---|
| `NotificationPreferences` record | `Happie.Api.Domain` | `HouseholdId`, `PersonId`, `DisabledTypes`, `FutureScopeTypes`. Methods `IsEnabled(type)` and `GetDateScope(type)`. A static `CreateDefault` returns the all-enabled value. |
| `NotificationPreferencesEntity` | `Infrastructure/Entities` | Partition `{HouseholdId}`, row `{PersonId}`. Properties `DisabledTypes` and `FutureScopeTypes`, both comma-separated integers. |
| `INotificationPreferencesMapper`, `NotificationPreferencesMapper` | `Infrastructure/Mappers` | Entity and domain conversion. |
| `INotificationPreferencesRepository`, `NotificationPreferencesRepository` | `Infrastructure/Repositories` | Table `NotificationPreferences`. `GetAllAsync(householdId)`, `GetAsync`, `UpsertAsync`, `DeleteAsync`. |
| `INotificationPreferencesHandler`, `NotificationPreferencesHandler` | `Handlers` | `GetAsync` and `UpdateAsync`. |
| `NotificationTypeResolver` | `Services` | Static map from a history translation key to the list of Notification_Types it covers. |
| `DateScopeEvaluator` | `Services` | Static `IsInScope(DateScope scope, DateOnly date, DateOnly today)`. |
| `IPushDispatcher`, `PushDispatcher` | `Services` | Sends a payload to every subscription of one person, continues after a failure, deletes subscriptions the push service reports as gone, and reports how many devices succeeded. |
| `IPushSubscriptionRepository` | `Infrastructure/Repositories` | See below. |

**`NotificationTypeResolver` mapping.**

| Translation keys | Types |
|---|---|
| `HistoryAttendanceSet`, `HistoryAttendanceSetSelf` | `Attendance` |
| `HistoryDishSet`, `HistoryDishDeleted`, `HistoryDishSetDinnerTimeCleared` | `Dish` |
| `HistoryDinnerTimeSet`, `HistoryDinnerTimeCleared` | `DinnerTime` |
| `HistoryDishAndDinnerTimeSet` | `Dish`, `DinnerTime` (the Combined_Dish_Notification) |
| `HistoryCommentSet`, `HistoryCommentSetSelf`, `HistoryCommentDeleted`, `HistoryCommentDeletedSelf` | `Comment` |
| `HistoryChefStatusChanged`, `HistoryChefStatusChangedSelf` | `Chef` |
| `HistoryGuestAdded`, `HistoryGuestAddedSelf`, `HistoryGuestRemoved`, `HistoryGuestRemovedSelf` | `Guests` |

Any other key throws `InvalidOperationException` (requirement 7.2). `HistoryDishSetDinnerTimeCleared` maps to `Dish` only, because a cleared dinner time never triggers a notification today.

**`IPushSubscriptionRepository`**

```csharp
Task<IReadOnlyList<PushSubscription>> GetAllAsync(Guid householdId, CancellationToken cancellationToken = default);
Task<IReadOnlyList<PushSubscription>> GetByPersonAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default);
Task UpsertAsync(PushSubscription subscription, CancellationToken cancellationToken = default);
Task DeleteByEndpointAsync(Guid householdId, Guid personId, string endpoint, CancellationToken cancellationToken = default);
Task DeleteAllByPersonAsync(Guid householdId, Guid personId, CancellationToken cancellationToken = default);
```

`GetAsync` and `DeleteAsync` (one subscription per person) are removed. `GuestHandler` and `HousemateHandler` switch to `DeleteAllByPersonAsync`.

Behavior of the repository:
- `UpsertAsync` writes the row keyed by the endpoint hash. A row of another person on the same endpoint is overwritten, which implements requirement 5.3. It then deletes legacy rows (row key is a person id) of any person with the same endpoint.
- `DeleteByEndpointAsync` reads the row for the endpoint hash and deletes it only when it belongs to the given person. It also deletes the person's legacy row when that row has the same endpoint. A person therefore cannot remove another person's device.
- `GetByPersonAsync` and `DeleteAllByPersonAsync` read the household partition and filter on the person id.

**`PushHandler` changes**

- `SubscribeAsync`: upserts the subscription. The repository replaces another person's row on the same endpoint (requirement 5.3) and keeps the person's rows on other endpoints (requirements 5.2, 5.4).
- `UnsubscribeAsync`: `DeleteByEndpointAsync` (requirement 5.6).
- `NudgeAsync` and `SendAutoNotificationsAsync`: group subscriptions by person, load the household's preferences once, and use the flows above. The message body is built per device in that device's stored locale.
- `PushNotificationService.SendAsync` is unchanged. `PushDispatcher` treats a `WebPushException` with status 404 or 410 as a gone subscription (requirement 5.10).

**`DayHandler` change**: the gates that call `IsTodayOrTomorrow(date)` before notifying use "today or later" instead. The check against the date scope moves to `PushHandler`.

### Client (`Happie.Web`)

| Component | Change |
|---|---|
| `SettingsModalView` | New member `PushSettings`. |
| `SettingsModal` | Adds a "Push notifications" button in the main view. The back button, title, and footer logic gets a `PushSettings` branch: back button shown, title "Push notifications", no footer (so no logout). |
| `PushSettingsView` (new) | Status block, enable and turn-off actions, and the list of types. Rendered in the modal body. |
| `NotificationTypeRow` (new) | One row: name, description, `role="switch"` toggle, and for an automatic type that is turned on a Date_Scope segmented control (a `role="radiogroup"` with two native radio inputs, centered under the description, no visible label, accessible name through `aria-label` "For which days: {type name}"; options "Today and tomorrow" and "Today and future days"). A segmented control shows both options at once, needs one tap, takes less height than a labelled select, and keeps arrow-key support through the native radios. The pill text wraps inside the pills on a narrow screen. |
| `PushTypesView` | Rows follow a fixed display order: Nudge_Standard, Nudge_Custom, Attendance, Chef, Dish, Dinner_Time, Comment, Guests (Chef directly below Attendance; the enum order is unchanged). Attendance covers attendance changes of housemates and guests (`UpsertGuestStatusAsync` writes `HistoryAttendanceSet`); Guests covers a guest being added to or removed from a day. The preferences belong to the person, so the controls stay enabled when push is not enabled on this device. A warning (banner colors with border) contains a "This device" link button (the `OnOpenDevice` callback, which `SettingsModal` handles by switching to the `PushDevice` view); the text is split over `PushTypes_DeviceHintBefore`, `PushTypes_DeviceHintLink` and `PushTypes_DeviceHintAfter`. Controls are disabled only offline and while a save runs. |
| `NotificationPreferencesService` (new, scoped) | Calls the preferences endpoints through `HttpClient`. Keeps the last loaded preferences in memory for the session. Offline-cache steering lists comparable calls as not cached, so these are not cached in IndexedDB. |
| `PushNotificationService` | New `GetStatusAsync()` returning `PushStatus`, `EnableAsync()`, and `DisableAsync()`. The opt-out flag is read in `CheckPermissionStateAsync` and `ReRegisterSubscriptionAsync`. |
| `PushStatus` enum (new) | `Unsupported`, `Denied`, `NotEnabled`, `Enabled`. |
| `index.html` | New `happie.getPushEndpoint()` that returns the endpoint of the browser's current subscription or null. |
| `NudgeModal` | Reads the `NudgeResponse`. When `Skipped` is not empty, it stays open and shows a result view. Otherwise it closes as before. |
| `MainLayout` | No functional change. The enable banner keeps working. |

**Status determination (`GetStatusAsync`)**

| `happie.getPushPermissionState` | Browser subscription | Opt-out flag | Result |
|---|---|---|---|
| `unsupported` | n/a | n/a | `Unsupported` |
| `denied` | n/a | n/a | `Denied` |
| `default` | n/a | n/a | `NotEnabled` |
| `granted` | present | not set | `Enabled` |
| `granted` | absent | any | `NotEnabled` |
| `granted` | present | set | `NotEnabled` |

**Enable and disable**

- `EnableAsync`: clears the opt-out flag, requests permission when the state is `default` (from the button click, which iOS requires), subscribes, and registers with the API through the existing `SubscribeAndRegisterAsync`. A declined prompt gives `Denied`. A failed registration is reported to the view, which shows an error and keeps `NotEnabled` (requirements 2.3, 2.7, 2.8).
- `DisableAsync`: sets the opt-out flag, then calls the existing `UnsubscribeAsync`. That call unsubscribes the browser, clears the service worker credentials, and deletes only the matching row on the server (requirement 2.10).
- Opt-out flag: `localStorage` key `pushOptOut:{personId}`. It is per person, so a different person who signs in on the same device still gets the default behavior. `CheckPermissionStateAsync` does not subscribe silently while the flag is set for the active person.
- Re-registration on app start (requirement 6.3) already happens in `CheckPermissionStateAsync`, once per app lifecycle, and needs no new code.
- When the active person changes (`ReRegisterSubscriptionAsync`) and the new person has the flag set, the app removes the browser subscription instead of registering it. Otherwise this device would keep delivering to the previous person.

**`PushSettingsView` states**

| Condition | Shown |
|---|---|
| `Unsupported` | Device view: explanation and link to `/push-help`. Types view: warning, toggles enabled. |
| `Denied` | Device view: explanation that the permission must be changed in the browser, and link to `/push-help`. Types view: warning, toggles enabled. |
| `NotEnabled` | Device view: "Enable push notifications" button. Types view: warning, toggles enabled. |
| `Enabled` | Device view: "Turn off on this device" action. Types view: no warning, toggles enabled. |
| Offline, preferences loaded earlier this session | Last known values, all controls disabled, offline notice. |
| Offline, preferences never loaded | Offline notice instead of the list. |
| Saving a toggle failed | Toggle reverted, error banner (`ModalShell` error slot). |

The last two rows refine requirement 3.9. With nothing loaded there are no true values to show, and showing defaults would mislead.

**`NudgeModal` result view.** After a response with skipped recipients, the body shows:
- a heading: "Nudge not sent" when every recipient was skipped, "Not everyone received your nudge" otherwise,
- one line per skipped recipient, with the name and the message for the reason,
- the names of recipients that received it, when there are any,
- the suggestion to ask the skipped people to turn on nudges under Settings, Push notifications,
- a close button (requirements 9.1 to 9.6).

Received recipients are the selected recipients minus skipped and failed ones. The existing behavior for failures only (modal closes) stays as it is.

### Localization

All new UI text goes in `AppStrings.resx` (Dutch) and `AppStrings.en.resx` (English): the settings entry, view title, status texts, type names and descriptions, scope labels, offline notice, errors, and the nudge result texts. Reason texts are chosen on the client from the reason code. None of these are history or nudge-message keys, so `SharedStrings` is untouched (requirement 9.7).

## Data Models

### `PushSubscriptions` table

| Field | Before | After |
|---|---|---|
| PartitionKey | `{HouseholdId}` | `{HouseholdId}` |
| RowKey | `{HousemateId}` | `{EndpointHash}`, the lowercase hex SHA-256 of the endpoint (64 characters) |
| Properties | Endpoint, P256dhKey, AuthKey, Locale | unchanged, plus `PersonId` (the owner) |

- A legacy row is recognized by its row key, which is a 36-character person id. The mapper takes the person id from the `PersonId` property and falls back to the row key for legacy rows.
- Because the row key is the endpoint hash, one endpoint can only have one row per household (requirements 5.1, 5.4).
- A legacy row with another endpoint belongs to another device and stays until that device registers (requirements 6.1, 6.2).
- Table Storage deletes of missing rows are already tolerated by `TableStorageClient`.
- When a device renews its subscription (new endpoint), the old row remains until the push service answers 404 or 410, and then `PushDispatcher` deletes it.
- The household partition is small, so reading it to find a person's devices costs about the same as the read `GetAllAsync` already does for each notification.

### `NotificationPreferences` table

| Field | Value |
|---|---|
| PartitionKey | `{HouseholdId}` |
| RowKey | `{PersonId}` |
| `DisabledTypes` | Comma-separated `NotificationType` integers, for example `"1,3"`. Empty string when nothing is disabled. |
| `FutureScopeTypes` | Comma-separated integers of automatic types that use `TodayAndFuture`. |

Deleting a housemate or guest also deletes this row (requirements 10.5, 10.6).

### Examples

```json
// GET /api/push/preferences (excerpt)
{ "types": [
  { "type": "NudgeStandard", "enabled": true },
  { "type": "Attendance", "enabled": true, "dateScope": "TodayAndTomorrow" },
  { "type": "Dish", "enabled": false, "dateScope": "TodayAndFuture" }
] }

// POST /api/days/{date}/nudge response
{ "failures": [], "skipped": [{ "recipientHousemateId": "...", "reason": "TYPE_DISABLED" }] }
```

## Error Handling

| Situation | Behavior |
|---|---|
| Invalid preferences update | `422 VALIDATION_ERROR` with the existing `ApiErrorResponse`. Client reverts the toggle and shows an error. |
| Preferences request without a valid session or from a request for another person | Not possible by route design. An invalid session gets `401` from the existing middleware. |
| Preferences load fails | The view shows an error and keeps controls disabled. |
| Subscribe fails on the client | Error in the view, status stays `NotEnabled` (requirement 2.8). |
| Unsubscribe backend call fails | Logged. The browser subscription is already removed, so no pushes reach the device. The stale row is removed on its first 404 or 410. |
| Delivery to one device fails | Logged, the other devices of the person still receive the message. Counted as a failure only when every device fails (requirements 5.9, 8.7). |
| Push service returns 404 or 410 | The subscription is deleted (requirement 5.10). |
| Delivery of an automatic notification fails | Logged, the save is not interrupted (requirement 7.7). |
| Translation key without a type mapping | `InvalidOperationException`. |
| Unknown stored type number in a preferences row | Ignored when mapping, so a rolled-back deployment does not break reads. |
| Preferences saved while two devices change them at once | Last write wins on the listed types. Table Storage upsert merges by whole row, so the handler reads, merges, and writes. A rare lost update is accepted. |

## Testing Strategy

Libraries: xUnit, FsCheck (at least 100 iterations per property), Moq, and bUnit, following the existing conventions (`_sut`, Act_Arrange_Assert names, helpers at the bottom, Arrange/Act/Assert comments).

**Property-based tests** (server logic that is a pure function or an invariant over generated input): see Correctness Properties.

**Unit and example tests**
- `NotificationTypeResolver`: every history key that `DayHandler` sends maps to the expected types, and an unknown key throws (requirements 7.1, 7.2).
- `NotificationPreferencesHandler`: validation failures and merge results.
- `PushHandler`: guest and housemate deletion removes subscriptions and preferences (5.5, 10.5, 10.6), gone subscription deletion (5.10), delivery failure does not throw (7.7).
- `DayHandler`: existing dinner time window tests stay (7.8). The gate now allows future dates.
- Functions: `AllowGuests` attribute on the new functions, the identity comes from the context (3.10, 3.11, 10.2, 10.3).
- `PushNotificationService` (client): status table, enable, disable, opt-out flag, with a mocked JS runtime and HTTP handler.
- bUnit: `SettingsModal` entry and navigation (1.x), `PushSettingsView` states and toggles (2.x, 3.x, 4.x, 10.1), `NudgeModal` result view (9.x).
- Resource test: every new key exists in both resx files (9.7).

**Integration tests (Azurite)**: `PushSubscriptionRepository` with legacy and new rows, and `NotificationPreferencesRepository` round trip. These follow the Azurite rules in `testing-conventions.md`.

**Not automated**: service worker renewal on `pushsubscriptionchange` (5.7), which is unchanged and verified manually on a device. The Table Storage consequences of the key change are covered by the Azurite tests.

**Screenshots**: this adds a view and a modal state. Per the screenshot steering, both manifests need entries for the push settings view states and the nudge result view, and the mode is asked before the first UI change.

**Documentation and steering updates** (part of the tasks): `domain-rules.md` (subscription management and the automatic notification rule), `entity-conventions.md` (key patterns, repository and mapper tables), `project-context.md` (components and endpoints), the guest-attendance design's list of guest-accessible endpoints, and a release notes entry.

## Correctness Properties

A property is a statement that must hold for all valid inputs. Each is implemented as one FsCheck test with at least 100 iterations, tagged `// Feature: push-notification-settings, Property {N}: {text}`.

### Property 1: Date scope evaluation

*For any* date scope, date, and today, `IsInScope` is true if and only if the date is not before today and, when the scope is `TodayAndTomorrow`, the date is not after today plus one day. A reference model with the same definition is the oracle.

**Validates: Requirements 4.6, 7.4**

### Property 2: Preference defaults

*For any* set of disabled types and set of future-scope types, a type is enabled if and only if it is not in the disabled set, and an automatic type has scope `TodayAndFuture` if and only if it is in the future-scope set. The default value (no record) enables every type with scope `TodayAndTomorrow`.

**Validates: Requirements 3.2, 3.7, 4.2**

### Property 3: Preferences storage round trip

*For any* valid `NotificationPreferences`, mapping to an entity and back returns an equal value. Unknown type numbers in the entity are ignored.

**Validates: Requirements 3.6**

### Property 4: Preferences update merge

*For any* stored preferences and valid update, the result contains the updated values for the listed types and the previous values for all other types, and applying the same update twice gives the same result as applying it once.

**Validates: Requirements 3.4, 4.3**

### Property 5: Subscription registry equals the reference model

*For any* initial set of subscriptions (new and legacy format) and any sequence of subscribe and unsubscribe operations by any persons on any endpoints, the stored subscriptions equal the reference model: each endpoint belongs to at most one person, the last person who registered an endpoint owns it, registering an endpoint again creates no second row, other endpoints of the same person are kept, and unsubscribe removes only the matching endpoint.

**Validates: Requirements 5.1, 5.2, 5.3, 5.4, 6.1, 6.2**

### Property 6: Delivery fan-out and resilience

*For any* set of devices of a person and any pattern of per-device delivery failures, the dispatcher attempts delivery to every device, and the person counts as failed if and only if every attempt failed.

**Validates: Requirements 5.8, 5.9, 8.6, 8.7**

### Property 7: Automatic notification recipients

*For any* household with generated subscriptions, preferences, actor, resolved type list, date, and today, the notified people are exactly those who are not the actor, have at least one subscription, and have at least one resolved type enabled whose date scope contains the date. Each notified person receives one message per device.

**Validates: Requirements 3.6, 7.3, 7.4, 7.5, 7.6**

### Property 8: Nudge outcome partition

*For any* set of recipients with generated subscriptions, preferences, and nudge kind, every recipient lands in exactly one of sent, failed, or skipped. A recipient without a subscription is skipped with `PUSH_NOT_ENABLED`, also when the type is disabled. A recipient with a subscription and the type disabled is skipped with `TYPE_DISABLED`. A predefined message uses the `NudgeStandard` type and a custom message uses `NudgeCustom`.

**Validates: Requirements 8.1, 8.2, 8.3, 8.4, 8.5**
