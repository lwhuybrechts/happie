using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Shared.Domain;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;

namespace Happie.Api.Tests.Fakes;

/// <summary>
/// The real saved dish and public dish handlers wired to in-memory repositories, for example tests that need
/// state instead of mocks.
/// </summary>
public class PublicDishTestStack
{
    /// <summary>Initializes the stack.</summary>
    public PublicDishTestStack()
    {
        var dishRepositoryMock = new Mock<IDishRepository>();
        var dayPlanDishLinkRepositoryMock = new Mock<IDayPlanDishLinkRepository>();
        dishRepositoryMock
            .Setup(x => x.GetAllByPartitionAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DishRecord>());
        dayPlanDishLinkRepositoryMock
            .Setup(x => x.GetAllByHouseholdAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<DayPlanDishLink>());

        ContentLoader = new DishContentLoader(
            SavedDishRepository,
            RecipeSummaryRepository,
            IngredientRepository,
            CookingInstructionRepository);
        Updater = new PublicDishIndexUpdater(SavedDishRepository, ContentLoader, VariantRepository, FamilyRepository);
        var converter = new SavedDishRecordConverter(
            dishRepositoryMock.Object,
            dayPlanDishLinkRepositoryMock.Object,
            NullLogger<SavedDishRecordConverter>.Instance);

        SavedDishHandler = new SavedDishHandler(
            SavedDishRepository,
            dishRepositoryMock.Object,
            dayPlanDishLinkRepositoryMock.Object,
            RecipeSummaryRepository,
            IngredientRepository,
            CookingInstructionRepository,
            converter,
            Updater,
            ContentLoader,
            IngredientCheckRepository,
            VariantRepository);
        PublicDishHandler = new PublicDishHandler(
            FamilyRepository,
            VariantRepository,
            SavedDishRepository,
            RecipeSummaryRepository,
            IngredientRepository,
            CookingInstructionRepository,
            ContentLoader,
            converter,
            Updater);
    }

    /// <summary>Gets the saved dish repository.</summary>
    public FakeSavedDishRepository SavedDishRepository { get; } = new();

    /// <summary>Gets the recipe summary repository.</summary>
    public FakeRecipeSummaryRepository RecipeSummaryRepository { get; } = new();

    /// <summary>Gets the ingredient repository.</summary>
    public FakeIngredientRepository IngredientRepository { get; } = new();

    /// <summary>Gets the cooking instruction repository.</summary>
    public FakeCookingInstructionRepository CookingInstructionRepository { get; } = new();

    /// <summary>Gets the ingredient check repository.</summary>
    public FakeIngredientCheckRepository IngredientCheckRepository { get; } = new();

    /// <summary>Gets the variant index repository.</summary>
    public FakePublicDishVariantRepository VariantRepository { get; } = new();

    /// <summary>Gets the family index repository.</summary>
    public FakePublicDishFamilyRepository FamilyRepository { get; } = new();

    /// <summary>Gets the content loader.</summary>
    public DishContentLoader ContentLoader { get; }

    /// <summary>Gets the index updater.</summary>
    public PublicDishIndexUpdater Updater { get; }

    /// <summary>Gets the saved dish handler.</summary>
    public SavedDishHandler SavedDishHandler { get; }

    /// <summary>Gets the public dish handler.</summary>
    public PublicDishHandler PublicDishHandler { get; }

    /// <summary>
    /// Stores a dish with a summary, one ingredient, one instruction, and one ingredient check, then refreshes the
    /// index for it.
    /// </summary>
    public async Task<SavedDish> SeedDishAsync(
        Guid householdId,
        Guid familyId,
        string description,
        bool isPublic = true,
        bool isDeleted = false)
    {
        var dish = new SavedDish(
            Guid.NewGuid(),
            householdId,
            description,
            isDeleted,
            HasContent: true,
            IsPublic: isPublic,
            DishFamilyId: familyId,
            DishFamilyJoinedAt: new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));
        await SavedDishRepository.UpsertAsync(dish);
        await RecipeSummaryRepository.UpsertAsync(new RecipeSummary(householdId, dish.Id, "Summary", 30, 4));

        var ingredientId = Guid.NewGuid();
        await IngredientRepository.UpsertAsync(new Ingredient(ingredientId, householdId, dish.Id, 2, UnitOfMeasurement.Piece, "Onion", 0));
        await CookingInstructionRepository.BatchUpsertAsync(
            new List<CookingInstruction> { new(Guid.NewGuid(), householdId, dish.Id, "Chop the onion.", 0) });
        await IngredientCheckRepository.UpsertAsync(new IngredientCheck(householdId, dish.Id, ingredientId, true));
        await Updater.RefreshVariantAsync(householdId, dish.Id);

        return dish;
    }

    /// <summary>Gets the content hash that the index would hold for a stored dish.</summary>
    public async Task<string> GetContentHashAsync(SavedDish dish)
    {
        var content = await ContentLoader.LoadAsync(dish.HouseholdId, dish.Id);
        return DishContentHasher.Compute(content!);
    }
}
