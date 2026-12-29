using Azure.Data.Tables;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Entities;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Xunit;

namespace Happie.Api.IntegrationTests.Push;

/// <summary>Integration tests for <see cref="PushSubscriptionRepository"/> against Azurite, with legacy and new rows.</summary>
public class PushSubscriptionRepositoryIntegrationTests
{
    private readonly TableServiceClient _tableServiceClient;
    private readonly PushSubscriptionRepository _sut;

    public PushSubscriptionRepositoryIntegrationTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        _tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(_tableServiceClient, PushSubscriptionTableHelper.TableName);

        _sut = new PushSubscriptionRepository(new TableStorageClient(_tableServiceClient), new PushSubscriptionMapper());
    }

    [Fact]
    public async Task GetAllAsync_LegacyAndNewRows_ReturnsBothWithPersonIds()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var legacyPersonId = Guid.NewGuid();
        var newPersonId = Guid.NewGuid();
        var legacy = PushSubscriptionTableHelper.CreateSubscription(householdId, legacyPersonId, "https://push.example.com/legacy");
        var current = PushSubscriptionTableHelper.CreateSubscription(householdId, newPersonId, "https://push.example.com/new");
        await PushSubscriptionTableHelper.AddLegacyRowAsync(_tableServiceClient, legacy);
        await _sut.UpsertAsync(current);

        // Act.
        var result = await _sut.GetAllAsync(householdId);

        // Assert.
        Assert.Equal(
            new[] { legacy, current }.OrderBy(x => x.Endpoint).ToList(),
            result.OrderBy(x => x.Endpoint).ToList());
    }

    [Fact]
    public async Task GetByPersonAsync_LegacyAndNewRowsOfSamePerson_ReturnsAllDevices()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        var legacy = PushSubscriptionTableHelper.CreateSubscription(householdId, personId, "https://push.example.com/legacy");
        var current = PushSubscriptionTableHelper.CreateSubscription(householdId, personId, "https://push.example.com/new");
        var other = PushSubscriptionTableHelper.CreateSubscription(householdId, Guid.NewGuid(), "https://push.example.com/other");
        await PushSubscriptionTableHelper.AddLegacyRowAsync(_tableServiceClient, legacy);
        await _sut.UpsertAsync(current);
        await _sut.UpsertAsync(other);

        // Act.
        var result = await _sut.GetByPersonAsync(householdId, personId);

        // Assert.
        Assert.Equal(
            new[] { legacy.Endpoint, current.Endpoint }.Order().ToList(),
            result.Select(x => x.Endpoint).Order().ToList());
    }

    [Fact]
    public async Task UpsertAsync_LegacyRowWithSameEndpoint_ReplacesLegacyRow()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        var subscription = PushSubscriptionTableHelper.CreateSubscription(householdId, personId, "https://push.example.com/device");
        await PushSubscriptionTableHelper.AddLegacyRowAsync(_tableServiceClient, subscription);

        // Act.
        await _sut.UpsertAsync(subscription);

        // Assert.
        Assert.Equal(
            [PushSubscriptionEntity.ComputeRowKey(subscription.Endpoint)],
            PushSubscriptionTableHelper.GetRowKeys(_tableServiceClient, householdId));
    }

    [Fact]
    public async Task UpsertAsync_LegacyRowWithOtherEndpoint_KeepsLegacyRow()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        var legacy = PushSubscriptionTableHelper.CreateSubscription(householdId, personId, "https://push.example.com/legacy");
        var current = PushSubscriptionTableHelper.CreateSubscription(householdId, personId, "https://push.example.com/new");
        await PushSubscriptionTableHelper.AddLegacyRowAsync(_tableServiceClient, legacy);

        // Act.
        await _sut.UpsertAsync(current);

        // Assert.
        Assert.Equal(
            new[] { personId.ToString(), PushSubscriptionEntity.ComputeRowKey(current.Endpoint) }.Order().ToList(),
            PushSubscriptionTableHelper.GetRowKeys(_tableServiceClient, householdId));
    }

    [Fact]
    public async Task UpsertAsync_OtherPersonOwnsLegacyEndpoint_TransfersOwnership()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var previousOwnerId = Guid.NewGuid();
        var newOwnerId = Guid.NewGuid();
        var endpoint = "https://push.example.com/shared-device";
        await PushSubscriptionTableHelper.AddLegacyRowAsync(
            _tableServiceClient,
            PushSubscriptionTableHelper.CreateSubscription(householdId, previousOwnerId, endpoint));

        // Act.
        await _sut.UpsertAsync(PushSubscriptionTableHelper.CreateSubscription(householdId, newOwnerId, endpoint));
        var result = await _sut.GetAllAsync(householdId);

        // Assert.
        Assert.Equal([(newOwnerId, endpoint)], result.Select(x => (x.HousemateId, x.Endpoint)).ToList());
    }

    [Fact]
    public async Task DeleteByEndpointAsync_LegacyRowWithSameEndpoint_DeletesLegacyRow()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var subscription = PushSubscriptionTableHelper.CreateSubscription(householdId, Guid.NewGuid(), "https://push.example.com/device");
        await PushSubscriptionTableHelper.AddLegacyRowAsync(_tableServiceClient, subscription);

        // Act.
        await _sut.DeleteByEndpointAsync(householdId, subscription.HousemateId, subscription.Endpoint);

        // Assert.
        Assert.Empty(PushSubscriptionTableHelper.GetRowKeys(_tableServiceClient, householdId));
    }

    [Fact]
    public async Task DeleteByEndpointAsync_OtherPerson_KeepsRow()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var subscription = PushSubscriptionTableHelper.CreateSubscription(householdId, Guid.NewGuid(), "https://push.example.com/device");
        await _sut.UpsertAsync(subscription);

        // Act.
        await _sut.DeleteByEndpointAsync(householdId, Guid.NewGuid(), subscription.Endpoint);

        // Assert.
        Assert.Equal(
            [PushSubscriptionEntity.ComputeRowKey(subscription.Endpoint)],
            PushSubscriptionTableHelper.GetRowKeys(_tableServiceClient, householdId));
    }

    [Fact]
    public async Task DeleteAllByPersonAsync_LegacyAndNewRows_DeletesOnlyThatPerson()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var personId = Guid.NewGuid();
        var other = PushSubscriptionTableHelper.CreateSubscription(householdId, Guid.NewGuid(), "https://push.example.com/other");
        await PushSubscriptionTableHelper.AddLegacyRowAsync(
            _tableServiceClient,
            PushSubscriptionTableHelper.CreateSubscription(householdId, personId, "https://push.example.com/legacy"));
        await _sut.UpsertAsync(PushSubscriptionTableHelper.CreateSubscription(householdId, personId, "https://push.example.com/new"));
        await _sut.UpsertAsync(other);

        // Act.
        await _sut.DeleteAllByPersonAsync(householdId, personId);

        // Assert.
        Assert.Equal(
            [PushSubscriptionEntity.ComputeRowKey(other.Endpoint)],
            PushSubscriptionTableHelper.GetRowKeys(_tableServiceClient, householdId));
    }
}
