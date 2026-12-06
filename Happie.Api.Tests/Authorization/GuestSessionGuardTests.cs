using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Moq;

namespace Happie.Api.Tests.Authorization;

/// <summary>Unit tests for <see cref="GuestSessionGuard"/>.</summary>
public class GuestSessionGuardTests
{
    private static readonly DateOnly Today = new(2025, 7, 15);

    /// <summary>A housemate session may request any date.</summary>
    [Fact]
    public void CheckDate_HousemateSession_PastDate_ReturnsNull()
    {
        // Arrange.
        var context = CreateContext(isGuest: false, personId: null);

        // Act.
        var result = GuestSessionGuard.CheckDate(context, Today.AddDays(-30), Today);

        // Assert.
        Assert.Null(result);
    }

    /// <summary>A guest session may request today and later.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(365)]
    public void CheckDate_GuestSession_TodayOrLater_ReturnsNull(int offsetDays)
    {
        // Arrange.
        var context = CreateContext(isGuest: true, personId: Guid.NewGuid());

        // Act.
        var result = GuestSessionGuard.CheckDate(context, Today.AddDays(offsetDays), Today);

        // Assert.
        Assert.Null(result);
    }

    /// <summary>A guest session requesting a past date gets 403 FORBIDDEN.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(-400)]
    public void CheckDate_GuestSession_PastDate_ReturnsForbidden(int offsetDays)
    {
        // Arrange.
        var context = CreateContext(isGuest: true, personId: Guid.NewGuid());

        // Act.
        var result = GuestSessionGuard.CheckDate(context, Today.AddDays(offsetDays), Today);

        // Assert.
        AssertForbidden(result);
    }

    /// <summary>A housemate session may act on any person.</summary>
    [Fact]
    public void CheckSelf_HousemateSession_OtherPerson_ReturnsNull()
    {
        // Arrange.
        var context = CreateContext(isGuest: false, personId: null);

        // Act.
        var result = GuestSessionGuard.CheckSelf(context, Guid.NewGuid());

        // Assert.
        Assert.Null(result);
    }

    /// <summary>A guest session may act on its pinned person.</summary>
    [Fact]
    public void CheckSelf_GuestSession_OwnPerson_ReturnsNull()
    {
        // Arrange.
        var personId = Guid.NewGuid();
        var context = CreateContext(isGuest: true, personId: personId);

        // Act.
        var result = GuestSessionGuard.CheckSelf(context, personId);

        // Assert.
        Assert.Null(result);
    }

    /// <summary>A guest session acting on another person gets 403 FORBIDDEN.</summary>
    [Fact]
    public void CheckSelf_GuestSession_OtherPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateContext(isGuest: true, personId: Guid.NewGuid());

        // Act.
        var result = GuestSessionGuard.CheckSelf(context, Guid.NewGuid());

        // Assert.
        AssertForbidden(result);
    }

    /// <summary>A guest session without a pinned person never passes the self check.</summary>
    [Fact]
    public void CheckSelf_GuestSession_WithoutPinnedPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateContext(isGuest: true, personId: null);

        // Act.
        var result = GuestSessionGuard.CheckSelf(context, Guid.NewGuid());

        // Assert.
        AssertForbidden(result);
    }

    /// <summary>The range start of a guest session in the past is raised to the earliest date.</summary>
    [Fact]
    public void ClampRangeStart_GuestSession_PastStart_ReturnsEarliestDate()
    {
        // Arrange.
        var context = CreateContext(isGuest: true, personId: Guid.NewGuid());

        // Act.
        var result = GuestSessionGuard.ClampRangeStart(context, Today.AddDays(-10), Today);

        // Assert.
        Assert.Equal(Today, result);
    }

    /// <summary>The range start of a guest session on or after the earliest date is left alone.</summary>
    [Fact]
    public void ClampRangeStart_GuestSession_FutureStart_ReturnsRequestedStart()
    {
        // Arrange.
        var context = CreateContext(isGuest: true, personId: Guid.NewGuid());

        // Act.
        var result = GuestSessionGuard.ClampRangeStart(context, Today.AddDays(3), Today);

        // Assert.
        Assert.Equal(Today.AddDays(3), result);
    }

    /// <summary>The range start of a housemate session is never changed.</summary>
    [Fact]
    public void ClampRangeStart_HousemateSession_PastStart_ReturnsRequestedStart()
    {
        // Arrange.
        var context = CreateContext(isGuest: false, personId: null);

        // Act.
        var result = GuestSessionGuard.ClampRangeStart(context, Today.AddDays(-10), Today);

        // Assert.
        Assert.Equal(Today.AddDays(-10), result);
    }

    private static void AssertForbidden(IActionResult? result)
    {
        var objectResult = Assert.IsType<ObjectResult>(result);
        Assert.Equal(403, objectResult.StatusCode);

        var error = Assert.IsType<ApiErrorResponse>(objectResult.Value);
        Assert.Equal(ApiErrorCodes.Forbidden, error.Code);
    }

    private static FunctionContext CreateContext(bool isGuest, Guid? personId)
    {
        var items = new Dictionary<object, object>();
        if (isGuest)
            items[FunctionContextKeys.Role] = SessionClaims.GuestRoleValue;

        if (personId.HasValue)
            items[FunctionContextKeys.PersonId] = personId.Value;

        var contextMock = new Mock<FunctionContext>();
        contextMock.Setup(x => x.Items).Returns(items);

        return contextMock.Object;
    }
}
