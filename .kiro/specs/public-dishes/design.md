# Design Document: Public Dishes

## Overview

A housemate can publish a Saved_Dish. Other households see published families in a "Public dishes" panel, preview the content, and copy it. A copy is an independent Saved_Dish that keeps a `DishFamilyId` link to the original. Nothing propagates automatically. A housemate can compare their version with the variants of other households and take over single differences or replace the whole version.

### Key decisions

1. **Two derived index tables answer every cross-household read.** `PublicDishFamilies` (one fixed partition) and `PublicDishVariants` (one partition per family). The household tables stay the source of truth. Handlers write the source first and then refresh the index. The refresh recomputes from the variants partition, so a retry cannot drift.
2. **One index refresh entry point.** `IPublicDishIndexUpdater.RefreshVariantAsync(householdId, savedDishId)` is called after every change to `IsPublic`, `IsDeleted`, description, or recipe content. It is idempotent and a no-op for dishes without a family.
3. **Content hash instead of content for grouping and comparing.** A SHA-256 over a canonical string of the description, summary, duration, servings, ingredients, and instructions. IDs and ingredient checks are excluded. The variants partition holds only the hash, so grouping and the "differs" check never load recipe content.
4. **Groups are addressed by `familyId` + `contentHash`, not by dish ID.** Copy, replace, and preview never need a `SavedDishId` or `HouseholdId` of another household, which keeps the privacy rule (Requirement 13) true by construction.
5. **The variants endpoints return the content of every group.** The picker needs word-level highlighting and a "2 ingredients differ" summary for all cards, and the preview needs the full content. One call returns all groups with content, loaded in parallel from the owning households' partitions. No cap is applied. Revisit when families get many distinct variants.
6. **The public list is filtered, ordered, and paged in the handler.** Table Storage cannot order by household count, so the handler reads the single `PublicDishFamilies` partition and returns pages with an opaque offset token. This replaces the "continuation token" idea of the prompt (Requirement 11.3 is worded accordingly).
7. **Take-over reuses the existing edit endpoints.** The client computes the diff and applies one change by calling the existing description and recipe PUT endpoints. Only "replace" gets a new endpoint, because it touches several tables and should validate the description conflict before any write.
8. **Public data is not cached offline.** A new `IPublicDishApiClient` calls the API directly. Only the saved dishes list, which gains `isPublic` and `hasDifferingVariants`, stays in the IndexedDB cache and is refreshed after every mutation.
9. **A family row exists only while a visible variant exists.** The family row is deleted when the last visible variant disappears. A household sees a family in the panel only when it has no active dish in it (Missing_Family). Since any visible variant of the household is also active, this automatically excludes families that contain only the household's own variants.
10. **`DishFamilyJoinedAt` on the Saved_Dish** (an addition to the prompt) gives the stable "Version A/B" order. It is set whenever a dish gets a family (publish, copy, duplicate), because the index rows are deleted and recreated when a dish is unpublished and published again.
11. **The "You already have a version" hint** (Requirement 4.12) cannot occur through the panel, because the panel lists only Missing_Families. The variants response carries `hasOwnVersion`, so the hint shows when a dish was added in another tab or device after the list loaded.

## Architecture

```mermaid
flowchart TD
    subgraph Web["Happie.Web (Blazor WASM)"]
        SDP[SavedDishesPage]
        PDP[PublicDishesPanel]
        PDPG[PublicDishesPage]
        PICK[DishVariantPicker]
        PREV[DishPreviewModal]
        CMP[DishCompareModal]
        DIFF[DishContentDiffer / WordDiffer]
        PAPI[IPublicDishApiClient]
        CAPI[ICachedApiClient]
    end
    subgraph Api["Happie.Api"]
        SDF[SavedDishesFunction]
        PDF[PublicDishesFunction]
        SDH[SavedDishHandler]
        PDH[PublicDishHandler]
        RH[RecipeHandler]
        IDX[PublicDishIndexUpdater]
        LOAD[DishContentLoader]
        HASH[DishContentHasher]
    end
    subgraph Tables["Azure Table Storage"]
        SD[(SavedDishes)]
        REC[(RecipeSummaries / Ingredients / CookingInstructions)]
        PF[(PublicDishFamilies)]
        PV[(PublicDishVariants)]
    end
    SDP --> PDP
    SDP --> CAPI
    PDP --> PAPI
    PDPG --> PAPI
    PDP --> PICK
    PDP --> PREV
    SDP --> CMP
    CMP --> DIFF
    PICK --> DIFF
    PAPI --> PDF
    PAPI --> SDF
    CAPI --> SDF
    SDF --> SDH
    PDF --> PDH
    SDH --> IDX
    RH --> IDX
    PDH --> IDX
    IDX --> LOAD
    IDX --> HASH
    LOAD --> SD
    LOAD --> REC
    IDX --> PV
    IDX --> PF
    PDH --> PF
    PDH --> PV
```

### Write path (index maintenance)

```mermaid
sequenceDiagram
    participant H as Handler
    participant S as Source tables
    participant U as IndexUpdater
    participant V as PublicDishVariants
    participant F as PublicDishFamilies
    H->>S: write dish or recipe change
    H->>U: RefreshVariantAsync(household, dish)
    U->>S: read dish and content
    alt family set and IsPublic and not IsDeleted
        U->>V: upsert variant row with new hash
    else
        U->>V: delete variant row
    end
    U->>V: read family partition
    alt no rows
        U->>F: delete family row
    else
        U->>F: upsert recomputed family row
    end
```

If the index refresh throws, the exception propagates (HTTP 500, logged and sent to Sentry). The source write stays. Retrying the same request, or any later change to a variant of that family, repairs the index (Requirement 9.13).

### Read paths

| Read | Tables touched |
|---|---|
| Public list | `PublicDishFamilies` (1 partition) and the own `SavedDishes` partition |
| Variants of a family | `PublicDishVariants` (1 partition), then for each group one owner's dish and recipe partitions |
| `hasDifferingVariants` on the saved dishes list | One `PublicDishVariants` partition per distinct family among own dishes (parallel, at most 8 at once). Own hashes are computed from the recipe content the list already loads |

## Components and Interfaces

### Backend

New and changed files. Each type lives in its own file and namespace per `coding-conventions.md`.

| Layer | Type | Change |
|---|---|---|
| Domain | `SavedDish` | Add `IsPublic`, `DishFamilyId`, `CopiedFromDishId`, `DishFamilyJoinedAt`, `HasDifferingVariants` (all with defaults, appended after `HasContent`) |
| Domain | `PublicDishFamily` (new) | `FamilyId`, `Description`, `HouseholdCount`, `LastChangedAt` |
| Domain | `PublicDishVariant` (new) | `FamilyId`, `HouseholdId`, `SavedDishId`, `Description`, `ContentHash`, `ChangedAt`, `FamilyJoinedAt` |
| Domain | `DishContent`, `DishContentIngredient` (new) | Content without IDs and checks, used for hashing, copying, and replacing |
| Entities | `SavedDishEntity` | Add `IsPublic` (bool), `DishFamilyId` (Guid?), `CopiedFromDishId` (Guid?), `DishFamilyJoinedAt` (DateTimeOffset, default = not set) |
| Entities | `PublicDishFamilyEntity`, `PublicDishVariantEntity` (new) | See data models |
| Mappers | `ISavedDishMapper` | Map new fields. `default` `DishFamilyJoinedAt` maps to null |
| Mappers | `IPublicDishFamilyMapper`, `IPublicDishVariantMapper` (new) | `ToModel` / `ToEntity` |
| Repositories | `IPublicDishFamilyRepository` (new, table `PublicDishFamilies`) | `GetAllAsync()`, `UpsertAsync`, `DeleteAsync(familyId)` |
| Repositories | `IPublicDishVariantRepository` (new, table `PublicDishVariants`) | `GetByFamilyAsync(familyId)`, `GetAsync(familyId, householdId, savedDishId)`, `UpsertAsync`, `DeleteAsync(...)` |
| Services | `IDishContentLoader` / `DishContentLoader` (new) | `LoadAsync(householdId, savedDishId)` returns `DishContent?` for an existing dish. Reads the four single-partition sources of one household |
| Services | `DishContentHasher` (new, static, pure) | `Compute(DishContent)` returns a lowercase hex SHA-256 |
| Services | `IPublicDishIndexUpdater` / `PublicDishIndexUpdater` (new) | `RefreshVariantAsync(householdId, savedDishId, cancellationToken)` (see write path) |
| Services | `ISavedDishRecordConverter` / `SavedDishRecordConverter` (new) | The existing private `ConvertMatchingDishRecordsAsync` of `SavedDishHandler`, extracted so Copy and Duplicate reuse it (Requirements 4.14 and 6.10) |
| Handlers | `ISavedDishHandler` / `SavedDishHandler` | Add `SetPublicAsync`, `DuplicateAsync`, `ReplaceContentAsync`, `GetOwnVariantsAsync`. Call the index updater after create/reactivate, update, delete. `GetAllActiveAsync` computes `HasDifferingVariants` |
| Handlers | `IPublicDishHandler` / `PublicDishHandler` (new) | `GetPublicDishesAsync(householdId, search, pageSize, pageToken)`, `GetVariantsAsync(householdId, familyId)`, `CopyAsync(householdId, familyId, contentHash, description?)` |
| Handlers | `IRecipeHandler` / `RecipeHandler` | Call the index updater after a successful summary, ingredients, or instructions update. Check updates do not call it |
| Results | `SavedDishPublishResult`, `SavedDishDuplicateResult`, `SavedDishReplaceResult`, `PublicDishCopyResult` (+ outcome enums) | Handler return types |
| Functions | `SavedDishesFunction` | Add `PATCH saved-dishes/{id}/publish`, `POST saved-dishes/{id}/duplicate`, `POST saved-dishes/{id}/replace`, `GET saved-dishes/{id}/variants`. `SavedDishDto` mapping adds new fields |
| Functions | `PublicDishesFunction` (new) | `GET saved-dishes/public`, `GET saved-dishes/public/{familyId}/variants`, `POST saved-dishes/copy` |

The literal routes `saved-dishes/public` and `saved-dishes/copy` take priority over `saved-dishes/{id}`, as `saved-dishes/suggestions` already does. All new functions omit `[Authorize]`, so the default policy applies and guest sessions get 403 `FORBIDDEN`. The web route `/public-dishes` does not collide with `/saved-dishes/{id}`.

### Content hash

```csharp
// Canonical form, one field per line, every text value length-prefixed so values cannot run into each other.
// description | summary (trimmed, empty = absent) | duration | servings
// ingredients ordered by SortOrder: amount ("R", invariant culture) | (int)unit | trimmed name
// instructions ordered by SortOrder: trimmed text
public static string Compute(DishContent content);
```

`DishContent` carries ingredients and instructions already ordered, so the hash depends on order. Reordering therefore counts as a difference.

### Index updater

```csharp
public async Task RefreshVariantAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken)
{
    var dish = await _savedDishRepository.GetAsync(householdId, savedDishId, cancellationToken);
    if (dish?.DishFamilyId is not { } familyId)
        return;

    if (dish is { IsPublic: true, IsDeleted: false })
    {
        var content = await _contentLoader.LoadAsync(householdId, savedDishId, cancellationToken);
        var hash = DishContentHasher.Compute(content);
        var existing = await _variantRepository.GetAsync(familyId, householdId, savedDishId, cancellationToken);
        var changedAt = existing is not null && existing.ContentHash == hash
            ? existing.ChangedAt
            : DateTimeOffset.UtcNow;
        await _variantRepository.UpsertAsync(new PublicDishVariant(...), cancellationToken);
    }
    else
        await _variantRepository.DeleteAsync(familyId, householdId, savedDishId, cancellationToken);

    await RecomputeFamilyAsync(familyId, cancellationToken);
}
```

`RecomputeFamilyAsync` reads the variants partition, builds the groups, and either deletes the family row (no rows) or upserts it with the representative description of the first group, the number of distinct `HouseholdId` values, and the maximum `ChangedAt`. Concurrent refreshes by different households can interleave, but each recomputes from the full partition, so the last one wins with correct data and an interrupted one is repaired by the next change.

### Variant grouping (shared pure logic)

`VariantGrouper.Group(IReadOnlyList<PublicDishVariant> rows)` returns groups ordered by household count descending, then latest `ChangedAt` descending. Each group has `ContentHash`, `HouseholdCount` (distinct households), `LastChangedAt`, `Description`, and `VersionIndex`. `VersionIndex` is the rank of the group's earliest `FamilyJoinedAt` among all groups, so the order is independent of the display order. The first group is `IsMostUsed` only when it has strictly more households than the second, or when it is the only group with more than one household.

### Handler flows

**Publish** (`SetPublicAsync`): dish missing → `NotFound`. Dish deleted and `isPublic` true → `ValidationError`. Unpublishing a deleted dish is allowed (it only clears the flag). When `isPublic` is true and the dish has no family, set `DishFamilyId` to a new Guid and `DishFamilyJoinedAt` to now. Unpublishing never clears the family. Upsert the dish, then refresh the index.

**Copy** (`CopyAsync`):

1. Validate the optional replacement description (trim, 1 to 100 characters, no `&`, like `CreateAsync`). Failure → `ValidationError`.
2. Read the family's variant rows. Keep rows with the requested hash from other households. None → `NotFound`.
3. Take the most recently changed row, load its content from the owner's partitions, and recompute the hash. A missing dish, a hidden dish, or a different hash → `NotFound`. (The owner changed it after the index was written.)
4. Resolve the description (replacement or source). A match with any dish of the household, active or deleted, compared case-insensitively → `AlreadyExists`.
5. Write the recipe rows with new IDs (`SortOrder` is the position), then the dish row last, with `IsPublic = true`, `DishFamilyId`, `CopiedFromDishId = sourceDishId`, `DishFamilyJoinedAt = now`. Writing the dish last means a failed copy leaves only invisible orphan rows.
6. Run `ISavedDishRecordConverter`, then refresh the index. Return the new dish (201).

**Duplicate**: validate the description like create. Source missing or deleted → `NotFound`. Any dish of the household with the same description → `AlreadyExists`. When the source has no family, assign a new family ID and `DishFamilyJoinedAt = now` to the source and upsert it. Create the duplicate like a copy (content from the household's own loader, `IsPublic = false`, `CopiedFromDishId = sourceId`). Run the converter and refresh the index for both dishes.

**Replace**: target missing or deleted → `NotFound`. Resolve the group as in copy steps 2 and 3 (other households only), else `NotFound`. A description conflict with another dish of the household → `AlreadyExists` before any write. Then update the description, upsert the summary, replace all ingredients (delete old rows and their checks, insert new rows with new IDs), replace all instructions, and refresh the index once. A failure in the middle leaves a partly replaced dish. Repeating the request completes it, because every step is an overwrite.

**Own variants** (`GetOwnVariantsAsync`): dish missing or without a family → `NotFound`. Otherwise the same groups as the public variants endpoint, excluding rows of the own household, with `differsFromOwn = group.ContentHash != ownHash` where `ownHash` is computed from the dish's current content.

**`HasDifferingVariants`**: in `GetAllActiveAsync`, for each active dish with a family, `ownHash` comes from the recipe content already loaded for the list. The distinct families are read from `PublicDishVariants` in parallel. The flag is true when any row has another `HouseholdId` and a different hash. No recipe content is read for the other variants.

**Public list**: read all family rows, load the household's dishes, and drop families where the household has an active dish. Apply the optional search (case-insensitive contains on the representative description), order by `HouseholdCount` descending then `LastChangedAt` descending, then skip and take. The page token is the base64url of the next offset. A missing or invalid token starts at 0.

## API Contracts

All in `Happie.Shared/Contracts/` with `[JsonPropertyName]` (lowercase wire format) and DataAnnotations on requests.

| Type | Kind | Fields |
|---|---|---|
| `SavedDishDto` (changed) | Dto | add `isPublic` (bool), `hasDifferingVariants` (bool), both defaulting to false |
| `SetSavedDishPublicRequest` | Request | `isPublic` |
| `DuplicateSavedDishRequest` | Request | `description` (`[Required]`, `[MaxLength(100)]`) |
| `CopyPublicDishRequest` | Request | `familyId`, `contentHash` (`[Required]`), `description` (optional, `[MaxLength(100)]`) |
| `ReplaceSavedDishContentRequest` | Request | `familyId`, `contentHash` |
| `PublicDishEntryDto` | Dto | `familyId`, `description`, `householdCount`, `lastChangedAt` |
| `PublicDishPageResponse` | Response | `items`, `nextPageToken` (null on the last page) |
| `DishContentIngredientDto` | Dto | `amount`, `unit`, `name` |
| `DishContentDto` | Dto | `description`, `summary`, `cookingDurationMinutes`, `servings`, `ingredients`, `instructions` (list of text) |
| `DishVariantGroupDto` | Dto | `contentHash`, `householdCount`, `lastChangedAt`, `versionIndex`, `isMostUsed`, `differsFromOwn`, `content` |
| `DishVariantsResponse` | Response | `familyId`, `hasOwnVersion`, `groups` |

| Endpoint | Success | Errors |
|---|---|---|
| `PATCH /api/saved-dishes/{id}/publish` | 200 `SavedDishDto` | 400 bad id, 404, 422 |
| `GET /api/saved-dishes/public?search=&pageSize=&pageToken=` | 200 `PublicDishPageResponse` (`pageSize` default 20, 1 to 50) | 400 invalid `pageSize` |
| `GET /api/saved-dishes/public/{familyId}/variants` | 200 `DishVariantsResponse` | 400, 404 when no group of another household is left |
| `GET /api/saved-dishes/{id}/variants` | 200 `DishVariantsResponse` | 400, 404 |
| `POST /api/saved-dishes/copy` | 201 `SavedDishDto` | 404, 409 `DISH_ALREADY_EXISTS`, 422 |
| `POST /api/saved-dishes/{id}/duplicate` | 201 `SavedDishDto` | 404, 409 `DISH_ALREADY_EXISTS`, 422 |
| `POST /api/saved-dishes/{id}/replace` | 200 `SavedDishDto` | 404, 409 `DISH_ALREADY_EXISTS` |

No new error code is needed. Responses never contain `HouseholdId`, `SavedDishId` of another household, `DishFamilyId` of a hidden variant, or ingredient checks. The `familyId` returned is that of a family with a visible variant.

### Frontend

| Type | Description |
|---|---|
| `IPublicDishApiClient` / `PublicDishApiClient` (`Happie.Web/Http/`) | `GetPublicDishesAsync`, `GetPublicVariantsAsync`, `GetOwnVariantsAsync`, `CopyAsync`, `DuplicateAsync`, `ReplaceAsync`, `SetPublicAsync`. Direct calls, no IndexedDB. After a successful mutation the caller invokes `ICachedApiClient.RefreshSavedDishesCacheAsync()` |
| `PublicDishesPanel` (component) | Loads the first 5 entries, hides when empty or offline, shows "Show all" when `nextPageToken` is set, uses `LoadingDots` after a delay |
| `PublicDishEntry` (component) | One entry: description and "Used by N households". Shared by the panel and the page |
| `PublicDishesPage` (`/public-dishes`) | Search box and paged list with a "load more" action. No `[AllowGuests]` |
| `PublicDishCopyFlow` (service, scoped) | Shared copy flow: fetch variants, open `DishPreviewModal` for one group or `DishVariantPicker` for several, ask for a new description on a 409, copy, refresh the caches |
| `DishVariantPicker` (component, `ModalShell`) | Cards per group with "Used by N households", "Most used", "Version A/B", last-changed date, difference summary, word-level highlighting against the preselected card, swipe or prev/next, a details action, and a mode flag for copy or compare |
| `DishPreviewModal` (component, `ModalShell`) | Read-only content, household count, date, "Copy this version" and cancel, the "already have a version" hint |
| `DishCompareModal` (component, `ModalShell`) | Own version beside the chosen group with word-level highlighting, a "take over" button per `DishChange`, and "Replace my version" behind a `ConfirmModal` |
| `WordDiffer` (`Happie.Web/Domain/`, pure) | Tokenises on whitespace and computes a longest-common-subsequence diff. Returns tokens marked unchanged, added, or removed for both sides |
| `DishContentDiffer` (`Happie.Web/Domain/`, pure) | `Diff(own, other)` returns a list of `DishChange` and `Apply(own, change)` returns the new own `DishContent`. Change kinds: `Description`, `Summary`, `Duration`, `Servings`, `IngredientAdded`, `IngredientRemoved`, `IngredientChanged`, `IngredientOrder`, `InstructionAdded`, `InstructionRemoved`, `InstructionChanged`, `InstructionOrder`. Ingredients are matched by case-insensitive name. Instructions are matched by longest common subsequence, and unmatched neighbours become a change |
| `SavedDishesPage` (changed) | Publish toggle and duplicate action per dish, Compare button when `hasDifferingVariants`, the panel below the Suggestions panel, and removal of `SavedDishes_ExplanationFuture` |
| Dish edit view (`DishDetailsPage`, changed) | Compare button when the dish has differing variants |

Take-over applies one `DishChange` and saves it through the existing endpoints: `PUT /api/saved-dishes/{id}` for the description, the summary `PUT`, the ingredients `PUT` with the full new list (new IDs for added items), or the instructions `PUT`. All of these refresh the index in the backend. After a take-over the modal reloads the own version and calls the own variants endpoint again.

Offline, `PublicDishesPanel` renders nothing and every action of this feature (publish, duplicate, compare, preview, copy, replace, take over) is disabled with the existing "requires internet" message.

### Localization

All new text uses `IStringLocalizer<AppStrings>` with `PublicDishes_*`, `DishVariantPicker_*`, `DishPreview_*`, and `DishCompare_*` keys in `AppStrings.resx` (Dutch) and `AppStrings.en.resx`. `SavedDishes_ExplanationFuture` is removed from both files. `SavedDishes_ExplanationCurrent` is extended with a sentence about sharing if it does not mention it yet. The page title stays `Happie`.

## Data Models

### Saved dish (`SavedDishes`, partition `{HouseholdId}`, row `{SavedDishId}`)

| Property | Type | Notes |
|---|---|---|
| `IsPublic` | bool | Default false. Existing rows read as false |
| `DishFamilyId` | Guid? | Null until the first copy or duplicate. Never cleared |
| `CopiedFromDishId` | Guid? | Provenance only |
| `DishFamilyJoinedAt` | DateTimeOffset | Non-nullable on the entity, `default` means "not set", the mapper turns it into null |

### `PublicDishFamilies`

| Entity | PartitionKey | RowKey |
|---|---|---|
| `PublicDishFamilyEntity` | `"families"` | `{DishFamilyId}` |

Properties: `Description` (string), `HouseholdCount` (int), `LastChangedAt` (DateTimeOffset).

### `PublicDishVariants`

| Entity | PartitionKey | RowKey |
|---|---|---|
| `PublicDishVariantEntity` | `{DishFamilyId}` | `{HouseholdId}_{SavedDishId}` |

Properties: `Description` (string), `ContentHash` (string), `ChangedAt` (DateTimeOffset), `FamilyJoinedAt` (DateTimeOffset).

### Steering and registration updates

`entity-conventions.md` gets rows for both entities, both repositories, and both mappers. `Program.cs` registers the new mappers, repositories, `IDishContentLoader`, `IPublicDishIndexUpdater`, `ISavedDishRecordConverter`, and `IPublicDishHandler` as singletons (mappers before repositories). `project-context.md` gets `PublicDishesPage` in the pages table and the new components in the component table. `domain-rules.md` gets a "Public Dishes" section. Both screenshot manifests get the panel with entries, the panel with "Show all", `PublicDishesPage`, the picker, the preview, and the compare modal. `ScreenshotDataReset` gets the two new tables.

## Error Handling

| Situation | Behavior |
|---|---|
| Publish a deleted dish | 422 `VALIDATION_ERROR` |
| Dish, family, or group not found, or group is own or hidden | 404 `NOT_FOUND` |
| Copy, duplicate, or replace gives a description that another dish of the household already has (active or deleted, case-insensitive) | 409 `DISH_ALREADY_EXISTS`. The copy flow then asks for a different description |
| Description empty, over 100 characters, or containing `&` | 422 `VALIDATION_ERROR` |
| Owner changed a variant after the index was written (hash mismatch) | 404. The client reloads the variants and shows a localized "this version is no longer available" message |
| Index refresh throws | Exception propagates (500). Source data stays. A retry repairs the index |
| Guest session | 403 `FORBIDDEN` from the default policy |
| Offline, network failure, or server error in the UI | Localized error message, input preserved, the entry stays visible |

## Testing Strategy

Property-based tests use FsCheck with at least 100 iterations, tagged `// Feature: public-dishes, Property {N}: {text}`. Handler properties run against in-memory fake repositories so a reference model can be compared. Example, edge-case, and UI tests use xUnit and bUnit. Integration tests run against Azurite. Read `testing-conventions.md` and `bunit-testing.md` before writing tests.

| Area | Test type |
|---|---|
| Hasher, grouper, differ, word differ, index updater, handlers, mappers | Property tests (below) |
| Publish 404 and 422, copy 404, duplicate 404, replace conflict without writes, index failure leaves source, hash mismatch | Edge-case unit tests |
| Defaults of `IsPublic`, copy public and duplicate private, copy has no checks, call counts of `hasDifferingVariants` and the public list, guest 403, no `AllowGuests` on new functions and page, no public data in IndexedDB, resx key parity, DTO has no id fields | Example unit tests |
| Panel, entry, page, picker, preview, compare modal, offline states, loading states, removed "coming soon" line | bUnit component tests |
| Repositories and index maintenance end to end, content loaded from owner partitions | Azurite integration tests |
| Screenshot manifests, removed resx and CSS, prompt file removal | Smoke checks |

## Correctness Properties

*A property is a statement that holds for all valid inputs. Each one below is implemented by one property-based test.*

### Property 1: Publish round trip
*For any* active dish (with or without a family) and any sequence of publish and unpublish calls, the stored `IsPublic` equals the last requested value, and publishing again after unpublishing restores the same variant row (same hash) and family row.
**Validates: Requirements 1.3, 3.4**

### Property 2: Family link assignment and stability
*For any* dish without a family, publishing it assigns a non-null `DishFamilyId` and `DishFamilyJoinedAt`, while a plain create never produces a family and unpublishing never clears one. *For any* dish (with or without a family) and any copy or duplicate, the new dish and the source share one non-null `DishFamilyId`, equal to the source's previous family when it had one. *For any* later sequence of publish, unpublish, delete, reactivate, rename, and recipe operations, the `DishFamilyId` of every dish stays the same.
**Validates: Requirements 2.2, 2.3, 2.4, 2.5**

### Property 3: Index equals a rebuild from the source
*For any* sequence of operations (create, rename, delete, reactivate, publish, unpublish, copy, duplicate, replace, summary, ingredient, and instruction edits) across several households, the index tables equal the tables rebuilt from the source data: a variant row exists exactly for each dish with a family that is public and not deleted, each family row has `HouseholdCount` equal to the number of distinct households among its variant rows, and a family row exists exactly when it has at least one variant row. Running a refresh a second time changes nothing.
**Validates: Requirements 1.6, 3.1, 9.7, 9.8, 9.9, 9.10, 9.11**

### Property 4: Content hash identity
*For any* two dish contents, the hash is equal when the descriptions, summaries, durations, servings, ingredients (amount, unit, trimmed name, order), and instructions (trimmed text, order) are equal, regardless of entity IDs and ingredient checks. The hash differs when any of those values differs.
**Validates: Requirements 9.6**

### Property 5: Copy fidelity
*For any* source dish with content, the copy's content hash equals the source's hash, every ingredient and instruction ID of the copy is different from the source's IDs, the copy has no ingredient checks, and the source's stored data is unchanged.
**Validates: Requirements 4.1, 4.2, 4.9, 6.2**

### Property 6: No propagation between variants
*For any* family and any edit, rename, publish, or delete of one variant, the stored content and flags of every other variant stay unchanged.
**Validates: Requirements 1.7, 4.10, 8.7**

### Property 7: Description rules for copy, duplicate, and replace
*For any* household with dishes and any candidate description, copy, duplicate, and replace fail with `DISH_ALREADY_EXISTS` and write nothing exactly when the trimmed candidate equals, ignoring case, the description of another dish of the household (active or deleted). Duplicate also fails with `VALIDATION_ERROR` exactly when the trimmed candidate is empty or longer than 100 characters.
**Validates: Requirements 4.6, 6.6, 6.7, 8.8**

### Property 8: Variant grouping and ordering
*For any* set of variant rows of a family, the groups partition the rows, all rows in a group share one hash, `householdCount` equals the number of distinct households in the group, the groups are ordered by `householdCount` descending then `lastChangedAt` descending, and `versionIndex` values are unique and ordered by the earliest `FamilyJoinedAt` of each group.
**Validates: Requirements 5.3, 5.4, 5.6, 5.9**

### Property 9: `HasDifferingVariants` equals the reference model
*For any* households holding variants of a family in any visibility state, a dish has `hasDifferingVariants` exactly when it has a family and at least one visible variant of another household has a different hash than the dish's own hash. Hidden variants and variants of the own household never set it, and exchanging the roles of two households keeps the result symmetric.
**Validates: Requirements 3.5, 6.9, 7.1, 7.4**

### Property 10: Public list contains exactly the missing families, ordered and paged
*For any* index and household, the concatenation of all pages equals the full list of families where the household has no active dish, filtered by a case-insensitive contains on the description when a search text is given, ordered by `householdCount` descending then `lastChangedAt` descending. Pages are disjoint, each page has at most `pageSize` items, and `nextPageToken` is null exactly on the last page.
**Validates: Requirements 10.3, 10.4, 10.6, 11.2, 11.3, 11.4**

### Property 11: Variants responses contain content and no foreign identifiers
*For any* data, each returned group's content equals the current content of its owning household's dish, and the serialized public list and variants responses contain no `HouseholdId`, no `SavedDishId` of another household, no `DishFamilyId` of a hidden variant, and no ingredient check.
**Validates: Requirements 2.7, 7.8, 13.3, 13.4, 17.6**

### Property 12: Word diff reconstructs both sides
*For any* two texts, the diff marks tokens so that joining the unchanged and removed tokens in order gives the first text and joining the unchanged and added tokens gives the second text. The diff of a text with itself has no added or removed tokens.
**Validates: Requirements 5.11, 7.7**

### Property 13: Take-over convergence
*For any* own content and other content, applying every `DishChange` of `Diff(own, other)` in any order yields a content with the same hash as `other`. Applying one change alters only the part that change describes. `Diff(x, x)` is empty, and applying a change a second time leaves the content unchanged.
**Validates: Requirements 8.5**

### Property 14: Replace result
*For any* target dish and group of another household, after replace the target's hash equals the group's hash and the target's `IsPublic`, family, and household are unchanged.
**Validates: Requirements 8.3, 8.6**

### Property 15: Entity mapper round trip
*For any* `SavedDish`, `PublicDishFamily`, and `PublicDishVariant`, `ToModel(ToEntity(x))` equals `x`, and the entities use the partition and row keys of the data model tables.
**Validates: Requirements 2.1, 9.2, 9.4**
