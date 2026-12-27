namespace Happie.Web.Domain;

/// <summary>The part of a dish that a <see cref="DishChange"/> describes.</summary>
public enum DishChangeKind
{
    Description,
    Summary,
    Duration,
    Servings,
    IngredientAdded,
    IngredientRemoved,
    IngredientChanged,
    IngredientOrder,
    InstructionAdded,
    InstructionRemoved,
    InstructionChanged,
    InstructionOrder
}
