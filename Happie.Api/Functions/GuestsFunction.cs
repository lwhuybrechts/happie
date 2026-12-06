using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Api.Handlers;
using Happie.Api.Http;
using Happie.Api.Results;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Functions;

/// <summary>Azure Function that handles guest profile management requests.</summary>
public class GuestsFunction
{
    private readonly IGuestHandler _guestHandler;

    /// <summary>Initializes a new instance of <see cref="GuestsFunction"/>.</summary>
    public GuestsFunction(IGuestHandler guestHandler)
    {
        _guestHandler = guestHandler;
    }

    /// <summary>Returns all active guests for the authenticated household.</summary>
    [Function("GetGuests")]
    public async Task<IActionResult> GetAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "guests")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];
        var guests = await _guestHandler.GetActiveGuestsAsync(householdId, cancellationToken);

        return new OkObjectResult(guests);
    }

    /// <summary>Creates a guest in the authenticated household.</summary>
    [Function("AddGuest")]
    public async Task<IActionResult> PostAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "guests")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        var readResult = await RequestValidator.ReadAndValidateAsync<AddGuestRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var result = await _guestHandler.AddGuestAsync(householdId, readResult.Body.Name!, readResult.Body.Password, cancellationToken);

        return result.Outcome switch
        {
            GuestOutcome.Success => new ObjectResult(result.Guest) { StatusCode = StatusCodes.Status201Created },
            GuestOutcome.ValidationError => new UnprocessableEntityObjectResult(new ApiErrorResponse(result.ErrorMessage!, ApiErrorCodes.ValidationError)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(GuestOutcome)}: {result.Outcome}"),
        };
    }

    /// <summary>Renames a guest and/or changes the guest's color.</summary>
    [Function("UpdateGuest")]
    [Authorize(Policy = AuthorizationPolicies.AllowGuests)]
    public async Task<IActionResult> PutAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "guests/{guestId}")] HttpRequest request,
        string guestId,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!RouteParser.TryParseGuid(guestId, out var parsedGuestId, out var error))
            return error;

        // A guest session may only change its own color.
        var guestForbidden = GuestSessionGuard.CheckSelf(context, parsedGuestId);
        if (guestForbidden is not null)
            return guestForbidden;

        var readResult = await RequestValidator.ReadAndValidateAsync<UpdateGuestRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var nameForbidden = GuestSessionGuard.CheckNoNameChange(context, readResult.Body.Name);
        if (nameForbidden is not null)
            return nameForbidden;

        var result = await _guestHandler.UpdateGuestAsync(householdId, parsedGuestId, readResult.Body.Name, readResult.Body.Color, cancellationToken);

        return result.Outcome switch
        {
            GuestOutcome.Success => new OkObjectResult(result.Guest),
            GuestOutcome.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Guest not found.", ApiErrorCodes.NotFound)),
            GuestOutcome.ValidationError => new UnprocessableEntityObjectResult(new ApiErrorResponse(result.ErrorMessage!, ApiErrorCodes.ValidationError)),
            GuestOutcome.ColorConflict => new ConflictObjectResult(new ApiErrorResponse(result.ErrorMessage!, ApiErrorCodes.ColorConflict)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(GuestOutcome)}: {result.Outcome}"),
        };
    }

    /// <summary>Changes the password of a guest. Guest sessions cannot call this.</summary>
    [Function("UpdateGuestPassword")]
    public async Task<IActionResult> PutPasswordAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "guests/{guestId}/password")] HttpRequest request,
        string guestId,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!RouteParser.TryParseGuid(guestId, out var parsedGuestId, out var error))
            return error;

        var readResult = await RequestValidator.ReadAndValidateAsync<UpdateGuestPasswordRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var result = await _guestHandler.UpdateGuestPasswordAsync(householdId, parsedGuestId, readResult.Body.Password!, cancellationToken);

        return result.Outcome switch
        {
            GuestOutcome.Success => new OkObjectResult(result.Guest),
            GuestOutcome.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Guest not found.", ApiErrorCodes.NotFound)),
            GuestOutcome.ValidationError => new UnprocessableEntityObjectResult(new ApiErrorResponse(result.ErrorMessage!, ApiErrorCodes.ValidationError)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(GuestOutcome)}: {result.Outcome}"),
        };
    }

    /// <summary>Reorders guests within the authenticated household.</summary>
    [Function("ReorderGuests")]
    public async Task<IActionResult> ReorderAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "guests/reorder")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        var readResult = await RequestValidator.ReadAndValidateAsync<ReorderGuestsRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        await _guestHandler.ReorderGuestsAsync(householdId, readResult.Body.OrderedIds, cancellationToken);

        return new NoContentResult();
    }

    /// <summary>Deletes a guest from the authenticated household.</summary>
    [Function("DeleteGuest")]
    public async Task<IActionResult> DeleteAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "guests/{guestId}")] HttpRequest request,
        string guestId,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!RouteParser.TryParseGuid(guestId, out var parsedGuestId, out var error))
            return error;

        var outcome = await _guestHandler.DeleteGuestAsync(householdId, parsedGuestId, cancellationToken);

        return outcome switch
        {
            DeleteGuestOutcome.Success => new NoContentResult(),
            DeleteGuestOutcome.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Guest not found.", ApiErrorCodes.NotFound)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(DeleteGuestOutcome)}: {outcome}"),
        };
    }
}
