using System.Reflection;
using System.Text.Json.Serialization;
using Happie.Shared.Contracts;

namespace Happie.Api.Tests.Contracts;

/// <summary>Verifies that the public dish contracts carry no identifiers of households, dishes, or ingredients.</summary>
public class PublicDishContractsTests
{
    private static readonly HashSet<string> ForbiddenNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "id",
        "householdId",
        "householdName",
        "savedDishId",
        "dishFamilyId",
        "copiedFromDishId",
        "ingredientId",
        "instructionId",
        "isChecked",
    };

    public static TheoryData<Type> ContractTypes => new()
    {
        typeof(PublicDishEntryDto),
        typeof(DishVariantGroupDto),
        typeof(DishContentDto),
        typeof(DishContentIngredientDto),
        typeof(DishVariantsResponse),
        typeof(PublicDishPageResponse),
    };

    [Theory]
    [MemberData(nameof(ContractTypes))]
    public void Properties_PublicDishContract_HaveNoIdentifierPropertyNames(Type contractType)
    {
        // Arrange.
        var types = CollectContractTypes(contractType);

        // Act.
        var found = types
            .SelectMany(x => x.GetProperties().Select(y => $"{x.Name}.{y.Name}"))
            .Where(x => ForbiddenNames.Contains(x.Split('.')[1]))
            .ToList();

        // Assert.
        Assert.Empty(found);
    }

    [Theory]
    [MemberData(nameof(ContractTypes))]
    public void WireNames_PublicDishContract_HaveNoIdentifierNames(Type contractType)
    {
        // Arrange.
        var types = CollectContractTypes(contractType);

        // Act.
        var found = types
            .SelectMany(x => x.GetProperties().Select(y => (Type: x.Name, Wire: y.GetCustomAttribute<JsonPropertyNameAttribute>()?.Name ?? y.Name)))
            .Where(x => ForbiddenNames.Contains(x.Wire))
            .Select(x => $"{x.Type}.{x.Wire}")
            .ToList();

        // Assert.
        Assert.Empty(found);
    }

    // Collects the contract type and every contract type nested in its property types.
    private static List<Type> CollectContractTypes(Type root)
    {
        var result = new List<Type>();
        var pending = new Stack<Type>();
        pending.Push(root);

        while (pending.Count > 0)
        {
            var type = pending.Pop();
            if (result.Contains(type))
                continue;

            result.Add(type);
            foreach (var property in type.GetProperties())
            {
                var propertyTypes = property.PropertyType.IsGenericType
                    ? property.PropertyType.GetGenericArguments()
                    : new[] { property.PropertyType };
                foreach (var propertyType in propertyTypes.Where(x => x.Namespace == typeof(PublicDishEntryDto).Namespace))
                    pending.Push(propertyType);
            }
        }

        return result;
    }
}
