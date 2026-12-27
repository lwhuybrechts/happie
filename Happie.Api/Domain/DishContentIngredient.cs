using Happie.Shared.Domain;

namespace Happie.Api.Domain;

/// <summary>An ingredient of a dish without IDs, checks, or sort order.</summary>
public record DishContentIngredient(
    double Amount,
    UnitOfMeasurement Unit,
    string Name);
