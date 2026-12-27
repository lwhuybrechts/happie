using ExpectedObjects;
using Happie.Api.Domain;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Api.Tests.Fakes;
using Moq;

namespace Happie.Api.Tests.Services;

public class PublicDishIndexUpdaterTests
{
    private readonly FakeSavedDishRepository _savedDishRepository = new();
    private readonly FakePublicDishVariantRepository _variantRepository = new();
    private readonly FakePublicDishFamilyRepository _familyRepository = new();
    private readonly Mock<IDishContentLoader> _contentLoaderMock = new();
    private readonly PublicDishIndexUpdater _sut;

    public PublicDishIndexUpdaterTests()
    {
        _sut = new PublicDishIndexUpdater(
            _savedDishRepository,
            _contentLoaderMock.Object,
            _variantRepository,
            _familyRepository);
    }

    [Fact]
    public async Task RefreshVariantAsync_IndexWriteFails_PropagatesAndLeavesSourceIntact()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = CreatePublicDish(householdId, Guid.NewGuid());
        await _savedDishRepository.UpsertAsync(dish);
        SetupLoad(dish, "Pasta");
        var failingVariantRepository = new Mock<IPublicDishVariantRepository>();
        failingVariantRepository
            .Setup(x => x.UpsertAsync(It.IsAny<PublicDishVariant>(), It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("Index unavailable."));
        var sut = new PublicDishIndexUpdater(
            _savedDishRepository,
            _contentLoaderMock.Object,
            failingVariantRepository.Object,
            _familyRepository);

        // Act.
        var exception = await Record.ExceptionAsync(() => sut.RefreshVariantAsync(householdId, dish.Id));

        // Assert.
        Assert.IsType<InvalidOperationException>(exception);
        dish.ToExpectedObject().ShouldEqual(await _savedDishRepository.GetAsync(householdId, dish.Id));
    }

    [Fact]
    public async Task RefreshVariantAsync_SecondRefresh_ChangesNothing()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = CreatePublicDish(householdId, Guid.NewGuid());
        await _savedDishRepository.UpsertAsync(dish);
        SetupLoad(dish, "Pasta");
        await _sut.RefreshVariantAsync(householdId, dish.Id);
        var afterFirst = await CreateSnapshotAsync();

        // Act.
        await _sut.RefreshVariantAsync(householdId, dish.Id);

        // Assert.
        afterFirst.ToExpectedObject().ShouldEqual(await CreateSnapshotAsync());
    }

    [Fact]
    public async Task RefreshVariantAsync_DishWithoutFamily_WritesNothing()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = CreatePublicDish(householdId, null);
        await _savedDishRepository.UpsertAsync(dish);
        SetupLoad(dish, "Pasta");

        // Act.
        await _sut.RefreshVariantAsync(householdId, dish.Id);

        // Assert.
        new PublicDishIndexSnapshot(new List<PublicDishVariant>(), new List<PublicDishFamily>())
            .ToExpectedObject()
            .ShouldEqual(await CreateSnapshotAsync());
    }

    [Fact]
    public async Task RefreshVariantAsync_LastVariantUnpublished_DeletesFamilyRow()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var dish = CreatePublicDish(householdId, Guid.NewGuid());
        await _savedDishRepository.UpsertAsync(dish);
        SetupLoad(dish, "Pasta");
        await _sut.RefreshVariantAsync(householdId, dish.Id);
        await _savedDishRepository.UpsertAsync(dish with { IsPublic = false });

        // Act.
        await _sut.RefreshVariantAsync(householdId, dish.Id);

        // Assert.
        new PublicDishIndexSnapshot(new List<PublicDishVariant>(), new List<PublicDishFamily>())
            .ToExpectedObject()
            .ShouldEqual(await CreateSnapshotAsync());
    }

    private void SetupLoad(SavedDish dish, string description)
    {
        _contentLoaderMock
            .Setup(x => x.LoadAsync(dish.HouseholdId, dish.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(CreateContent(description));
    }

    private async Task<PublicDishIndexSnapshot> CreateSnapshotAsync() =>
        new(_variantRepository.All.ToList(), (await _familyRepository.GetAllAsync()).ToList());

    private static SavedDish CreatePublicDish(Guid householdId, Guid? familyId) =>
        new(
            Guid.NewGuid(),
            householdId,
            "Pasta",
            false,
            HasContent: true,
            IsPublic: true,
            DishFamilyId: familyId,
            DishFamilyJoinedAt: familyId is null ? null : DateTimeOffset.UtcNow.AddDays(-1));

    private static DishContent CreateContent(string description) =>
        new(description, "Summary", 30, 4, new List<DishContentIngredient>(), new List<string> { "Boil." });
}
