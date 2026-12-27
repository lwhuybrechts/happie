using Happie.Shared.Domain;

namespace Happie.Shared.ReleaseNotes;

/// <summary>A release note with a Dutch and an English text.</summary>
/// <param name="Nl">The Dutch text.</param>
/// <param name="En">The English text.</param>
public sealed record LocalizedNote(string Nl, string En)
{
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
