using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Microsoft.Extensions.Logging;

namespace Happie.Api.Services;

/// <summary>Converts free-text dish records into saved dish links (retroactive conversion).</summary>
public class SavedDishRecordConverter : ISavedDishRecordConverter
{
    private readonly IDishRepository _dishRepository;
    private readonly IDayPlanDishLinkRepository _dayPlanDishLinkRepository;
    private readonly ILogger<SavedDishRecordConverter> _logger;

    /// <summary>Initializes a new instance of <see cref="SavedDishRecordConverter"/>.</summary>
    public SavedDishRecordConverter(
        IDishRepository dishRepository,
        IDayPlanDishLinkRepository dayPlanDishLinkRepository,
        ILogger<SavedDishRecordConverter> logger)
    {
        _dishRepository = dishRepository;
        _dayPlanDishLinkRepository = dayPlanDishLinkRepository;
        _logger = logger;
    }

    /// <inheritdoc/>
    public async Task ConvertMatchingDishRecordsAsync(Guid householdId, SavedDish savedDish, IReadOnlyList<SavedDish> allSavedDishes, CancellationToken cancellationToken = default)
    {
        var dishRecords = await _dishRepository.GetAllByPartitionAsync(householdId, cancellationToken);

        // Only convert records that have NO existing links.
        var existingLinks = await _dayPlanDishLinkRepository.GetAllByHouseholdAsync(householdId, cancellationToken);
        var datesWithLinks = existingLinks.Select(x => x.Date).ToHashSet();

        var recordsWithoutLinks = dishRecords
            .Where(x => !datesWithLinks.Contains(x.Date) &&
                        !string.IsNullOrWhiteSpace(x.Description))
            .ToList();

        foreach (var record in recordsWithoutLinks)
        {
            try
            {
                var trimmedDescription = record.Description.Trim();

                // Use the shared matcher to resolve single or multi-part descriptions.
                var matchedDishes = SavedDishMatcher.TryMatchAll(trimmedDescription, allSavedDishes);
                if (matchedDishes is null)
                    continue;

                // Only convert if the newly created/reactivated savedDish is among the matches.
                if (!matchedDishes.Any(x => x.Id == savedDish.Id))
                    continue;

                // Create links for all matched dishes.
                for (var i = 0; i < matchedDishes.Count; i++)
                {
                    var link = new DayPlanDishLink(householdId, record.Date, matchedDishes[i].Id, i);
                    await _dayPlanDishLinkRepository.CreateAsync(link, cancellationToken);
                }

                var clearedRecord = record with { Description = string.Empty };
                await _dishRepository.UpsertAsync(clearedRecord, cancellationToken);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Failed to convert DishRecord {Date} to link SavedDish {SavedDishId} in household {HouseholdId}.",
                    record.Date,
                    savedDish.Id,
                    householdId);
            }
        }
    }
}
