# Implementation Plan: Public Dishes

## Overview

The plan builds the backend first (data model, index, handlers, endpoints), then the pure client logic (diffing), then the UI, and ends with documentation, screenshots, and cleanup. All code is C#. Before touching a file, read the matching steering file (`api-conventions.md`, `entity-conventions.md`, `domain-rules.md`, `ui-conventions.md`, `i18n-conventions.md`, `loading-strategy.md`, `testing-conventions.md`, `bunit-testing.md`, `screenshot-comparison.md`). Property tests use FsCheck with at least 100 iterations and the tag `// Feature: public-dishes, Property {N}: {text}`.

## Tasks

- [x] 1. Extend the data model and add the index tables
  - [x] 1.1 Extend `SavedDish`, `SavedDishEntity`, and `SavedDishMapper`
    - Add `IsPublic`, `DishFamilyId`, `CopiedFromDishId`, `DishFamilyJoinedAt`, and `HasDifferingVariants` to the domain record with defaults, appended after `HasContent`
    - Add the four stored properties to the entity (non-nullable `DateTimeOffset` with `default` as "not set") and map them, turning `default` into null
    - Existing rows must read as private with no family
    - _Requirements: 1.1, 2.1_
  - [x] 1.2 Add the new domain types
    - `PublicDishFamily`, `PublicDishVariant`, `DishContent`, `DishContentIngredient` in `Happie.Api/Domain/`, one type per file
    - _Requirements: 9.2, 9.4_
  - [x] 1.3 Add entities, mappers, and repositories for the two index tables
    - `PublicDishFamilyEntity` (partition `"families"`, row `{DishFamilyId}`) and `PublicDishVariantEntity` (partition `{DishFamilyId}`, row `{HouseholdId}_{SavedDishId}`) with their mappers and repositories (`IPublicDishFamilyRepository`, `IPublicDishVariantRepository`)
    - Register mappers, then repositories, in `Program.cs`
    - No repository method queries `SavedDishes` across households
    - _Requirements: 9.1, 9.2, 9.3, 9.4, 9.5_
  - [x] 1.4 Write property test for the entity mapper round trip
    - **Property 15: Entity mapper round trip**
    - **Validates: Requirements 2.1, 9.2, 9.4**

- [x] 2. Implement hashing, content loading, grouping, and the index updater
  - [x] 2.1 Implement `DishContentHasher`
    - Static, pure SHA-256 over the canonical form of the design (length-prefixed values, summary trimmed with empty as absent, ingredients and instructions in `SortOrder`, IDs and checks excluded)
    - _Requirements: 9.6_
  - [x] 2.2 Write property test for the content hash
    - **Property 4: Content hash identity**
    - **Validates: Requirements 9.6**
  - [x] 2.3 Implement `IDishContentLoader` / `DishContentLoader`
    - Reads the dish, summary, ingredients, and instructions of one household and returns ordered `DishContent` without IDs and checks
    - _Requirements: 7.11, 9.12_
  - [x] 2.4 Implement `VariantGrouper`
    - Groups variant rows by hash with distinct-household counts, ordering by households then last change, `VersionIndex` by earliest `FamilyJoinedAt`, and the `IsMostUsed` rule of the design
    - _Requirements: 5.3, 5.4, 5.6, 5.7, 5.9_
  - [x] 2.5 Write property test for variant grouping and ordering
    - **Property 8: Variant grouping and ordering**
    - **Validates: Requirements 5.3, 5.4, 5.6, 5.9**
  - [x] 2.6 Implement `IPublicDishIndexUpdater` / `PublicDishIndexUpdater`
    - `RefreshVariantAsync` upserts or deletes the variant row (keeping `ChangedAt` when the hash is unchanged) and recomputes the family row from the variants partition, deleting it when no row is left
    - No-op for dishes without a family. Exceptions propagate. Register in `Program.cs`
    - _Requirements: 9.7, 9.8, 9.9, 9.10, 9.13_
  - [x] 2.7 Write unit tests for the index updater edge cases
    - Failure after the source write leaves the source intact, and a second refresh changes nothing
    - _Requirements: 9.10, 9.13_

- [x] 3. Hook the index into the existing handlers
  - [x] 3.1 Extract `ISavedDishRecordConverter` / `SavedDishRecordConverter`
    - Move `ConvertMatchingDishRecordsAsync` out of `SavedDishHandler` without changing behavior, inject it, and keep the existing handler tests green
    - _Requirements: 4.14, 6.10_
  - [x] 3.2 Call the index updater from `SavedDishHandler` and `RecipeHandler`
    - `SavedDishHandler`: after create, reactivate, update, and delete
    - `RecipeHandler`: after successful summary, ingredients, and instructions updates (not after check updates)
    - _Requirements: 3.3, 9.7, 9.11_

- [x] 4. Implement the backend operations
  - [x] 4.1 Create in-memory fake repositories and a reference model for property tests
    - Fakes for the saved dish, recipe, link, record, and index repositories in `Happie.Api.Tests`, one type per file, plus a rebuild-from-source function that produces the expected index
    - _Requirements: 9.7_
  - [x] 4.2 Add the shared contracts
    - `SetSavedDishPublicRequest`, `DuplicateSavedDishRequest`, `CopyPublicDishRequest`, `ReplaceSavedDishContentRequest`, `PublicDishEntryDto`, `PublicDishPageResponse`, `DishContentIngredientDto`, `DishContentDto`, `DishVariantGroupDto`, `DishVariantsResponse`, and `isPublic` and `hasDifferingVariants` on `SavedDishDto`, with DataAnnotations
    - _Requirements: 1.8, 13.2, 14.2_
  - [x] 4.3 Implement publish and unpublish
    - `ISavedDishHandler.SetPublicAsync` with result and outcome types, then the `PATCH saved-dishes/{id}/publish` function
    - _Requirements: 1.3, 1.4, 1.5, 1.6, 1.7, 3.4_
  - [x] 4.4 Write property test for the publish round trip
    - **Property 1: Publish round trip**
    - **Validates: Requirements 1.3, 3.4**
  - [x] 4.5 Implement duplicate
    - `ISavedDishHandler.DuplicateAsync` (private by default, family assignment for both dishes, description rules, converter) and the `POST saved-dishes/{id}/duplicate` function
    - _Requirements: 2.2, 2.3, 6.2, 6.3, 6.4, 6.6, 6.7, 6.8, 6.10_
  - [x] 4.6 Implement `IPublicDishHandler` variants and copy
    - `GetVariantsAsync` (groups with content, other households only, `hasOwnVersion`) and `CopyAsync` (steps 1 to 6 of the design, dish row written last, public by default, `CopiedFromDishId`, converter, index refresh)
    - _Requirements: 2.2, 2.3, 4.1, 4.2, 4.3, 4.4, 4.5, 4.6, 4.7, 4.8, 4.9, 4.14, 7.8, 17.6, 17.7_
  - [x] 4.7 Implement the public list
    - `GetPublicDishesAsync` reads the family partition and the own dishes, filters Missing_Families, applies search and ordering, and returns offset-token pages
    - _Requirements: 10.3, 10.4, 10.6, 10.14, 11.2, 11.3, 11.4_
  - [x] 4.8 Implement own variants, replace, and `HasDifferingVariants`
    - `GetOwnVariantsAsync` with `differsFromOwn`, `ReplaceContentAsync` (conflict check before any write, overwrite steps, one index refresh), and the flag in `GetAllActiveAsync` using one parallel partition read per distinct family and the already loaded recipe content
    - _Requirements: 7.1, 7.8, 7.9, 7.10, 7.12, 8.3, 8.6, 8.8_
  - [x] 4.9 Add the functions and wire the endpoints
    - New `PublicDishesFunction` (`GET saved-dishes/public`, `GET saved-dishes/public/{familyId}/variants`, `POST saved-dishes/copy`), the new `SavedDishesFunction` endpoints (`{id}/replace`, `{id}/variants`), and the extended `SavedDishDto` mapping
    - No `[Authorize]` attribute, so the default policy applies and guests get 403. Use `RequestValidator`, `RouteParser`, and `ApiErrorResponse` with `ApiErrorCodes`. Register `IPublicDishHandler`
    - _Requirements: 4.1, 7.8, 11.8, 11.9, 14.2, 14.3, 14.4, 14.5_
  - [x] 4.10 Write property test for family link assignment and stability
    - **Property 2: Family link assignment and stability**
    - **Validates: Requirements 2.2, 2.3, 2.4, 2.5**
  - [x] 4.11 Write property test for index equality with the rebuilt source
    - **Property 3: Index equals a rebuild from the source**
    - **Validates: Requirements 1.6, 3.1, 9.7, 9.8, 9.9, 9.10, 9.11**
  - [x] 4.12 Write property test for copy fidelity
    - **Property 5: Copy fidelity**
    - **Validates: Requirements 4.1, 4.2, 4.9, 6.2**
  - [x] 4.13 Write property test for no propagation between variants
    - **Property 6: No propagation between variants**
    - **Validates: Requirements 1.7, 4.10, 8.7**
  - [x] 4.14 Write property test for the description rules
    - **Property 7: Description rules for copy, duplicate, and replace**
    - **Validates: Requirements 4.6, 6.6, 6.7, 8.8**
  - [x] 4.15 Write property test for `HasDifferingVariants`
    - **Property 9: `HasDifferingVariants` equals the reference model**
    - **Validates: Requirements 3.5, 6.9, 7.1, 7.4**
  - [x] 4.16 Write property test for the public list
    - **Property 10: Public list contains exactly the missing families, ordered and paged**
    - **Validates: Requirements 10.3, 10.4, 10.6, 11.2, 11.3, 11.4**
  - [x] 4.17 Write property test for the variants responses
    - **Property 11: Variants responses contain content and no foreign identifiers**
    - **Validates: Requirements 2.7, 7.8, 13.3, 13.4, 17.6**
  - [x] 4.18 Write property test for replace
    - **Property 14: Replace result**
    - **Validates: Requirements 8.3, 8.6**
  - [x] 4.19 Write unit tests for edge cases and examples
    - Publish 404 and 422, copy 404 (own, hidden, hash mismatch), duplicate 404, replace conflict without writes, copy defaults (public, no checks, `CopiedFromDishId`), duplicate private, call counts for `HasDifferingVariants` and the public list, functions have no `AllowGuests` policy, DTOs have no identifier fields
    - _Requirements: 1.4, 1.5, 4.3, 4.4, 4.5, 4.8, 6.4, 6.8, 7.9, 7.10, 7.12, 8.8, 10.14, 11.8, 13.2_

- [x] 5. Checkpoint: backend
  - Ensure all tests pass, ask the user if questions arise.

- [x] 6. Implement the client diff logic and API client
  - [x] 6.1 Implement `WordDiffer`
    - Pure longest-common-subsequence diff on whitespace tokens in `Happie.Web/Domain/`
    - _Requirements: 5.11, 7.7_
  - [x] 6.2 Write property test for the word diff
    - **Property 12: Word diff reconstructs both sides**
    - **Validates: Requirements 5.11, 7.7**
  - [x] 6.3 Implement `DishContentDiffer`
    - `Diff(own, other)` returning `DishChange` items of all kinds in the design, and `Apply(own, change)` returning new content, including the ordering changes so applying all changes reproduces the hash of `other`
    - _Requirements: 7.7, 8.4, 8.5_
  - [x] 6.4 Write property test for take-over convergence
    - **Property 13: Take-over convergence**
    - **Validates: Requirements 8.5**
  - [x] 6.5 Implement `IPublicDishApiClient` / `PublicDishApiClient`
    - Direct HTTP calls for the seven operations, no IndexedDB use, and refresh of the saved dishes cache after successful mutations through `ICachedApiClient.RefreshSavedDishesCacheAsync`
    - _Requirements: 12.1_

- [x] 7. Implement the UI
  - [x] 7.1 Add the localization keys
    - `PublicDishes_*`, `DishVariantPicker_*`, `DishPreview_*`, `DishCompare_*` in `AppStrings.resx` and `AppStrings.en.resx`, and the sharing sentence in `SavedDishes_ExplanationCurrent` when it is missing
    - _Requirements: 14.1, 15.4_
  - [x] 7.2 Build `DishPreviewModal`
    - On `ModalShell`: description, summary, duration, servings, ingredients, instructions (each only when present), household count, last-changed date, "Copy this version", cancel, the "already have a version" hint, and `LoadingDots` after a delay
    - _Requirements: 4.12, 17.1, 17.2, 17.3, 17.4, 17.5, 17.9_
  - [x] 7.3 Build `DishVariantPicker`
    - On `ModalShell`: group cards with household count, "Most used", "Version A/B", date, difference summary, word-level highlighting against the preselected card, tap, swipe, prev/next, a details action that opens the preview, copy and compare modes, and no household names or IDs
    - _Requirements: 4.12, 5.6, 5.7, 5.8, 5.9, 5.10, 5.11, 5.12, 5.13, 5.14, 5.15, 7.5_
  - [x] 7.4 Build `PublicDishCopyFlow`
    - Scoped service: fetch variants, open the preview for one group or the picker for several, ask for a different description on a 409, call copy, refresh the caches, and surface errors
    - _Requirements: 4.6, 4.11, 5.1, 5.2, 5.13, 10.7, 10.8, 10.12, 10.13_
  - [x] 7.5 Build `PublicDishEntry` and `PublicDishesPanel`
    - Up to 5 entries ("Used by N households"), "Show all" link when `nextPageToken` is set, hidden when empty or offline, `LoadingDots` after a delay per `loading-strategy.md`
    - _Requirements: 10.1, 10.4, 10.5, 10.9, 10.10, 10.11, 12.2_
  - [x] 7.6 Build `PublicDishesPage` at `/public-dishes`
    - `<PageTitle>Happie</PageTitle>`, no `[AllowGuests]`, search box, paged list with "load more", the same entry and copy flow, offline handling
    - _Requirements: 11.1, 11.2, 11.3, 11.4, 11.5, 11.6, 11.7, 12.3_
  - [x] 7.7 Build `DishCompareModal`
    - On `ModalShell`: own version beside the chosen group with word-level highlighting, a "take over" button per `DishChange` that saves through the existing endpoints, "Replace my version" behind `ConfirmModal`, and a refresh of the modal and the compare state after every change
    - _Requirements: 7.6, 7.7, 8.1, 8.2, 8.3, 8.4, 8.5, 8.8, 8.9_
  - [x] 7.8 Update `SavedDishesPage` and the dish edit view
    - Publish toggle and duplicate action per dish (with a description prompt prefilled with the source), Compare button when `hasDifferingVariants` (page and `DishDetailsPage`), the panel below the Suggestions panel, offline disabling, and removal of the `SavedDishes_ExplanationFuture` paragraph, resx entries, and the `.saved-dishes-page__info-text--future` CSS rule
    - _Requirements: 1.2, 6.1, 6.5, 7.2, 7.3, 7.5, 10.1, 10.2, 12.3, 15.1, 15.2, 15.3_
  - [x] 7.9 Write bUnit component tests
    - Panel states (entries, "Show all", hidden, offline, loading), page search and paging, picker and preview content, compare modal actions, publish toggle, duplicate prompt, Compare button visibility, removed "coming soon" line, resx key parity for Dutch and English
    - _Requirements: 1.2, 5.10, 7.2, 7.3, 10.5, 10.9, 10.10, 12.2, 12.3, 14.1, 15.1_

- [x] 8. Checkpoint: UI
  - Ensure all tests pass, ask the user if questions arise.

- [x] 9. Documentation, screenshots, integration tests, and cleanup
  - [x] 9.1 Update the steering files
    - `entity-conventions.md` (entities, repositories, mappers, key table), `project-context.md` (page and component tables), and a "Public Dishes" section in `domain-rules.md`
    - _Requirements: 11.10, 11.11_
  - [x] 9.2 Update both screenshot manifests and the data reset
    - Add the panel with entries, the panel with "Show all", `PublicDishesPage`, the variant picker, the preview, and the compare modal, remove the "coming soon" line, and add the two new tables to `ScreenshotDataReset`. Follow `screenshot-comparison.md`
    - _Requirements: 15.5, 16.1, 17.11_
  - [x] 9.3 Write Azurite integration tests
    - Repositories for both index tables, index maintenance across publish, edit, and delete, and loading group content from the owning household's partitions
    - _Requirements: 7.11, 9.2, 9.4, 9.7, 9.12_
  - [x] 9.4 Remove the prompt file
    - Delete `.kiro/specs/feature-prompts/prompt-public-dishes.md` and any reference to it. Do this only after the feature is implemented
    - _Requirements: 15.6_

- [x] 10. Final checkpoint
  - Ensure all tests pass, ask the user if questions arise.

- [x] 11. Follow-up changes from manual testing
  - [x] 11.1 Move publish, duplicate, and compare to the dish details page
    - Remove the publish, duplicate, and compare buttons from the `SavedDishesPage` rows (Edit, Statistics, and Delete stay; no overflow menu)
    - On `DishDetailsPage`, add a "Share with other households" toggle switch with the help line "Other households can see this dish and copy it." while on; turning it on asks for confirmation in a `ConfirmModal` that explains what other households see, turning it off needs no confirmation
    - Move the duplicate action and the Compare button to `DishDetailsPage`, and replace the compare icon (currently looks like a fullscreen icon) with an icon that reads as "compare versions"
    - Update the bUnit tests, steering files, and resx keys (both languages)
    - _Requirements: 1.2, 6.1, 7.2, 7.3_
  - [x] 11.2 Clarify the compare modal, copy navigation, and the public dishes page
    - Add a sentence to `DishCompareModal` saying "their version" is a copy of the same dish in another household
    - Make take-over of a removed ingredient or instruction understandable: the button under "my version" removes the item because their version does not have it, so label and mark it as such
    - After a successful copy from `PublicDishesPanel` or `PublicDishesPage`, navigate to the new dish's details page
    - On `PublicDishesPage`, add a line under the heading saying it lists dishes other households share that you don't have yet, use the same wording in the empty state, and add an explanation at the bottom that dishes can be shared between households by making them public
    - Update the bUnit tests and resx keys (both languages)
    - _Requirements: 4.11, 7.6, 7.7, 8.4, 11.1_
  - [x] 11.3 Seed local test data for public dishes
    - Extend `seed-local.csx` with other households that publish more than 20 dishes the test household doesn't have (so "Load more" shows), and one dish of the test household that has differing versions in at least two other households (so the compare flow shows the variant picker). Index rows must match the real content hashes
  - [x] 11.4 Update the screenshot states and capture a focused set
    - Update the manifests and drivers for the changed states, then capture a `focused` before/after set for the saved dishes, dish details, compare, and public dishes states per `screenshot-comparison.md`
  - [x] 11.6 Dish details page: share switch without confirmation and an overflow menu
    - Remove the share confirmation (and its resx keys and screenshot state); the switch saves directly
    - Move Rename, Duplicate, and Compare into a `⋯` `OverflowMenu` in the title panel; show a dot on the `⋯` button when the dish has differing variants
    - Use "share" wording consistently
    - _Requirements: 1.2, 6.1, 7.2, 7.3_
  - [x] 11.7 Public dishes page and preview modal design
    - Replace the intro line with an info icon next to the title that shows the explanation, like the statistics charts do
    - Give the bottom note the same styling as the explanation sections on other pages, with "share" wording
    - Redesign `DishPreviewModal` so the section headers stand out from their content, following the app's design
    - _Requirements: 11.1, 17.1_
  - [x] 11.8 Compare modal layout and save as a new dish
    - On narrow screens, show one list where each value has a colored side bar for mine or theirs, and show a field once when both versions are equal; keep side by side on desktop with a wider modal and the same color bars
    - Remove the footer Close button, and add a "Save as new dish" action next to "Replace my version" that copies their version as a new dish with a description prompt, then opens it
    - _Requirements: 7.6, 7.7, 8.1, 4.1_
  - [x] 11.9 Update the screenshot states and capture a focused round 2 set
    - Capture label `round2` with mode `focused` and build the index with labels `after,round2`
  - [x] 11.10 Round 3 tweaks and a focused round 3 set
    - Remove the info button on `PublicDishesPage` and move its message into the bottom note, which says to share "with the switch at the top of the dish's page"
    - Remove the share help line on `DishDetailsPage` and the dot on the `⋯` button
    - Rename "My version" / "Mine" to "Our version" / "Ours" in the compare modal
    - Remove the color bars from the desktop side-by-side compare layout, keep them on mobile
    - Capture label `round3` with mode `focused` and build the index with labels `round2,round3`
  - [x] 11.5 Checkpoint: follow-up
    - Ensure all tests pass, ask the user if questions arise.

- [x] 12. Second follow-up round
  - [x] 12.1 Make the compare modal actions clearer
    - Rename "Save as new dish" to "Save theirs as new dish"
    - Make it clear that each take-over saves right away and that the footer buttons act on the whole dish, not on the take-overs
    - _Requirements: 7.6, 8.1, 8.4_
  - [x] 12.2 Screenshot tooling: skip option and dialog-only comparison
    - Add a `skip` option to the mode question in `screenshot-comparison.md`
    - Compare modal states on the dialog area only, so a different background behind an identical dialog does not count as changed
  - [x] 12.3 Fix the build warnings
    - Update `Microsoft.Extensions.Validation` past the advisory GHSA-rqwp-67g9-2w53, and fix `CS8613` in `FakeInvocationFeatures.cs`
  - [x] 12.4 Capture a focused round 4 set
    - Capture label `round4` with mode `focused` for the compare modal states and build the index with labels `round3,round4`
  - [x] 12.5 Checkpoint: second follow-up
    - Ensure all tests pass, ask the user if questions arise.
  - [x] 12.6 Compare modal: remove the take-over note and hide the footer when nothing differs
    - Remove the "Take over, Add and Remove save that change right away" note and its resx key
    - When no difference is left, hide the footer with "Save theirs as new dish" and "Replace ours with theirs"
    - Screenshots skipped by the user
    - _Requirements: 7.6, 8.1_

## Task Dependency Graph

```json
{
  "waves": [
    { "id": 0, "tasks": ["1.1", "1.2"] },
    { "id": 1, "tasks": ["1.3", "2.1", "2.4", "3.1"] },
    { "id": 2, "tasks": ["1.4", "2.2", "2.3", "2.5", "4.1", "4.2"] },
    { "id": 3, "tasks": ["2.6"] },
    { "id": 4, "tasks": ["2.7", "3.2"] },
    { "id": 5, "tasks": ["4.3", "4.5", "4.6", "4.7", "4.8"] },
    { "id": 6, "tasks": ["4.9", "4.4"] },
    { "id": 7, "tasks": ["4.10", "4.11", "4.12", "4.13", "4.14", "4.15", "4.16", "4.17", "4.18", "4.19"] },
    { "id": 8, "tasks": ["5"] },
    { "id": 9, "tasks": ["6.1", "6.5", "7.1"] },
    { "id": 10, "tasks": ["6.2", "6.3"] },
    { "id": 11, "tasks": ["6.4", "7.2", "7.3"] },
    { "id": 12, "tasks": ["7.4", "7.7"] },
    { "id": 13, "tasks": ["7.5", "7.6"] },
    { "id": 14, "tasks": ["7.8"] },
    { "id": 15, "tasks": ["7.9", "9.1", "9.3"] },
    { "id": 16, "tasks": ["8"] },
    { "id": 17, "tasks": ["9.2"] },
    { "id": 18, "tasks": ["9.4"] },
    { "id": 19, "tasks": ["10"] },
    { "id": 20, "tasks": ["11.1"] },
    { "id": 21, "tasks": ["11.2"] },
    { "id": 22, "tasks": ["11.3"] },
    { "id": 23, "tasks": ["11.4"] },
    { "id": 24, "tasks": ["11.6", "11.7", "11.8"] },
    { "id": 25, "tasks": ["11.9"] },
    { "id": 26, "tasks": ["11.10"] },
    { "id": 27, "tasks": ["11.5"] },
    { "id": 28, "tasks": ["12.1", "12.2", "12.3"] },
    { "id": 29, "tasks": ["12.4"] },
    { "id": 30, "tasks": ["12.5"] },
    { "id": 31, "tasks": ["12.6"] }
  ]
}
```

## Notes

- Tasks marked with `*` are optional (tests) and can be skipped for a faster first version, but the property tests cover the core correctness rules of the design.
- Each task references the requirements it satisfies for traceability.
- Property tests use FsCheck with at least 100 iterations and the tag `// Feature: public-dishes, Property {N}: {text}`.
- Task 9.4 (removing the prompt file) runs only after the feature is implemented.
- Checkpoints (tasks 5, 8, and 10) are the points to run all tests and ask the user questions.
