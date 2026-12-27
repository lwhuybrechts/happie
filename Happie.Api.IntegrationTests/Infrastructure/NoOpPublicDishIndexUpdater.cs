using Happie.Api.Services;

namespace Happie.Api.IntegrationTests.Infrastructure;

/// <summary>A no-op index updater used in integration tests that do not cover the public dish index.</summary>
internal class NoOpPublicDishIndexUpdater : IPublicDishIndexUpdater
{
    /// <inheritdoc/>
    public Task RefreshVariantAsync(Guid householdId, Guid savedDishId, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
