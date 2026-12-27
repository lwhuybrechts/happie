using System.Net;
using System.Net.Http.Json;
using Happie.Shared.Contracts;
using Happie.Web.Services.Caching;

namespace Happie.Web.Http;

/// <summary>HTTP client for the public dishes API. Does not use IndexedDB.</summary>
public class PublicDishApiClient : IPublicDishApiClient
{
    private readonly HttpClient _httpClient;
    private readonly ICachedApiClient _cachedApiClient;

    public PublicDishApiClient(HttpClient httpClient, ICachedApiClient cachedApiClient)
    {
        _httpClient = httpClient;
        _cachedApiClient = cachedApiClient;
    }

    /// <inheritdoc />
    public async Task<PublicDishPageResponse> GetPublicDishesAsync(string? search, int? pageSize, string? pageToken)
    {
        var parts = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
            parts.Add($"search={Uri.EscapeDataString(search)}");
        if (pageSize is { } size)
            parts.Add($"pageSize={size}");
        if (!string.IsNullOrEmpty(pageToken))
            parts.Add($"pageToken={Uri.EscapeDataString(pageToken)}");

        var url = parts.Count == 0 ? "saved-dishes/public" : $"saved-dishes/public?{string.Join('&', parts)}";
        var response = await _httpClient.GetAsync(url);
        response.EnsureSuccessStatusCode();

        var page = await response.Content.ReadFromJsonAsync<PublicDishPageResponse>();
        return page ?? throw new HttpRequestException($"Empty response when calling {url}");
    }

    /// <inheritdoc />
    public async Task<PublicDishApiResult<DishVariantsResponse>> GetPublicVariantsAsync(Guid familyId)
    {
        var response = await _httpClient.GetAsync($"saved-dishes/public/{familyId}/variants");
        return await ReadResultAsync<DishVariantsResponse>(response);
    }

    /// <inheritdoc />
    public async Task<PublicDishApiResult<DishVariantsResponse>> GetOwnVariantsAsync(Guid savedDishId)
    {
        var response = await _httpClient.GetAsync($"saved-dishes/{savedDishId}/variants");
        return await ReadResultAsync<DishVariantsResponse>(response);
    }

    /// <inheritdoc />
    public async Task<PublicDishApiResult<SavedDishDto>> CopyAsync(CopyPublicDishRequest request)
    {
        var response = await _httpClient.PostAsJsonAsync("saved-dishes/copy", request);
        return await ReadMutationResultAsync(response);
    }

    /// <inheritdoc />
    public async Task<PublicDishApiResult<SavedDishDto>> DuplicateAsync(Guid savedDishId, string description)
    {
        var response = await _httpClient.PostAsJsonAsync(
            $"saved-dishes/{savedDishId}/duplicate",
            new DuplicateSavedDishRequest(description));
        return await ReadMutationResultAsync(response);
    }

    /// <inheritdoc />
    public async Task<PublicDishApiResult<SavedDishDto>> ReplaceAsync(Guid savedDishId, Guid familyId, string contentHash)
    {
        var response = await _httpClient.PostAsJsonAsync(
            $"saved-dishes/{savedDishId}/replace",
            new ReplaceSavedDishContentRequest(familyId, contentHash));
        return await ReadMutationResultAsync(response);
    }

    /// <inheritdoc />
    public async Task<PublicDishApiResult<SavedDishDto>> SetPublicAsync(Guid savedDishId, bool isPublic)
    {
        var response = await _httpClient.PatchAsJsonAsync(
            $"saved-dishes/{savedDishId}/publish",
            new SetSavedDishPublicRequest(isPublic));
        return await ReadMutationResultAsync(response);
    }

    private async Task<PublicDishApiResult<SavedDishDto>> ReadMutationResultAsync(HttpResponseMessage response)
    {
        var result = await ReadResultAsync<SavedDishDto>(response);

        // The saved dishes list changed, so replace the cached copy.
        if (result.IsSuccess)
            await _cachedApiClient.RefreshSavedDishesCacheAsync();

        return result;
    }

    private static async Task<PublicDishApiResult<T>> ReadResultAsync<T>(HttpResponseMessage response) where T : class
    {
        switch (response.StatusCode)
        {
            case HttpStatusCode.NotFound:
                return new PublicDishApiResult<T>(PublicDishApiOutcome.NotFound);
            case HttpStatusCode.Conflict:
                return new PublicDishApiResult<T>(PublicDishApiOutcome.AlreadyExists);
            case HttpStatusCode.UnprocessableEntity:
                return new PublicDishApiResult<T>(PublicDishApiOutcome.ValidationError);
        }

        response.EnsureSuccessStatusCode();

        var value = await response.Content.ReadFromJsonAsync<T>();
        if (value is null)
            throw new HttpRequestException("Empty response from the public dishes API.");

        return new PublicDishApiResult<T>(PublicDishApiOutcome.Success, value);
    }
}
