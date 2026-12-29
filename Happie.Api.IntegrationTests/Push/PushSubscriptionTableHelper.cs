using Azure.Data.Tables;
using Happie.Api.Domain;
using Happie.Api.Infrastructure.Entities;
using Happie.Shared.Domain;

namespace Happie.Api.IntegrationTests.Push;

/// <summary>Helper that writes legacy push subscription rows, whose row key is the person id, straight into the table.</summary>
public static class PushSubscriptionTableHelper
{
    /// <summary>The name of the push subscriptions table.</summary>
    public const string TableName = "PushSubscriptions";

    /// <summary>Creates a subscription for the given person and endpoint.</summary>
    public static PushSubscription CreateSubscription(Guid householdId, Guid personId, string endpoint) =>
        new(personId, householdId, endpoint, "p256dh-key", "auth-key", Locale.Nl);

    /// <summary>Writes a legacy row (row key is the person id, no PersonId property) to the table.</summary>
    public static async Task AddLegacyRowAsync(TableServiceClient tableServiceClient, PushSubscription subscription)
    {
        var entity = new PushSubscriptionEntity
        {
            PartitionKey = subscription.HouseholdId.ToString(),
            RowKey = subscription.HousemateId.ToString(),
            Endpoint = subscription.Endpoint,
            P256dhKey = subscription.P256dhKey,
            AuthKey = subscription.AuthKey,
            Locale = subscription.Locale,
        };

        await tableServiceClient.GetTableClient(TableName).UpsertEntityAsync(entity);
    }

    /// <summary>Returns the row keys that are stored for a household, sorted.</summary>
    public static List<string> GetRowKeys(TableServiceClient tableServiceClient, Guid householdId) =>
        tableServiceClient.GetTableClient(TableName)
            .Query<TableEntity>(x => x.PartitionKey == householdId.ToString())
            .Select(x => x.RowKey)
            .Order()
            .ToList();
}
