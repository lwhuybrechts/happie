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
        var context = CreateContext(isGuest: false, personId: null);

        Assert.Null(GuestSessionGuard.CheckDate(context, Today.AddDays(-30), Today));
    }

    /// <summary>A guest session may request today and later.</summary>
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(365)]
    public void CheckDate_GuestSession_TodayOrLater_ReturnsNull(int offsetDays)
    {
        var context = CreateContext(isGuest: true, personId: Guid.NewGuid());

        Assert.Null(GuestSessionGuard.CheckDate(context, Today.AddDays(offsetDays), Today));
    }

    /// <summary>A guest session requesting a past date gets 403 FORBIDDEN.</summary>
    [Theory]
    [InlineData(-1)]
    [InlineData(-400)]
    public void CheckDate_GuestSession_PastDate_ReturnsForbidden(int offsetDays)
    {
        var context = CreateContext(isGuest: true, personId: Guid.NewGuid());

        var result = GuestSessionGuard.CheckDate(context, Today.AddDays(offsetDays), Today);

        AssertForbidden(result);
    }

    /// <summary>A housemate session may act on any person.</summary>
    [Fact]
    public void CheckSelf_HousemateSession_OtherPerson_ReturnsNull()
    {
        var context = CreateContext(isGuest: false, personId: null);

        Assert.Null(GuestSessionGuard.CheckSelf(context, Guid.NewGuid()));
    }

    /// <summary>A guest session may act on its pinned person.</summary>
    [Fact]
    public void CheckSelf_GuestSession_OwnPerson_ReturnsNull()
    {
        var personId = Guid.NewGuid();
        var context = CreateContext(isGuest: true, personId: personId);

        Assert.Null(GuestSessionGuard.CheckSelf(context, personId));
    }

    /// <summary>A guest session acting on another person gets 403 FORBIDDEN.</summary>
    [Fact]
    public void CheckSelf_GuestSession_OtherPerson_ReturnsForbidden()
    {
        var context = CreateContext(isGuest: true, personId: Guid.NewGuid());

        AssertForbidden(GuestSessionGuard.CheckSelf(context, Guid.NewGuid()));
    }

    /// <summary>A guest session without a pinned person never passes the self check.</summary>
    [Fact]
    public void CheckSelf_GuestSession_WithoutPinnedPerson_ReturnsForbidden()
    {
        var context = CreateContext(isGuest: true, personId: null);

        AssertForbidden(GuestSessionGuard.CheckSelf(context, Guid.NewGuid()));
    }

    /// <summary>The range start of a guest session is raised to today and left alone otherwise.</summary>
    [Fact]
    public void ClampRangeStart_ClampsOnlyForGuests()
    {
        var guest = CreateContext(isGuest: true, personId: Guid.NewGuid());
        var housemate = CreateContext(isGuest: false, personId: null);
        var past = Today.AddDays(-10);

        Assert.Equal(Today, GuestSessionGuard.ClampRangeStart(guest, past, Today));
        Assert.Equal(Today.AddDays(3), GuestSessionGuard.ClampRangeStart(guest, Today.AddDays(3), Today));
        Assert.Equal(past, GuestSessionGuard.ClampRangeStart(housemate, past, Today));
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