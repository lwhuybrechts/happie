namespace Happie.Api.Infrastructure.Entities;

/// <summary>Azure Table Storage entity representing a family of public dish variants in the public dishes index.</summary>
public class PublicDishFamilyEntity : MyTableEntity
{
    /// <summary>The fixed partition key shared by all family rows.</summary>
    public const string FamiliesPartitionKey = "families";

    /// <summary>Parameterless constructor required for Azure Table Storage deserialization.</summary>
    public PublicDishFamilyEntity() { }

    /// <summary>Initializes with PK="families" and RK={DishFamilyId}.</summary>
    public PublicDishFamilyEntity(Guid familyId)
    {
        PartitionKey = FamiliesPartitionKey;
        RowKey = familyId.ToString();
    }

    /// <summary>Representative description of the family.</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>Number of distinct households with a visible variant in the family.</summary>
    public int HouseholdCount { get; set; }

    /// <summary>The most recent change of any variant in the family.</summary>
    public DateTimeOffset LastChangedAt { get; set; }
}
