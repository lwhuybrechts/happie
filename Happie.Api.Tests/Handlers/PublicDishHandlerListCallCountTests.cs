using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Moq;

namespace Happie.Api.Tests.Handlers;

/// <summary>Call count tests for <see cref="PublicDishHandler.GetPublicDishesAsync"/>.</summary>
public class PublicDishHandlerListCallCountTests
{
    private readonly Mock<IPublicDishFamilyRepository> _familyRepositoryMock = new();

    private readonly Mock<IPublicDishVariantRepository> _variantRepositoryMock = new();

    private readonly Mock<ISavedDishRepository> _savedDishRepositoryMock = new();

    private readonly Mock<IRecipeSummaryRepository> _recipeSummaryRepositoryMock = new();

    private readonly Mock<IIngredientRepository> _ingredientRepositoryMock = new();

    private readonly Mock<ICookingInstructionRepository> _cookingInstructionRepositoryMock = new();

    private readonly Mock<IDishContentLoader> _contentLoaderMock = new();

    private readonly PublicDishHandler _sut;

    public PublicDishHandlerListCallCountTests()
    {
        _sut = new PublicDishHandler(
            _familyRepositoryMock.Object,
            _variantRepositoryMock.Object,
            _savedDishRepositoryMock.Object,
            _recipeSummaryRepositoryMock.Object,
            _ingredientRepositoryMock.Object,
            _cookingInstructionRepositoryMock.Object,
            _contentLoaderMock.Object,
            new Mock<ISavedDishRecordConverter>().Object,
            new Mock<IPublicDishIndexUpdater>().Object);
    }

    [Fact]
    public async Task GetPublicDishesAsync_ManyFamilies_ReadsTheFamilyPartitionOnce()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupFamilies(CreateFamily("Curry", 3), CreateFamily("Soup", 2), CreateFamily("Stew", 1));
        SetupOwnDishes(householdId);

        // Act.
        await _sut.GetPublicDishesAsync(householdId, null, 20, null);

        // Assert.
        _familyRepositoryMock.Verify(x => x.GetAllAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task GetPublicDishesAsync_ManyFamilies_ReadsNoVariantPartitionAndNoRecipeContent()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupFamilies(CreateFamily("Curry", 3), CreateFamily("Soup", 2));
        SetupOwnDishes(householdId);

        // Act.
        await _sut.GetPublicDishesAsync(householdId, "c", 20, null);

        // Assert.
        _variantRepositoryMock.Verify(x => x.GetByFamilyAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _contentLoaderMock.Verify(x => x.LoadAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
        _ingredientRepositoryMock.Verify(x => x.GetAllAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task GetPublicDishesAsync_ManyFamilies_ReadsTheOwnDishPartitionOnce()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        SetupFamilies(CreateFamily("Curry", 3));
        SetupOwnDishes(householdId);

        // Act.
        await _sut.GetPublicDishesAsync(householdId, null, 20, null);

        // Assert.
        _savedDishRepositoryMock.Verify(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()), Times.Once);
        _savedDishRepositoryMock.Verify(x => x.GetAllAsync(It.Is<Guid>(y => y != householdId), It.IsAny<CancellationToken>()), Times.Never);
    }

    private void SetupFamilies(params PublicDishFamily[] families)
    {
        _familyRepositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(families.ToList());
    }

    private void SetupOwnDishes(Guid householdId, params SavedDish[] dishes)
    {
        _savedDishRepositoryMock
            .Setup(x => x.GetAllAsync(householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dishes.ToList());
    }

    private static PublicDishFamily CreateFamily(string description, int householdCount) =>
        new(Guid.NewGuid(), description, householdCount, new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.Zero));
}
