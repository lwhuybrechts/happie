using Happie.Api.Constants;
using Happie.Api.Handlers;
using Happie.Api.Http;
using Happie.Api.Results;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Happie.Api.Functions;

/// <summary>Azure Function that handles reading and copying the public dishes of other households.</summary>
public class PublicDishesFunction
{
    private const int DefaultPageSize = 20;

    private const int MaximumPageSize = 50;

    private readonly IPublicDishHandler _publicDishHandler;

    /// <summary>Initializes a new instance of <see cref="PublicDishesFunction"/>.</summary>
    public PublicDishesFunction(IPublicDishHandler publicDishHandler)
    {
        _publicDishHandler = publicDishHandler;
    }

    /// <summary>Returns a page of public dish families the household does not have yet.</summary>
    [Function("GetPublicDishes")]
    public async Task<IActionResult> GetAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "saved-dishes/public")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        var pageSize = DefaultPageSize;
        string? pageSizeString = request.Query["pageSize"];
        if (!string.IsNullOrEmpty(pageSizeString)
            && (!int.TryParse(pageSizeString, out pageSize) || pageSize < 1 || pageSize > MaximumPageSize))
            return new BadRequestObjectResult(new ApiErrorResponse($"Query parameter 'pageSize' must be a number between 1 and {MaximumPageSize}.", ApiErrorCodes.BadRequest));

        string? search = request.Query["search"];
        string? pageToken = request.Query["pageToken"];

        var result = await _publicDishHandler.GetPublicDishesAsync(householdId, search, pageSize, pageToken, cancellationToken);
        var items = result.Items
            .Select(x => new PublicDishEntryDto(x.FamilyId, x.Description, x.HouseholdCount, x.LastChangedAt))
            .ToList();

        return new OkObjectResult(new PublicDishPageResponse(items, result.NextPageToken));
    }

    /// <summary>Returns the variant groups of a public dish family with their content.</summary>
    [Function("GetPublicDishVariants")]
    public async Task<IActionResult> GetVariantsAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "saved-dishes/public/{familyId}/variants")] HttpRequest request,
        string familyId,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        if (!RouteParser.TryParseGuid(familyId, out var parsedFamilyId, out _))
            return new BadRequestObjectResult(new ApiErrorResponse("Invalid dish family ID.", ApiErrorCodes.BadRequest));

        var result = await _publicDishHandler.GetVariantsAsync(householdId, parsedFamilyId, cancellationToken);
        if (result is null)
            return new NotFoundObjectResult(new ApiErrorResponse("Public dish not found.", ApiErrorCodes.NotFound));

        var groups = result.Groups
            .Select(x => DishVariantDtoMapper.ToDto(x.Group, x.Content, differsFromOwn: false))
            .ToList();

        return new OkObjectResult(new DishVariantsResponse(result.FamilyId, result.HasOwnVersion, groups));
    }

    /// <summary>Copies a public dish variant into the household.</summary>
    [Function("CopyPublicDish")]
    public async Task<IActionResult> PostCopyAsync(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "saved-dishes/copy")] HttpRequest request,
        FunctionContext context,
        CancellationToken cancellationToken)
    {
        var householdId = (Guid)context.Items[FunctionContextKeys.HouseholdId];

        var readResult = await RequestValidator.ReadAndValidateAsync<CopyPublicDishRequest>(request, cancellationToken);
        if (!readResult.IsSuccess)
            return readResult.Error;

        var body = readResult.Body;
        var result = await _publicDishHandler.CopyAsync(householdId, body.FamilyId, body.ContentHash, body.Description, cancellationToken);

        return result.Outcome switch
        {
            PublicDishCopyOutcome.Created => new ObjectResult(DishVariantDtoMapper.ToDto(result.SavedDish!)) { StatusCode = StatusCodes.Status201Created },
            PublicDishCopyOutcome.NotFound => new NotFoundObjectResult(new ApiErrorResponse("Public dish not found.", ApiErrorCodes.NotFound)),
            PublicDishCopyOutcome.AlreadyExists => new ObjectResult(new ApiErrorResponse("A saved dish with this description already exists.", ApiErrorCodes.DishAlreadyExists)) { StatusCode = StatusCodes.Status409Conflict },
            PublicDishCopyOutcome.ValidationError => new UnprocessableEntityObjectResult(new ApiErrorResponse("Description must be between 1 and 100 characters.", ApiErrorCodes.ValidationError)),
            _ => throw new InvalidOperationException($"Unhandled {nameof(PublicDishCopyOutcome)}: {result.Outcome}"),
        };
    }
}
