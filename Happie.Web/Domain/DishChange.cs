using Happie.Shared.Contracts;

namespace Happie.Web.Domain;

/// <summary>
/// One difference between the own and another version of a dish that can be taken over on its own.
/// Which members are filled depends on <see cref="Kind"/>:
/// Description and Summary use <see cref="Text"/>, Duration and Servings use <see cref="Number"/>,
/// ingredient changes use <see cref="Ingredient"/> (Removed: the own ingredient, Changed: the new ingredient
/// with <see cref="PreviousIngredient"/> as the own one), instruction changes use <see cref="Text"/>
/// (Removed: the own text, Changed: the new text with <see cref="PreviousText"/> as the own one).
/// <see cref="Anchors"/> lists the preceding items of the other version, nearest first, and places an added item.
/// <see cref="Order"/> lists all items of the other version in order and applies to whatever items exist.
/// </summary>
public sealed record DishChange(
    DishChangeKind Kind,
    string? Text = null,
    string? PreviousText = null,
    int? Number = null,
    DishContentIngredientDto? Ingredient = null,
    DishContentIngredientDto? PreviousIngredient = null,
    IReadOnlyList<DishOrderSlot>? Anchors = null,
    IReadOnlyList<DishOrderSlot>? Order = null);
