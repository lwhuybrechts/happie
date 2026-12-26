# Feature Prompt: Public Dishes

## Summary

The Public Dishes feature allows a housemate to toggle a Saved_Dish from private (household-only) to public, making it visible as a suggestion in other households. When a housemate in another household copies a public dish, the system creates a household-local Saved_Dish that stays linked to the original through a shared dish family. The copy is owned by the receiving household and can be edited, renamed, deleted, or referenced in day plans independently. Changes never propagate automatically. Instead, a housemate can compare their version with the public variants in the same family and choose which differences to take over.

## User Story

As a housemate, I want to share my saved dishes publicly so that other households can discover and copy them, and I want to copy public dishes from other households into my own collection so I can reuse good meal ideas without typing them manually. I also want to see how other households changed a dish I share with them, and take over the changes I like.

## Key Behaviors to Specify

1. **Toggle-to-public** — A Saved_Dish gains a boolean `IsPublic` flag (default false). A housemate can toggle this flag on the SavedDishesPage. Only active (non-deleted) dishes can be made public.
2. **Public dish visibility** — Public dishes appear in a cross-household suggestions section (separate from the existing household-local suggestions). The suggestions show the dish description. Household names are not shown anywhere, because the app does not expose household names to housemates. Public dishes from the housemate's own household are excluded from cross-household suggestions.
3. **Dish family (the link between copies)** — Every Saved_Dish that is shared or copied belongs to a dish family, identified by a `DishFamilyId` (Guid) stored on the Saved_Dish.
   - The first time a dish is copied, the original receives a new `DishFamilyId` and the copy gets the same value. Dishes that are never copied have no family.
   - A copy of a copy joins the same family. There is no special "original": all members of a family are equal variants. Optionally, store `CopiedFromDishId` on the copy for provenance only. It is not used for visibility or comparison.
   - A household may hold several dishes in the same family (see behavior 11). The data model, the index tables, and the API must not assume one dish per family per household.
   - The family link is never removed. It survives unpublishing, soft-deleting, and undeleting of any member. Saved dishes are only ever soft-deleted (`IsDeleted`), there is no permanent deletion, so a family link never has to be cleaned up.
4. **Copy semantics** — Copying a public dish creates a new Saved_Dish in the receiving household with the same description and the same recipe content (new IDs for ingredients and cooking instructions), a new unique ID, and the source's `DishFamilyId`.
   - **The copy is public by default** (`IsPublic = true`). The housemate can toggle it to private afterwards, for example to make changes that other households should not see. A copy that is private keeps its family link.
   - Changes to one variant never propagate to other variants automatically.
   - The existing rule that a household cannot have two dishes with the same description (case-insensitive) stays in force. When the copy would conflict, the housemate must give the copy a different description before it is created.
   - When the receiving household already has a dish in the same family, the picker shows an informational hint ("You already have a version of this dish"). The copy is still allowed.
5. **Visibility rules for family members** — A variant is visible to other households only when `IsPublic = true` and `IsDeleted = false`. This rule applies to the public suggestions, the copy picker, and the compare view.
   - When a variant is made private or is soft-deleted, its family link is kept but hidden. The link is not shown anywhere in the UI and is not returned by the API to other households.
   - When the variant is undeleted or made public again, it reappears in its family without any extra action.
   - Hidden variants do not count as differences, so they never trigger the compare button.
6. **Choosing a variant when copying** — When a household copies a dish that has more than one visible variant in its family, it must choose which variant to copy. Decision: use a **variant picker with highlighted differences**, not a full merge view.
   - Identical variants (same description and recipe content) are grouped into one card, with a count of the households that use it (for example "Used by 3 households").
   - Variants are labeled without household names: "Most used" on the biggest group, a short summary of what differs from the preselected card (for example "2 ingredients differ, instructions differ"), the last-changed date, and a stable fallback label ("Version A", "Version B") assigned by the order in which the variants joined the family.
   - Cards are shown most-used first, then by most recently changed. The first card is preselected.
   - Each card highlights the differences from the preselected card at word level. The housemate taps a card (or swipes between cards on mobile) and confirms with "Copy this version".
   - A merge view is not used here, because the receiving household has no version yet to merge into.
   - When the family has only one visible variant, the picker is skipped and the dish is copied directly.
7. **Comparing with other variants (compare button)** — On the SavedDishesPage and in the dish edit view, a "Compare" button appears on a dish only when it belongs to a family and at least one other visible variant from another household differs from the household's own version (description or recipe content). When no variant differs, the button is not shown.
   - The button works the same whether the dish was originally the source or a copy, because all variants are equal.
   - When there are multiple differing variants, the housemate first selects one in a variant list (same grouped cards and labels as in the copy picker, with prev/next navigation), and then sees the diff between that variant and their own version.
   - The diff view shows both versions with word-level highlighting. The housemate has two options:
     - **Replace my version** with the other version in full (with a confirmation).
     - **Take over individual changes**: each difference has a "take over" action that applies only that change to the household's own version. The result is saved as a normal edit.
   - Taking over changes or replacing the version is a normal edit of the household's own dish. It does not change the other variant, and the visibility (`IsPublic`) of the own dish stays as it is.
   - Compared content: description, ingredients, and cooking instructions (check whether the recipe summary belongs to it). Household-specific data such as ingredient checks is not compared or copied.
8. **Discovery, index tables, and partitioning** — All existing tables use the `HouseholdId` as partition key, so a cross-household query on `SavedDishes` would scan every partition. Do not query that table across households. Add two derived index tables, so every read touches one partition:
   - `PublicDishFamilies`: PartitionKey is a fixed value (for example `"families"`, the same approach as `HouseholdEntity` with `"households"`), RowKey is `{DishFamilyId}`. One row per family that has at least one visible variant, with a representative description, the number of households with a visible variant, and the last-changed time. The discovery list reads this one partition, with paging on the table's continuation token and optional search on the description. Own-household exclusion is done in the handler: a family is hidden when the only visible variants belong to the own household (compare the household count with the own visible variant).
   - `PublicDishVariants`: PartitionKey is `{DishFamilyId}`, RowKey is `{HouseholdId}_{SavedDishId}`. One row per visible variant, with the description and a content hash over description and recipe content. The copy picker and the compare button read one partition per family. Grouping of identical variants and the "differs" check use the hash, so no recipe content is loaded for this. The full content of a chosen variant is loaded afterwards from the owning household's own partitions (single-partition queries).
   - The index tables are derived data. The household tables stay the source of truth. Every change to `IsPublic`, `IsDeleted`, description, or recipe content (including the recipe edit flows) updates the variant row, recomputes the hash, and recomputes the family row from its variant partition (recount instead of increment, so a retry cannot drift). Table Storage has no transaction across tables, so write the source first and the index second, and make the index update idempotent.
   - The `HasDifferingVariants` flag for the SavedDishesPage is computed per own dish that has a family, with one variant-partition query each (run in parallel). Dishes without a family cost nothing.
   - Both tables need a row in the PartitionKey / RowKey table of `entity-conventions.md`, with entity, mapper, and repository per the conventions.
9. **Privacy** — Household names are never shown or returned. Only the dish content, the household count, and the last-changed date are exposed. `HouseholdId`, `SavedDishId` and the `DishFamilyId` of hidden variants are not returned to other households.
10. **Unpublishing** — When a public dish is unpublished (toggled back to private), it no longer appears in other households' suggestions, pickers, or compare views. Existing copies are unaffected and keep their family link.
11. **Duplicating a dish within the household** — A housemate can duplicate one of their own active dishes to create a variant of it, for example to adapt a dish and keep the original.
    - The duplicate gets a new ID, the same recipe content (new IDs for ingredients and cooking instructions), and the same `DishFamilyId` as the source. When the source has no family yet, both receive a new one.
    - The duplicate is **private by default** (`IsPublic = false`), so unfinished changes are not shared. This differs deliberately from a cross-household copy, which is public by default. The housemate can publish it afterwards.
    - The duplicate needs a description that differs from every other dish in the household (case-insensitive), so the housemate enters a new description while duplicating (prefilled with the source description, so the housemate edits it).
    - Variants in the same household are not compared with each other. The compare button and the compare view only use visible variants from other households.
    - In the copy picker and the compare view, identical variants from the same household count as one household. Two different public variants from the same household appear as separate cards.

12. **Where public dishes are shown** — Public dishes from other households are shown in a **"Public dishes" panel on the SavedDishesPage, directly below the existing household-local Suggestions panel** and above the explanation block. The Suggestions panel itself stays unchanged (it only offers dishes from the household's own day plans).
    - The panel lists up to **5** families that the household does not have yet, meaning families without an active dish of this household. Each entry shows the representative description (the most used variant) and the number of households ("Used by 3 households"). Tapping an entry copies the dish (behavior 4), or opens the variant picker when the family has more than one visible variant (behavior 6).
    - Entries are ordered most used first, then most recently changed.
    - When more than 5 such families exist, the panel shows a "Show all" link to a separate **PublicDishesPage** (route `/public-dishes`, a literal route that does not collide with `/saved-dishes/{id}`). The page lists all of them with paging and a search box on the description, and uses the same entries and copy flow.
    - The panel is hidden while there is nothing to show, like the Suggestions panel. It uses the same loading pattern (`LoadingDots` after a delay) and follows `loading-strategy.md`.
    - Public dishes are not cached in IndexedDB, and the panel and page need a connection. Offline, the panel is hidden and copy actions are disabled with the existing "requires internet" message.
    - The page is closed to guest sessions (no `[AllowGuests]` attribute), like the SavedDishesPage, and its endpoints do not declare the `AllowGuests` policy.
    - The panel needs the first 5 qualifying families plus a check whether a sixth exists. Since families the household already has are filtered in the handler, the handler reads the `PublicDishFamilies` partition and filters and orders in memory. This is acceptable at the expected scale and must be revisited if the number of public families grows into the thousands.
    - Add `PublicDishesPage` to the pages table in `project-context.md` and the new panel and components to its component table, and add all new states (panel with entries, panel with "Show all", PublicDishesPage, variant picker, compare modal) to both screenshot manifests (see `screenshot-comparison.md`).
13. **Remove the "coming soon" line** — On the SavedDishesPage the explanation block ends with a "Coming soon: dish edit history and sharing dishes with other households." line. When this feature is implemented, remove that whole line, including its mention of dish edit history, even though the history feature is not part of this work. Concretely:
    - Remove the `<p>` that renders `SavedDishes_ExplanationFuture` in `SavedDishesPage.razor`.
    - Remove the `SavedDishes_ExplanationFuture` entries from `AppStrings.resx` and `AppStrings.en.resx`.
    - Remove the now unused `.saved-dishes-page__info-text--future` rule from `SavedDishesPage.razor.css`.
    - Update the explanation text (`SavedDishes_ExplanationCurrent`) only if it needs to mention sharing. Remove the line from the screenshot manifests and any test that refers to it, if present.

14. **Remove this prompt file** — This file (`.kiro/specs/feature-prompts/prompt-public-dishes.md`) is only input for writing the feature spec. Once the feature spec has been written and the feature has been implemented, delete this file. Also remove any references to it.

## Open Points (to decide in the design phase)

- **Scope of the diff**: whether the recipe summary is part of the compared content, and whether any other per-dish data exists that belongs to the comparison.

## Out of Scope (ideas for later)

- **Dismissing a variant**: letting a household mark a specific variant as "ignore", so the compare button stops appearing for it, and resetting that when the variant changes again.
- **Merging families**: merging separately created dishes with the same description into one family.
- **Reporting and moderation**: a report action that hides a variant from public suggestions.

## Affected Components and Data Models

| Component | Impact |
|---|---|
| `SavedDish` domain record | Add `IsPublic` boolean field, `DishFamilyId` (nullable Guid), and optional `CopiedFromDishId` |
| `SavedDishEntity` | Add `IsPublic`, `DishFamilyId`, and `CopiedFromDishId` properties |
| `SavedDishMapper` | Map new fields |
| New domain types, entities, mappers, repositories | `PublicDishFamily` and `PublicDishVariant` with their entities, mappers, and repositories for the `PublicDishFamilies` and `PublicDishVariants` tables |
| `ISavedDishRepository` / `SavedDishRepository` | Existing household-partition access stays. No cross-partition queries |
| `ISavedDishHandler` / `SavedDishHandler` | Add toggle-public logic, copy logic (including auto-public and family assignment), duplicate logic (private by default), index maintenance, variant grouping, public suggestions query, compare query, and take-over/replace logic |
| `RecipeHandler` | Update the variant row and content hash after every recipe change of a dish that has a family |
| `SavedDishesFunction` | New endpoint(s): `PATCH /api/saved-dishes/{id}/publish`, `GET /api/saved-dishes/public`, `POST /api/saved-dishes/copy`, `POST /api/saved-dishes/{id}/duplicate`, `GET /api/saved-dishes/{id}/variants` (visible variants of the family, grouped) |
| `SavedDishesPage` | Add publish/unpublish toggle per dish, duplicate action per dish, "Public dishes" panel below the Suggestions panel (max 5 entries, "Show all" link), conditional compare button, and remove the "coming soon" line (behavior 13) |
| `PublicDishesPage` (new, route `/public-dishes`) | Full list of public dishes the household does not have yet, with paging, search, and the same copy flow |
| New components | `DishVariantPicker` (grouped variant cards with highlighted differences, used for copy and compare selection) and `DishCompareModal` (diff view with replace and per-change take-over), both built on `ModalShell` |
| `SavedDishDto` | Add `IsPublic` field and a `HasDifferingVariants` flag that drives the compare button. Never expose `DishFamilyId` of hidden variants |
| `Happie.Shared/Contracts/` | New request/response types for public dish operations and variant groups |
| Azure Table Storage | New `PublicDishFamilies` and `PublicDishVariants` index tables (see behavior 8) |
| `AppStrings.resx` / `AppStrings.en.resx` | Localization keys for public dish UI elements, the variant picker, and the compare view |
