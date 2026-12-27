using Happie.Shared.Contracts;

namespace Happie.Web.Domain;

/// <summary>
/// Pure comparison of two dish versions. Applying every change of <see cref="Diff"/> in any order makes the own
/// content hash-equal to the other content. Ingredients and instructions are assumed to be unique by key within
/// one version, because duplicates cannot be told apart by an independent change.
/// </summary>
public static class DishContentDiffer
{
    /// <summary>Returns the changes that turn <paramref name="own"/> into <paramref name="other"/>.</summary>
    public static IReadOnlyList<DishChange> Diff(DishContentDto own, DishContentDto other)
    {
        var changes = new List<DishChange>();

        if (own.Description != other.Description)
            changes.Add(new DishChange(DishChangeKind.Description, Text: other.Description));

        if (NormalizeSummary(own.Summary) != NormalizeSummary(other.Summary))
            changes.Add(new DishChange(DishChangeKind.Summary, Text: NormalizeSummary(other.Summary)));

        if (own.CookingDurationMinutes != other.CookingDurationMinutes)
            changes.Add(new DishChange(DishChangeKind.Duration, Number: other.CookingDurationMinutes));

        if (own.Servings != other.Servings)
            changes.Add(new DishChange(DishChangeKind.Servings, Number: other.Servings));

        DiffIngredients(own, other, changes);
        DiffInstructions(own, other, changes);
        return changes;
    }

    /// <summary>Returns the own content with the change taken over. Applying the same change again has no further effect.</summary>
    public static DishContentDto Apply(DishContentDto own, DishChange change)
    {
        return change.Kind switch
        {
            DishChangeKind.Description => own with { Description = change.Text ?? string.Empty },
            DishChangeKind.Summary => own with { Summary = NormalizeSummary(change.Text) },
            DishChangeKind.Duration => own with { CookingDurationMinutes = change.Number },
            DishChangeKind.Servings => own with { Servings = change.Number },
            DishChangeKind.IngredientAdded => own with { Ingredients = AddIngredient(own.Ingredients, change) },
            DishChangeKind.IngredientRemoved => own with { Ingredients = RemoveByKey(own.Ingredients, IngredientKey(change.Ingredient!.Name), x => IngredientKey(x.Name)) },
            DishChangeKind.IngredientChanged => own with { Ingredients = ChangeIngredient(own.Ingredients, change) },
            DishChangeKind.IngredientOrder => own with { Ingredients = OrderedListEditor.Reorder(own.Ingredients, change.Order!, x => IngredientKey(x.Name)) },
            DishChangeKind.InstructionAdded => own with { Instructions = AddInstruction(own.Instructions, change) },
            DishChangeKind.InstructionRemoved => own with { Instructions = RemoveByKey(own.Instructions, InstructionKey(change.Text!), InstructionKey) },
            DishChangeKind.InstructionChanged => own with { Instructions = ChangeInstruction(own.Instructions, change) },
            DishChangeKind.InstructionOrder => own with { Instructions = OrderedListEditor.Reorder(own.Instructions, change.Order!, InstructionKey) },
            _ => throw new InvalidOperationException($"Unhandled dish change kind: {change.Kind}.")
        };
    }

    private static void DiffIngredients(DishContentDto own, DishContentDto other, List<DishChange> changes)
    {
        var ownItems = UniqueIngredients(own.Ingredients);
        var otherItems = UniqueIngredients(other.Ingredients);
        var ownByKey = ownItems.ToDictionary(x => IngredientKey(x.Name));
        var otherKeys = otherItems.Select(x => IngredientKey(x.Name)).ToHashSet();
        var otherSlots = otherItems.Select(x => new DishOrderSlot(IngredientKey(x.Name), null)).ToList();

        for (var index = 0; index < otherItems.Count; index++)
        {
            var item = otherItems[index];
            if (!ownByKey.TryGetValue(IngredientKey(item.Name), out var ownItem))
            {
                var anchors = otherSlots.Take(index).Reverse().ToList();
                changes.Add(new DishChange(DishChangeKind.IngredientAdded, Ingredient: item, Anchors: anchors));
            }
            else if (ownItem != item)
                changes.Add(new DishChange(DishChangeKind.IngredientChanged, Ingredient: item, PreviousIngredient: ownItem));
        }

        foreach (var item in ownItems.Where(x => !otherKeys.Contains(IngredientKey(x.Name))))
            changes.Add(new DishChange(DishChangeKind.IngredientRemoved, Ingredient: item));

        var ownCommon = ownItems.Select(x => IngredientKey(x.Name)).Where(otherKeys.Contains);
        var otherCommon = otherItems.Select(x => IngredientKey(x.Name)).Where(ownByKey.ContainsKey);
        if (!ownCommon.SequenceEqual(otherCommon))
            changes.Add(new DishChange(DishChangeKind.IngredientOrder, Order: otherSlots));
    }

    private static void DiffInstructions(DishContentDto own, DishContentDto other, List<DishChange> changes)
    {
        var ownTexts = own.Instructions.Select(InstructionKey).ToList();
        var otherTexts = other.Instructions.Select(InstructionKey).ToList();
        var ownCount = ownTexts.Count;
        var otherCount = otherTexts.Count;
        var ownToOther = Enumerable.Repeat(-1, ownCount).ToArray();
        var otherToOwn = Enumerable.Repeat(-1, otherCount).ToArray();
        var changedOther = new bool[otherCount];

        // Longest common subsequence over the suffixes.
        var lengths = new int[ownCount + 1, otherCount + 1];
        for (var i = ownCount - 1; i >= 0; i--)
        {
            for (var j = otherCount - 1; j >= 0; j--)
            {
                lengths[i, j] = ownTexts[i] == otherTexts[j]
                    ? lengths[i + 1, j + 1] + 1
                    : Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
            }
        }

        var subsequence = new List<(int Own, int Other)>();
        var ownIndex = 0;
        var otherIndex = 0;
        while (ownIndex < ownCount && otherIndex < otherCount)
        {
            if (ownTexts[ownIndex] == otherTexts[otherIndex])
            {
                subsequence.Add((ownIndex, otherIndex));
                ownToOther[ownIndex] = otherIndex;
                otherToOwn[otherIndex] = ownIndex;
                ownIndex++;
                otherIndex++;
            }
            else if (lengths[ownIndex + 1, otherIndex] >= lengths[ownIndex, otherIndex + 1])
                ownIndex++;
            else
                otherIndex++;
        }

        // Equal texts outside the subsequence moved, so they are matched instead of removed and added.
        for (var i = 0; i < ownCount; i++)
        {
            if (ownToOther[i] >= 0)
                continue;

            var j = Enumerable.Range(0, otherCount).FirstOrDefault(x => otherToOwn[x] < 0 && otherTexts[x] == ownTexts[i], -1);
            if (j < 0)
                continue;

            ownToOther[i] = j;
            otherToOwn[j] = i;
        }

        // Unmatched neighbours between two subsequence pairs become changes.
        var previousOwn = 0;
        var previousOther = 0;
        foreach (var (boundaryOwn, boundaryOther) in subsequence.Append((ownCount, otherCount)))
        {
            var ownGap = Enumerable.Range(previousOwn, boundaryOwn - previousOwn).Where(x => ownToOther[x] < 0).ToList();
            var otherGap = Enumerable.Range(previousOther, boundaryOther - previousOther).Where(x => otherToOwn[x] < 0).ToList();

            for (var index = 0; index < Math.Min(ownGap.Count, otherGap.Count); index++)
            {
                ownToOther[ownGap[index]] = otherGap[index];
                otherToOwn[otherGap[index]] = ownGap[index];
                changedOther[otherGap[index]] = true;
            }

            previousOwn = boundaryOwn + 1;
            previousOther = boundaryOther + 1;
        }

        var otherSlots = Enumerable.Range(0, otherCount)
            .Select(x => new DishOrderSlot(otherTexts[x], changedOther[x] ? ownTexts[otherToOwn[x]] : null))
            .ToList();

        for (var j = 0; j < otherCount; j++)
        {
            if (changedOther[j])
                changes.Add(new DishChange(DishChangeKind.InstructionChanged, Text: otherTexts[j], PreviousText: ownTexts[otherToOwn[j]]));
            else if (otherToOwn[j] < 0)
                changes.Add(new DishChange(DishChangeKind.InstructionAdded, Text: otherTexts[j], Anchors: otherSlots.Take(j).Reverse().ToList()));
        }

        for (var i = 0; i < ownCount; i++)
        {
            if (ownToOther[i] < 0)
                changes.Add(new DishChange(DishChangeKind.InstructionRemoved, Text: ownTexts[i]));
        }

        var matchedOther = ownToOther.Where(x => x >= 0).ToList();
        if (!matchedOther.SequenceEqual(matchedOther.Order()))
            changes.Add(new DishChange(DishChangeKind.InstructionOrder, Order: otherSlots));
    }

    private static IReadOnlyList<DishContentIngredientDto> AddIngredient(IReadOnlyList<DishContentIngredientDto> items, DishChange change)
    {
        var item = change.Ingredient!;
        var key = IngredientKey(item.Name);
        if (items.Any(x => IngredientKey(x.Name) == key))
            return items;

        return OrderedListEditor.InsertAfterAnchors(items, item, change.Anchors!, x => IngredientKey(x.Name));
    }

    private static IReadOnlyList<DishContentIngredientDto> ChangeIngredient(IReadOnlyList<DishContentIngredientDto> items, DishChange change)
    {
        var item = change.Ingredient!;
        var index = items.ToList().FindIndex(x => IngredientKey(x.Name) == IngredientKey(item.Name));
        if (index < 0)
            return items;

        var result = items.ToList();
        result[index] = item;
        return result;
    }

    private static IReadOnlyList<string> AddInstruction(IReadOnlyList<string> items, DishChange change)
    {
        var key = InstructionKey(change.Text!);
        if (items.Any(x => InstructionKey(x) == key))
            return items;

        return OrderedListEditor.InsertAfterAnchors(items, key, change.Anchors!, InstructionKey);
    }

    private static IReadOnlyList<string> ChangeInstruction(IReadOnlyList<string> items, DishChange change)
    {
        var key = InstructionKey(change.Text!);
        if (items.Any(x => InstructionKey(x) == key))
            return items;

        var index = items.ToList().FindIndex(x => InstructionKey(x) == InstructionKey(change.PreviousText!));
        if (index < 0)
            return items;

        var result = items.ToList();
        result[index] = key;
        return result;
    }

    private static IReadOnlyList<T> RemoveByKey<T>(IReadOnlyList<T> items, string key, Func<T, string> keyOf)
    {
        var index = items.ToList().FindIndex(x => keyOf(x) == key);
        if (index < 0)
            return items;

        var result = items.ToList();
        result.RemoveAt(index);
        return result;
    }

    // Keeps the first ingredient of each key and trims the name, as the content hash does.
    private static List<DishContentIngredientDto> UniqueIngredients(IReadOnlyList<DishContentIngredientDto> items)
    {
        return items
            .Select(x => x with { Name = x.Name.Trim() })
            .DistinctBy(x => IngredientKey(x.Name))
            .ToList();
    }

    private static string IngredientKey(string name)
    {
        return name.Trim().ToLowerInvariant();
    }

    private static string InstructionKey(string text)
    {
        return text.Trim();
    }

    private static string? NormalizeSummary(string? summary)
    {
        var trimmed = summary?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
