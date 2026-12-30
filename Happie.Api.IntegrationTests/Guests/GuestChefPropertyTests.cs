using System.Text.Json;
using Azure.Data.Tables;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Functions;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Happie.Api.Services;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>Property-based tests for the guest chef toggle.</summary>
public class GuestChefPropertyTests
{
    private readonly IHousemateRepository _housemateRepository;
    private readonly IAttendanceRepository _attendanceRepository;
    private readonly DayHandler _dayHandler;
    private readonly DaysFunction _sut;

    /// <summary>Initializes a new instance of <see cref="GuestChefPropertyTests"/> and truncates all relevant tables.</summary>
    public GuestChefPropertyTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        var tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(tableServiceClient, "Housemates");
        TableHelper.TruncateTable(tableServiceClient, "AttendanceRecords");
        TableHelper.TruncateTable(tableServiceClient, "DishRecords");
        TableHelper.TruncateTable(tableServiceClient, "Comments");
        TableHelper.TruncateTable(tableServiceClient, "DayHistory");
        TableHelper.TruncateTable(tableServiceClient, "SavedDishes");
        TableHelper.TruncateTable(tableServiceClient, "DayPlanDishLinks");

        var storageClient = new TableStorageClient(tableServiceClient);
        _housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());
        _attendanceRepository = new AttendanceRepository(storageClient, new AttendanceRecordMapper());
        var dishRepository = new DishRepository(storageClient, new DishRecordMapper());
        var commentRepository = new CommentRepository(storageClient, new CommentMapper());

        _dayHandler = new DayHandler(
            _housemateRepository,
            _attendanceRepository,
            dishRepository,
            commentRepository,
            new DayHistoryRepository(storageClient, new DayHistoryEntryMapper()),
            new NoOpPushHandler(),
            new SavedDishRepository(storageClient, new SavedDishMapper()),
            new DayPlanDishLinkRepository(storageClient, new DayPlanDishLinkMapper()));

        _sut = new DaysFunction(_dayHandler, _attendanceRepository, dishRepository, commentRepository);
    }

    // Feature: happie, Property 3 (guest-attendance): Chef toggle authorization and state
    /// <summary>
    /// For any sequence of chef updates by a guest session on its own record, every update succeeds and the record
    /// holds the requested IsChef value afterwards.
    /// Validates: Requirements 1.7, 4.3, 4.7
    /// </summary>
    [Property(MaxTest = 100)]
    public Property PutGuestChefStatusAsync_GuestOnOwnRecord_StoresRequestedValue()
    {
        return Prop.ForAll(
            Arb.From(Gen.Choose(1, 6).SelectMany(x => Gen.Elements(true, false).ArrayOf(x))),
            async requestedValues =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var date = HouseholdClock.GetToday();
                var guest = await CreateGuestAsync(householdId, 0);
                await _dayHandler.AddGuestToDayAsync(householdId, date, guest.Id, guest.Id);
                var context = GuestSessionFunctionContext.CreateGuest(householdId, guest.Id);
                var failure = string.Empty;

                // Act.
                for (var index = 0; index < requestedValues.Length && failure.Length == 0; index++)
                {
                    var result = await _sut.PutGuestChefStatusAsync(CreateRequest(requestedValues[index]), date.ToString("yyyy-MM-dd"), guest.Id.ToString(), context, CancellationToken.None);
                    var record = await _attendanceRepository.GetAsync(householdId, date, guest.Id);
                    if (result is not NoContentResult || record?.IsChef != requestedValues[index])
                        failure = $"Update {index} requested {requestedValues[index]}: result {result.GetType().Name}, stored {record?.IsChef}";
                }

                // Assert.
                return (failure.Length == 0).Label(failure);
            });
    }

    // Feature: happie, Property 3 (guest-attendance): Chef toggle authorization and state
    /// <summary>
    /// For any requested value, the guest chef update against a housemate record is always rejected: a guest session
    /// gets 403, a housemate session gets 404, and the housemate's stored chef flag never changes.
    /// Validates: Requirements 1.7, 4.3, 4.7
    /// </summary>
    [Property(MaxTest = 100)]
    public Property PutGuestChefStatusAsync_HousemateRecord_AlwaysRejectedAndUnchanged()
    {
        return Prop.ForAll(
            Arb.From(Gen.Elements(true, false).SelectMany(requested => Gen.Elements(true, false).Select(initial => (Requested: requested, Initial: initial)))),
            async scenario =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var date = HouseholdClock.GetToday();
                var guest = await CreateGuestAsync(householdId, 0);
                var housemate = new Housemate(Guid.NewGuid(), householdId, "Housemate", HousemateColors.Palette[1], false, 1);
                await _housemateRepository.UpsertAsync(housemate);
                await _attendanceRepository.UpsertAsync(new AttendanceRecord(householdId, housemate.Id, date, AttendanceStatus.EatingIn, scenario.Initial, null));
                var guestContext = GuestSessionFunctionContext.CreateGuest(householdId, guest.Id);
                var housemateContext = GuestSessionFunctionContext.CreateHousemate(householdId, housemate.Id);

                // Act.
                var guestResult = await _sut.PutGuestChefStatusAsync(CreateRequest(scenario.Requested), date.ToString("yyyy-MM-dd"), housemate.Id.ToString(), guestContext, CancellationToken.None);
                var housemateResult = await _sut.PutGuestChefStatusAsync(CreateRequest(scenario.Requested), date.ToString("yyyy-MM-dd"), housemate.Id.ToString(), housemateContext, CancellationToken.None);
                var handlerResult = await _dayHandler.UpsertGuestChefStatusAsync(householdId, date, housemate.Id, scenario.Requested, guest.Id);
                var record = await _attendanceRepository.GetAsync(householdId, date, housemate.Id);

                // Assert.
                return (GetStatusCode(guestResult) == 403
                        && GetStatusCode(housemateResult) == 404
                        && !handlerResult
                        && record?.IsChef == scenario.Initial)
                    .Label($"Requested {scenario.Requested}, initial {scenario.Initial}: guest status {GetStatusCode(guestResult)}, housemate status {GetStatusCode(housemateResult)}, handler result {handlerResult}, stored {record?.IsChef}");
            });
    }

    private async Task<Housemate> CreateGuestAsync(Guid householdId, int colorIndex)
    {
        var guest = new Housemate(Guid.NewGuid(), householdId, "Guest " + colorIndex, HousemateColors.Palette[colorIndex], false, colorIndex, Kind: PersonKind.Guest);
        await _housemateRepository.UpsertAsync(guest);

        return guest;
    }

    private static int? GetStatusCode(IActionResult result) => (result as ObjectResult)?.StatusCode;

    private static HttpRequest CreateRequest(bool isChef)
    {
        var request = new DefaultHttpContext().Request;
        request.ContentType = "application/json";
        request.Body = new MemoryStream(JsonSerializer.SerializeToUtf8Bytes(new UpdateGuestChefRequest(isChef)));

        return request;
    }
}
