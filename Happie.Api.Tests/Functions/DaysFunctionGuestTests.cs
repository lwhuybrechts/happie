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

/// <summary>Unit tests for the guest session scoping in <see cref="DaysFunction"/>.</summary>
public class DaysFunctionGuestTests
{
    private readonly Mock<IDayHandler> _dayHandlerMock = new();
    private readonly Mock<IAttendanceRepository> _attendanceRepositoryMock = new();
    private readonly Mock<IDishRepository> _dishRepositoryMock = new();
    private readonly Mock<ICommentRepository> _commentRepositoryMock = new();
    private readonly DaysFunction _sut;

    /// <summary>Initializes a new instance of <see cref="DaysFunctionGuestTests"/>.</summary>
    public DaysFunctionGuestTests()
    {
        _sut = new DaysFunction(
            _dayHandlerMock.Object,
            _attendanceRepositoryMock.Object,
            _dishRepositoryMock.Object,
            _commentRepositoryMock.Object);
    }

    private static string PastDate => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2).ToString("yyyy-MM-dd");

    private static string FutureDate => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd");

    /// <summary>A guest requesting a past day plan gets 403 and the handler is not called.</summary>
    [Fact]
    public async Task GetAsync_GuestPastDate_ReturnsForbidden()
    {
        var context = CreateGuestContext(Guid.NewGuid());

        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), PastDate, context, CancellationToken.None);

        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
        _dayHandlerMock.Verify(x => x.GetDayPlanAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A guest can request yesterday (UTC), so guests in time zones behind UTC keep their own today.</summary>
    [Fact]
    public async Task GetAsync_GuestYesterdayUtc_CallsHandler()
    {
        var context = CreateGuestContext(Guid.NewGuid());
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd");
        _dayHandlerMock
            .Setup(x => x.GetDayPlanAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DayPlanResponse)null!);

        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), yesterday, context, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>A housemate can still request a past day plan.</summary>
    [Fact]
    public async Task GetAsync_HousematePastDate_CallsHandler()
    {
        var context = CreateHousemateContext();
        _dayHandlerMock
            .Setup(x => x.GetDayPlanAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DayPlanResponse)null!);

        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), PastDate, context, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>A guest comment on another person is forbidden.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestOtherPerson_ReturnsForbidden()
    {
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));

        var result = await _sut.PutCommentAsync(request, FutureDate, Guid.NewGuid().ToString(), context, CancellationToken.None);

        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest comment on a past day is forbidden.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestPastDate_ReturnsForbidden()
    {
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));

        var result = await _sut.PutCommentAsync(request, PastDate, guestId.ToString(), context, CancellationToken.None);

        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest that is not attending cannot add a comment.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestNotAttending_ReturnsUnprocessableEntity()
    {
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));
        _attendanceRepositoryMock
            .Setup(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), guestId, It.IsAny<CancellationToken>()))
            .ReturnsAsync((AttendanceRecord?)null);

        var result = await _sut.PutCommentAsync(request, FutureDate, guestId.ToString(), context, CancellationToken.None);

        Assert.IsType<UnprocessableEntityObjectResult>(result);
        _dayHandlerMock.Verify(x => x.UpsertCommentAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>An attending guest can comment on its own record.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestAttendingSelf_ReturnsNoContent()
    {
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));
        _attendanceRepositoryMock
            .Setup(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), guestId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new AttendanceRecord(Guid.NewGuid(), guestId, DateOnly.FromDateTime(DateTime.UtcNow), AttendanceStatus.EatingIn, false, null));
        _dayHandlerMock
            .Setup(x => x.UpsertCommentAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), guestId, "hi", guestId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _sut.PutCommentAsync(request, FutureDate, guestId.ToString(), context, CancellationToken.None);

        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>A guest deleting another person's comment is forbidden.</summary>
    [Fact]
    public async Task DeleteCommentAsync_GuestOtherPerson_ReturnsForbidden()
    {
        var context = CreateGuestContext(Guid.NewGuid());

        var result = await _sut.DeleteCommentAsync(HttpRequestFactory.Create<object?>(null), FutureDate, Guid.NewGuid().ToString(), context, CancellationToken.None);

        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest calendar range in the past is forbidden.</summary>
    [Fact]
    public async Task GetCalendarAsync_GuestRangeInPast_ReturnsForbidden()
    {
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.CreateWithQuery(("from", PastDate), ("to", PastDate));

        var result = await _sut.GetCalendarAsync(request, context, CancellationToken.None);

        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest calendar range that starts in the past is clamped to today.</summary>
    [Fact]
    public async Task GetCalendarAsync_GuestRangeStartsInPast_ClampsFromToEarliestGuestDate()
    {
        var context = CreateGuestContext(Guid.NewGuid());
        var today = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var request = HttpRequestFactory.CreateWithQuery(("from", today.AddDays(-10).ToString("yyyy-MM-dd")), ("to", today.AddDays(10).ToString("yyyy-MM-dd")));
        _dayHandlerMock
            .Setup(x => x.GetCalendarAsync(It.IsAny<Guid>(), today, today.AddDays(10), It.IsAny<CancellationToken>()))
            .ReturnsAsync((CalendarResponse)null!);

        var result = await _sut.GetCalendarAsync(request, context, CancellationToken.None);

        Assert.IsType<OkObjectResult>(result);
        _dayHandlerMock.Verify(x => x.GetCalendarAsync(It.IsAny<Guid>(), today, today.AddDays(10), It.IsAny<CancellationToken>()), Times.Once);
    }

    private static FunctionContext CreateGuestContext(Guid guestId) =>
        CreateContext(new Dictionary<object, object>
        {
            [FunctionContextKeys.HouseholdId] = Guid.NewGuid(),
            [FunctionContextKeys.HousemateId] = guestId,
            [FunctionContextKeys.PersonId] = guestId,
            [FunctionContextKeys.Role] = SessionClaims.GuestRoleValue,
        });

    private static FunctionContext CreateHousemateContext() =>
        CreateContext(new Dictionary<object, object>
        {
            [FunctionContextKeys.HouseholdId] = Guid.NewGuid(),
            [FunctionContextKeys.HousemateId] = Guid.NewGuid(),
        });

    private static FunctionContext CreateContext(Dictionary<object, object> items)
    {
        var contextMock = new Mock<FunctionContext>();
        contextMock.Setup(x => x.Items).Returns(items);
        return contextMock.Object;
    }
}