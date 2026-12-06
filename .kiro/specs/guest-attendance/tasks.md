# Implementation Plan

## Overview

This plan implements guest attendance per the design: guests as person records with a kind flag and optional password in the existing `Housemates` storage, guest login with pinned JWT claims, an opt-in route allowlist, day-plan guest attendance, the Guests section on the housemates page, calendar and nudge integration, and guest-inclusive statistics. Property-based tests map one-to-one to the 12 design properties.

## Tasks

- [x] 1. Shared domain and storage foundation (checkpoint)

  - [x] 1.1 Add `PersonKind` enum (append-only, housemate = 0, guest = 1) to `Happie.Shared/Domain/PersonKind.cs` and append `GuestAdded`, `GuestRemoved`, `GuestChefStatus` to `ChangeType`. _Requirements: 5.7_
  - [x] 1.2 Extend `HousemateEntity` with `Kind` (`int`) and `PasswordHash` (`string?`), update `HousemateMapper` and the `Housemate` domain record, and update all existing constructor call sites to pass `PersonKind.Housemate` via an optional default parameter. _Requirements: 1.4, 3.1_
  - [x] 1.3 Add contract types in `Happie.Shared/Contracts/`: `GuestDto`, `AddGuestRequest` (name, optional password), `UpdateGuestRequest`, `ReorderGuestsRequest`, `AddDayGuestRequest`, `UpdateGuestChefRequest`, and extend `LoginResponse` with `role`, guest profile, and guest-aware housemate list semantics. Use `Request`/`Dto`/`Response` suffix rules and DataAnnotations (`[MinLength(12)]` on password). _Requirements: 1.4, 2.2, 3.1, 3.6_
  - [x] 1.4 Add `GuestPermissions` static route-allowlist class to `Happie.Api/Constants/` with the routes listed in the design, ready for use by the middleware. _Requirements: 4.13, 4.14_ (superseded by 1.5)
  - [x] 1.5 Rework the guest route allowlist to be attribute-driven: update design.md (decision #4, allowlist section, error table, Property 4) and tasks.md references, delete `GuestPermissions`, add `AllowGuestAccessAttribute` and a `GuestRouteAllowlist` builder that scans the assembly for marked methods and extracts their `[HttpTrigger]` route and methods, apply the attribute to the existing guest-accessible functions, update task 3.2 and 10.1 wording, and add/adjust unit tests for the builder. _Requirements: 4.13, 4.14_

  - [x] 1.6 Migrate authentication to ASP.NET Core integration: switch to `UseAspNetCoreIntegration` (Worker AspNetCore integration, active via `ConfigureFunctionsWebApplication`), configure `AddAuthentication().AddJwtBearer()` with the HMAC `JwtSigningKey`, replace `JwtMiddleware` with ASP.NET Core policy-based authorization — a `GuestAccess` policy with a `GuestAccessRequirement` handler, evaluated for every non-anonymous function so access is denied by default (role != guest, or role == guest and endpoint declares the requirement via `[Authorize(Policy)]`), keep the `ApiErrorResponse` 401/403 envelope, map claims (householdId, personId, role) into `FunctionContext.Items` via a thin shim so handlers are unchanged, update design.md and tasks.md (3.2, 3.4, 10.1 wording), and update/extend tests. _Requirements: 4.7, 4.8, 4.9, 4.10, 4.13, 4.14_ (note: superseded by 1.8 where it concerns the `GuestAccess` policy, `GuestAccessRequirement`, `FunctionAuthorizationMap` and the evaluation model; the middleware/`FunctionSessionAuthorizer` split and the claims shim remain. Original note: the AspNetCore integration's internal endpoint pipeline runs no `UseAuthentication`/`UseAuthorization` and its endpoints carry no custom method-attribute metadata, Microsoft documents that the integration does not expose the ASP.NET Core middleware pipeline and issue Azure/azure-functions-dotnet-worker#903 (method attributes in middleware) is still open, so enforcement runs in a thin worker middleware, `FunctionsAuthorizationMiddleware`, which delegates to `FunctionSessionAuthorizer` (ASP.NET Core `IAuthenticationService`/`IAuthorizationService`, testable without a `FunctionContext`), with `FunctionAuthorizationMap` as the endpoint metadata source and `AddFunctionsAuthorization` as the registration)
  - [x] 1.7 Readability: add a blank line after each `return` statement (before the next statement) in `Happie.Api/Authorization/FunctionSessionAuthorizer.cs`. _Requirements: 4.13_
  - [x] 1.8 Align function authorization with standard ASP.NET Core semantics: default policy = authenticated and not a guest (no `role=guest` claim, so existing tokens keep working); guest-accessible functions declare `[Authorize(Policy = "AllowGuests")]` (authenticated user only); the middleware combines each function's `IAuthorizeData` via `AuthorizationPolicy.CombineAsync` and evaluates it with `IPolicyEvaluator`, so every declared policy is enforced; remove the `GuestAccessRequirement` marker/resource handler; resolve function attributes lazily from `FunctionDefinition.EntryPoint` with caching instead of a startup assembly scan; fail at startup when `JwtSigningKey` is missing; update design.md, tasks 3.2/3.4/10.1 wording, and tests. _Requirements: 4.7, 4.8, 4.9, 4.10, 4.13, 4.14_
  - [x] 1.9 Make startup validation of all options classes effective (ValidateDataAnnotations + ValidateOnStart), with unit tests. _Requirements: 4.13_
  - [x] 1.10 Modernize token handling: create and validate tokens with JsonWebTokenHandler, set HttpContext.User after authorization, and add issuer and audience to new tokens without validating them yet. _Requirements: 4.7_
  - [x] 1.11 Update steering for the authentication changes: add an authorization section to `api-conventions.md`, align its options rules with Key Vault secret-name constants, and add the JwtBearer and policies line to the Authentication Flow in `project-context.md`. _Requirements: 4.13_
  - [x] 1.12 Correct the documented Sentry DSN source: the API reads `Sentry:Dsn`, which in Azure comes from the Key Vault secret `Sentry--Dsn` (the Key Vault provider maps `--` to `:`), not from a `SentryDsn` secret. Update `infrastructure.md`, the secrets table in `project-context.md`, and the `SentryOptions` XML comment. _Requirements: 4.13_

- [x] 2. Guest profile API (checkpoint)

  - [x] 2.1 Create `IGuestHandler`/`GuestHandler`: list active guests, create guest (name 1–50 trimmed, auto-assign unused palette color unique among active persons, password ≥ 12 characters rejected when equal to any household or guest password), rename, change color (409 `COLOR_CONFLICT` on conflict), reorder, and hard/soft delete branched on linked attendance records and comments. _Requirements: 1.4, 2.2, 2.3, 2.4, 2.7, 3.2, 3.3, 3.4_
  - [x] 2.2 Create `GuestsFunction` with `GET /api/guests`, `POST /api/guests`, `PUT /api/guests/{guestId}`, `POST /api/guests/reorder`, `DELETE /api/guests/{guestId}`, using `RouteParser` and `RequestValidator` only, delegating to `GuestHandler`. _Requirements: 2.1, 2.2, 2.3, 2.4, 2.7_
  - [x] 2.3 Register handler, mapper, and repositories in `Program.cs`; verify the login flow still returns only housemates for household sessions. _Requirements: 3.6_

- [x] 3. Guest sessions and permission enforcement (checkpoint)

  - [x] 3.1 Extend `LoginHandler` to fall back to guest password matching when no household matches, and issue a JWT with `personId` and `role=guest` claims scoped to the guest's household; return the guest profile with an empty housemate list. _Requirements: 3.1, 3.5, 3.6_
  - [x] 3.2 Extend `FunctionsAuthorizationMiddleware` guest handling (already claims-aware via `SessionClaims`): issue-time pinning comes with 3.1; verify that guest requests whose `X-Housemate-Id` differs from the pinned `personId` are rejected (401, implemented in `SessionClaims.TryResolveActingPerson`), and reject guest requests on routes whose function method does not declare the `AllowGuests` policy (403, via the default policy that denies guests, evaluated by `FunctionSessionAuthorizer` with `IPolicyEvaluator` on the metadata from `FunctionAuthorizationMetadataResolver`). Housemate tokens without `personId` keep current behavior. _Requirements: 4.7, 4.8, 4.9, 4.10, 4.13, 4.14_
  - [x] 3.3 Enforce today-onward date scoping for guest sessions in `DaysFunction`/`DayHandler` (day plan) and clamp the calendar range in `GetCalendarAsync`. _Requirements: 4.1, 4.12_
  - [x] 3.4 Add self-only guards for guest add/remove/chef/comment operations, comparing the route guest ID with the token `personId` claim (available in `FunctionContext.Items` via `FunctionContextKeys.PersonId`); these guards can be expressed as additional authorization policies (declared next to `AllowGuests`, which, like any explicit policy, replaces the default) comparing route values with the claim, or directly in the day handlers. Implemented as `GuestSessionGuard` (`CheckDate`, `CheckSelf`, `ClampRangeStart`) called from `DaysFunction`; applied to the comment endpoints now, and tasks 4.1 and 4.2 call `CheckSelf` from the add/remove/chef endpoints they create. _Requirements: 4.2, 4.3, 4.4, 4.5_
  - [x] 3.5 Integration tests: guest login issues a pinned token with empty housemate list; the default policy and `AllowGuests` accept exactly the guest-declared routes for guests; past dates forbidden; self-only mutations enforced. Add at least one test that runs through the full request pipeline (the real host DI container with `FunctionsAuthorizationMiddleware`, not handlers called directly), so startup wiring errors such as scoped-from-singleton resolution and the 401/403 `ApiErrorResponse` short-circuit are covered: an anonymous login request, a request without a token (401), a housemate token on a default-policy function, and a guest token on a default-policy function (403) and on an `AllowGuests` function. _Requirements: 3.1, 3.6, 4.1, 4.7, 4.12_

- [x] 4. Guest attendance in the day plan (checkpoint)

  - [x] 4.1 Implement add-guest-to-day and remove-guest-from-day in `DayHandler`: create an `EatingIn` attendance record with optional chef flag; removal deletes the record and the guest's comment for that date; both record `DayHistory` entries with the new guest ChangeTypes and the acting person ID. _Requirements: 1.3, 1.4, 1.6, 1.8, 5.7_
  - [x] 4.2 Implement the guest chef toggle endpoint (`PUT /api/days/{date}/guests/{guestId}/chef`) updating `IsChef` on the guest's attendance record, with self-only enforcement for guest sessions. _Requirements: 1.7, 4.3_
  - [x] 4.3 Extend `DayPlanResponse` with the guest list, per-guest attendance, and comment slots so the eating-in count includes guests; extend the calendar color lookup to include active guests. _Requirements: 5.1, 5.2, 5.3_ (`Attendance` now lists housemates only and `GuestAttendance` lists attending guests (nullable only for responses cached before guests existed); the full guest list is not in the day plan but is loaded from `GET /api/guests` by the client (task 5.1); guest comments were already part of `Comments`, and the calendar lookup already covered non-deleted guests)
  - [x] 4.4 FsCheck property tests P1 (attendance transition), P2 (comment lifecycle), P9 (eating-in count identity) with 100+ iterations against an Azurite-backed handler. _Requirements: 1.3, 1.6, 1.8, 4.4, 4.5, 4.6, 5.1, 5.2_

- [x] 5. Client foundation for guests (checkpoint)

  - [x] 5.1 Add guest models and API client methods (list/create/update/reorder/delete guests, day guest add/remove/chef), storing and sending the pinned person ID as `X-Housemate-Id` for guest sessions. Cache the guest list through `CachedApiClient` like saved dishes (the day plan does not carry it) and invalidate it after every guest mutation. _Requirements: 2.2, 3.1_
  - [x] 5.2 Implement guest session state: `role` and `personId` from login, navigation gating to day plan and calendar only, own-color-only editing on the housemates page, no access to saved dishes or statistics, and date navigation clamped to today onward. _Requirements: 4.1, 4.9, 4.11, 4.12, 4.13, 4.14_
  - [x] 5.3 Update `LoginPage` for the guest flow: guest password logs in without housemate selection, landing on the day plan. _Requirements: 3.6_

- [x] 6. DayPlanPage guest UI (checkpoint)

  - [x] 6.1 Build the `GuestSelectionModal` component: existing guests list (loaded from `GET /api/guests` when the modal opens) with color dots, add-new form with name and optional password field (live length hint, client-side 12-character minimum), wired to the guest and day-guest endpoints. _Requirements: 1.1, 1.2, 1.3, 1.4, 3.3_
  - [x] 6.2 Render guest rows below the housemate rows: `HousemateAvatar`, name, chef button, X remove button, and no three-state toggle; add the add-guest icon next to the attendance section title. _Requirements: 1.1, 1.3, 1.5, 1.6, 1.7_ (in a guest session the icon adds the guest to the day directly, only the own guest row is editable, and housemate toggles are disabled; comments, history and nudges receive housemates and attending guests, and the new-comment slot only shows for a person on the day's list)
  - [x] 6.3 bUnit tests: guest row renders without V/? buttons and with X and chef buttons; modal lists existing guests and creates new ones; eating-in count includes guests. _Requirements: 1.2, 1.5, 1.6, 1.7, 5.1_
  - [x] 6.4 Hide dish editing, dinner-time editing, and the saved dish controls in `DishPanel` for guest sessions so the dish shows read-only (the API already rejects these changes from guests), with bUnit tests. _Requirements: 4.8_

- [x] 7. HousematesPage Guests section (checkpoint)

  - [x] 7.1 Add the "Guests" section below housemates: rows with avatar, name, rename, color (ColorPickerModal), reorder, delete, per-guest statistics link, and an add button, reusing existing housemate controls pointed at the guest endpoints. _Requirements: 2.1, 2.2, 2.6, 2.7_
  - [x] 7.2 bUnit tests for the section: rendering, rename, color change with conflict, reorder, and stats link navigation. _Requirements: 2.1, 2.2, 2.6_

- [x] 8. Calendar and nudges (checkpoint)

  - [x] 8.1 Show guest color dots on `CalendarPage` (colors come from the extended calendar response) and hide past days in guest mode. _Requirements: 5.3, 4.12_
  - [x] 8.2 Extend `NudgeModal` recipients to active persons (housemates and guests, minus sender), and allow guest sessions to send and receive nudges via the existing person-keyed push subscription flow. _Requirements: 5.4, 5.5, 5.6_
  - [x] 8.3 Integration tests: nudge from a guest to a housemate and from a housemate to a guest; recipient set equals attending persons minus sender. _Requirements: 5.4, 5.5, 5.6_

- [ ] 9. Statistics (checkpoint)

  - [x] 9.1 Update `DishStatisticsHandler` and `HousemateStatisticsHandler` person filters to include non-deleted guests, and add range-visibility: a guest appears in a range only with at least one attendance record inside it; deleted guests never appear. _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5_
  - [ ] 9.2 FsCheck property tests P11 (aggregation parity) and P12 (range visibility and deleted exclusion) with 100+ iterations. _Requirements: 6.1, 6.2, 6.3, 6.4, 6.5_

- [ ] 10. Remaining property-based and regression tests (checkpoint)

  - [ ] 10.1 FsCheck property tests P6 (password policy: 11/12 length boundary, uniqueness against households and guests, all-alphabetic acceptance), P7 (color uniqueness under generated mutation sequences), P8 (hard/soft delete branching and active-list exclusion), P10 (nudge recipient set), P3 (chef toggle authorization and state), P4 (guest access policy completeness: accepted iff the function method declares the `AllowGuests` policy per `FunctionAuthorizationMetadataResolver`, rejected otherwise), P5 (past-date guard). _Requirements: 1.4, 1.7, 2.2, 2.3, 2.4, 3.2, 3.3, 3.4, 4.1, 4.3, 4.7, 4.12, 5.4, 5.5, 5.6_
  - [ ] 10.2 Run the full test suite (unit, bUnit, integration, FsCheck) and fix regressions; verify existing housemate flows are unchanged. _Requirements: 2.3, 2.4, 3.6, 4.7, 5.1_

- [ ] 11. Localization and polish (checkpoint)

  - [ ] 11.1 Add Dutch and English resx strings for all new guest UI (modal, section, buttons, validation messages) and keep the browser tab title `Happie` everywhere. _Requirements: 1.1, 1.2, 2.1_
  - [ ] 11.2 Update the offline cache behavior for the new guest endpoints where applicable (queueing guest add/remove like other mutations). _Requirements: 1.6_

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.2", "1.3", "1.4"] },
    { "id": 1, "tasks": ["2.1", "2.2", "3.1", "3.2"] },
    { "id": 2, "tasks": ["2.3", "3.3", "3.4"] },
    { "id": 3, "tasks": ["3.5", "4.1", "4.2"] },
    { "id": 4, "tasks": ["4.3", "4.4"] },
    { "id": 5, "tasks": ["5.1", "5.2", "5.3"] },
    { "id": 6, "tasks": ["6.1", "6.2", "7.1", "8.1", "8.2"] },
    { "id": 7, "tasks": ["6.3", "6.4", "7.2", "8.3", "9.1"] },
    { "id": 8, "tasks": ["9.2"] },
    { "id": 9, "tasks": ["10.1", "10.2", "11.1", "11.2"] }
  ]
}
```

## Notes

- Tasks 1–4 are backend-only; the client work (5–8) can proceed against the finished API surface.
- Property tests map one-to-one to design properties P1–P12; P1, P2, P9 are in 4.4, P11, P12 in 9.2, the rest in 10.1.
- Each numbered top-level task is a checkpoint: run the associated tests before starting the next wave.
