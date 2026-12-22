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

    /// <summary>A guest requesting a past day plan gets 403 and the handler is not called.</summary>
    [Fact]
    public async Task GetAsync_GuestPastDate_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), PastDate, context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
        _dayHandlerMock.Verify(x => x.GetDayPlanAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A guest can request yesterday (UTC), so guests in time zones behind UTC keep their own today.</summary>
    [Fact]
    public async Task GetAsync_GuestYesterdayUtc_CallsHandler()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1).ToString("yyyy-MM-dd");
        SetupGetDayPlan();

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), yesterday, context, CancellationToken.None);

        // Assert.
        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>A housemate can still request a past day plan.</summary>
    [Fact]
    public async Task GetAsync_HousematePastDate_CallsHandler()
    {
        // Arrange.
        var context = CreateHousemateContext();
        SetupGetDayPlan();

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), PastDate, context, CancellationToken.None);

        // Assert.
        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>A guest comment on another person is forbidden.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestOtherPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));

        // Act.
        var result = await _sut.PutCommentAsync(request, FutureDate, Guid.NewGuid().ToString(), context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest comment on a past day is forbidden.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestPastDate_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));

        // Act.
        var result = await _sut.PutCommentAsync(request, PastDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest that is not attending cannot add a comment.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestNotAttending_ReturnsUnprocessableEntity()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));
        SetupGetAttendance(guestId, null);

        // Act.
        var result = await _sut.PutCommentAsync(request, FutureDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<UnprocessableEntityObjectResult>(result);
        _dayHandlerMock.Verify(x => x.UpsertCommentAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>An attending guest can comment on its own record.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestAttendingSelf_ReturnsNoContent()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));
        SetupGetAttendance(guestId, new AttendanceRecord(Guid.NewGuid(), guestId, DateOnly.FromDateTime(DateTime.UtcNow), AttendanceStatus.EatingIn, false, null));
        SetupUpsertComment(guestId, "hi");

        // Act.
        var result = await _sut.PutCommentAsync(request, FutureDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>A guest deleting another person's comment is forbidden.</summary>
    [Fact]
    public async Task DeleteCommentAsync_GuestOtherPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());

        // Act.
        var result = await _sut.DeleteCommentAsync(HttpRequestFactory.Create<object?>(null), FutureDate, Guid.NewGuid().ToString(), context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest calendar range in the past is forbidden.</summary>
    [Fact]
    public async Task GetCalendarAsync_GuestRangeInPast_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.CreateWithQuery(("from", PastDate), ("to", PastDate));

        // Act.
        var result = await _sut.GetCalendarAsync(request, context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest calendar range that starts in the past is clamped to the earliest guest date.</summary>
    [Fact]
    public async Task GetCalendarAsync_GuestRangeStartsInPast_ClampsFromToEarliestGuestDate()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var earliestDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-1);
        var request = HttpRequestFactory.CreateWithQuery(("from", earliestDate.AddDays(-10).ToString("yyyy-MM-dd")), ("to", earliestDate.AddDays(10).ToString("yyyy-MM-dd")));
        SetupGetCalendar(earliestDate, earliestDate.AddDays(10));

        // Act.
        var result = await _sut.GetCalendarAsync(request, context, CancellationToken.None);

        // Assert.
        Assert.IsType<OkObjectResult>(result);
        _dayHandlerMock.Verify(x => x.GetCalendarAsync(It.IsAny<Guid>(), earliestDate, earliestDate.AddDays(10), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A guest adding another guest to a day is forbidden.</summary>
    [Fact]
    public async Task PostDayGuestAsync_GuestOtherPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.Create(new AddDayGuestRequest(Guid.NewGuid()));

        // Act.
        var result = await _sut.PostDayGuestAsync(request, FutureDate, context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
        _dayHandlerMock.Verify(x => x.AddGuestToDayAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A guest adding itself to a past day is forbidden.</summary>
    [Fact]
    public async Task PostDayGuestAsync_GuestPastDate_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new AddDayGuestRequest(guestId));

        // Act.
        var result = await _sut.PostDayGuestAsync(request, PastDate, context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest adding itself to a future day calls the handler with the guest as acting person.</summary>
    [Fact]
    public async Task PostDayGuestAsync_GuestSelf_ReturnsNoContent()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new AddDayGuestRequest(guestId));
        SetupAddGuestToDay(guestId, guestId, true);

        // Act.
        var result = await _sut.PostDayGuestAsync(request, FutureDate, context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>A housemate can add any guest, including to a past day.</summary>
    [Fact]
    public async Task PostDayGuestAsync_HousemateAnyGuestPastDate_CallsHandler()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateHousemateContext();
        var request = HttpRequestFactory.Create(new AddDayGuestRequest(guestId));
        SetupAddGuestToDay(guestId, null, true);

        // Act.
        var result = await _sut.PostDayGuestAsync(request, PastDate, context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>An unknown guest returns 404.</summary>
    [Fact]
    public async Task PostDayGuestAsync_GuestNotFound_ReturnsNotFound()
    {
        // Arrange.
        var request = HttpRequestFactory.Create(new AddDayGuestRequest(Guid.NewGuid()));
        SetupAddGuestToDay(null, null, false);

        // Act.
        var result = await _sut.PostDayGuestAsync(request, FutureDate, CreateHousemateContext(), CancellationToken.None);

        // Assert.
        Assert.IsType<NotFoundObjectResult>(result);
    }

    /// <summary>A guest removing another guest from a day is forbidden.</summary>
    [Fact]
    public async Task DeleteDayGuestAsync_GuestOtherPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());

        // Act.
        var result = await _sut.DeleteDayGuestAsync(HttpRequestFactory.Create<object?>(null), FutureDate, Guid.NewGuid().ToString(), context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest removing itself calls the handler.</summary>
    [Fact]
    public async Task DeleteDayGuestAsync_GuestSelf_ReturnsNoContent()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        SetupRemoveGuestFromDay(guestId, guestId, true);

        // Act.
        var result = await _sut.DeleteDayGuestAsync(HttpRequestFactory.Create<object?>(null), FutureDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>A malformed guest ID returns 404.</summary>
    [Fact]
    public async Task DeleteDayGuestAsync_InvalidGuestId_ReturnsNotFound()
    {
        // Arrange.
        var context = CreateHousemateContext();

        // Act.
        var result = await _sut.DeleteDayGuestAsync(HttpRequestFactory.Create<object?>(null), FutureDate, "not-a-guid", context, CancellationToken.None);

        // Assert.
        Assert.IsType<NotFoundObjectResult>(result);
    }

    /// <summary>A guest toggling the chef status of another guest is forbidden.</summary>
    [Fact]
    public async Task PutGuestChefStatusAsync_GuestOtherPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.Create(new UpdateGuestChefRequest(true));

        // Act.
        var result = await _sut.PutGuestChefStatusAsync(request, FutureDate, Guid.NewGuid().ToString(), context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest toggling its own chef status passes the requested value to the handler.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PutGuestChefStatusAsync_GuestSelf_PassesRequestedValue(bool isChef)
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateGuestChefRequest(isChef));
        SetupUpsertGuestChefStatus(guestId, isChef, guestId, true);

        // Act.
        var result = await _sut.PutGuestChefStatusAsync(request, FutureDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>A guest that does not attend returns 404.</summary>
    [Fact]
    public async Task PutGuestChefStatusAsync_NotAttending_ReturnsNotFound()
    {
        // Arrange.
        var request = HttpRequestFactory.Create(new UpdateGuestChefRequest(true));
        SetupUpsertGuestChefStatus(null, null, null, false);

        // Act.
        var result = await _sut.PutGuestChefStatusAsync(request, FutureDate, Guid.NewGuid().ToString(), CreateHousemateContext(), CancellationToken.None);

        // Assert.
        Assert.IsType<NotFoundObjectResult>(result);
    }

    /// <summary>A guest changing the status of another guest is forbidden.</summary>
    [Fact]
    public async Task PutGuestStatusAsync_GuestOtherPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.Create(new UpdateGuestStatusRequest(AttendanceStatus.Unknown));

        // Act.
        var result = await _sut.PutGuestStatusAsync(request, FutureDate, Guid.NewGuid().ToString(), context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
    }

    /// <summary>A guest changing its own status passes the requested value to the handler.</summary>
    [Theory]
    [InlineData(AttendanceStatus.EatingIn)]
    [InlineData(AttendanceStatus.Unknown)]
    public async Task PutGuestStatusAsync_GuestSelf_PassesRequestedStatus(AttendanceStatus status)
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateGuestStatusRequest(status));
        SetupUpsertGuestStatus(guestId, status, guestId, true);

        // Act.
        var result = await _sut.PutGuestStatusAsync(request, FutureDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>A status that would remove the guest is rejected as a validation error.</summary>
    [Fact]
    public async Task PutGuestStatusAsync_NotEatingIn_ReturnsUnprocessableEntity()
    {
        // Arrange.
        var request = HttpRequestFactory.Create(new UpdateGuestStatusRequest(AttendanceStatus.NotEatingIn));

        // Act.
        var result = await _sut.PutGuestStatusAsync(request, FutureDate, Guid.NewGuid().ToString(), CreateHousemateContext(), CancellationToken.None);

        // Assert.
        Assert.IsType<UnprocessableEntityObjectResult>(result);
    }

    /// <summary>A guest that does not attend returns 404.</summary>
    [Fact]
    public async Task PutGuestStatusAsync_NotAttending_ReturnsNotFound()
    {
        // Arrange.
        var request = HttpRequestFactory.Create(new UpdateGuestStatusRequest(AttendanceStatus.Unknown));
        SetupUpsertGuestStatus(null, null, null, false);

        // Act.
        var result = await _sut.PutGuestStatusAsync(request, FutureDate, Guid.NewGuid().ToString(), CreateHousemateContext(), CancellationToken.None);

        // Assert.
        Assert.IsType<NotFoundObjectResult>(result);
    }

    /// <summary>A guest that is unsure may comment on the day.</summary>
    [Fact]
    public async Task PutCommentAsync_UnknownGuestSelf_PassesToHandler()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("Hello"));
        SetupGetAttendance(guestId, new AttendanceRecord(Guid.NewGuid(), guestId, DateOnly.FromDateTime(DateTime.UtcNow), AttendanceStatus.Unknown, false, null));
        SetupUpsertComment(guestId, "Hello");

        // Act.
        var result = await _sut.PutCommentAsync(request, FutureDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    private static string PastDate => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-2).ToString("yyyy-MM-dd");

    private static string FutureDate => DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1).ToString("yyyy-MM-dd");

    private void SetupGetDayPlan()
    {
        _dayHandlerMock
            .Setup(x => x.GetDayPlanAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DayPlanResponse)null!);
    }

    private void SetupGetCalendar(DateOnly from, DateOnly to)
    {
        _dayHandlerMock
            .Setup(x => x.GetCalendarAsync(It.IsAny<Guid>(), from, to, It.IsAny<CancellationToken>()))
            .ReturnsAsync((CalendarResponse)null!);
    }

    private void SetupGetAttendance(Guid personId, AttendanceRecord? returns)
    {
        _attendanceRepositoryMock
            .Setup(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), personId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupUpsertComment(Guid personId, string text)
    {
        _dayHandlerMock
            .Setup(x => x.UpsertCommentAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), personId, text, personId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);
    }

    private void SetupAddGuestToDay(Guid? guestId, Guid? actingPersonId, bool returns)
    {
        _dayHandlerMock
            .Setup(x => x.AddGuestToDayAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.Is<Guid>(y => guestId == null || y == guestId), It.Is<Guid>(y => actingPersonId == null || y == actingPersonId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupRemoveGuestFromDay(Guid? guestId, Guid? actingPersonId, bool returns)
    {
        _dayHandlerMock
            .Setup(x => x.RemoveGuestFromDayAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.Is<Guid>(y => guestId == null || y == guestId), It.Is<Guid>(y => actingPersonId == null || y == actingPersonId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupUpsertGuestChefStatus(Guid? guestId, bool? isChef, Guid? actingPersonId, bool returns)
    {
        _dayHandlerMock
            .Setup(x => x.UpsertGuestChefStatusAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.Is<Guid>(y => guestId == null || y == guestId), It.Is<bool>(y => isChef == null || y == isChef), It.Is<Guid>(y => actingPersonId == null || y == actingPersonId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupUpsertGuestStatus(Guid? guestId, AttendanceStatus? status, Guid? actingPersonId, bool returns)
    {
        _dayHandlerMock
            .Setup(x => x.UpsertGuestStatusAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.Is<Guid>(y => guestId == null || y == guestId), It.Is<AttendanceStatus>(y => status == null || y == status), It.Is<Guid>(y => actingPersonId == null || y == actingPersonId), It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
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
