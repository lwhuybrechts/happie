# Design Document — Guest Attendance

## Overview

Guests become first-class persons in Happie. Rather than a parallel guest subsystem, the existing person infrastructure (housemates table, attendance records, comments, push subscriptions, colors, sort order) is extended with a person kind and an optional password. Guests are persons of kind `Guest` in the same `Housemates` table, reuse `AttendanceRecord` and `Comment` keyed by person ID, and get a restricted session: a JWT with a `role=guest` claim and a pinned `personId` claim, enforced by standard ASP.NET Core policy-based authorization: JWT bearer authentication, a default policy that denies guests, and an `AllowGuests` policy that functions declare with `[Authorize(Policy = "AllowGuests")]` to opt in. A worker middleware evaluates each function's declared `[Authorize]` data on the Functions Worker ASP.NET Core integration.

This keeps calendar dots, eating-in counts, nudges, history, and statistics nearly free, because they already aggregate over person IDs.

## Key Decisions

1. **One person table, not two.** `HousemateEntity` gains a `Kind` property (`int`: 0 = Housemate, 1 = Guest, append-only enum `PersonKind` in `Happie.Shared.Domain`) and a nullable `PasswordHash` (BCrypt, guests only). The table name `Housemates` stays; no data migration of partition/row keys. The domain record `Housemate` is renamed conceptually but kept as-is with the two added fields to limit blast radius; handlers filter by `Kind` where the surfaces differ.

2. **Attendance records are person-keyed.** `AttendanceRecord.HousemateId` already works as an opaque person GUID; guests write records with the same shape. A guest's record has `Status = EatingIn` when the guest is added and may change to `Unknown` (the ? button). A guest never has another stored status: the ✗ button removes the guest from the day instead. "Guest added to a day" is defined as: an attendance record exists for that guest on that date. Removal deletes the record and the guest's comment for that date.

3. **Guest sessions are pinned in the token.** The JWT gains `personId` and `role` claims. For housemate logins, `personId` is absent and `X-Housemate-Id` may be any active housemate (current behavior preserved). For guest logins, `personId` is the guest's ID; the authorization middleware rejects any `X-Housemate-Id` that differs. This makes identity spoofing by guests impossible without touching the housemate flow.

   Tokens are created and validated with `JsonWebTokenHandler` (HS256, short claim names, 30-day lifetime). New tokens also carry `iss` (`happie-api`) and `aud` (`happie-web`), taken from `JwtOptions` (constant defaults, not secrets). Validation does not check them yet: tokens issued before this change have neither claim and stay valid for up to 30 days. `JwtBearerConfiguration` already holds the expected `ValidIssuer` and `ValidAudience`; `ValidateIssuer` and `ValidateAudience` are switched to true in a separate follow-up after this feature is released, no earlier than 30 days after deployment; that change is not part of this feature. After a successful authorization the authorizer sets `HttpContext.User` to the authenticated principal.

4. **Opt-in guest access via standard ASP.NET Core policies.** Authentication and authorization use the ASP.NET Core model with its usual semantics:
   - `AddAuthentication().AddJwtBearer()` validates the HMAC `JwtSigningKey` (issuer and audience are not validated yet, see decision 3; zero clock skew). The key comes from `JwtOptions`, which is validated on startup, so a missing key fails at startup and not per request.
   - The **default policy** is: authenticated user AND not a guest (no `role` claim equal to `guest`). Functions that declare nothing get this policy, so they are closed to guests by default.
   - The named policy **`AllowGuests`** is: authenticated user only. Function methods that guests may call declare `[Authorize(Policy = "AllowGuests")]`. As in ASP.NET Core, an explicit `[Authorize(Policy = X)]` replaces the default policy, so every other declared policy or role is enforced on its own terms.
   - `[AllowAnonymous]` (only `LoginFunction`) skips authentication and authorization.
   - **Backwards compatibility:** the default policy must never require a positive housemate role. Housemate tokens issued before guests existed carry only `householdId` and no `role` claim, and cached clients keep using them until they expire. "Not a guest" keeps them working.

   Microsoft documents that the AspNetCore integration does not expose the ASP.NET Core middleware pipeline, and the worker offers no framework-native way to read method attributes during a function invocation (Azure/azure-functions-dotnet-worker issue #903 is still open), so the isolated worker does not enforce `[Authorize]` on a function method. Custom middleware is therefore required. `FunctionsAuthorizationMiddleware` is a thin wrapper that mirrors ASP.NET Core's `UseAuthorization`:
   1. `FunctionAuthorizationMetadataResolver` resolves the method from `FunctionDefinition.EntryPoint` (`Namespace.Type.Method`) lazily on first invocation, caches the result per function ID, and collects the class-level and method-level `IAuthorizeData` and `IAllowAnonymous`. This replaces a startup assembly scan. An entry point that cannot be resolved fails closed: it gets the default policy (never anonymous) and a warning is logged.
   2. `FunctionSessionAuthorizer` builds the effective policy with `AuthorizationPolicy.CombineAsync(IAuthorizationPolicyProvider, authorizeData)`. With no declared data this returns the fallback policy (null, because none is configured), and the default policy is used instead. It adds the JwtBearer scheme to the policy when missing, because `IPolicyEvaluator` only authenticates the schemes on the policy.
   3. It then runs `IPolicyEvaluator.AuthenticateAsync` and `AuthorizeAsync`, like `UseAuthorization`. Challenged maps to 401 `UNAUTHORIZED` and Forbidden to 403 `FORBIDDEN`, both as `ApiErrorResponse`.
   4. After authorization succeeds, the Happie-specific step resolves the household and the acting person (`X-Housemate-Id`, which must match the pinned `personId` for guests, otherwise 401) and the middleware copies them with the role into `FunctionContext.Items`, so handlers stay unchanged.

   New endpoints are inaccessible to guests until their method declares `AllowGuests`, satisfying the opt-in requirement. Date scoping (today and later only) is additionally enforced inside the day/calendar handlers.

5. **Guest login reuses the existing login endpoint.** `POST /api/auth/login` first tries household passwords (unchanged). On no match it scans all guests' password hashes; a match issues a guest-scoped token and returns a response with `role: "guest"`, the guest's own profile, and an empty housemate list.

6. **Password rules.** Guest passwords: minimum 12 characters, no character-class requirements, must differ from every household password and every other guest password (checked by BCrypt verification against all stored hashes). Rejections return 422 `VALIDATION_ERROR`. No update/reset endpoint is added.

7. **Stats reuse person aggregation.** The statistics handlers already read all attendance records and join against non-deleted persons; including guests is a filter change (`!IsDeleted` regardless of kind). Guest visibility in a time range: a guest appears in a range's graphs/tables only when they have at least one attendance record inside that range. Housemate visibility is unchanged. On a dish's timeline a guest additionally needs to have been chef on a day that dish was cooked (at any time), so guests who never cooked the dish get no row.

## Architecture

```mermaid
flowchart TD
    subgraph Client
        LP[LoginPage] --> AUTH[AuthApiClient]
        DP[DayPlanPage] --> GUESTADD[GuestSelectionModal]
        HP[HousematesPage] --> GSEC[Guests section]
        NAV[NavGuards guest mode]
    end
    subgraph API
        MW[FunctionsAuthorizationMiddleware] --> META[FunctionAuthorizationMetadataResolver\nEntryPoint lookup, cached]
        META --> POL[Combine declared Authorize data\nnone declared: default policy]
        POL --> EVAL[IPolicyEvaluator\nJWT bearer authenticate and authorize]
        EVAL -->|401 or 403| ERR[ApiErrorResponse]
        EVAL -->|allowed| H[Handlers]
        H --> REPO[Repositories]
        REPO --> TS[(Table Storage\nHousemates with Kind)]
    end
    AUTH --> MW
```

### New and changed endpoints

| Method | Route | Caller | Purpose |
|---|---|---|---|
| POST | `/api/auth/login` | anonymous | Unchanged path; extended to match guest passwords |
| GET | `/api/guests` | housemate | List active guests for the household |
| POST | `/api/guests` | housemate | Create guest (name, optional password ≥ 12 chars, unique) |
| PUT | `/api/guests/{guestId}` | housemate | Rename / change color |
| POST | `/api/guests/reorder` | housemate | Reorder guests |
| DELETE | `/api/guests/{guestId}` | housemate | Hard or soft delete per linked records |
| POST | `/api/days/{date}/guests` | housemate, guest (self) | Add guest to the day (creates EatingIn record) |
| DELETE | `/api/days/{date}/guests/{guestId}` | housemate, guest (self) | Remove guest; deletes record and comment |
| PUT | `/api/days/{date}/guests/{guestId}/chef` | housemate, guest (self) | Toggle chef/helping status |
| PUT | `/api/days/{date}/guests/{guestId}/status` | housemate, guest (self) | Set the status of an attending guest to `EatingIn` or `Unknown` |

`GET /api/days/{date}` and `GET /api/days` (the calendar/days list) are unchanged in shape; the response already carries attendance, comments, and per-person colors, extended to guests. The day plan response gains `guestAttendance` (the attending guests, same shape as `attendance`) and `attendance` lists housemates only. The full guest list is not part of the day plan: guest sessions would see non-attending guests, and most requests do not need it. The client loads it from `GET /api/guests` (housemate only) when the Guest Selection Modal opens, caches it like saved dishes, and refreshes the cache after every guest mutation.

Housemate endpoints (`GET/POST/PUT/DELETE /api/housemates*`) reject guest tokens because only the list `GET` declares the `AllowGuests` policy; the mutation methods declare nothing, so the default policy (not a guest) applies and guest sessions get 403.

### Guest-accessible endpoints (initial)

Enforcement is policy-driven: a route is guest-accessible if and only if its function method declares `[Authorize(Policy = "AllowGuests")]`; functions without a declared policy use the default policy, which denies guests. The list below documents the initial set of guest-accessible endpoints; it is not a second source of truth.

- `GET /api/days/{date}` — a past date is allowed only when the guest attended that day; superseded by the spec `guest-past-day-access` (Requirements 1 and 4).
- `GET /api/days` (calendar) — returns today, later days, and attended past days; superseded by the spec `guest-past-day-access` (Requirement 2)
- `GET /api/housemates` — read-only person listing (names/colors needed for rendering)
- `POST /api/days/{date}/guests` — self only
- `DELETE /api/days/{date}/guests/{guestId}` — self only
- `PUT /api/days/{date}/guests/{guestId}/chef` — self only
- `PUT /api/days/{date}/guests/{guestId}/status` — self only
- `PUT /api/days/{date}/comments/{guestId}` — self only, only when attending
- `DELETE /api/days/{date}/comments/{guestId}` — self only
- `POST /api/days/{date}/nudge` — send
- `POST /api/push/unsubscribe`: remove own subscription when the session ends
- `POST /api/push/subscribe` — register own subscription
- `GET /api/push/preferences` — own notification preferences (identity from the session, no route id); added by the spec `push-notification-settings`
- `PUT /api/push/preferences` — update own notification preferences; added by the spec `push-notification-settings`
- `PUT /api/guests/{guestId}` — own color only (name changes blocked in handler)

"Self only" is enforced in the handlers by comparing the `personId` claim with the route's guest ID; the policy alone is not sufficient there.

## Data Models

### Entity changes

`HousemateEntity` (table `Housemates`, partition `{HouseholdId}`, row `{PersonId}`) gains:

- `Kind` (`int`, maps `PersonKind`): 0 housemate, 1 guest
- `PasswordHash` (`string?`): BCrypt hash, null for housemates and password-less guests

`PersonKind` is a new append-only enum in `Happie.Shared/Domain/PersonKind.cs`; entity stores the `int` per entity conventions.

### Domain type changes

`Housemate` record gains `PersonKind Kind` and `string? PasswordHash`. All existing constructor call sites pass `PersonKind.Housemate` as the default via an optional parameter to keep the change mechanical.

### Records keyed by person ID (no schema change)

- `AttendanceRecord` — `HousemateId` field semantically becomes person ID
- `Comment` — same
- `PushSubscription` — same
- `DayHistoryEntry` — acting person ID and affected person ID both accept guests

### New ChangeTypes (appended to the enum, never reordered)

```csharp
GuestAdded,
GuestRemoved,
GuestChefStatus,
```

## Components and Interfaces

### DayPlanPage

- Attendance section: housemate rows (unchanged), then a divider, then guest rows. Guests render `HousemateAvatar`, name, a chef button, and an X button; no three-state toggle.
- Add-guest icon next to the section title. Opens `GuestSelectionModal`: existing guests (with color dots), plus an "add new guest" form (name, optional password field with live length hint). Selecting an existing guest or submitting a new one calls `POST /api/days/{date}/guests` (new guests are created first via `POST /api/guests`).
- The client's eating-in count derives from `EatingIn` attendance entries, so guests are counted automatically.
- In guest mode the page hides dish editing, dinner-time editing, housemate attendance controls, and the housemates/saved-dishes/stats navigation entries. Date navigation cannot go before today.

### HousematesPage

- New "Guests" section below housemates: rows with avatar, name, color swatch (ColorPickerModal), reorder controls, a stats link per guest, and an add button. Rename/color/reorder/delete reuse the housemate controls pointed at the guest endpoints.
- `PageTitle` remains `Happie`.

### CalendarPage

- `colorById` lookup in `DayHandler.GetCalendarAsync` includes non-deleted guests, so guest dots appear per day. Guest mode clamps the visible range to today onward.

### NudgeModal

- Recipient list built from active persons (housemates and guests) minus the sender. Guests can send and receive; the push subscription and locale rendering already key by person ID.

### LoginPage

- Guest password match returns `role: "guest"` and the guest's own profile; the client stores the person ID and skips housemate selection entirely. The login response contract gains `role`, `guest` profile, and keeps `housemates` empty for guest sessions.

## Error Handling

| Situation | Response |
|---|---|
| Missing, malformed, wrongly signed, or expired token (policy evaluation is challenged) | 401 `UNAUTHORIZED` |
| Guest token on a function whose effective policy denies guests (no declared policy, so the default policy applies) or whose declared policy is not met | 403 `FORBIDDEN` |
| Guest `X-Housemate-Id` mismatch with token `personId` | 401 `UNAUTHORIZED` |
| Guest requesting a day before today | 403 `FORBIDDEN` |
| Guest mutation targeting another person | 403 `FORBIDDEN` |
| Password < 12 characters, or already used by a household/guest | 422 `VALIDATION_ERROR` with a specific message |
| Color already in use | 409 `COLOR_CONFLICT` (unchanged) |
| Guest or day not found | 404 `NOT_FOUND` |

Unhandled `PersonKind` values in switch expressions throw `InvalidOperationException` per existing convention.

## Testing Strategy

- **Unit tests (xUnit)**: password policy (boundary 11/12 chars, uniqueness against stored hashes), color assignment for new guests, guest soft/hard delete branching, chef toggle state transitions.
- **Property-based tests (FsCheck, ≥ 100 iterations)**: see Correctness Properties.
- **Integration tests (Azurite, existing `Happie.Api.IntegrationTests`)**: guest login issuing a pinned token; GuestAccess policy enforcement across routes; day plan with mixed housemate/guest attendance; calendar dots; nudge delivery to a guest; statistics including and excluding guests by range.
- **bUnit component tests**: guest row rendering (no V/? buttons, X and chef present), Guest Selection Modal, Guests section on HousematesPage, guest-mode navigation hiding.

## Correctness Properties

The invariants below are verified with FsCheck against the handlers with an Azurite-backed repository (integration-style, same pattern as the existing test suite). 100 iterations each.

### Property 1: Guest attendance transition

For any date and any existing guest, adding the guest yields exactly one attendance record with status `EatingIn` and increases the eating-in count by exactly one; removing the guest yields no attendance record and decreases the count by exactly one when present. **Validates: Requirements 1.3, 1.4, 1.6, 5.1, 5.2**

### Property 2: Comment lifecycle

For any sequence of add/remove operations on a guest and date, a comment exists for that guest on that date if and only if the guest's attendance record exists. **Validates: Requirements 1.8, 4.4, 4.5, 4.6**

### Property 3: Chef toggle authorization and state

A guest session's chef update on its own record always results in the requested `IsChef` value; the same request against a housemate record is always rejected. **Validates: Requirements 1.7, 4.3, 4.7**

### Property 4: Guest access policy completeness

For every generated (route, method) pair, a guest token is accepted if and only if the pair's function method declares the `AllowGuests` policy (resolved from the function's `EntryPoint` by `FunctionAuthorizationMetadataResolver` and evaluated by `IPolicyEvaluator`); every other pair returns 403, because the default policy denies guests. **Validates: Requirements 4.7, 4.8, 4.9, 4.10, 4.13, 4.14**

### Property 5: Past-date guard

For any date strictly before today, guest write requests are always forbidden; for today or later they are allowed. Guest reads of past days follow the spec `guest-past-day-access` (allowed only for attended days). **Validates: Requirements 4.1, 4.12**

### Property 6: Password policy

Any password shorter than 12 characters is rejected; any password of 12+ characters is rejected if and only if it equals an existing household or guest password. **Validates: Requirements 3.2, 3.3, 3.4**

### Property 7: Color uniqueness under mutation

After any generated sequence of guest creation, rename, and color change, no two active persons in the household share a color, and every color is from the 30-value palette. **Validates: Requirements 1.4, 2.2**

### Property 8: Delete branching

Deleting a guest with at least one linked attendance record or comment always soft-deletes (never in active lists, history retains "Name (deleted)"); deleting a guest with none hard-deletes. **Validates: Requirements 2.3, 2.4, 2.5**

### Property 9: Eating-in count identity

The day's eating-in count equals the number of `EatingIn` attendance records, over housemates and guests alike. **Validates: Requirements 5.1, 5.2**

### Property 10: Nudge recipient set

For any day, the eligible nudge recipient set equals the active persons attending that day minus the sender, regardless of kind. **Validates: Requirements 5.4, 5.5, 5.6**

### Property 11: Stats aggregation parity

Guest attendance and guest chef days contribute to dish and housemate statistics identically to housemate records with the same shape. **Validates: Requirements 6.1, 6.2**

### Property 12: Stats range visibility

A guest appears in a time range's statistics if and only if they have at least one attendance record within that range; a deleted guest never appears. On a dish timeline a guest also needs to have cooked that dish. **Validates: Requirements 6.3, 6.4, 6.5, 6.6**

Each property maps one-to-one to a FsCheck test in `Happie.Api.IntegrationTests/Guests/`.
