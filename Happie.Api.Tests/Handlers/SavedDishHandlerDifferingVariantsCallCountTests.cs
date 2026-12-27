using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Call count tests for the HasDifferingVariants computation of <see cref="SavedDishHandler.GetAllActiveAsync"/>.</summary>
public class SavedDishHandlerDifferingVariantsCallCountTests
{
    private readonly Mock<ISavedDishRepository> _savedDishRepositoryMock = new();

    private readonly Mock<IRecipeSummaryRepository> _recipeSummaryRepositoryMock = new();

    private readonly Mock<IIngredientRepository> _ingredientRepositoryMock = new();

    private readonly Mock<ICookingInstructionRepository> _cookingInstructionRepositoryMock = new();

    private readonly Mock<IPublicDishVariantRepository> _variantRepositoryMock = new();

    private readonly Mock<IDishContentLoader> _contentLoaderMock = new();

    private readonly SavedDishHandler _sut;

    public SavedDishHandlerDifferingVariantsCallCountTests()
    {
        _sut = new SavedDishHandler(
            _savedDishRepositoryMock.Object,
            new Mock<IDishRepository>().Object,
            new Mock<IDayPlanDishLinkRepository>().Object,
            _recipeSummaryRepositoryMock.Object,
            _ingredientRepositoryMock.Object,
            _cookingInstructionRepositoryMock.Object,
            new Mock<ISavedDishRecordConverter>().Object,
            new Mock<IPublicDishIndexUpdater>().Object,
            _contentLoaderMock.Object,
            new Mock<IIngredientCheckRepository>().Object,
            _variantRepositoryMock.Object);
    }

    [Fact]
    public async Task GetAllActiveAsync_TwoDishesInOneFamily_ReadsThatFamilyPartitionOnce()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        SetupHousehold(householdId, CreateDish(householdId, "Curry", familyId), CreateDish(householdId, "Curry two", familyId));
        SetupVariants(familyId);

        // Act.
        await _sut.GetAllActiveAsync(householdId);

        // Assert.
        _variantRepositoryMock.Verify(x => x.GetByFamilyAsync(familyId, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetAllActiveAsync_DishesInTwoFamiliesAndOneWithout_ReadsOnlyThePartitionsOfTheTwoFamilies()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var firstFamilyId = Guid.NewGuid();
        var secondFamilyId = Guid.NewGuid();
        SetupHousehold(
            householdId,
            CreateDish(householdId, "Curry", firstFamilyId),
            CreateDish(householdId, "Soup", secondFamilyId),
            CreateDish(householdId, "Stew", null));
        SetupVariants(firstFamilyId);
        SetupVariants(secondFamilyId);

        // Act.
        await _sut.GetAllActiveAsync(householdId);

        // Assert.
        _variantRepositoryMock.Verify(x => x.GetByFamilyAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task GetAllActiveAsync_NoDishHasAFamily_ReadsNoVariantPartition()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupHousehold(householdId, CreateDish(householdId, "Curry", null), CreateDish(householdId, "Soup", null));

        // Act.
        await _sut.GetAllActiveAsync(householdId);

        // Assert.
        _variantRepositoryMock.Verify(x => x.GetByFamilyAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetAllActiveAsync_VariantsOfOtherHouseholds_LoadsNoRecipeContentOfThem()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var otherHouseholdId = Guid.NewGuid();
        var familyId = Guid.NewGuid();
        SetupHousehold(householdId, CreateDish(householdId, "Curry", familyId));
        SetupVariants(familyId, CreateVariant(familyId, otherHouseholdId));

        // Act.
        await _sut.GetAllActiveAsync(householdId);

        // Assert.
        _contentLoaderMock.Verify(x => x.LoadAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _recipeSummaryRepositoryMock.Verify(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _recipeSummaryRepositoryMock.Verify(x => x.GetAllByHouseholdAsync(otherHouseholdId, It.IsAny<CancellationToken>()), Times.Never);
        _ingredientRepositoryMock.Verify(x => x.GetAllAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _ingredientRepositoryMock.Verify(x => x.GetAllByHouseholdAsync(otherHouseholdId, It.IsAny<CancellationToken>()), Times.Never);
        _cookingInstructionRepositoryMock.Verify(x => x.GetAllAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _cookingInstructionRepositoryMock.Verify(x => x.GetAllByHouseholdAsync(otherHouseholdId, It.IsAny<CancellationToken>()), Times.Never);
    }

    private void SetupHousehold(Guid householdId, params SavedDish[] dishes)
    {
        _savedDishRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dishes.ToList());
        _recipeSummaryRepositoryMock
            .Setup(x => x.GetAllByHouseholdAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<RecipeSummary>());
        _ingredientRepositoryMock
            .Setup(x => x.GetAllByHouseholdAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Ingredient>());
        _cookingInstructionRepositoryMock
            .Setup(x => x.GetAllByHouseholdAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<CookingInstruction>());
    }

    private void SetupVariants(Guid familyId, params PublicDishVariant[] variants)
    {
        _variantRepositoryMock
            .Setup(x => x.GetByFamilyAsync(familyId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(variants.ToList());
    }

    private static SavedDish CreateDish(Guid householdId, string description, Guid? familyId) =>
        new(Guid.NewGuid(), householdId, description, false, IsPublic: true, DishFamilyId: familyId);

    private static PublicDishVariant CreateVariant(Guid familyId, Guid householdId) =>
        new(
            familyId,
            householdId,
            Guid.NewGuid(),
            "Curry",
            "other-hash",
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));
}
