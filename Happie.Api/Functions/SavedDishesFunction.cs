using Happie.Api.Constants;
using Happie.Api.Handlers;
using Happie.Api.Http;
using Happie.Api.Results;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Functions;

/// <summary>Azure Function that handles saved dish management requests.</summary>
public class SavedDishesFunction
{
    private readonly ISavedDishHandler _savedDishHandler;

    /// <summary>Initializes a new instance of <see cref="SavedDishesFunction"/>.</summary>
    public SavedDishesFunction(ISavedDishHandler savedDishHandler)
    {
        _savedDishHandler = savedDishHandler;
    }

    /// <summary>Returns all active (non-deleted) saved dishes for the authenticated household, sorted alphabetically.</summary>
    [Function("GetSavedDishes")]
    public async Task<IActionResult> GetAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "saved-dishes")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        var dishes = await _savedDishHandler.GetAllActiveAsync(householdId, cancellationToken);
        var dtos = dishes.Select(x => DishVariantDtoMapper.ToDto(x)).ToList();

        return new OkObjectResult(dtos);
    }

    /// <summary>Creates a new saved dish or reactivates a soft-deleted match.</summary>
    [Function("CreateSavedDish")]
    public async Task<IActionResult> PostAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "saved-dishes")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        var readResult = await RequestValidator.ReadAndValidateAsync<CreateSavedDishRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var result = await _savedDishHandler.CreateAsync(householdId, readResult.Body.Description, cancellationToken);

        return result.Outcome switch
        {
            SavedDishCreateOutcome.Created => new ObjectResult(DishVariantDtoMapper.ToDto(result.SavedDish!)) { StatusCode = StatusCodes.Status201Created },
            SavedDishCreateOutcome.Reactivated => new ObjectResult(DishVariantDtoMapper.ToDto(result.SavedDish!)) { StatusCode = StatusCodes.Status201Created },
            SavedDishCreateOutcome.AlreadyExists => new ObjectResult(new ApiErrorResponse("A saved dish with this description already exists.", ApiErrorCodes.DishAlreadyExists)) { StatusCode = StatusCodes.Status409Conflict },
            SavedDishCreateOutcome.ValidationError => new UnprocessableEntityObjectResult(new ApiErrorResponse("Description must be between 1 and 100 characters.", ApiErrorCodes.ValidationError)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(SavedDishCreateOutcome)}: {result.Outcome}"),
        };
    }

    /// <summary>Updates the description of an existing saved dish.</summary>
    [Function("UpdateSavedDish")]
    public async Task<IActionResult> PutAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "saved-dishes/{id}")] HttpRequest request,
        string id,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!Guid.TryParse(id, out var parsedId))
            return new BadRequestObjectResult(new ApiErrorResponse("Invalid saved dish ID.", ApiErrorCodes.BadRequest));

        var readResult = await RequestValidator.ReadAndValidateAsync<UpdateSavedDishRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var result = await _savedDishHandler.UpdateAsync(householdId, parsedId, readResult.Body.Description, cancellationToken);

        return result.Outcome switch
        {
            SavedDishUpdateOutcome.Updated => new OkObjectResult(DishVariantDtoMapper.ToDto(result.SavedDish!)),
            SavedDishUpdateOutcome.AlreadyExists => new ObjectResult(new ApiErrorResponse("A saved dish with this description already exists.", ApiErrorCodes.DishAlreadyExists)) { StatusCode = StatusCodes.Status409Conflict },
            SavedDishUpdateOutcome.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Saved dish not found.", ApiErrorCodes.NotFound)),
            SavedDishUpdateOutcome.ValidationError => new UnprocessableEntityObjectResult(new ApiErrorResponse("Description must be between 1 and 100 characters.", ApiErrorCodes.ValidationError)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(SavedDishUpdateOutcome)}: {result.Outcome}"),
        };
    }

    /// <summary>Soft-deletes a saved dish.</summary>
    [Function("DeleteSavedDish")]
    public async Task<IActionResult> DeleteAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "delete", Route = "saved-dishes/{id}")] HttpRequest request,
        string id,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!Guid.TryParse(id, out var parsedId))
            return new BadRequestObjectResult(new ApiErrorResponse("Invalid saved dish ID.", ApiErrorCodes.BadRequest));

        var outcome = await _savedDishHandler.DeleteAsync(householdId, parsedId, cancellationToken);

        return outcome switch
        {
            SavedDishDeleteResult.Deleted => new NoContentResult(),
            SavedDishDeleteResult.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Saved dish not found.", ApiErrorCodes.NotFound)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(SavedDishDeleteResult)}: {outcome}"),
        };
    }

    /// <summary>Publishes or unpublishes a saved dish.</summary>
    [Function("SetSavedDishPublic")]
    public async Task<IActionResult> PatchPublishAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "patch", Route = "saved-dishes/{id}/publish")] HttpRequest request,
        string id,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!RouteParser.TryParseGuid(id, out var parsedId, out _))
            return new BadRequestObjectResult(new ApiErrorResponse("Invalid saved dish ID.", ApiErrorCodes.BadRequest));

        var readResult = await RequestValidator.ReadAndValidateAsync<SetSavedDishPublicRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var result = await _savedDishHandler.SetPublicAsync(householdId, parsedId, readResult.Body.IsPublic, cancellationToken);

        return result.Outcome switch
        {
            SavedDishPublishOutcome.Updated => new OkObjectResult(DishVariantDtoMapper.ToDto(result.SavedDish!)),
            SavedDishPublishOutcome.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Saved dish not found.", ApiErrorCodes.NotFound)),
            SavedDishPublishOutcome.ValidationError => new UnprocessableEntityObjectResult(new ApiErrorResponse("A deleted saved dish cannot be published.", ApiErrorCodes.ValidationError)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(SavedDishPublishOutcome)}: {result.Outcome}"),
        };
    }

    /// <summary>Duplicates a saved dish with its content under a new description.</summary>
    [Function("DuplicateSavedDish")]
    public async Task<IActionResult> PostDuplicateAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "saved-dishes/{id}/duplicate")] HttpRequest request,
        string id,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!RouteParser.TryParseGuid(id, out var parsedId, out _))
            return new BadRequestObjectResult(new ApiErrorResponse("Invalid saved dish ID.", ApiErrorCodes.BadRequest));

        var readResult = await RequestValidator.ReadAndValidateAsync<DuplicateSavedDishRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var result = await _savedDishHandler.DuplicateAsync(householdId, parsedId, readResult.Body.Description, cancellationToken);

        return result.Outcome switch
        {
            SavedDishDuplicateOutcome.Created => new ObjectResult(DishVariantDtoMapper.ToDto(result.SavedDish!)) { StatusCode = StatusCodes.Status201Created },
            SavedDishDuplicateOutcome.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Saved dish not found.", ApiErrorCodes.NotFound)),
            SavedDishDuplicateOutcome.AlreadyExists => new ObjectResult(new ApiErrorResponse("A saved dish with this description already exists.", ApiErrorCodes.DishAlreadyExists)) { StatusCode = StatusCodes.Status409Conflict },
            SavedDishDuplicateOutcome.ValidationError => new UnprocessableEntityObjectResult(new ApiErrorResponse("Description must be between 1 and 100 characters.", ApiErrorCodes.ValidationError)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(SavedDishDuplicateOutcome)}: {result.Outcome}"),
        };
    }

    /// <summary>Replaces the content of a saved dish with a variant of another household.</summary>
    [Function("ReplaceSavedDishContent")]
    public async Task<IActionResult> PostReplaceAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "saved-dishes/{id}/replace")] HttpRequest request,
        string id,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!RouteParser.TryParseGuid(id, out var parsedId, out _))
            return new BadRequestObjectResult(new ApiErrorResponse("Invalid saved dish ID.", ApiErrorCodes.BadRequest));

        var readResult = await RequestValidator.ReadAndValidateAsync<ReplaceSavedDishContentRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var result = await _savedDishHandler.ReplaceContentAsync(householdId, parsedId, readResult.Body.FamilyId, readResult.Body.ContentHash, cancellationToken);

        return result.Outcome switch
        {
            SavedDishReplaceOutcome.Replaced => new OkObjectResult(DishVariantDtoMapper.ToDto(result.SavedDish!)),
            SavedDishReplaceOutcome.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Saved dish not found.", ApiErrorCodes.NotFound)),
            SavedDishReplaceOutcome.AlreadyExists => new ObjectResult(new ApiErrorResponse("A saved dish with this description already exists.", ApiErrorCodes.DishAlreadyExists)) { StatusCode = StatusCodes.Status409Conflict },
            _ => throw new InvalidOperationException($"Unhandled {nameof(SavedDishReplaceOutcome)}: {result.Outcome}"),
        };
    }

    /// <summary>Returns the variant groups of other households for a saved dish.</summary>
    [Function("GetSavedDishVariants")]
    public async Task<IActionResult> GetVariantsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "saved-dishes/{id}/variants")] HttpRequest request,
        string id,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!RouteParser.TryParseGuid(id, out var parsedId, out _))
            return new BadRequestObjectResult(new ApiErrorResponse("Invalid saved dish ID.", ApiErrorCodes.BadRequest));

        var result = await _savedDishHandler.GetOwnVariantsAsync(householdId, parsedId, cancellationToken);
        if (result is null)
            return new NotFoundObjectResult(new ApiErrorResponse("Saved dish not found.", ApiErrorCodes.NotFound));

        var groups = result.Groups
            .Select(x => DishVariantDtoMapper.ToDto(x.Group, x.Content, x.DiffersFromOwn))
            .ToList();

        return new OkObjectResult(new DishVariantsResponse(result.FamilyId, HasOwnVersion: true, groups));
    }

    /// <summary>Returns up to 5 recent custom dish descriptions that are not yet saved.</summary>
    [Function("GetSavedDishSuggestions")]
    public async Task<IActionResult> GetSuggestionsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "saved-dishes/suggestions")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        var suggestions = await _savedDishHandler.GetSuggestionsAsync(householdId, cancellationToken);
        var dtos = suggestions.Select(x => new SavedDishSuggestionDto(x)).ToList();

        return new OkObjectResult(dtos);
    }
}
