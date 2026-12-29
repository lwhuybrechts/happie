using Azure.Data.Tables;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Happie.Api.Results;
using Happie.Shared.Domain;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>Property-based tests for color uniqueness among active persons.</summary>
public class GuestColorPropertyTests
{
    private readonly IHousemateRepository _housemateRepository;
    private readonly GuestHandler _sut;

    /// <summary>Initializes a new instance of <see cref="GuestColorPropertyTests"/> and truncates all relevant tables.</summary>
    public GuestColorPropertyTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        var tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(tableServiceClient, "Housemates");
        TableHelper.TruncateTable(tableServiceClient, "Households");
        TableHelper.TruncateTable(tableServiceClient, "AttendanceRecords");
        TableHelper.TruncateTable(tableServiceClient, "Comments");

        var storageClient = new TableStorageClient(tableServiceClient);
        _housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());

        _sut = new GuestHandler(
            _housemateRepository,
            new HouseholdRepository(storageClient, new HouseholdMapper()),
            new AttendanceRepository(storageClient, new AttendanceRecordMapper()),
            new CommentRepository(storageClient, new CommentMapper()),
            new PushSubscriptionRepository(storageClient, new PushSubscriptionMapper()),
            new NotificationPreferencesRepository(storageClient, new NotificationPreferencesMapper()));
    }

    // Feature: happie, Property 7 (guest-attendance): Color uniqueness under mutation
    /// <summary>
    /// After every step of any sequence of guest creations, renames, and color changes, no two active persons of the
    /// household share a color and every color comes from the palette. A color change to a color in use is rejected
    /// with a color conflict.
    /// Validates: Requirements 1.4, 2.2
    /// </summary>
    [Property(MaxTest = 100)]
    public Property UpdateGuestAsync_AnyMutationSequence_ActiveColorsStayUniqueAndInPalette()
    {
        var operationGen = Gen.Choose(0, 2).SelectMany(kind =>
            Gen.Choose(0, 19).SelectMany(guestIndex =>
                Gen.Choose(0, HousemateColors.Palette.Count - 1).Select(paletteIndex => (Kind: kind, GuestIndex: guestIndex, PaletteIndex: paletteIndex))));
        var scenarioGen = Gen.Choose(0, 5).SelectMany(housemateCount =>
            Gen.Choose(0, HousemateColors.Palette.Count - 1).SelectMany(colorOffset =>
                Gen.Choose(1, 15).SelectMany(length =>
                    operationGen.ArrayOf(length).Select(operations => (HousemateCount: housemateCount, ColorOffset: colorOffset, Operations: operations)))));

        return Prop.ForAll(
            Arb.From(scenarioGen),
            async scenario =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                for (var index = 0; index < scenario.HousemateCount; index++)
                {
                    var color = HousemateColors.Palette[(scenario.ColorOffset + (index * 3)) % HousemateColors.Palette.Count];
                    await _housemateRepository.UpsertAsync(new Housemate(Guid.NewGuid(), householdId, "Housemate " + index, color, false, index));
                }

                var guestIds = new List<Guid>();
                var failure = string.Empty;

                // Act.
                for (var step = 0; step < scenario.Operations.Length && failure.Length == 0; step++)
                {
                    var operation = scenario.Operations[step];
                    var color = HousemateColors.Palette[operation.PaletteIndex];
                    var guestId = guestIds.Count == 0 ? Guid.Empty : guestIds[operation.GuestIndex % guestIds.Count];

                    if (operation.Kind == 0 || guestIds.Count == 0)
                    {
                        var added = await _sut.AddGuestAsync(householdId, "Guest " + step, null);
                        if (added.Outcome != GuestOutcome.Success)
                            failure = $"Step {step}: adding a guest gave {added.Outcome}";
                        else
                            guestIds.Add(added.Guest!.Id);
                    }
                    else if (operation.Kind == 1)
                    {
                        var renamed = await _sut.UpdateGuestAsync(householdId, guestId, "Renamed " + step, null);
                        if (renamed.Outcome != GuestOutcome.Success)
                            failure = $"Step {step}: renaming gave {renamed.Outcome}";
                    }
                    else
                    {
                        var colorInUseByOther = (await _housemateRepository.GetAllAsync(householdId))
                            .Any(x => !x.IsDeleted && x.Id != guestId && x.Color == color);
                        var recolored = await _sut.UpdateGuestAsync(householdId, guestId, null, color);
                        var expectedOutcome = colorInUseByOther ? GuestOutcome.ColorConflict : GuestOutcome.Success;
                        if (recolored.Outcome != expectedOutcome)
                            failure = $"Step {step}: changing to {color} gave {recolored.Outcome}, expected {expectedOutcome}";
                    }

                    if (failure.Length == 0)
                        failure = await FindColorViolationAsync(householdId, step);
                }

                // Assert.
                return (failure.Length == 0).Label(failure);
            });
    }

    private async Task<string> FindColorViolationAsync(Guid householdId, int step)
    {
        var colors = (await _housemateRepository.GetAllAsync(householdId))
            .Where(x => !x.IsDeleted)
            .Select(x => x.Color)
            .ToList();

        if (colors.Any(x => !HousemateColors.Palette.Contains(x)))
            return $"After step {step} a color is not from the palette";

        return colors.Distinct().Count() == colors.Count
            ? string.Empty
            : $"After step {step} two active persons share a color";
    }
}
