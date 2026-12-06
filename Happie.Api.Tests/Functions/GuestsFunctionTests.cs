using System.Reflection;
using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Api.Functions;
using Happie.Api.Handlers;
using Happie.Api.Results;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Moq;

namespace Happie.Api.Tests.Functions;

/// <summary>Unit tests for the guest session scoping in <see cref="GuestsFunction"/>.</summary>
public class GuestsFunctionTests
{
    private readonly Mock<IGuestHandler> _guestHandlerMock = new();
    private readonly GuestsFunction _sut;

    /// <summary>Initializes a new instance of <see cref="GuestsFunctionTests"/>.</summary>
    public GuestsFunctionTests()
    {
        _sut = new GuestsFunction(_guestHandlerMock.Object);
    }

    /// <summary>The update endpoint opts in to guest sessions with the AllowGuests policy.</summary>
    [Fact]
    public void PutAsync_Declaration_OptsInToAllowGuestsPolicy()
    {
        // Arrange.
        var method = typeof(GuestsFunction).GetMethod(nameof(GuestsFunction.PutAsync))!;

        // Act.
        var policy = method.GetCustomAttribute<AuthorizeAttribute>()?.Policy;

        // Assert.
        Assert.Equal(AuthorizationPolicies.AllowGuests, policy);
    }

    /// <summary>A guest updating another guest is forbidden and the handler is not called.</summary>
    [Fact]
    public async Task PutAsync_GuestOtherPerson_ReturnsForbidden()
    {
        // Arrange.
        var context = CreateGuestContext(Guid.NewGuid());
        var request = HttpRequestFactory.Create(new UpdateGuestRequest(null, "#FF0000"));

        // Act.
        var result = await _sut.PutAsync(request, Guid.NewGuid().ToString(), context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
        _guestHandlerMock.Verify(x => x.UpdateGuestAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A guest renaming itself is forbidden and the handler is not called.</summary>
    [Fact]
    public async Task PutAsync_GuestSelfWithName_ReturnsForbidden()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateGuestRequest("New name", null));

        // Act.
        var result = await _sut.PutAsync(request, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.Equal(403, Assert.IsType<ObjectResult>(result).StatusCode);
        _guestHandlerMock.Verify(x => x.UpdateGuestAsync(It.IsAny<Guid>(), It.IsAny<Guid>(), It.IsAny<string?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    /// <summary>A guest changing its own color reaches the handler.</summary>
    [Fact]
    public async Task PutAsync_GuestSelfColorOnly_ReturnsOk()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateGuestContext(guestId);
        var request = HttpRequestFactory.Create(new UpdateGuestRequest(null, "#FF0000"));
        SetupUpdateGuest(guestId, null, "#FF0000", new GuestResult(GuestOutcome.Success, new GuestDto(guestId, "Guest", "#FF0000", false)));

        // Act.
        var result = await _sut.PutAsync(request, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>A housemate can rename any guest.</summary>
    [Fact]
    public async Task PutAsync_HousemateRename_ReturnsOk()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var context = CreateHousemateContext();
        var request = HttpRequestFactory.Create(new UpdateGuestRequest("New name", null));
        SetupUpdateGuest(guestId, "New name", null, new GuestResult(GuestOutcome.Success, new GuestDto(guestId, "New name", "#FF0000", false)));

        // Act.
        var result = await _sut.PutAsync(request, guestId.ToString(), context, CancellationToken.None);

        // Assert.
        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>The password endpoint does not opt in to guest sessions.</summary>
    [Fact]
    public void PutPasswordAsync_Declaration_DoesNotOptInToGuestSessions()
    {
        // Arrange.
        var method = typeof(GuestsFunction).GetMethod(nameof(GuestsFunction.PutPasswordAsync))!;

        // Act.
        var attribute = method.GetCustomAttribute<AuthorizeAttribute>();

        // Assert.
        Assert.Null(attribute);
    }

    /// <summary>A valid password change returns the updated guest.</summary>
    [Fact]
    public async Task PutPasswordAsync_ValidPassword_ReturnsOk()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var request = HttpRequestFactory.Create(new UpdateGuestPasswordRequest("new-guest-password"));
        SetupUpdateGuestPassword(guestId, "new-guest-password", new GuestResult(GuestOutcome.Success, new GuestDto(guestId, "Guest", "#FF0000", true)));

        // Act.
        var result = await _sut.PutPasswordAsync(request, guestId.ToString(), CreateHousemateContext(), CancellationToken.None);

        // Assert.
        Assert.IsType<OkObjectResult>(result);
    }

    /// <summary>A rejected password returns a validation error.</summary>
    [Fact]
    public async Task PutPasswordAsync_PasswordRejected_ReturnsUnprocessableEntity()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var request = HttpRequestFactory.Create(new UpdateGuestPasswordRequest("new-guest-password"));
        SetupUpdateGuestPassword(guestId, "new-guest-password", new GuestResult(GuestOutcome.ValidationError, ErrorMessage: "This password is already in use."));

        // Act.
        var result = await _sut.PutPasswordAsync(request, guestId.ToString(), CreateHousemateContext(), CancellationToken.None);

        // Assert.
        Assert.IsType<UnprocessableEntityObjectResult>(result);
    }

    /// <summary>An unknown guest returns not found.</summary>
    [Fact]
    public async Task PutPasswordAsync_UnknownGuest_ReturnsNotFound()
    {
        // Arrange.
        var guestId = Guid.NewGuid();
        var request = HttpRequestFactory.Create(new UpdateGuestPasswordRequest("new-guest-password"));
        SetupUpdateGuestPassword(guestId, "new-guest-password", new GuestResult(GuestOutcome.NotFound));

        // Act.
        var result = await _sut.PutPasswordAsync(request, guestId.ToString(), CreateHousemateContext(), CancellationToken.None);

        // Assert.
        Assert.IsType<NotFoundObjectResult>(result);
    }

    private void SetupUpdateGuestPassword(Guid guestId, string password, GuestResult returns)
    {
        _guestHandlerMock
            .Setup(x => x.UpdateGuestPasswordAsync(It.IsAny<Guid>(), guestId, password, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupUpdateGuest(Guid guestId, string? name, string? color, GuestResult returns)
    {
        _guestHandlerMock
            .Setup(x => x.UpdateGuestAsync(It.IsAny<Guid>(), guestId, name, color, It.IsAny<CancellationToken>()))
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
