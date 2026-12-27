using Azure.Data.Tables;
using Happie.Api.Domain;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Xunit;

namespace Happie.Api.IntegrationTests.PublicDishes;

/// <summary>Integration tests for <see cref="PublicDishFamilyRepository"/> against Azurite.</summary>
public class PublicDishFamilyRepositoryIntegrationTests
{
    private const string TableName = "PublicDishFamilies";

    private readonly TableServiceClient _tableServiceClient;
    private readonly PublicDishFamilyRepository _sut;

    public PublicDishFamilyRepositoryIntegrationTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        _tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(_tableServiceClient, TableName);

        _sut = new PublicDishFamilyRepository(new TableStorageClient(_tableServiceClient), new PublicDishFamilyMapper());
    }

    [Fact]
    public async Task UpsertAsync_NewFamily_IsReturnedByGetAll()
    {
        // Arrange.
        var family = CreateFamily("Lasagne", 3);

        // Act.
        await _sut.UpsertAsync(family);
        var result = await _sut.GetAllAsync();

        // Assert.
        Assert.Equal([family], result);
    }

    [Fact]
    public async Task UpsertAsync_ExistingFamily_ReplacesRow()
    {
        // Arrange.
        var family = CreateFamily("Lasagne", 3);
        await _sut.UpsertAsync(family);
        var changed = family with { Description = "Lasagne bolognese", HouseholdCount = 5 };

        // Act.
        await _sut.UpsertAsync(changed);
        var result = await _sut.GetAllAsync();

        // Assert.
        Assert.Equal([changed], result);
    }

    [Fact]
    public async Task GetAllAsync_MultipleFamilies_ReturnsAll()
    {
        // Arrange.
        var first = CreateFamily("Lasagne", 2);
        var second = CreateFamily("Stamppot", 4);
        await _sut.UpsertAsync(first);
        await _sut.UpsertAsync(second);

        // Act.
        var result = await _sut.GetAllAsync();

        // Assert.
        Assert.Equal(
            new[] { first, second }.OrderBy(x => x.FamilyId),
            result.OrderBy(x => x.FamilyId));
    }

    [Fact]
    public async Task GetAllAsync_EmptyTable_ReturnsEmptyList()
    {
        // Arrange.
        // Act.
        var result = await _sut.GetAllAsync();

        // Assert.
        Assert.Empty(result);
    }

    [Fact]
    public async Task DeleteAsync_ExistingFamily_RemovesOnlyThatFamily()
    {
        // Arrange.
        var removed = CreateFamily("Lasagne", 2);
        var kept = CreateFamily("Stamppot", 4);
        await _sut.UpsertAsync(removed);
        await _sut.UpsertAsync(kept);

        // Act.
        await _sut.DeleteAsync(removed.FamilyId);
        var result = await _sut.GetAllAsync();

        // Assert.
        Assert.Equal([kept], result);
    }

    [Fact]
    public async Task DeleteAsync_UnknownFamily_DoesNotThrow()
    {
        // Arrange.
        var familyId = Guid.NewGuid();

        // Act.
        var exception = await Record.ExceptionAsync(() => _sut.DeleteAsync(familyId));

        // Assert.
        Assert.Null(exception);
    }

    [Fact]
    public async Task UpsertAsync_NewFamily_StoresRowUnderFamiliesPartitionWithFamilyIdAsRowKey()
    {
        // Arrange.
        var family = CreateFamily("Lasagne", 3);

        // Act.
        await _sut.UpsertAsync(family);
        var entity = await _tableServiceClient
            .GetTableClient(TableName)
            .GetEntityAsync<TableEntity>("families", family.FamilyId.ToString());

        // Assert.
        Assert.Equal(family.FamilyId.ToString(), entity.Value.RowKey);
    }

    private static PublicDishFamily CreateFamily(string description, int householdCount) =>
        new(
            Guid.NewGuid(),
            description,
            householdCount,
            new DateTimeOffset(2025, 8, 1, 12, 0, 0, TimeSpan.Zero));
}
