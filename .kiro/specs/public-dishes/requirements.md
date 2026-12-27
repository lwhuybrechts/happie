# Requirements Document

## Introduction

The Public Dishes feature lets a housemate publish a Saved_Dish so that other households can discover and copy it. A copy is an independent Saved_Dish in the receiving household that stays linked to the original through a Dish_Family. Changes never propagate automatically. A housemate can instead compare their version with the visible variants of other households and take over the differences they like. A housemate can also duplicate their own dish to create a private variant.

The feature adds a "Public dishes" panel to the SavedDishesPage, a PublicDishesPage with the full list, a variant picker, and a compare modal. Cross-household reads go through two derived index tables so that every read touches one partition. Household names are never shown or returned.

This spec is derived from a feature prompt that has since been removed. The open point in that prompt (scope of the diff) is resolved as follows: the compared content is the description, the recipe summary (summary text, cooking duration, servings), the ingredients, and the cooking instructions. Household-specific data such as ingredient checks is not compared or copied.

## Glossary

- **App**: The Happie Progressive Web App (Blazor WebAssembly frontend).
- **API**: The Happie Azure Functions backend.
- **Saved_Dish**: A reusable dish of a household with a description, an `IsDeleted` flag, and optional recipe content. Saved dishes are only soft-deleted, never physically deleted.
- **Saved_Dishes_Page**: The existing page at route `/saved-dishes` that lists and manages the saved dishes of the household.
- **Explanation_Section**: The existing explanation block at the bottom of the Saved_Dishes_Page.
- **Recipe_Content**: The recipe data of a Saved_Dish: recipe summary (summary text, cooking duration, servings), ingredients, and cooking instructions.
- **Dish_Content**: The description of a Saved_Dish together with its Recipe_Content. Ingredient checks are not part of Dish_Content.
- **IsPublic**: A boolean flag on a Saved_Dish, default false, that marks the dish as shared with other households.
- **Dish_Family**: A set of Saved_Dishes linked through a shared `DishFamilyId` (Guid). All members are equal variants, there is no special original. A Saved_Dish gets a family when it is first published, copied, or duplicated.
- **Variant**: A Saved_Dish that belongs to a Dish_Family.
- **Visible_Variant**: A Variant with `IsPublic` true and `IsDeleted` false.
- **Hidden_Variant**: A Variant that is not a Visible_Variant. It keeps its family link.
- **Copy**: The creation of a new Saved_Dish in the receiving household from a Visible_Variant of another household.
- **Duplicate**: The creation of a new Saved_Dish in the same household from one of its own active Saved_Dishes.
- **Content_Hash**: A hash over the Dish_Content of a Variant, used to group identical variants and to detect differences without loading recipe content.
- **Variant_Group**: A set of Visible_Variants with the same Content_Hash, presented as one card. Identical variants of the same household count as one household.
- **PublicDishFamilies_Table**: Derived index table with PartitionKey a fixed value and RowKey `{DishFamilyId}`. It holds one row per family that has at least one Visible_Variant, with a representative description, the number of households with a Visible_Variant, and the last-changed time.
- **PublicDishVariants_Table**: Derived index table with PartitionKey `{DishFamilyId}` and RowKey `{HouseholdId}_{SavedDishId}`. It holds one row per Visible_Variant, with the description and the Content_Hash.
- **Index_Tables**: The PublicDishFamilies_Table and the PublicDishVariants_Table together. They are derived data. The household tables stay the source of truth.
- **Public_Dishes_Panel**: The panel on the SavedDishesPage, directly below the Suggestions_Section, listing public families the household does not have yet.
- **Suggestions_Section**: The existing household-local suggestions panel on the SavedDishesPage.
- **Public_Dishes_Page**: The new page at route `/public-dishes` listing all public families the household does not have yet, with paging and search.
- **Public_Dish_Entry**: One entry in the Public_Dishes_Panel or the Public_Dishes_Page, showing the representative description and the number of households using the family.
- **Representative_Description**: The description of the most used Variant_Group of a family.
- **Missing_Family**: A Dish_Family in which the requesting household has no active Saved_Dish.
- **Variant_Picker**: The `DishVariantPicker` component, built on `ModalShell`, that shows Variant_Groups as cards with highlighted differences.
- **Dish_Preview**: A read-only modal, built on `ModalShell`, that shows the Dish_Content of one Variant_Group of another household before the housemate copies it.
- **Compare_Modal**: The `DishCompareModal` component, built on `ModalShell`, that shows the diff between the household's own version and another Variant_Group, with replace and per-change take-over.
- **Compare_Button**: A button on the SavedDishesPage and in the dish edit view that opens the Variant_Picker for comparison.
- **Differing_Variant**: A Visible_Variant of another household whose Content_Hash differs from the Content_Hash of the household's own Saved_Dish.
- **Take_Over**: Applying a single difference from another Variant_Group to the household's own Saved_Dish as a normal edit.
- **Replace**: Applying the full Dish_Content of another Variant_Group to the household's own Saved_Dish as a normal edit.
- **Guest_Session**: A session of a guest, as defined by the guest-attendance feature.

## Requirements

### Requirement 1: Publish and Unpublish a Saved Dish

**User Story:** As a housemate, I want to toggle a saved dish between private and public, so that I decide which dishes other households can see.

#### Acceptance Criteria

1. THE Saved_Dish SHALL have an `IsPublic` flag that defaults to false.
2. THE Saved_Dishes_Page SHALL display a publish/unpublish toggle on each active Saved_Dish.
3. WHEN a housemate toggles the publish control of an active Saved_Dish, THE API SHALL persist the new `IsPublic` value on the Saved_Dish through `PATCH /api/saved-dishes/{id}/publish`. Publishing a Saved_Dish without a family assigns one (Requirement 2.2).
4. IF a housemate attempts to publish a Saved_Dish with `IsDeleted` true, THEN THE API SHALL return HTTP 422 with error code `VALIDATION_ERROR`.
5. IF a housemate attempts to change the `IsPublic` value of a Saved_Dish that does not exist in the household, THEN THE API SHALL return HTTP 404 with error code `NOT_FOUND`.
6. WHEN a Saved_Dish is unpublished, THE API SHALL stop returning the Saved_Dish to other households in public suggestions, in the Variant_Picker, and in the Compare_Modal.
7. WHEN a Saved_Dish is unpublished, THE API SHALL leave all existing Copies of the Saved_Dish unchanged, including their family link.
8. THE API SHALL expose the `IsPublic` value in the `SavedDishDto`.

### Requirement 2: Dish Family Link

**User Story:** As a housemate, I want copies of a dish to stay linked to each other, so that I can compare and take over changes later.

#### Acceptance Criteria

1. THE Saved_Dish SHALL have an optional `DishFamilyId` (nullable Guid) and an optional `CopiedFromDishId` (nullable Guid) that is used for provenance only.
2. WHEN a Saved_Dish without a family is copied or duplicated for the first time, THE API SHALL assign one new `DishFamilyId` to both the source Saved_Dish and the new Saved_Dish. WHEN a Saved_Dish without a family is published, THE API SHALL assign one new `DishFamilyId` and a `DishFamilyJoinedAt` to it. A Saved_Dish created without publishing, copying, or duplicating has no family.
3. WHEN a Saved_Dish that belongs to a Dish_Family is copied or duplicated, THE API SHALL give the new Saved_Dish the `DishFamilyId` of the source.
4. WHEN a Variant is copied, THE API SHALL treat all members of the Dish_Family as equal and SHALL NOT use `CopiedFromDishId` for visibility or comparison.
5. THE API SHALL keep the family link of a Variant when the Variant is unpublished, soft-deleted, or undeleted.
6. THE API SHALL allow a household to hold several Saved_Dishes in the same Dish_Family.
7. THE API SHALL NOT return the `DishFamilyId` of a Hidden_Variant to another household.
8. THE API SHALL NOT assume one Saved_Dish per Dish_Family per household in the data model, the Index_Tables, or the API.

### Requirement 3: Variant Visibility

**User Story:** As a housemate, I want only published, active dishes to be visible to other households, so that private and deleted dishes stay hidden.

#### Acceptance Criteria

1. THE API SHALL treat a Variant as visible to other households only when `IsPublic` is true and `IsDeleted` is false.
2. THE API SHALL apply the visibility rule of criterion 3.1 to the public suggestions, the Variant_Picker, and the Compare_Modal.
3. WHEN a Variant becomes a Hidden_Variant, THE API SHALL keep its family link and SHALL NOT show the family link in the App.
4. WHEN a Hidden_Variant is undeleted or published again, THE API SHALL return it as a Visible_Variant in its family without any extra action.
5. THE API SHALL NOT count Hidden_Variants as differences when determining whether the Compare_Button is shown.

### Requirement 4: Copy a Public Dish

**User Story:** As a housemate, I want to copy a public dish from another household into my own collection, so that I can reuse good meal ideas without typing them.

#### Acceptance Criteria

1. WHEN a housemate copies a Visible_Variant, THE API SHALL create a new Saved_Dish in the receiving household with the description and Recipe_Content of the source, a new unique ID, and the `DishFamilyId` of the source, through `POST /api/saved-dishes/copy`.
2. WHEN the API copies Recipe_Content, THE API SHALL assign new IDs to the copied ingredients and cooking instructions.
3. WHEN the API copies Recipe_Content, THE API SHALL NOT copy ingredient checks.
4. WHEN a Copy is created, THE API SHALL set `IsPublic` of the new Saved_Dish to true.
5. WHEN a Copy is created, THE API SHALL store the ID of the source Saved_Dish in `CopiedFromDishId` of the new Saved_Dish.
6. IF the description of the Copy equals the description of an existing Saved_Dish in the receiving household (case-insensitive after trimming), THEN THE API SHALL return HTTP 409 with error code `DISH_ALREADY_EXISTS` and SHALL NOT create the Copy.
7. IF a Copy request contains a replacement description, THEN THE API SHALL use the trimmed replacement description (1 to 100 characters) instead of the source description.
8. IF the requested source Variant is not a Visible_Variant, or belongs to the receiving household, THEN THE API SHALL return HTTP 404 with error code `NOT_FOUND`.
9. WHEN a Copy is created, THE API SHALL leave the source Saved_Dish and all other Variants unchanged.
10. WHEN a later change is made to any Variant, THE API SHALL NOT propagate the change to other Variants.
11. IF a Copy conflicts on description, THEN THE App SHALL ask the housemate for a different description before the Copy is created.
12. WHILE the receiving household has an active Saved_Dish in the same Dish_Family as the copy source, THE Variant_Picker and the Dish_Preview SHALL show the hint "You already have a version of this dish" and SHALL still allow the Copy.
13. THE API SHALL allow the housemate to change `IsPublic` of a Copy to false afterwards, and the Copy SHALL keep its family link.
14. WHEN a Copy is created, THE API SHALL link existing day plan DishRecords of the household that match the description, in the same way as for a newly added Saved_Dish.

### Requirement 5: Choosing a Variant When Copying

**User Story:** As a housemate, I want to choose which variant to copy when several versions exist, so that I get the version I like best.

#### Acceptance Criteria

1. WHEN a housemate starts a Copy and the Dish_Family has more than one Variant_Group, THE App SHALL open the Variant_Picker.
2. WHEN a housemate starts a Copy and the Dish_Family has exactly one Variant_Group, THE App SHALL open the Dish_Preview for it without opening the Variant_Picker.
3. THE API SHALL group Visible_Variants with an identical Content_Hash into one Variant_Group.
4. THE API SHALL count identical Visible_Variants of the same household as one household in a Variant_Group.
5. THE API SHALL show two different Visible_Variants of the same household as separate Variant_Groups.
6. THE Variant_Picker SHALL show each Variant_Group as a card with the number of households ("Used by 3 households"), the last-changed date, and a fallback label ("Version A", "Version B") assigned by the order in which the variants joined the Dish_Family.
7. THE Variant_Picker SHALL label the Variant_Group with the most households as "Most used".
8. THE Variant_Picker SHALL show on each card a short summary of what differs from the preselected card.
9. THE Variant_Picker SHALL order the cards by number of households descending, then by most recent change.
10. WHEN the Variant_Picker opens, THE Variant_Picker SHALL preselect the first card.
11. THE Variant_Picker SHALL highlight the differences between each card and the preselected card at word level.
12. WHEN a housemate taps a card or swipes between cards on a mobile device, THE Variant_Picker SHALL select that card.
13. WHEN a housemate confirms with "Copy this version", THE App SHALL send a Copy request for a Visible_Variant of the selected Variant_Group.
14. WHEN a housemate activates the details action on a card, THE App SHALL open the Dish_Preview for the Variant_Group of that card.
15. THE Variant_Picker SHALL NOT show household names, `HouseholdId`, or `SavedDishId`.

### Requirement 6: Duplicate a Dish Within the Household

**User Story:** As a housemate, I want to duplicate one of my own dishes, so that I can adapt a dish and keep the original.

#### Acceptance Criteria

1. THE Saved_Dishes_Page SHALL display a duplicate action on each active Saved_Dish.
2. WHEN a housemate duplicates an active Saved_Dish, THE API SHALL create a new Saved_Dish with a new ID, the Recipe_Content of the source with new IDs for ingredients and cooking instructions, and the `DishFamilyId` of the source, through `POST /api/saved-dishes/{id}/duplicate`.
3. WHEN a housemate duplicates a Saved_Dish without a family, THE API SHALL assign one new `DishFamilyId` to both the source and the duplicate.
4. WHEN a Duplicate is created, THE API SHALL set `IsPublic` of the Duplicate to false.
5. WHEN a housemate starts a Duplicate, THE App SHALL prompt for a description prefilled with the source description.
6. IF the description of the Duplicate equals the description of any Saved_Dish in the household (case-insensitive after trimming), THEN THE API SHALL return HTTP 409 with error code `DISH_ALREADY_EXISTS` and SHALL NOT create the Duplicate.
7. IF the description of the Duplicate is empty, whitespace-only after trimming, or longer than 100 characters after trimming, THEN THE API SHALL return HTTP 422 with error code `VALIDATION_ERROR`.
8. IF the source Saved_Dish does not exist in the household or has `IsDeleted` true, THEN THE API SHALL return HTTP 404 with error code `NOT_FOUND`.
9. THE API SHALL NOT compare Variants of the same household with each other in the Compare_Button or the Compare_Modal.
10. WHEN a Duplicate is created, THE API SHALL link existing day plan DishRecords of the household that match the description, in the same way as for a newly added Saved_Dish.

### Requirement 7: Compare With Other Variants

**User Story:** As a housemate, I want to see how other households changed a dish I share, so that I can take over the changes I like.

#### Acceptance Criteria

1. THE API SHALL set `HasDifferingVariants` on a `SavedDishDto` to true only when the Saved_Dish belongs to a Dish_Family and at least one Differing_Variant exists.
2. THE Saved_Dishes_Page SHALL show the Compare_Button on a Saved_Dish only when `HasDifferingVariants` is true.
3. THE dish edit view SHALL show the Compare_Button only when `HasDifferingVariants` is true.
4. THE Compare_Button SHALL behave identically whether the Saved_Dish was originally the source or a Copy.
5. WHEN a housemate activates the Compare_Button and more than one Variant_Group of Differing_Variants exists, THE App SHALL open the Variant_Picker with prev/next navigation before showing the diff.
6. WHEN a housemate activates the Compare_Button and exactly one Variant_Group of Differing_Variants exists, THE App SHALL open the Compare_Modal for that Variant_Group directly.
7. THE Compare_Modal SHALL show the housemate's own version and the selected Variant_Group with word-level highlighting of the differences in description, recipe summary, ingredients, and cooking instructions.
8. THE API SHALL return variants through `GET /api/saved-dishes/{id}/variants` using only the Visible_Variants of other households in the Dish_Family of the given Saved_Dish.
9. THE API SHALL compute `HasDifferingVariants` by comparing Content_Hash values and SHALL NOT load recipe content for this check.
10. THE API SHALL read one PublicDishVariants_Table partition per own Saved_Dish that has a family when computing `HasDifferingVariants`, and SHALL NOT read any partition for a Saved_Dish without a family.
11. WHEN the Compare_Modal opens, THE API SHALL load the full Dish_Content of the chosen Variant_Group from the owning household's own partitions.
12. IF the Saved_Dish passed to `GET /api/saved-dishes/{id}/variants` does not exist in the household or has no family, THEN THE API SHALL return HTTP 404 with error code `NOT_FOUND`.

### Requirement 8: Replace and Take Over Changes

**User Story:** As a housemate, I want to replace my version or take over single changes, so that I keep control over my own dish.

#### Acceptance Criteria

1. THE Compare_Modal SHALL offer a "Replace my version" action.
2. WHEN a housemate activates "Replace my version", THE Compare_Modal SHALL ask for confirmation before changing the Saved_Dish.
3. WHEN a housemate confirms Replace, THE API SHALL set the Dish_Content of the household's Saved_Dish to the Dish_Content of the selected Variant_Group as a normal edit.
4. THE Compare_Modal SHALL offer a "take over" action on each individual difference.
5. WHEN a housemate activates a "take over" action, THE API SHALL apply only that difference to the household's Saved_Dish as a normal edit.
6. WHEN a Take_Over or Replace is applied, THE API SHALL leave the `IsPublic` value of the household's Saved_Dish unchanged.
7. WHEN a Take_Over or Replace is applied, THE API SHALL leave the compared Variant unchanged.
8. IF a Take_Over or Replace would give the Saved_Dish a description that equals the description of another Saved_Dish of the household (case-insensitive after trimming), THEN THE API SHALL return HTTP 409 with error code `DISH_ALREADY_EXISTS` and SHALL NOT change the Saved_Dish.
9. WHEN a Take_Over or Replace succeeds, THE App SHALL refresh the Compare_Modal and the Compare_Button state of the Saved_Dish.

### Requirement 9: Index Tables

**User Story:** As a developer, I want cross-household reads to touch a single partition, so that discovery does not scan every household partition.

#### Acceptance Criteria

1. THE API SHALL NOT query the SavedDishes table across households.
2. THE API SHALL store the PublicDishFamilies_Table with a fixed PartitionKey and RowKey `{DishFamilyId}`, with one row per Dish_Family that has at least one Visible_Variant.
3. THE API SHALL store in each PublicDishFamilies_Table row a representative description, the number of households with a Visible_Variant, and the last-changed time.
4. THE API SHALL store the PublicDishVariants_Table with PartitionKey `{DishFamilyId}` and RowKey `{HouseholdId}_{SavedDishId}`, with one row per Visible_Variant.
5. THE API SHALL store in each PublicDishVariants_Table row the description and the Content_Hash.
6. THE API SHALL compute the Content_Hash over the Dish_Content, and SHALL NOT include ingredient checks.
7. WHEN `IsPublic`, `IsDeleted`, the description, or the Recipe_Content of a Variant changes, THE API SHALL write the household source data first and then update the variant row, recompute the Content_Hash, and recompute the family row.
8. WHEN the API recomputes a family row, THE API SHALL derive the household count from the PublicDishVariants_Table partition of the family instead of incrementing a counter.
9. WHEN a family has no Visible_Variant left, THE API SHALL remove the family row from the PublicDishFamilies_Table.
10. THE API SHALL make every index update idempotent, so that a retry cannot change the result.
11. WHEN a recipe edit flow changes Recipe_Content of a Variant, THE API SHALL update the variant row and the Content_Hash through the same index update.
12. WHEN the API loads the full Dish_Content of a chosen variant, THE API SHALL read it from the owning household's own partitions.
13. IF an index update fails after the source write succeeded, THEN THE API SHALL report the failure and SHALL leave the source data intact.

### Requirement 10: Public Dishes Panel

**User Story:** As a housemate, I want to see public dishes my household does not have yet on the saved dishes page, so that I can find new ideas quickly.

#### Acceptance Criteria

1. THE Saved_Dishes_Page SHALL show the Public_Dishes_Panel directly below the Suggestions_Section and above the Explanation_Section.
2. THE Suggestions_Section SHALL remain unchanged and SHALL list only dishes from the household's own day plans.
3. THE API SHALL return `GET /api/saved-dishes/public` with only Missing_Families, excluding families whose only Visible_Variants belong to the requesting household.
4. THE API SHALL return at most 5 Public_Dish_Entries to the Public_Dishes_Panel and SHALL indicate whether a sixth exists.
5. THE Public_Dish_Entry SHALL show the Representative_Description and the number of households ("Used by 3 households").
6. THE API SHALL order Public_Dish_Entries by number of households descending, then by most recent change.
7. WHEN a housemate taps a Public_Dish_Entry and the family has exactly one Variant_Group, THE App SHALL open the Dish_Preview for it.
8. WHEN a housemate taps a Public_Dish_Entry and the family has more than one Variant_Group, THE App SHALL open the Variant_Picker.
9. WHERE more than 5 Missing_Families exist, THE Public_Dishes_Panel SHALL show a "Show all" link to the Public_Dishes_Page.
10. WHILE no Missing_Family exists, THE Public_Dishes_Panel SHALL be hidden.
11. WHILE the Public_Dishes_Panel loads, THE App SHALL show `LoadingDots` after a delay according to `loading-strategy.md`.
12. WHEN a Copy from the Public_Dishes_Panel succeeds, THE App SHALL show the new Saved_Dish in the saved dishes list and remove its family from the Public_Dishes_Panel.
13. IF a Copy from the Public_Dishes_Panel fails, THEN THE App SHALL show a localized error message and keep the entry visible.
14. THE API SHALL read the PublicDishFamilies_Table partition and SHALL filter and order Missing_Families in memory.

### Requirement 11: Public Dishes Page

**User Story:** As a housemate, I want a page with all public dishes I do not have yet, so that I can browse and search beyond the first five.

#### Acceptance Criteria

1. THE App SHALL serve the Public_Dishes_Page at the literal route `/public-dishes`.
2. THE Public_Dishes_Page SHALL list all Missing_Families as Public_Dish_Entries ordered like the Public_Dishes_Panel.
3. THE Public_Dishes_Page SHALL page the list through an opaque page token returned by the API, because the order (households descending, then most recent change) cannot be produced by Table Storage.
4. WHEN a housemate enters text in the search box, THE API SHALL return only Missing_Families whose Representative_Description contains the text (case-insensitive).
5. THE Public_Dishes_Page SHALL use the same Public_Dish_Entry and the same copy flow as the Public_Dishes_Panel.
6. THE Public_Dishes_Page SHALL show `LoadingDots` after a delay according to `loading-strategy.md`.
7. THE App SHALL NOT declare `[AllowGuests]` on the Public_Dishes_Page.
8. THE API SHALL NOT declare the `AllowGuests` policy on any public dish endpoint.
9. WHEN a Guest_Session requests a public dish endpoint, THE API SHALL return HTTP 403 with error code `FORBIDDEN`.
10. THE App SHALL add the Public_Dishes_Page to the pages table in `project-context.md`.
11. THE App SHALL add the new components to the component table in `project-context.md`.

### Requirement 12: Offline Behavior

**User Story:** As a housemate, I want the app to behave predictably offline, so that I do not see stale public data.

#### Acceptance Criteria

1. THE App SHALL NOT cache public dish data in IndexedDB.
2. WHILE the App is offline, THE Public_Dishes_Panel SHALL be hidden.
3. WHILE the App is offline, THE App SHALL disable copy, duplicate, compare, publish, take-over, and replace actions and show the existing "requires internet" message.

### Requirement 13: Privacy

**User Story:** As a housemate, I want my household's identity to stay private, so that sharing a dish does not reveal who I am.

#### Acceptance Criteria

1. THE API SHALL NOT return household names to any housemate.
2. THE API SHALL expose to other households only the Dish_Content, the household count, and the last-changed date of a Visible_Variant.
3. THE API SHALL NOT return `HouseholdId` or `SavedDishId` of Variants of other households.
4. THE API SHALL NOT return the `DishFamilyId` of a Hidden_Variant to other households.
5. THE API SHALL exclude Visible_Variants of the requesting household from the public suggestions.

### Requirement 14: Localization and Authorization

**User Story:** As a Dutch or English speaking housemate, I want all new text in my language and all new endpoints protected.

#### Acceptance Criteria

1. THE App SHALL show all new user-visible text through `IStringLocalizer<AppStrings>` with entries in `AppStrings.resx` and `AppStrings.en.resx`.
2. THE API SHALL return errors for the new endpoints in the `ApiErrorResponse` shape with codes from `ApiErrorCodes`.
3. THE API SHALL require the `Authorization` and `X-Housemate-Id` headers on every new endpoint.
4. IF a request to a new endpoint has missing or invalid credentials, THEN THE API SHALL return HTTP 401 with error code `UNAUTHORIZED`.
5. THE API SHALL accept a Saved_Dish only from the household of the authenticated session for publish, duplicate, replace, and take-over operations.

### Requirement 15: Cleanup of the Coming-Soon Line and Prompt File

**User Story:** As a housemate, I want the explanation text to match what the app can do, so that it does not promise features that exist.

#### Acceptance Criteria

1. THE Saved_Dishes_Page SHALL NOT render the `SavedDishes_ExplanationFuture` paragraph.
2. THE App SHALL remove the `SavedDishes_ExplanationFuture` entries from `AppStrings.resx` and `AppStrings.en.resx`.
3. THE App SHALL remove the `.saved-dishes-page__info-text--future` rule from `SavedDishesPage.razor.css`.
4. WHERE the text `SavedDishes_ExplanationCurrent` does not mention sharing, THE App SHALL update it to mention sharing.
5. THE App SHALL remove references to the removed line from the screenshot manifests and from tests.
6. WHEN the feature is implemented, THE repository SHALL no longer contain `.kiro/specs/feature-prompts/prompt-public-dishes.md` or references to it.

### Requirement 16: Screenshot Manifests

**User Story:** As a developer, I want the new UI states covered by the screenshot manifests, so that visual changes stay reviewable.

#### Acceptance Criteria

1. THE repository SHALL add the Public_Dishes_Panel with entries, the Public_Dishes_Panel with "Show all", the Public_Dishes_Page, the Variant_Picker, and the Compare_Modal to both screenshot manifests described in `screenshot-comparison.md`.

### Requirement 17: Preview a Public Dish Before Copying

**User Story:** As a housemate, I want to see the summary, ingredients, and instructions of a public dish before I copy it, so that I only copy dishes I want.

#### Acceptance Criteria

1. THE Dish_Preview SHALL show the description, and the recipe summary, cooking duration, servings, ingredients, and cooking instructions of the Variant_Group, for each part that has a value.
2. THE Dish_Preview SHALL show the number of households that use the Variant_Group and the last-changed date.
3. THE Dish_Preview SHALL offer a "Copy this version" action and a cancel action.
4. WHEN a housemate activates "Copy this version" in the Dish_Preview, THE App SHALL send a Copy request for a Visible_Variant of the Variant_Group.
5. WHEN a housemate cancels the Dish_Preview, THE App SHALL close it without creating a Saved_Dish.
6. THE API SHALL return the Dish_Content of a Variant_Group of a visible family to a housemate of another household.
7. IF the requested Variant_Group has no Visible_Variant of another household anymore, THEN THE API SHALL return HTTP 404 with error code `NOT_FOUND`.
8. THE API SHALL NOT return household names, `HouseholdId`, `SavedDishId`, or ingredient checks in the Dish_Content of the preview.
9. WHILE the Dish_Content of the Dish_Preview loads, THE App SHALL show `LoadingDots` after a delay according to `loading-strategy.md`.
10. WHILE the App is offline, THE App SHALL disable the Dish_Preview action and show the existing "requires internet" message.
11. THE repository SHALL add the Dish_Preview to both screenshot manifests described in `screenshot-comparison.md`.
