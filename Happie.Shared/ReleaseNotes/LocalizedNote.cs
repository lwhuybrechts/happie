using Happie.Shared.Domain;

namespace Happie.Shared.ReleaseNotes;

/// <summary>A release note with a Dutch and an English text.</summary>
/// <param name="Nl">The Dutch text.</param>
/// <param name="En">The English text.</param>
/// <param name="NlDetails">The optional Dutch details.</param>
/// <param name="EnDetails">The optional English details.</param>
public sealed record LocalizedNote(string Nl, string En, string? NlDetails = null, string? EnDetails = null)
{
    /// <summary>True when either details text is set, even when it is invalid.</summary>
    public bool HasDetails => NlDetails is not null || EnDetails is not null;

    /// <summary>
    /// Returns the details of the requested locale, or the other locale's details when they are empty.
    /// Returns null when the note has no usable details in either locale.
    /// </summary>
    /// <param name="locale">The requested locale.</param>
    public string? GetDetails(Locale locale)
    {
        var (requested, other) = locale switch
        {
            Locale.Nl => (NlDetails, EnDetails),
            Locale.En => (EnDetails, NlDetails),
            _ => throw new InvalidOperationException($"Unhandled locale '{locale}'."),
        };

        if (!string.IsNullOrWhiteSpace(requested))
            return requested;

        return string.IsNullOrWhiteSpace(other) ? null : other;
    }

    /// <summary>Returns the text of the requested locale, or the other locale's text when it is empty.</summary>
    /// <param name="locale">The requested locale.</param>
    public string GetText(Locale locale)
    {
        var (requested, other) = locale switch
        {
            Locale.Nl => (Nl, En),
            Locale.En => (En, Nl),
            _ => throw new InvalidOperationException($"Unhandled locale '{locale}'."),
        };

        return string.IsNullOrEmpty(requested) ? other : requested;
    }
}
