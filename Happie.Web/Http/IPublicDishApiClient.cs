using Happie.Shared.Contracts;

namespace Happie.Web.Http;

/// <summary>
/// Client for the public dishes API. Calls the API directly without IndexedDB. After a successful
/// mutation the saved dishes cache is refreshed. Expected failures (404, 409, 422) are returned as an
/// outcome, other failures throw <see cref="HttpRequestException"/>.
/// </summary>
public interface IPublicDishApiClient
{
    /// <summary>Gets one page of public dish families the household does not have yet.</summary>
    Task<PublicDishPageResponse> GetPublicDishesAsync(string? search, int? pageSize, string? pageToken);

    /// <summary>Gets the variant groups of a public family. NotFound when no group of another household is left.</summary>
    Task<PublicDishApiResult<DishVariantsResponse>> GetPublicVariantsAsync(Guid familyId);

    /// <summary>Gets the variant groups of other households for an own saved dish. NotFound when the dish has no family.</summary>
    Task<PublicDishApiResult<DishVariantsResponse>> GetOwnVariantsAsync(Guid savedDishId);

    /// <summary>Copies a public variant into the household. AlreadyExists when the description is taken.</summary>
    Task<PublicDishApiResult<SavedDishDto>> CopyAsync(CopyPublicDishRequest request);

    /// <summary>Duplicates an own saved dish under a new description. AlreadyExists when the description is taken.</summary>
    Task<PublicDishApiResult<SavedDishDto>> DuplicateAsync(Guid savedDishId, string description);

    /// <summary>Replaces the content of an own saved dish with a variant group. AlreadyExists on a description conflict.</summary>
    Task<PublicDishApiResult<SavedDishDto>> ReplaceAsync(Guid savedDishId, Guid familyId, string contentHash);

    /// <summary>Publishes or unpublishes an own saved dish. ValidationError when a deleted dish is published.</summary>
    Task<PublicDishApiResult<SavedDishDto>> SetPublicAsync(Guid savedDishId, bool isPublic);
}
