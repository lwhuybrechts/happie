namespace Happie.Shared.Domain;

/// <summary>
/// The kind of person a person record represents. Append-only: never reorder or remove members,
/// because the integer value is persisted in Table Storage.
/// </summary>
public enum PersonKind
{
    /// <summary>A permanent, authorized user of a household with full access.</summary>
    Housemate = 0,

    /// <summary>A non-permanent person who eats along and optionally logs in with a guest password.</summary>
    Guest = 1,
}
