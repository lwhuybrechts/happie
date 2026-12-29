using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Api.Domain;
using Happie.Api.Functions;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Moq;

namespace Happie.Api.Tests.Functions;

/// <summary>Unit tests for guest read access to past days in <see cref="DaysFunction"/>.</summary>
public class DaysFunctionGuestViewTests
{
    private readonly Mock<IDayHandler> _dayHandlerMock = new();
    private readonly Mock<IAttendanceRepository> _attendanceRepositoryMock = new();
    private readonly Mock<IDishRepository> _dishRepositoryMock = new();
    private readonly Mock<ICommentRepository> _commentRepositoryMock = new();
    private readonly DaysFunction _sut;

    /// <summary>Initializes a new instance of <see cref="DaysFunctionGuestViewTests"/>.</summary>
    public DaysFunctionGuestViewTests()
    {
        _sut = new DaysFunction(
            _dayHandlerMock.Object,
            _attendanceRepositoryMock.Object,
            _dishRepositoryMock.Object,
            _commentRepositoryMock.Object);
    }

    /// <summary>A guest can read a past day on which the guest attends.</summary>
    [Theory]
    [InlineData(AttendanceStatus.EatingIn)]
    [InlineData(AttendanceStatus.Unknown)]
    public async Task GetAsync_GuestAttendedPastDate_ReturnsOk(AttendanceStatus status)
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        SetupGetDayPlan();
        SetupGetAttendance(guestId, CreateAttendanceRecord(guestId, PastDate, status));

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), ToString(PastDate), context, CancellationToken.None);

        // Assert.
        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>A guest cannot read a past day without an attendance record.</summary>
    [Fact]
    public async Task GetAsync_GuestUnattendedPastDate_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        SetupGetAttendance(guestId, null);

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), ToString(PastDate), context, CancellationToken.None);

        // Assert.
        Assert.Equal((403, ApiErrorCodes.Forbidden), GetStatusAndCode(result));
    }

    /// <summary>A guest whose record no longer counts as attending cannot read the past day.</summary>
    [Fact]
    public async Task GetAsync_GuestNotEatingInPastDate_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        SetupGetAttendance(guestId, CreateAttendanceRecord(guestId, PastDate, AttendanceStatus.NotEatingIn));

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), ToString(PastDate), context, CancellationToken.None);

        // Assert.
        Assert.Equal((403, ApiErrorCodes.Forbidden), GetStatusAndCode(result));
    }

    /// <summary>A guest can read today without an attendance record.</summary>
    [Fact]
    public async Task GetAsync_GuestToday_ReturnsOk()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        SetupGetDayPlan();

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), ToString(Today), context, CancellationToken.None);

        // Assert.
        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>A guest calendar range returns the attended past day and the days from the earliest guest date.</summary>
    [Fact]
    public async Task GetCalendarAsync_GuestMixedRange_ReturnsAttendedAndCurrentDays()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.CreateWithQuery(("from", ToString(Today.AddDays(-3))), ("to", ToString(Today.AddDays(1))));
        SetupGetCalendar(CreateCalendarResponse(-3, -2, -1, 0, 1));
        SetupGetByDateRange(
            CreateAttendanceRecord(guestId, Today.AddDays(-2), AttendanceStatus.EatingIn),
            CreateAttendanceRecord(guestId, Today.AddDays(-3), AttendanceStatus.NotEatingIn),
            CreateAttendanceRecord(Guid.NewGuid(), Today.AddDays(-3), AttendanceStatus.EatingIn));

        // Act.
        var result = await _sut.GetCalendarAsync(request, context, CancellationToken.None);

        // Assert.
        var response = Assert.IsType<CalendarResponse>(Assert.IsType<OkObjectResult>(result).Value);
        Assert.Equal(
            new[] { Today.AddDays(-2), Today.AddDays(-1), Today, Today.AddDays(1) },
            response.Days.Select(x => x.Date).ToArray());
    }

    /// <summary>A guest calendar range with no visible day is forbidden.</summary>
    [Fact]
    public async Task GetCalendarAsync_GuestNoVisibleDay_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.CreateWithQuery(("from", ToString(Today.AddDays(-5))), ("to", ToString(Today.AddDays(-3))));
        SetupGetCalendar(CreateCalendarResponse(-5, -4, -3));
        SetupGetByDateRange();

        // Act.
        var result = await _sut.GetCalendarAsync(request, context, CancellationToken.None);

        // Assert.
        Assert.Equal((403, ApiErrorCodes.Forbidden), GetStatusAndCode(result));
    }

    private static DateOnly Today => DateOnly.FromDateTime(DateTime.UtcNow);

    private static DateOnly PastDate => Today.AddDays(-3);

    private static string ToString(DateOnly date) => date.ToString("yyyy-MM-dd");

    private static (int? StatusCode, string? Code) GetStatusAndCode(IActionResult result)
    {
        var objectResult = Assert.IsType<ObjectResult>(result);

        return (objectResult.StatusCode, Assert.IsType<ApiErrorResponse>(objectResult.Value).Code);
    }

    private void SetupGetDayPlan()
    {
        _dayHandlerMock
            .Setup(x => x.GetDayPlanAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DayPlanResponse)null!);
    }

    private void SetupGetCalendar(CalendarResponse returns)
    {
        _dayHandlerMock
            .Setup(x => x.GetCalendarAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupGetAttendance(Guid personId, AttendanceRecord? returns)
    {
        _attendanceRepositoryMock
            .Setup(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), personId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupGetByDateRange(params AttendanceRecord[] returns)
    {
        _attendanceRepositoryMock
            .Setup(x => x.GetByDateRangeAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private static AttendanceRecord CreateAttendanceRecord(Guid housemateId, DateOnly date, AttendanceStatus status) =>
        new(Guid.NewGuid(), housemateId, date, status, false, null);

    private static CalendarResponse CreateCalendarResponse(params int[] dayOffsets) =>
        new(dayOffsets.Select(x => new CalendarDayDto(Today.AddDays(x), new List<string>())).ToList());

    private static FunctionContext CreateGuestContext(Guid guestId)
    {
        var contextMock = new Mock<FunctionContext>();
        contextMock.Setup(x => x.Items).Returns(new Dictionary<object, object>
        {
            [FunctionContextKeys.HouseholdId] = Guid.NewGuid(),
            [FunctionContextKeys.HousemateId] = guestId,
            [FunctionContextKeys.PersonId] = guestId,
            [FunctionContextKeys.Role] = SessionClaims.GuestRoleValue,
        });

        return contextMock.Object;
    }
}
