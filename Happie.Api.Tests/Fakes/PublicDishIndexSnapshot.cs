using Happie.Api.Domain;

namespace Happie.Api.Tests.Fakes;

/// <summary>
/// The content of both index tables, used to compare the stored index with a rebuild from the source.
/// This is a class instead of a record, because the value equality of a record compares the lists by reference
/// and ExpectedObjects then falls back on that equality instead of comparing the items.
/// </summary>
public class PublicDishIndexSnapshot
{
    /// <summary>Initializes a new instance of <see cref="PublicDishIndexSnapshot"/>.</summary>
    public PublicDishIndexSnapshot(IReadOnlyList<PublicDishVariant> variants, IReadOnlyList<PublicDishFamily> families)
    {
        Variants = variants;
        Families = families;
    }

    /// <summary>The rows of the variants table.</summary>
    public IReadOnlyList<PublicDishVariant> Variants { get; }

    /// <summary>The rows of the families table.</summary>
    public IReadOnlyList<PublicDishFamily> Families { get; }
}
