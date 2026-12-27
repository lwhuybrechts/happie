using Azure;
using Azure.Data.Tables;
using Happie.E2ETests.Infrastructure;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;

namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The data behind the public dish states: two other households that publish dishes, so the test household sees public families it does not have yet.
/// The data is created through the API, so the index tables are filled by the real handlers, and then the dates of the index rows are set to fixed values,
/// so the sets show the same dates and the same order in every run. <see cref="ScreenshotDataReset.ResetHouseholdAsync"/> removes it at the start of every run.
/// <list type="bullet">
/// <item>Pumpkin soup: two versions that differ (one household each), so the variant picker shows two cards.</item>
/// <item>Chili sin carne: one version with a recipe, so the preview shows content.</item>
/// <item>Pad thai, Shakshuka, Falafel wraps, Greek salad: one version each without a recipe. Together with the two above the panel holds more than five entries.</item>
/// <item>Fish and chips: the test household has a dish with this description, so copying it asks for another description.</item>
/// <item>Spaghetti bolognese: the test household published it and both other households copied it and changed the recipe, so the dish has two differing versions and the compare flow starts with the variant picker.</item>
/// </list>
/// </summary>
public static class ScreenshotPublicDishSeed
{
    /// <summary>The ID of the first other household.</summary>
    public const string FirstHouseholdId = "00000000-0000-0000-0000-000000000010";

    /// <summary>The ID of the second other household.</summary>
    public const string SecondHouseholdId = "00000000-0000-0000-0000-000000000020";

    /// <summary>The description of the family with two differing versions.</summary>
    public const string PumpkinSoupName = "Pumpkin soup";

    /// <summary>The description of the family with one version that has a recipe.</summary>
    public const string ChiliName = "Chili sin carne";

    /// <summary>The description of the family that the test household cannot copy without choosing another description.</summary>
    public const string FishAndChipsName = "Fish and chips";

    private const string FirstHousemateId = "00000000-0000-0000-0000-000000000011";
    private const string SecondHousemateId = "00000000-0000-0000-0000-000000000021";
    private const string FirstPassword = "public-dishes-one-e2e";
    private const string SecondPassword = "public-dishes-two-e2e";
    private const string ApiUrl = "http://localhost:7071/api/";
    private const string SpaghettiName = ScreenshotStatsSeed.SpaghettiName;

    // The descriptions in the order of their fixed dates. A family earlier in the list changed more recently, so it is listed first among equals.
    private static readonly string[] FamilyOrder =
    [
        PumpkinSoupName, ChiliName, "Pad thai", "Shakshuka", "Falafel wraps", "Greek salad", FishAndChipsName, SpaghettiName,
    ];

    private static readonly DateTimeOffset FirstFamilyDate = new(2026, 2, 20, 12, 0, 0, TimeSpan.Zero);

    private static bool s_isSeeded;

    /// <summary>Every household whose rows the seed creates and the reset removes, in the order of their fixed dates.</summary>
    public static IReadOnlyList<string> HouseholdIds { get; } = [HappieAppFixture.HouseholdId, FirstHouseholdId, SecondHouseholdId];

    /// <summary>Forgets the seed after the reset removed it, so the next <see cref="EnsureAsync"/> creates it again.</summary>
    public static void Invalidate() => s_isSeeded = false;

    /// <summary>
    /// Creates the public dishes of the other households when they do not exist yet. An API without the public dish endpoints (the baseline of a comparison)
    /// cannot store them, so the seed stops there and the states that need them do not exist in that set.
    /// </summary>
    public static async Task EnsureAsync(HappieAppFixture fixture)
    {
        if (s_isSeeded)
            return;

        try
        {
            await SeedAsync(fixture);
        }
        catch (HttpRequestException exception) when (exception.StatusCode is System.Net.HttpStatusCode.NotFound or System.Net.HttpStatusCode.MethodNotAllowed)
        {
            // The API does not know the public dish endpoints.
        }

        s_isSeeded = true;
    }

    private static async Task SeedAsync(HappieAppFixture fixture)
    {
        SeedHouseholds();

        var ids = await ScreenshotStatsSeed.EnsurePersistentAsync(fixture);

        // The test household publishes the dish that another household copies and changes.
        await fixture.Api.SetPublicAsync(ids.Spaghetti, true);

        using var first = new HappieApiClient(ApiUrl);
        using var second = new HappieApiClient(ApiUrl);
        await LoginAsync(first, FirstPassword);
        await LoginAsync(second, SecondPassword);

        await PublishPumpkinSoupAsync(first);
        await PublishChiliAsync(first);

        foreach (var description in new[] { "Pad thai", "Shakshuka", "Falafel wraps", "Greek salad", FishAndChipsName })
            await PublishPlainDishAsync(first, description);

        await CopyAndChangeSpaghettiAsync(first);
        await CopyAndChangePumpkinSoupAsync(second);
        await CopyAndChangeSpaghettiAsync(second, CreateSecondSpaghettiSummary(), CreateSecondSpaghettiIngredients(), CreateSecondSpaghettiInstructions());
        await SetFixedDatesAsync();
    }

    // Inserts the two households and their housemates. Upserts keep it repeatable.
    private static void SeedHouseholds()
    {
        var householdsClient = new TableClient(HappieAppFixture.StorageConnectionString, "Households");
        householdsClient.CreateIfNotExists();
        var housematesClient = new TableClient(HappieAppFixture.StorageConnectionString, "Housemates");
        housematesClient.CreateIfNotExists();

        var households = new[]
        {
            (Id: FirstHouseholdId, Name: "Public dishes household one", Password: FirstPassword, HousemateId: FirstHousemateId),
            (Id: SecondHouseholdId, Name: "Public dishes household two", Password: SecondPassword, HousemateId: SecondHousemateId),
        };

        foreach (var household in households)
        {
            householdsClient.UpsertEntity(new TableEntity("households", household.Id)
            {
                ["Name"] = household.Name,
                ["PasswordHash"] = BCrypt.Net.BCrypt.HashPassword(household.Password, 4),
            });
            housematesClient.UpsertEntity(new TableEntity(household.Id, household.HousemateId)
            {
                ["Name"] = "Casey",
                ["Color"] = "#43A047",
                ["IsDeleted"] = false,
            });
        }
    }

    private static async Task LoginAsync(HappieApiClient api, string password)
    {
        var (token, housemate) = await api.LoginAsync(password);
        api.Authenticate(token, housemate.Id);
    }

    private static async Task PublishPumpkinSoupAsync(HappieApiClient api)
    {
        var dish = await api.EnsureSavedDishAsync(PumpkinSoupName);
        await SetRecipeAsync(api, dish.Id, CreatePumpkinSummary(), CreatePumpkinIngredients(), CreatePumpkinInstructions());
        await api.SetPublicAsync(dish.Id, true);
    }

    private static async Task PublishChiliAsync(HappieApiClient api)
    {
        var dish = await api.EnsureSavedDishAsync(ChiliName);

        await SetRecipeAsync(
            api,
            dish.Id,
            new UpdateSummaryRequest("A hearty bean stew with smoked paprika that is ready in half an hour.", 30, 4),
            [
                new(Guid.NewGuid(), 2, UnitOfMeasurement.Can, "Kidney beans", 0),
                new(Guid.NewGuid(), 1, UnitOfMeasurement.Can, "Chopped tomatoes", 1),
                new(Guid.NewGuid(), 1, UnitOfMeasurement.Piece, "Red pepper", 2),
                new(Guid.NewGuid(), 2, UnitOfMeasurement.Tsp, "Smoked paprika", 3),
            ],
            [
                new(Guid.NewGuid(), "Fry the pepper in a large pan until it softens.", 0),
                new(Guid.NewGuid(), "Add the beans, the tomatoes and the paprika and simmer for 20 minutes.", 1),
            ]);

        await api.SetPublicAsync(dish.Id, true);
    }

    private static async Task PublishPlainDishAsync(HappieApiClient api, string description)
    {
        var dish = await api.EnsureSavedDishAsync(description);
        await api.SetPublicAsync(dish.Id, true);
    }

    // The first household copies the public version of the spaghetti of the test household and changes the recipe, so the test household has a differing version.
    private static Task CopyAndChangeSpaghettiAsync(HappieApiClient api) =>
        CopyAndChangeSpaghettiAsync(api, CreateFirstSpaghettiSummary(), CreateFirstSpaghettiIngredients(), CreateFirstSpaghettiInstructions());

    // The household of the client copies the spaghetti and changes the recipe. Neither version has the tomato paste and the oregano of the own recipe.
    private static async Task CopyAndChangeSpaghettiAsync(
        HappieApiClient api,
        UpdateSummaryRequest summary,
        IReadOnlyList<IngredientDto> ingredients,
        IReadOnlyList<CookingInstructionDto> instructions)
    {
        var copy = await CopyAsync(api, SpaghettiName);

        await SetRecipeAsync(api, copy.Id, summary, ingredients, instructions);
    }

    // The second household copies the pumpkin soup of the first household and changes the recipe, so the family has two differing versions.
    private static async Task CopyAndChangePumpkinSoupAsync(HappieApiClient api)
    {
        var copy = await CopyAsync(api, PumpkinSoupName);

        await SetRecipeAsync(
            api,
            copy.Id,
            new UpdateSummaryRequest("A creamy soup of roasted pumpkin with a little chili and coconut milk.", 45, 6),
            [
                new(Guid.NewGuid(), 1000, UnitOfMeasurement.G, "Pumpkin", 0),
                new(Guid.NewGuid(), 1, UnitOfMeasurement.Piece, "Onion", 1),
                new(Guid.NewGuid(), 1, UnitOfMeasurement.Piece, "Red chili", 2),
                new(Guid.NewGuid(), 400, UnitOfMeasurement.Ml, "Coconut milk", 3),
            ],
            [
                new(Guid.NewGuid(), "Roast the pumpkin in the oven for 30 minutes.", 0),
                new(Guid.NewGuid(), "Fry the onion and the chili, add the pumpkin and the coconut milk and blend until smooth.", 1),
            ]);
    }

    // Copies the first public version of the family with the description, as the household of the client.
    private static async Task<SavedDishDto> CopyAsync(HappieApiClient api, string description)
    {
        var entry = (await api.GetPublicDishesAsync()).First(x => x.Description == description);
        var variants = await api.GetPublicVariantsAsync(entry.FamilyId);

        return await api.CopyPublicDishAsync(entry.FamilyId, variants.Groups[0].ContentHash);
    }

    private static async Task SetRecipeAsync(
        HappieApiClient api,
        Guid savedDishId,
        UpdateSummaryRequest summary,
        IReadOnlyList<IngredientDto> ingredients,
        IReadOnlyList<CookingInstructionDto> instructions)
    {
        await api.SetRecipeSummaryAsync(savedDishId, summary);
        await api.SetRecipeIngredientsAsync(savedDishId, ingredients);
        await api.SetRecipeInstructionsAsync(savedDishId, instructions);
    }

    // The real times of the index rows differ per run. Fixed dates give the same picture and the same order in every run.
    private static async Task SetFixedDatesAsync()
    {
        var variantClient = new TableClient(HappieAppFixture.StorageConnectionString, "PublicDishVariants");
        var familyClient = new TableClient(HappieAppFixture.StorageConnectionString, "PublicDishFamilies");
        var latestPerFamily = new Dictionary<string, DateTimeOffset>();

        await foreach (var row in variantClient.QueryAsync<TableEntity>())
        {
            var householdIndex = FindHouseholdIndex(row.RowKey);
            if (householdIndex < 0)
                continue;

            var description = row.GetString("Description");
            var familyIndex = Array.IndexOf(FamilyOrder, description);
            var date = FirstFamilyDate.AddDays(-familyIndex).AddHours(householdIndex);

            await variantClient.UpdateEntityAsync(
                new TableEntity(row.PartitionKey, row.RowKey) { ["ChangedAt"] = date, ["FamilyJoinedAt"] = date },
                ETag.All,
                TableUpdateMode.Merge);

            if (!latestPerFamily.TryGetValue(row.PartitionKey, out var latest) || date > latest)
                latestPerFamily[row.PartitionKey] = date;
        }

        foreach (var (familyId, latest) in latestPerFamily)
        {
            await familyClient.UpdateEntityAsync(
                new TableEntity("families", familyId) { ["LastChangedAt"] = latest },
                ETag.All,
                TableUpdateMode.Merge);
        }
    }

    private static int FindHouseholdIndex(string variantRowKey)
    {
        for (var index = 0; index < HouseholdIds.Count; index++)
        {
            if (variantRowKey.StartsWith($"{HouseholdIds[index]}_", StringComparison.OrdinalIgnoreCase))
                return index;
        }

        return -1;
    }

    private static UpdateSummaryRequest CreateFirstSpaghettiSummary() =>
        new("A slow cooked meat sauce with red wine that is served over fresh spaghetti with grated parmesan.", 60, 6);

    private static IReadOnlyList<IngredientDto> CreateFirstSpaghettiIngredients() =>
    [
        new(Guid.NewGuid(), 500, UnitOfMeasurement.G, "Spaghetti", 0),
        new(Guid.NewGuid(), 500, UnitOfMeasurement.G, "Minced beef", 1),
        new(Guid.NewGuid(), 1, UnitOfMeasurement.Piece, "Onion", 2),
        new(Guid.NewGuid(), 3, UnitOfMeasurement.Clove, "Garlic", 3),
        new(Guid.NewGuid(), 400, UnitOfMeasurement.G, "Chopped tomatoes", 4),
        new(Guid.NewGuid(), 150, UnitOfMeasurement.Ml, "Red wine", 5),
        new(Guid.NewGuid(), 50, UnitOfMeasurement.G, "Parmesan cheese", 6),
    ];

    private static IReadOnlyList<CookingInstructionDto> CreateFirstSpaghettiInstructions() =>
    [
        new(Guid.NewGuid(), "Chop the onion and the garlic and fry them in olive oil until soft.", 0),
        new(Guid.NewGuid(), "Add the minced beef and fry it until it is brown all over.", 1),
        new(Guid.NewGuid(), "Pour in the red wine and the tomatoes and let the sauce simmer for 45 minutes.", 2),
        new(Guid.NewGuid(), "Boil the spaghetti in salted water until it is al dente and drain it.", 3),
        new(Guid.NewGuid(), "Serve the sauce on the spaghetti and sprinkle the parmesan on top.", 4),
    ];

    private static UpdateSummaryRequest CreateSecondSpaghettiSummary() =>
        new("A quick weeknight bolognese with a splash of milk that is ready in half an hour.", 30, 2);

    private static IReadOnlyList<IngredientDto> CreateSecondSpaghettiIngredients() =>
    [
        new(Guid.NewGuid(), 200, UnitOfMeasurement.G, "Spaghetti", 0),
        new(Guid.NewGuid(), 250, UnitOfMeasurement.G, "Minced beef", 1),
        new(Guid.NewGuid(), 1, UnitOfMeasurement.Piece, "Carrot", 2),
        new(Guid.NewGuid(), 400, UnitOfMeasurement.G, "Chopped tomatoes", 3),
        new(Guid.NewGuid(), 100, UnitOfMeasurement.Ml, "Milk", 4),
    ];

    private static IReadOnlyList<CookingInstructionDto> CreateSecondSpaghettiInstructions() =>
    [
        new(Guid.NewGuid(), "Grate the carrot and fry it with the minced beef until brown.", 0),
        new(Guid.NewGuid(), "Add the tomatoes and the milk and let the sauce simmer for 15 minutes.", 1),
        new(Guid.NewGuid(), "Boil the spaghetti in salted water until it is al dente and drain it.", 2),
    ];

    private static UpdateSummaryRequest CreatePumpkinSummary() =>
        new("A smooth soup of roasted pumpkin with ginger and coconut milk.", 40, 4);

    private static IReadOnlyList<IngredientDto> CreatePumpkinIngredients() =>
    [
        new(Guid.NewGuid(), 1000, UnitOfMeasurement.G, "Pumpkin", 0),
        new(Guid.NewGuid(), 1, UnitOfMeasurement.Piece, "Onion", 1),
        new(Guid.NewGuid(), 2, UnitOfMeasurement.Clove, "Garlic", 2),
        new(Guid.NewGuid(), 400, UnitOfMeasurement.Ml, "Coconut milk", 3),
    ];

    private static IReadOnlyList<CookingInstructionDto> CreatePumpkinInstructions() =>
    [
        new(Guid.NewGuid(), "Roast the pumpkin in the oven for 30 minutes.", 0),
        new(Guid.NewGuid(), "Fry the onion and the garlic until soft.", 1),
        new(Guid.NewGuid(), "Add the pumpkin and the coconut milk and blend until smooth.", 2),
    ];
}
