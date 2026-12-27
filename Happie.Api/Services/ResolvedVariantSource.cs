using Happie.Api.Domain;

namespace Happie.Api.Services;

/// <summary>The index row and the verified content of a variant that another household shares publicly.</summary>
public record ResolvedVariantSource(
    PublicDishVariant Row,
    DishContent Content
);
