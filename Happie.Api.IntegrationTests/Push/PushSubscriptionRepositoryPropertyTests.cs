using Azure.Data.Tables;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;

namespace Happie.Api.IntegrationTests.Push;

/// <summary>Property-based tests for <see cref="PushSubscriptionRepository"/> against Azurite.</summary>
public class PushSubscriptionRepositoryPropertyTests
{
    private const int PersonCount = 3;
    private const int EndpointCount = 4;

    private static readonly Guid[] PersonIds = Enumerable.Range(0, PersonCount).Select(x => Guid.NewGuid()).ToArray();

    private readonly TableServiceClient _tableServiceClient;
    private readonly PushSubscriptionRepository _sut;

    public PushSubscriptionRepositoryPropertyTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        _tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(_tableServiceClient, PushSubscriptionTableHelper.TableName);

        _sut = new PushSubscriptionRepository(new TableStorageClient(_tableServiceClient), new PushSubscriptionMapper());
    }

    // Feature: push-notification-settings, Property 5: Subscription registry equals the reference model
    /// <summary>
    /// For any initial set of subscriptions (new and legacy format) and any sequence of subscribe and unsubscribe
    /// operations, the stored subscriptions equal the reference model.
    /// Validates: Requirements 5.1, 5.2, 5.3, 5.4, 6.1, 6.2
    /// </summary>
    [Property(MaxTest = 100)]
    public Property PushSubscriptionRepository_AnyOperationSequence_EqualsReferenceModel()
    {
        var rowGen = Gen.Choose(0, PersonCount - 1).SelectMany(person =>
            Gen.Choose(0, EndpointCount - 1).SelectMany(endpoint =>
                Gen.Elements(true, false).Select(isLegacy => (Person: person, Endpoint: endpoint, IsLegacy: isLegacy))));
        var operationGen = Gen.Elements(true, false).SelectMany(isSubscribe =>
            Gen.Choose(0, PersonCount - 1).SelectMany(person =>
                Gen.Choose(0, EndpointCount - 1).Select(endpoint => (IsSubscribe: isSubscribe, Person: person, Endpoint: endpoint))));
        var scenarioGen = Gen.Choose(0, 6).SelectMany(rowCount =>
            Gen.Choose(0, 10).SelectMany(operationCount =>
                Gen.ListOf(rowGen, rowCount).SelectMany(rows =>
                    Gen.ListOf(operationGen, operationCount).Select(operations => (Rows: rows.ToList(), Operations: operations.ToList())))));

        return Prop.ForAll(
            Arb.From(scenarioGen),
            async scenario =>
            {
                // Arrange.
                // A fresh household per iteration keeps iterations apart without cleanup.
                var householdId = Guid.NewGuid();
                var model = new Dictionary<string, Guid>();
                var legacyPersons = new HashSet<int>();
                foreach (var row in scenario.Rows)
                {
                    var endpoint = EndpointOf(row.Endpoint);
                    if (model.ContainsKey(endpoint))
                        continue;

                    var subscription = PushSubscriptionTableHelper.CreateSubscription(householdId, PersonIds[row.Person], endpoint);
                    if (row.IsLegacy && legacyPersons.Add(row.Person))
                        await PushSubscriptionTableHelper.AddLegacyRowAsync(_tableServiceClient, subscription);
                    else
                        await _sut.UpsertAsync(subscription);

                    model[endpoint] = PersonIds[row.Person];
                }

                // Act.
                foreach (var operation in scenario.Operations)
                {
                    var endpoint = EndpointOf(operation.Endpoint);
                    var personId = PersonIds[operation.Person];
                    if (operation.IsSubscribe)
                    {
                        await _sut.UpsertAsync(PushSubscriptionTableHelper.CreateSubscription(householdId, personId, endpoint));
                        model[endpoint] = personId;
                    }
                    else
                    {
                        await _sut.DeleteByEndpointAsync(householdId, personId, endpoint);
                        if (model.TryGetValue(endpoint, out var owner) && owner == personId)
                            model.Remove(endpoint);
                    }
                }

                var stored = await _sut.GetAllAsync(householdId);

                // Assert.
                var expected = model.Select(x => (x.Key, x.Value)).Order().ToList();
                var actual = stored.Select(x => (x.Endpoint, x.HousemateId)).Order().ToList();
                var perPersonMatches = true;
                foreach (var personId in PersonIds)
                {
                    var ownEndpoints = (await _sut.GetByPersonAsync(householdId, personId)).Select(x => x.Endpoint).Order().ToList();
                    var expectedEndpoints = model.Where(x => x.Value == personId).Select(x => x.Key).Order().ToList();
                    perPersonMatches &= ownEndpoints.SequenceEqual(expectedEndpoints);
                }

                return (expected.SequenceEqual(actual) && perPersonMatches)
                    .Label($"Expected [{string.Join(", ", expected)}] but stored [{string.Join(", ", actual)}]");
            });
    }

    private static string EndpointOf(int index) => $"https://push.example.com/device-{index}";
}
