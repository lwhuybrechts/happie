using Azure.Data.Tables;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Functions;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>Property-based tests for the past-date guard of guest sessions on the day plan and calendar functions.</summary>
public class GuestPastDatePropertyTests
{
    private readonly DaysFunction _sut;

    /// <summary>Initializes a new instance of <see cref="GuestPastDatePropertyTests"/> and truncates all relevant tables.</summary>
    public GuestPastDatePropertyTests()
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
        var housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());
        var attendanceRepository = new AttendanceRepository(storageClient, new AttendanceRecordMapper());
        var dishRepository = new DishRepository(storageClient, new DishRecordMapper());
        var commentRepository = new CommentRepository(storageClient, new CommentMapper());

        var dayHandler = new DayHandler(
            housemateRepository,
            attendanceRepository,
            dishRepository,
            commentRepository,
            new DayHistoryRepository(storageClient, new DayHistoryEntryMapper()),
            new NoOpPushHandler(),
            new SavedDishRepository(storageClient, new SavedDishMapper()),
            new DayPlanDishLinkRepository(storageClient, new DayPlanDishLinkMapper()));

        _sut = new DaysFunction(dayHandler, attendanceRepository, dishRepository, commentRepository);
    }

    // Feature: happie, Property 5 (guest-attendance): Past-date guard
    /// <summary>
    /// For any date before the earliest allowed guest date (yesterday in UTC), a guest day-plan request is forbidden.
    /// Today and later dates are allowed, and a housemate session may request any date.
    /// Validates: Requirements 4.1, 4.12
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetAsync_AnyDate_GuestForbiddenBeforeTodayHousemateAlwaysAllowed()
    {
        return Prop.ForAll(
            Arb.From(Gen.Choose(-400, 400)),
            async offsetDays =>
            {
                // Arrange.
                var date = GetToday().AddDays(offsetDays);
                var householdId = Guid.NewGuid();
                var guestContext = GuestSessionFunctionContext.CreateGuest(householdId, Guid.NewGuid());
                var housemateContext = GuestSessionFunctionContext.CreateHousemate(householdId, Guid.NewGuid());

                // Act.
                var guestResult = await _sut.GetAsync(CreateRequest(), date.ToString("yyyy-MM-dd"), guestContext, CancellationToken.None);
                var housemateResult = await _sut.GetAsync(CreateRequest(), date.ToString("yyyy-MM-dd"), housemateContext, CancellationToken.None);

                // Assert.
                // Yesterday (UTC) is the time zone grace day, so it may be allowed.
                var guestAsExpected = offsetDays switch
                {
                    < -1 => GetStatusCode(guestResult) == 403,
                    -1 => GetStatusCode(guestResult) is 200 or 403,
                    _ => GetStatusCode(guestResult) == 200,
                };

                return (guestAsExpected && GetStatusCode(housemateResult) == 200)
                    .Label($"Offset {offsetDays}: guest status {GetStatusCode(guestResult)}, housemate status {GetStatusCode(housemateResult)}");
            });
    }

    // Feature: happie, Property 5 (guest-attendance): Past-date guard
    /// <summary>
    /// For any date range that ends before the earliest allowed guest date, a guest calendar request is forbidden.
    /// A range that ends today or later is allowed (clamped), and a housemate session may request any range.
    /// Validates: Requirements 4.1, 4.12
    /// </summary>
    [Property(MaxTest = 100)]
    public Property GetCalendarAsync_AnyRange_GuestForbiddenWhenRangeEndsBeforeToday()
    {
        return Prop.ForAll(
            Arb.From(Gen.Choose(-400, 400).SelectMany(startOffset => Gen.Choose(0, 31).Select(length => (StartOffset: startOffset, Length: length)))),
            async range =>
            {
                // Arrange.
                var from = GetToday().AddDays(range.StartOffset);
                var to = from.AddDays(range.Length);
                var endOffset = range.StartOffset + range.Length;
                var householdId = Guid.NewGuid();
                var guestContext = GuestSessionFunctionContext.CreateGuest(householdId, Guid.NewGuid());
                var housemateContext = GuestSessionFunctionContext.CreateHousemate(householdId, Guid.NewGuid());

                // Act.
                var guestResult = await _sut.GetCalendarAsync(CreateRequest(from, to), guestContext, CancellationToken.None);
                var housemateResult = await _sut.GetCalendarAsync(CreateRequest(from, to), housemateContext, CancellationToken.None);

                // Assert.
                // Yesterday (UTC) is the time zone grace day, so a range ending there may be allowed.
                var guestAsExpected = endOffset switch
                {
                    < -1 => GetStatusCode(guestResult) == 403,
                    -1 => GetStatusCode(guestResult) is 200 or 403,
                    _ => GetStatusCode(guestResult) == 200,
                };

                return (guestAsExpected && GetStatusCode(housemateResult) == 200)
                    .Label($"Range offset {range.StartOffset} length {range.Length}: guest status {GetStatusCode(guestResult)}, housemate status {GetStatusCode(housemateResult)}");
            });
    }

    private static DateOnly GetToday() => DateOnly.FromDateTime(DateTime.UtcNow);

    private static int? GetStatusCode(IActionResult result) => (result as ObjectResult)?.StatusCode;

    private static HttpRequest CreateRequest() => new DefaultHttpContext().Request;

    private static HttpRequest CreateRequest(DateOnly from, DateOnly to)
    {
        var request = new DefaultHttpContext().Request;
        request.QueryString = new QueryString($"?from={from:yyyy-MM-dd}&to={to:yyyy-MM-dd}");

        return request;
    }
}
