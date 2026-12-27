using Happie.Api.Domain;

namespace Happie.Api.Results;

/// <summary>A variant group of another household with its content and whether it differs from the own dish.</summary>
public record SavedDishOwnVariantGroupEntry(
    VariantGroup Group,
    DishContent Content,
    bool DiffersFromOwn
);
