using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Api.Handlers;
using Happie.Api.Http;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Functions;

/// <summary>Azure Function that reads and updates the push notification preferences of the signed-in person.</summary>
public class NotificationPreferencesFunction
{
    private readonly INotificationPreferencesHandler _handler;

    /// <summary>Initializes a new instance of <see cref="NotificationPreferencesFunction"/>.</summary>
    public NotificationPreferencesFunction(INotificationPreferencesHandler handler)
    {
        _handler = handler;
    }

    /// <summary>Gets the notification preferences of the signed-in person.</summary>
    // Guest-accessible: a guest reads their own preferences. The person is always the signed-in identity.
    [Function("GetNotificationPreferences")]
    [Authorize(Policy = AuthorizationPolicies.AllowGuests)]
    public async Task<IActionResult> GetAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "push/preferences")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];
        var housemateId = (Guid)context.Items[FunctionContextKeys.HousemateId];

        var response = await _handler.GetAsync(householdId, housemateId, cancellationToken);

        return new OkObjectResult(response);
    }

    /// <summary>Updates the listed notification types of the signed-in person and returns the full preferences.</summary>
    // Guest-accessible: a guest updates their own preferences. The person is always the signed-in identity.
    [Function("UpdateNotificationPreferences")]
    [Authorize(Policy = AuthorizationPolicies.AllowGuests)]
    public async Task<IActionResult> UpdateAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "push/preferences")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];
        var housemateId = (Guid)context.Items[FunctionContextKeys.HousemateId];

        var readResult = await RequestValidator.ReadAndValidateAsync<UpdateNotificationPreferencesRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var response = await _handler.UpdateAsync(householdId, housemateId, readResult.Body.Types, cancellationToken);
        if (response is null)
            return new UnprocessableEntityObjectResult(new ApiErrorResponse(
                "Invalid notification preferences: list each type at most once, give no date scope to a nudge type and a date scope to every automatic type.",
                ApiErrorCodes.ValidationError));

        return new OkObjectResult(response);
    }
}
