using Azure.Data.Tables;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Happie.Api.Results;
using Happie.Api.Services;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;

namespace Happie.Api.IntegrationTests.PublicDishes;

/// <summary>Wires the real handlers, services, and repositories of the public dishes feature against Azurite.</summary>
internal sealed class PublicDishTestServices
{
    private static readonly string[] TableNames =
    [
        "SavedDishes",
        "RecipeSummaries",
        "Ingredients",
        "IngredientChecks",
        "CookingInstructions",
        "DishRecords",
        "DayPlanDishLinks",
        "PublicDishFamilies",
        "PublicDishVariants",
    ];

    /// <summary>Initializes the services and truncates every table they use.</summary>
    public PublicDishTestServices()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        TableServiceClient = new TableServiceClient(connectionString);

        foreach (var tableName in TableNames)
            TableHelper.TruncateTable(TableServiceClient, tableName);

        var storageClient = new TableStorageClient(TableServiceClient);

        SavedDishRepository = new SavedDishRepository(storageClient, new SavedDishMapper());
        FamilyRepository = new PublicDishFamilyRepository(storageClient, new PublicDishFamilyMapper());
        VariantRepository = new PublicDishVariantRepository(storageClient, new PublicDishVariantMapper());

        var dishRepository = new DishRepository(storageClient, new DishRecordMapper());
        var linkRepository = new DayPlanDishLinkRepository(storageClient, new DayPlanDishLinkMapper());
        var summaryRepository = new RecipeSummaryRepository(storageClient, new RecipeSummaryMapper());
        var ingredientRepository = new IngredientRepository(storageClient, new IngredientMapper());
        var instructionRepository = new CookingInstructionRepository(storageClient, new CookingInstructionMapper());
        var checkRepository = new IngredientCheckRepository(storageClient, new IngredientCheckMapper());
        var converter = new SavedDishRecordConverter(dishRepository, linkRepository, NullLogger<SavedDishRecordConverter>.Instance);

        ContentLoader = new DishContentLoader(SavedDishRepository, summaryRepository, ingredientRepository, instructionRepository);
        IndexUpdater = new PublicDishIndexUpdater(SavedDishRepository, ContentLoader, VariantRepository, FamilyRepository);

        SavedDishHandler = new SavedDishHandler(
            SavedDishRepository,
            dishRepository,
            linkRepository,
            summaryRepository,
            ingredientRepository,
            instructionRepository,
            converter,
            IndexUpdater,
            ContentLoader,
            checkRepository,
            VariantRepository);

        RecipeHandler = new RecipeHandler(
            SavedDishRepository,
            summaryRepository,
            ingredientRepository,
            instructionRepository,
            checkRepository,
            IndexUpdater);

        PublicDishHandler = new PublicDishHandler(
            FamilyRepository,
            VariantRepository,
            SavedDishRepository,
            summaryRepository,
            ingredientRepository,
            instructionRepository,
            ContentLoader,
            converter,
            IndexUpdater);
    }

    /// <summary>The Azure Table Storage service client, for reading raw rows.</summary>
    public TableServiceClient TableServiceClient { get; }

    /// <summary>The saved dish repository.</summary>
    public SavedDishRepository SavedDishRepository { get; }

    /// <summary>The family index repository.</summary>
    public PublicDishFamilyRepository FamilyRepository { get; }

    /// <summary>The variant index repository.</summary>
    public PublicDishVariantRepository VariantRepository { get; }

    /// <summary>The real content loader.</summary>
    public DishContentLoader ContentLoader { get; }

    /// <summary>The real index updater.</summary>
    public PublicDishIndexUpdater IndexUpdater { get; }

    /// <summary>The real saved dish handler.</summary>
    public SavedDishHandler SavedDishHandler { get; }

    /// <summary>The real recipe handler.</summary>
    public RecipeHandler RecipeHandler { get; }

    /// <summary>The real public dish handler.</summary>
    public PublicDishHandler PublicDishHandler { get; }

    /// <summary>
    /// Creates a dish with a recipe, duplicates it so that both dishes join a family, and publishes the source.
    /// Returns the published source dish.
    /// </summary>
    public async Task<SavedDish> CreatePublishedDishWithFamilyAsync(Guid householdId, string description)
    {
        var created = await SavedDishHandler.CreateAsync(householdId, description);
        var dishId = created.SavedDish!.Id;

        await RecipeHandler.UpdateSummaryAsync(householdId, dishId, new UpdateSummaryRequest("Lekker en snel", 30, 4), CancellationToken.None);
        await RecipeHandler.UpdateIngredientsAsync(
            householdId,
            dishId,
            new UpdateIngredientsRequest(
            [
                new IngredientDto(Guid.NewGuid(), 500, UnitOfMeasurement.G, "Pasta", 0),
                new IngredientDto(Guid.NewGuid(), 2, UnitOfMeasurement.Clove, "Knoflook", 1),
            ]),
            CancellationToken.None);
        await RecipeHandler.UpdateInstructionsAsync(
            householdId,
            dishId,
            new UpdateInstructionsRequest(
            [
                new CookingInstructionDto(Guid.NewGuid(), "Kook de pasta.", 0),
                new CookingInstructionDto(Guid.NewGuid(), "Bak de knoflook.", 1),
            ]),
            CancellationToken.None);

        var duplicate = await SavedDishHandler.DuplicateAsync(householdId, dishId, description + " kopie");
        if (duplicate.Outcome != SavedDishDuplicateOutcome.Created)
            throw new InvalidOperationException($"Duplicate failed: {duplicate.Outcome}.");

        var published = await SavedDishHandler.SetPublicAsync(householdId, dishId, true);
        return published.SavedDish!;
    }
}
