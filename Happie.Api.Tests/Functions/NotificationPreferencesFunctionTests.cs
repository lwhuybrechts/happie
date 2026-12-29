using System.Reflection;
using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Api.Functions;
using Happie.Api.Handlers;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Moq;

namespace Happie.Api.Tests.Functions;

/// <summary>Unit tests for <see cref="NotificationPreferencesFunction"/>.</summary>
public class NotificationPreferencesFunctionTests
{
    private readonly Mock<INotificationPreferencesHandler> _handlerMock = new();
    private readonly NotificationPreferencesFunction _sut;

    /// <summary>Initializes a new instance of <see cref="NotificationPreferencesFunctionTests"/>.</summary>
    public NotificationPreferencesFunctionTests()
    {
        _sut = new NotificationPreferencesFunction(_handlerMock.Object);
    }

    /// <summary>Both preferences endpoints opt in to guest sessions with the AllowGuests policy.</summary>
    [Theory]
    [InlineData(nameof(NotificationPreferencesFunction.GetAsync))]
    [InlineData(nameof(NotificationPreferencesFunction.UpdateAsync))]
    public void Declaration_Endpoint_OptsInToAllowGuestsPolicy(string methodName)
    {
        // Arrange.
        var method = typeof(NotificationPreferencesFunction).GetMethod(methodName)!;

        // Act.
        var policy = method.GetCustomAttribute<AuthorizeAttribute>()?.Policy;

        // Assert.
        Assert.Equal(AuthorizationPolicies.AllowGuests, policy);
    }

    /// <summary>The preferences of the signed-in identity are read and returned.</summary>
    [Fact]
    public async Task GetAsync_SignedInPerson_ReturnsPreferencesOfContextIdentity()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var response = CreateResponse();
        SetupGet(householdId, housemateId, response);
        var context = CreateContext(householdId, housemateId);

        // Act.
        var result = await _sut.GetAsync(new DefaultHttpContext().Request, context, CancellationToken.None);

        // Assert.
        Assert.Same(response, Assert.IsType<OkObjectResult>(result).Value);
    }

    /// <summary>The update is applied for the signed-in identity and the handler result is returned.</summary>
    [Fact]
    public async Task UpdateAsync_ValidRequest_UpdatesContextIdentity()
    {
        // Arrange.
        var householdId = Guid.NewGuid();
        var housemateId = Guid.NewGuid();
        var response = CreateResponse();
        SetupUpdate(householdId, housemateId, response);
        var context = CreateContext(householdId, housemateId);
        var request = HttpRequestFactory.Create(new UpdateNotificationPreferencesRequest(
            [new NotificationTypePreferenceDto(NotificationType.Attendance, true, DateScope.TodayAndFuture)]));

        // Act.
        var result = await _sut.UpdateAsync(request, context, CancellationToken.None);

        // Assert.
        Assert.Same(response, Assert.IsType<OkObjectResult>(result).Value);
    }

    /// <summary>An update the handler rejects returns 422.</summary>
    [Fact]
    public async Task UpdateAsync_InvalidUpdate_ReturnsUnprocessableEntity()
    {
        // Arrange.
        var context = CreateContext(Guid.NewGuid(), Guid.NewGuid());
        SetupUpdate(null, null, null);
        var request = CreateInvalidUpdateRequest();

        // Act.
        var result = await _sut.UpdateAsync(request, context, CancellationToken.None);

        // Assert.
        Assert.IsType<UnprocessableEntityObjectResult>(result);
    }

    /// <summary>An update the handler rejects returns the VALIDATION_ERROR code.</summary>
    [Fact]
    public async Task UpdateAsync_InvalidUpdate_ReturnsValidationErrorCode()
    {
        // Arrange.
        var context = CreateContext(Guid.NewGuid(), Guid.NewGuid());
        SetupUpdate(null, null, null);
        var request = CreateInvalidUpdateRequest();

        // Act.
        var result = await _sut.UpdateAsync(request, context, CancellationToken.None);

        // Assert.
        var objectResult = (UnprocessableEntityObjectResult)result;
        Assert.Equal(ApiErrorCodes.ValidationError, ((ApiErrorResponse)objectResult.Value!).Code);
    }

    private void SetupGet(Guid householdId, Guid personId, NotificationPreferencesResponse returns)
    {
        _handlerMock
            .Setup(x => x.GetAsync(householdId, personId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private void SetupUpdate(Guid? householdId, Guid? personId, NotificationPreferencesResponse? returns)
    {
        _handlerMock
            .Setup(x => x.UpdateAsync(
                It.Is<Guid>(y => householdId == null || y == householdId),
                It.Is<Guid>(y => personId == null || y == personId),
                It.IsAny<IReadOnlyList<NotificationTypePreferenceDto>>(),
                It.IsAny<CancellationToken>()))
            .ReturnsAsync(returns);
    }

    private static HttpRequest CreateInvalidUpdateRequest() =>
        HttpRequestFactory.Create(new UpdateNotificationPreferencesRequest(
            [new NotificationTypePreferenceDto(NotificationType.NudgeStandard, true, DateScope.TodayAndFuture)]));

    private static NotificationPreferencesResponse CreateResponse() =>
        new([new NotificationTypePreferenceDto(NotificationType.NudgeStandard, true)]);

    private static FunctionContext CreateContext(Guid householdId, Guid housemateId)
    {
        var items = new Dictionary<object, object>
        {
            [FunctionContextKeys.HouseholdId] = householdId,
            [FunctionContextKeys.HousemateId] = housemateId,
        };
        var contextMock = new Mock<FunctionContext>();
        contextMock.Setup(x => x.Items).Returns(items);

        return contextMock.Object;
    }
}
