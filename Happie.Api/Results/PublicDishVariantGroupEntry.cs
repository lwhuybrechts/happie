using Happie.Api.Domain;

namespace Happie.Api.Results;

/// <summary>A variant group of a public dish family together with its content. Contains no household or dish identifiers.</summary>
public record PublicDishVariantGroupEntry(
    VariantGroup Group,
    DishContent Content
);
