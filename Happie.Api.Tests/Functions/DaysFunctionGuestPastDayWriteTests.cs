using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Api.Domain;
using Happie.Api.Functions;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Services;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Moq;

namespace Happie.Api.Tests.Functions;

/// <summary>
/// Unit tests for write protection of past days for guests and for the housemate behavior that grants
/// and revokes guest read access, in <see cref="DaysFunction"/> and <see cref="PushFunction"/>.
/// </summary>
public class DaysFunctionGuestPastDayWriteTests
{
    private readonly Mock<IDayHandler> _dayHandlerMock = new();
    private readonly Mock<IAttendanceRepository> _attendanceRepositoryMock = new();
    private readonly Mock<IDishRepository> _dishRepositoryMock = new();
    private readonly Mock<ICommentRepository> _commentRepositoryMock = new();
    private readonly Mock<IPushHandler> _pushHandlerMock = new();
    private readonly DaysFunction _sut;
    private readonly PushFunction _pushSut;

    /// <summary>Initializes a new instance of <see cref="DaysFunctionGuestPastDayWriteTests"/>.</summary>
    public DaysFunctionGuestPastDayWriteTests()
    {
        _sut = new DaysFunction(
            _dayHandlerMock.Object,
            _attendanceRepositoryMock.Object,
            _dishRepositoryMock.Object,
            _commentRepositoryMock.Object);
        _pushSut = new PushFunction(_pushHandlerMock.Object);
    }

    /// <summary>A guest that attended a past day cannot add itself to it.</summary>
    [Fact]
    public async Task PostDayGuestAsync_GuestAttendedPastDate_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new AddDayGuestRequest(guestId));

        // Act.
        var result = await _sut.PostDayGuestAsync(request, PastDate, context, CancellationToken.None);

        // Assert.
        AssertForbidden(result);
    }

    /// <summary>A guest that attended a past day cannot change its status on it.</summary>
    [Fact]
    public async Task PutGuestStatusAsync_GuestAttendedPastDate_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateGuestStatusRequest(AttendanceStatus.EatingIn));

        // Act.
        var result = await _sut.PutGuestStatusAsync(request, PastDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        AssertForbidden(result);
    }

    /// <summary>A guest that attended a past day cannot change its chef status on it.</summary>
    [Fact]
    public async Task PutGuestChefStatusAsync_GuestAttendedPastDate_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateGuestChefRequest(true));

        // Act.
        var result = await _sut.PutGuestChefStatusAsync(request, PastDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        AssertForbidden(result);
    }

    /// <summary>A guest that attended a past day cannot comment on it.</summary>
    [Fact]
    public async Task PutCommentAsync_GuestAttendedPastDate_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateCommentRequest("hi"));
        SetupGetAttendance(CreateAttendanceRecord(guestId));

        // Act.
        var result = await _sut.PutCommentAsync(request, PastDate, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        AssertForbidden(result);
    }

    /// <summary>A guest cannot nudge for a past day.</summary>
    [Fact]
    public async Task NudgeAsync_GuestPastDate_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.Create(new Happie.Shared.Contracts.NudgeRequest(new List<Guid> { Guid.NewGuid() }, NudgeMessageKey.Custom, "hi"));

        // Act.
        var result = await _pushSut.NudgeAsync(request, PastDate, context, CancellationToken.None);

        // Assert.
        AssertForbidden(result);
    }

    /// <summary>A housemate can add a guest to a past day.</summary>
    [Fact]
    public async Task PostDayGuestAsync_HousematePastDate_ReturnsNoContent()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateHousemateContext();
        var request = HttpRequestFactory.Create(new AddDayGuestRequest(guestId));
        SetupAddGuestToDay(guestId, null);

        // Act.
        var result = await _sut.PostDayGuestAsync(request, PastDate, context, CancellationToken.None);

        // Assert.
        Assert.IsType<NoContentResult>(result);
    }

    /// <summary>A guest can read a past day after a housemate added it to that day.</summary>
    [Fact]
    public async Task GetAsync_GuestPastDateAfterHousemateAdd_ReturnsOk()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var request = HttpRequestFactory.Create(new AddDayGuestRequest(guestId));
        SetupAddGuestToDay(guestId, CreateAttendanceRecord(guestId));
        SetupGetDayPlan();
        await _sut.PostDayGuestAsync(request, PastDate, CreateHousemateContext(), CancellationToken.None);

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), PastDate, CreateGuestContext(guestId), CancellationToken.None);

        // Assert.
        Assert.Equal(200, Assert.IsType<OkObjectResult>(result).StatusCode);
    }

    /// <summary>A guest cannot read a past day after a housemate removed it from that day.</summary>
    [Fact]
    public async Task GetAsync_GuestPastDateAfterHousemateRemoval_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        SetupGetAttendance(CreateAttendanceRecord(guestId));
        SetupRemoveGuestFromDay(guestId);
        SetupGetDayPlan();
        await _sut.DeleteDayGuestAsync(HttpRequestFactory.Create<object?>(null), PastDate, guestId.ToString(), CreateHousemateContext(), CancellationToken.None);

        // Act.
        var result = await _sut.GetAsync(HttpRequestFactory.Create<object?>(null), PastDate, CreateGuestContext(guestId), CancellationToken.None);

        // Assert.
        AssertForbidden(result);
    }

    private static string PastDate => HouseholdClock.GetToday().AddDays(-5).ToString("yyyy-MM-dd");

    private static void AssertForbidden(IActionResult result)
    {
        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(403, objectResult.StatusCode);
        Assert.Equal(ApiErrorCodes.Forbidden, Assert.IsType<ApiErrorResponse>(objectResult.Value).Code);
    }

    private void SetupGetDayPlan()
    {
        _dayHandlerMock
            .Setup(x => x.GetDayPlanAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((DayPlanResponse)null!);
    }

    private void SetupGetAttendance(AttendanceRecord? returns)
    {
        _attendanceRepositoryMock
            .Setup(x => x.GetAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupAddGuestToDay(Guid guestId, AttendanceRecord? recordAfterAdd)
    {
        _dayHandlerMock
            .Setup(x => x.AddGuestToDayAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), guestId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Callback(() => SetupGetAttendance(recordAfterAdd))
            .ReturnsAsync(true);
    }

    private void SetupRemoveGuestFromDay(Guid guestId)
    {
        _dayHandlerMock
            .Setup(x => x.RemoveGuestFromDayAsync(It.IsAny<Guid>(), It.IsAny<DateOnly>(), guestId, It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .Callback(() => SetupGetAttendance(null))
            .ReturnsAsync(true);
    }

    private static AttendanceRecord CreateAttendanceRecord(Guid guestId) =>
        new(Guid.NewGuid(), guestId, HouseholdClock.GetToday().AddDays(-5), AttendanceStatus.EatingIn, false, null);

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
