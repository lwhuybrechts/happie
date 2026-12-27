namespace Happie.Web.Domain;

/// <summary>Edits that insert into and reorder a list by item key, without depending on the other edits of a take-over.</summary>
internal static class OrderedListEditor
{
    /// <summary>Inserts the item after the nearest anchor that exists in the list, or at the start when none exists.</summary>
    public static List<T> InsertAfterAnchors<T>(IReadOnlyList<T> items, T item, IReadOnlyList<DishOrderSlot> anchors, Func<T, string> keyOf)
    {
        var result = items.ToList();
        var position = 0;

        foreach (var anchor in anchors)
        {
            var index = result.FindIndex(x => Matches(keyOf(x), anchor));
            if (index < 0)
                continue;

            position = index + 1;
            break;
        }

        result.Insert(position, item);
        return result;
    }

    /// <summary>
    /// Sorts the items that occur in the slots into slot order. They keep using the positions they occupied,
    /// and items without a slot stay where they are.
    /// </summary>
    public static List<T> Reorder<T>(IReadOnlyList<T> items, IReadOnlyList<DishOrderSlot> slots, Func<T, string> keyOf)
    {
        var slotUsed = new bool[slots.Count];
        var knownPositions = new List<int>();
        var knownSlots = new List<int>();

        for (var position = 0; position < items.Count; position++)
        {
            var key = keyOf(items[position]);
            for (var slot = 0; slot < slots.Count; slot++)
            {
                if (slotUsed[slot] || !Matches(key, slots[slot]))
                    continue;

                slotUsed[slot] = true;
                knownPositions.Add(position);
                knownSlots.Add(slot);
                break;
            }
        }

        var result = items.ToList();
        var sortedPositions = knownPositions
            .Select((position, index) => (position, slot: knownSlots[index]))
            .OrderBy(x => x.slot)
            .Select(x => x.position)
            .ToList();

        for (var index = 0; index < knownPositions.Count; index++)
            result[knownPositions[index]] = items[sortedPositions[index]];

        return result;
    }

    private static bool Matches(string key, DishOrderSlot slot)
    {
        return key == slot.Key || (slot.PreviousKey is not null && key == slot.PreviousKey);
    }
}
