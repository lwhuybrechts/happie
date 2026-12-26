using Azure.Data.Tables;
using Happie.E2ETests.Infrastructure;

namespace Happie.E2ETests.Screenshots;

/// <summary>
/// Resets the test household before a capture run (every row removed, baseline seeded again) and removes the day data of the fixed dates before each
/// device run, so every run and every device starts from the same data.
/// </summary>
public static class ScreenshotDataReset
{
    private static readonly string[] DayTables = ["AttendanceRecords", "Comments", "DayHistory", "DayPlanDishLinks", "DishRecords"];

    // The row keys of these tables start with the date. The ranges cover the days of the statistics seed data (see ScreenshotStatsSeed), the calendar
    // month and the days of the states. The state days run from 2026-05-01 for one day per manifest entry.
    private static readonly (string Start, string End)[] RowKeyRanges =
    [
        ("2025-10-01", "2026-03-01"),
        ("2026-03-01", "2026-04-01"),
        ("2026-05-01", "2028-01-01"),
    ];

    // Every table that holds rows of the test household. All of them use the household ID as the partition key.
    private static readonly string[] HouseholdTables =
    [
        "AttendanceRecords", "Comments", "CookingInstructions", "DayHistory", "DayPlanDishLinks", "DishRecords", "Housemates", "IngredientChecks",
        "Ingredients", "PushSubscriptions", "RecipeSummaries", "SavedDishes",
    ];

    /// <summary>
    /// Deletes every row of the test household in every table (housemates, guests, saved dishes, recipes and all day data), so leftovers of earlier runs
    /// cannot show up in a set, and then seeds the same baseline as a fresh database. Every capture run starts here, so every set sees identical data.
    /// </summary>
    public static async Task ResetHouseholdAsync(HappieAppFixture fixture)
    {
        foreach (var tableName in HouseholdTables)
        {
            var client = new TableClient(HappieAppFixture.StorageConnectionString, tableName);
            await client.CreateIfNotExistsAsync();

            var rows = client.QueryAsync<TableEntity>($"PartitionKey eq '{HappieAppFixture.HouseholdId}'", select: ["PartitionKey", "RowKey"]);

            await foreach (var row in rows)
                await client.DeleteEntityAsync(row.PartitionKey, row.RowKey);
        }

        ScreenshotStatsSeed.InvalidateAll();
        await fixture.SeedBaselineAsync();
    }

    /// <summary>Deletes every attendance, comment, history, dish link and dish row on the fixed dates.</summary>
    public static async Task ClearAsync()
    {
        // The statistics seed data is removed below, so it has to be created again.
        ScreenshotStatsSeed.Invalidate();

        foreach (var tableName in DayTables)
        {
            var client = new TableClient(HappieAppFixture.StorageConnectionString, tableName);
            await client.CreateIfNotExistsAsync();

            foreach (var (rangeStart, rangeEnd) in RowKeyRanges)
            {
                var filter = $"PartitionKey eq '{HappieAppFixture.HouseholdId}' and RowKey ge '{rangeStart}' and RowKey lt '{rangeEnd}'";
                var rows = client.QueryAsync<TableEntity>(filter, select: ["PartitionKey", "RowKey"]);

                await foreach (var row in rows)
                    await client.DeleteEntityAsync(row.PartitionKey, row.RowKey);
            }
        }
    }
}
