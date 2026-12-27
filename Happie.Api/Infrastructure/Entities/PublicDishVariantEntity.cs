namespace Happie.Api.Infrastructure.Entities;

/// <summary>Azure Table Storage entity representing the published variant of one saved dish in a family.</summary>
public class PublicDishVariantEntity : MyTableEntity
{
    /// <summary>Parameterless constructor required for Azure Table Storage deserialization.</summary>
    public PublicDishVariantEntity() { }

    /// <summary>Initializes with PK={DishFamilyId} and RK={HouseholdId}_{SavedDishId}.</summary>
    public PublicDishVariantEntity(Guid familyId, Guid householdId, Guid savedDishId)
    {
        PartitionKey = familyId.ToString();
        RowKey = $"{householdId}_{savedDishId}";
    }

    /// <summary>Description of the variant.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Hash of the variant content.</summary>
    public string ContentHash { get; set; } = string.Empty;

    /// <summary>When the content of the variant last changed.</summary>
    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>When the dish joined the family.</summary>
    public DateTimeOffset FamilyJoinedAt { get; set; }
}
