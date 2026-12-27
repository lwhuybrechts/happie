using Azure.Data.Tables;
using Happie.Api.Domain;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Xunit;

namespace Happie.Api.IntegrationTests.PublicDishes;

/// <summary>Integration tests for <see cref="PublicDishVariantRepository"/> against Azurite.</summary>
public class PublicDishVariantRepositoryIntegrationTests
{
    private const string TableName = "PublicDishVariants";

    private readonly TableServiceClient _tableServiceClient;
    private readonly PublicDishVariantRepository _sut;

    public PublicDishVariantRepositoryIntegrationTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        _tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(_tableServiceClient, TableName);

        _sut = new PublicDishVariantRepository(new TableStorageClient(_tableServiceClient), new PublicDishVariantMapper());
    }

    [Fact]
    public async Task UpsertAsync_NewVariant_IsReturnedByGet()
    {
        // Arrange.
        var variant = CreateVariant(Guid.NewGuid());

        // Act.
        await _sut.UpsertAsync(variant);
        var result = await _sut.GetAsync(variant.FamilyId, variant.HouseholdId, variant.SavedDishId);

        // Assert.
        Assert.Equal(variant, result);
    }

    [Fact]
    public async Task UpsertAsync_ExistingVariant_ReplacesRow()
    {
        // Arrange.
        var variant = CreateVariant(Guid.NewGuid());
        await _sut.UpsertAsync(variant);
        var changed = variant with { Description = "Andere naam", ContentHash = "def456" };

        // Act.
        await _sut.UpsertAsync(changed);
        var result = await _sut.GetByFamilyAsync(variant.FamilyId);

        // Assert.
        Assert.Equal([changed], result);
    }

    [Fact]
    public async Task GetAsync_UnknownVariant_ReturnsNull()
    {
        // Arrange.
        var variant = CreateVariant(Guid.NewGuid());

        // Act.
        var result = await _sut.GetAsync(variant.FamilyId, variant.HouseholdId, variant.SavedDishId);

        // Assert.
        Assert.Null(result);
    }

    [Fact]
    public async Task GetByFamilyAsync_TwoFamilies_ReturnsOnlyRowsOfRequestedFamily()
    {
        // Arrange.
        var familyId = Guid.NewGuid();
        var first = CreateVariant(familyId);
        var second = CreateVariant(familyId);
        var otherFamily = CreateVariant(Guid.NewGuid());
        await _sut.UpsertAsync(first);
        await _sut.UpsertAsync(second);
        await _sut.UpsertAsync(otherFamily);

        // Act.
        var result = await _sut.GetByFamilyAsync(familyId);

        // Assert.
        Assert.Equal(
            new[] { first, second }.OrderBy(x => x.SavedDishId),
            result.OrderBy(x => x.SavedDishId));
    }

    [Fact]
    public async Task GetByFamilyAsync_SameHouseholdTwoDishes_ReturnsBothRows()
    {
        // Arrange.
        var familyId = Guid.NewGuid();
        var householdId = Guid.NewGuid();
        var first = CreateVariant(familyId) with { HouseholdId = householdId };
        var second = CreateVariant(familyId) with { HouseholdId = householdId };
        await _sut.UpsertAsync(first);
        await _sut.UpsertAsync(second);

        // Act.
        var result = await _sut.GetByFamilyAsync(familyId);

        // Assert.
        Assert.Equal(2, result.Count);
    }

    [Fact]
    public async Task DeleteAsync_ExistingVariant_RemovesOnlyThatVariant()
    {
        // Arrange.
        var familyId = Guid.NewGuid();
        var removed = CreateVariant(familyId);
        var kept = CreateVariant(familyId);
        await _sut.UpsertAsync(removed);
        await _sut.UpsertAsync(kept);

        // Act.
        await _sut.DeleteAsync(familyId, removed.HouseholdId, removed.SavedDishId);
        var result = await _sut.GetByFamilyAsync(familyId);

        // Assert.
        Assert.Equal([kept], result);
    }

    [Fact]
    public async Task DeleteAsync_UnknownVariant_DoesNotThrow()
    {
        // Arrange.
        var variant = CreateVariant(Guid.NewGuid());

        // Act.
        var exception = await Record.ExceptionAsync(() => _sut.DeleteAsync(variant.FamilyId, variant.HouseholdId, variant.SavedDishId));

        // Assert.
        Assert.Null(exception);
    }

    [Fact]
    public async Task UpsertAsync_NewVariant_StoresRowUnderFamilyPartitionWithHouseholdAndDishAsRowKey()
    {
        // Arrange.
        var variant = CreateVariant(Guid.NewGuid());

        // Act.
        await _sut.UpsertAsync(variant);
        var entity = await _tableServiceClient
            .GetTableClient(TableName)
            .GetEntityAsync<TableEntity>(variant.FamilyId.ToString(), $"{variant.HouseholdId}_{variant.SavedDishId}");

        // Assert.
        Assert.Equal(variant.ContentHash, entity.Value.GetString("ContentHash"));
    }

    private static PublicDishVariant CreateVariant(Guid familyId) =>
        new(
            familyId,
            Guid.NewGuid(),
            Guid.NewGuid(),
            "Lasagne",
            "abc123",
            new DateTimeOffset(2025, 8, 2, 12, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2025, 8, 1, 12, 0, 0, TimeSpan.Zero));
}
