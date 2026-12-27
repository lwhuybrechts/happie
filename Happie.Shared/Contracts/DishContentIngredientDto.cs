using System.Text.Json.Serialization;
using Happie.Shared.Domain;

namespace Happie.Shared.Contracts;

/// <summary>An ingredient of a dish variant, without identifiers or check state.</summary>
public record DishContentIngredientDto(
    [property: JsonPropertyName("amount")] double Amount,
    [property: JsonPropertyName("unit")] UnitOfMeasurement Unit,
    [property: JsonPropertyName("name")] string Name);
