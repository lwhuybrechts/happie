using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Infrastructure.Mappers;

namespace Happie.Api.Tests.Infrastructure;

/// <summary>Property-based tests for the entity mapper round trip of saved dishes and the public dish index.</summary>
public class PublicDishMapperRoundTripPropertyTests
{
    private readonly SavedDishMapper _savedDishMapper = new();

    private readonly PublicDishFamilyMapper _familyMapper = new();

    private readonly PublicDishVariantMapper _variantMapper = new();

    // Feature: public-dishes, Property 15: Entity mapper round trip
    [Property(MaxTest = 100)]
    public Property SavedDishMapper_ToEntityThenToModel_ReturnsEqualSavedDish()
    {
        return Prop.ForAll(
            SavedDishArb(),
            savedDish =>
            {
                // Arrange.
                // The saved dish is constructed by the arbitrary.

                // Act.
                var entity = _savedDishMapper.ToEntity(savedDish);
                var roundTripped = _savedDishMapper.ToModel(savedDish.HouseholdId, entity);

                // Assert.
                return (roundTripped == savedDish)
                    .Label($"Expected {savedDish} but got {roundTripped}");
            });
    }

    // Feature: public-dishes, Property 15: Entity mapper round trip
    [Property(MaxTest = 100)]
    public Property PublicDishFamilyMapper_ToEntityThenToModel_ReturnsEqualFamily()
    {
        return Prop.ForAll(
            FamilyArb(),
            family =>
            {
                // Arrange.
                // The family is constructed by the arbitrary.

                // Act.
                var entity = _familyMapper.ToEntity(family);
                var roundTripped = _familyMapper.ToModel(entity);

                // Assert.
                return (roundTripped == family)
                    .Label($"Expected {family} but got {roundTripped}");
            });
    }

    // Feature: public-dishes, Property 15: Entity mapper round trip
    [Property(MaxTest = 100)]
    public Property PublicDishVariantMapper_ToEntityThenToModel_ReturnsEqualVariant()
    {
        return Prop.ForAll(
            VariantArb(),
            variant =>
            {
                // Arrange.
                // The variant is constructed by the arbitrary.

                // Act.
                var entity = _variantMapper.ToEntity(variant);
                var roundTripped = _variantMapper.ToModel(entity);

                // Assert.
                return (roundTripped == variant)
                    .Label($"Expected {variant} but got {roundTripped}");
            });
    }

    private static Arbitrary<SavedDish> SavedDishArb()
    {
        var gen = GuidGen().SelectMany(id =>
            GuidGen().SelectMany(householdId =>
                TextGen(1, 100).SelectMany(description =>
                    BoolGen().SelectMany(isDeleted =>
                        BoolGen().SelectMany(isPublic =>
                            NullableGuidGen().SelectMany(familyId =>
                                NullableGuidGen().SelectMany(copiedFromId =>
                                    NullableDateGen().Select(joinedAt =>
                                        new SavedDish(
                                            id,
                                            householdId,
                                            description,
                                            isDeleted,
                                            IsPublic: isPublic,
                                            DishFamilyId: familyId,
                                            CopiedFromDishId: copiedFromId,
                                            DishFamilyJoinedAt: joinedAt)))))))));

        return Arb.From(gen);
    }

    private static Arbitrary<PublicDishFamily> FamilyArb()
    {
        var gen = GuidGen().SelectMany(familyId =>
            TextGen(1, 100).SelectMany(description =>
                Gen.Choose(0, 1000).SelectMany(householdCount =>
                    DateGen().Select(lastChangedAt =>
                        new PublicDishFamily(familyId, description, householdCount, lastChangedAt)))));

        return Arb.From(gen);
    }

    private static Arbitrary<PublicDishVariant> VariantArb()
    {
        var gen = GuidGen().SelectMany(familyId =>
            GuidGen().SelectMany(householdId =>
                GuidGen().SelectMany(savedDishId =>
                    TextGen(1, 100).SelectMany(description =>
                        TextGen(1, 64).SelectMany(contentHash =>
                            DateGen().SelectMany(changedAt =>
                                DateGen().Select(joinedAt =>
                                    new PublicDishVariant(
                                        familyId,
                                        householdId,
                                        savedDishId,
                                        description,
                                        contentHash,
                                        changedAt,
                                        joinedAt))))))));

        return Arb.From(gen);
    }

    private static Gen<Guid> GuidGen() => ArbMap.Default.GeneratorFor<Guid>();

    private static Gen<bool> BoolGen() => Gen.Elements(true, false);

    private static Gen<string> TextGen(int minimumLength, int maximumLength) =>
        Gen.Choose(minimumLength, maximumLength)
            .SelectMany(length => Gen.ListOf(Gen.Choose(33, 126).Select(x => (char)x), length)
                .Select(chars => new string(chars.ToArray())));

    // Never default, because default is the "not set" value of the entity.
    private static Gen<DateTimeOffset> DateGen() =>
        Gen.Choose(1, int.MaxValue).Select(x => DateTimeOffset.UnixEpoch.AddSeconds(x));

    private static Gen<DateTimeOffset?> NullableDateGen() =>
        Gen.OneOf(
            Gen.Constant<DateTimeOffset?>(null),
            DateGen().Select(x => (DateTimeOffset?)x));

    private static Gen<Guid?> NullableGuidGen() =>
        Gen.OneOf(
            Gen.Constant<Guid?>(null),
            GuidGen().Select(x => (Guid?)x));
}
