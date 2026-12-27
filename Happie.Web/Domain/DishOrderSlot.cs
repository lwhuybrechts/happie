namespace Happie.Web.Domain;

/// <summary>
/// A position of the other version's list. <see cref="Key"/> identifies the item in the other version.
/// <see cref="PreviousKey"/> is the key the item still has in the own version while its change is not taken over yet.
/// </summary>
public sealed record DishOrderSlot(string Key, string? PreviousKey);
