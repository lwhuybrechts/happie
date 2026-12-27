using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;

namespace Happie.E2ETests.Infrastructure;

/// <summary>Calls the local Happie API to log in and to create test data.</summary>
public sealed class HappieApiClient : IDisposable
{
    private readonly HttpClient _httpClient;

    public HappieApiClient(string baseUrl)
    {
        _httpClient = new HttpClient { BaseAddress = new Uri(baseUrl) };
    }

    /// <summary>Logs in with the household password and returns the token and the first housemate.</summary>
    public async Task<(string Token, HousemateDto Housemate)> LoginAsync(string password)
    {
        var response = await _httpClient.PostAsJsonAsync("auth/login", new LoginRequest(password));
        response.EnsureSuccessStatusCode();

        var login = await response.Content.ReadFromJsonAsync<LoginResponse>()
            ?? throw new InvalidOperationException("The login response was empty.");

        return (login.Token, login.Housemates[0]);
    }

    /// <summary>Sets the attendance status of a housemate on a day.</summary>
    public async Task SetAttendanceAsync(string date, string housemateId, AttendanceStatus status)
    {
        var response = await _httpClient.PutAsJsonAsync($"days/{date}/attendance/{housemateId}", new UpdateAttendanceRequest(status));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Signs every following request as the given housemate.</summary>
    public void Authenticate(string token, Guid housemateId)
    {
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        _httpClient.DefaultRequestHeaders.Remove("X-Housemate-Id");
        _httpClient.DefaultRequestHeaders.Add("X-Housemate-Id", housemateId.ToString());
    }

    /// <summary>Creates a saved dish. A dish that already exists is accepted, so seeding can run repeatedly.</summary>
    public async Task CreateSavedDishAsync(string description)
    {
        var response = await _httpClient.PostAsJsonAsync("saved-dishes", new CreateSavedDishRequest(description));

        if (response.StatusCode != HttpStatusCode.Conflict)
            response.EnsureSuccessStatusCode();
    }

    /// <summary>Creates a guest without a password, unless a guest with that name already exists, so seeding can run repeatedly.</summary>
    public async Task CreateGuestAsync(string name)
    {
        var existingGuests = await _httpClient.GetFromJsonAsync<List<GuestDto>>("guests") ?? [];

        if (existingGuests.Any(x => x.Name == name))
            return;

        var response = await _httpClient.PostAsJsonAsync("guests", new AddGuestRequest(name, null));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Sets or clears the chef status of a housemate on a day.</summary>
    public async Task SetChefAsync(string date, Guid housemateId, bool isChef)
    {
        var response = await _httpClient.PutAsJsonAsync($"days/{date}/chef/{housemateId}", new UpdateChefStatusRequest(isChef));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Links saved dishes to a day. The dish description stays empty, because a day holds either saved dishes or a free text.</summary>
    public async Task LinkDishesAsync(string date, IReadOnlyList<Guid> savedDishIds)
    {
        var request = new UpdateDishRequest(null, null, null, 0, savedDishIds);
        var response = await _httpClient.PutAsJsonAsync($"days/{date}/dish", request);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Returns the active saved dishes of the household.</summary>
    public async Task<IReadOnlyList<SavedDishDto>> GetSavedDishesAsync() =>
        await _httpClient.GetFromJsonAsync<List<SavedDishDto>>("saved-dishes") ?? [];

    /// <summary>Creates a saved dish when it does not exist yet and returns it, so seeding can run repeatedly.</summary>
    public async Task<SavedDishDto> EnsureSavedDishAsync(string description)
    {
        await CreateSavedDishAsync(description);

        var dishes = await GetSavedDishesAsync();
        return dishes.First(x => x.Description == description);
    }

    /// <summary>Replaces the recipe summary of a saved dish.</summary>
    public async Task SetRecipeSummaryAsync(Guid savedDishId, UpdateSummaryRequest request)
    {
        var response = await _httpClient.PutAsJsonAsync($"saved-dishes/{savedDishId}/summary", request);
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Replaces the ingredient list of a saved dish.</summary>
    public async Task SetRecipeIngredientsAsync(Guid savedDishId, IReadOnlyList<IngredientDto> ingredients)
    {
        var response = await _httpClient.PutAsJsonAsync($"saved-dishes/{savedDishId}/ingredients", new UpdateIngredientsRequest(ingredients));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Replaces the cooking instructions of a saved dish.</summary>
    public async Task SetRecipeInstructionsAsync(Guid savedDishId, IReadOnlyList<CookingInstructionDto> instructions)
    {
        var response = await _httpClient.PutAsJsonAsync($"saved-dishes/{savedDishId}/instructions", new UpdateInstructionsRequest(instructions));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Sets the checked state of one ingredient of a saved dish.</summary>
    public async Task SetIngredientCheckAsync(Guid savedDishId, Guid ingredientId, bool isChecked)
    {
        var response = await _httpClient.PutAsJsonAsync($"saved-dishes/{savedDishId}/ingredients/{ingredientId}/check", new UpdateIngredientCheckRequest(isChecked));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Returns the guests of the household.</summary>
    public async Task<IReadOnlyList<GuestDto>> GetGuestsAsync() =>
        await _httpClient.GetFromJsonAsync<List<GuestDto>>("guests") ?? [];

    /// <summary>Creates a guest with a password when it does not exist yet, and gives an existing guest without a password that password.</summary>
    public async Task<GuestDto> EnsureGuestWithPasswordAsync(string name, string password)
    {
        var existing = (await GetGuestsAsync()).FirstOrDefault(x => x.Name == name);

        if (existing is null)
        {
            var created = await _httpClient.PostAsJsonAsync("guests", new AddGuestRequest(name, password));
            created.EnsureSuccessStatusCode();
            return (await GetGuestsAsync()).First(x => x.Name == name);
        }

        if (existing.HasPassword)
            return existing;

        var response = await _httpClient.PutAsJsonAsync($"guests/{existing.Id}/password", new UpdateGuestPasswordRequest(password));
        response.EnsureSuccessStatusCode();
        return (await GetGuestsAsync()).First(x => x.Name == name);
    }

    /// <summary>Adds a guest to a day as an attending person.</summary>
    public async Task AddGuestToDayAsync(string date, Guid guestId)
    {
        var response = await _httpClient.PostAsJsonAsync($"days/{date}/guests", new AddDayGuestRequest(guestId));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Sets or clears the chef status of a guest that attends a day.</summary>
    public async Task SetGuestChefAsync(string date, Guid guestId, bool isChef)
    {
        var response = await _httpClient.PutAsJsonAsync($"days/{date}/guests/{guestId}/chef", new UpdateGuestChefRequest(isChef));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Logs in with the password of a guest and returns the guest session.</summary>
    public async Task<LoginResponse> LoginAsGuestAsync(string password)
    {
        var response = await _httpClient.PostAsJsonAsync("auth/login", new LoginRequest(password));
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<LoginResponse>()
            ?? throw new InvalidOperationException("The login response was empty.");
    }

    /// <summary>Publishes or unpublishes a saved dish.</summary>
    public async Task SetPublicAsync(Guid savedDishId, bool isPublic)
    {
        var response = await _httpClient.PatchAsJsonAsync($"saved-dishes/{savedDishId}/publish", new SetSavedDishPublicRequest(isPublic));
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Duplicates a saved dish under a new description and returns the duplicate.</summary>
    public async Task<SavedDishDto> DuplicateSavedDishAsync(Guid savedDishId, string description)
    {
        var response = await _httpClient.PostAsJsonAsync($"saved-dishes/{savedDishId}/duplicate", new DuplicateSavedDishRequest(description));
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<SavedDishDto>()
            ?? throw new InvalidOperationException("The duplicate response was empty.");
    }

    /// <summary>Deletes a saved dish. The API keeps it as a deleted row.</summary>
    public async Task DeleteSavedDishAsync(Guid savedDishId)
    {
        var response = await _httpClient.DeleteAsync($"saved-dishes/{savedDishId}");
        response.EnsureSuccessStatusCode();
    }

    /// <summary>Returns the public dish families that the household does not have yet, in the order of the API.</summary>
    public async Task<IReadOnlyList<PublicDishEntryDto>> GetPublicDishesAsync()
    {
        var page = await _httpClient.GetFromJsonAsync<PublicDishPageResponse>("saved-dishes/public?pageSize=50")
            ?? throw new InvalidOperationException("The public dishes response was empty.");

        return page.Items;
    }

    /// <summary>Returns the versions of a public dish family, grouped by identical content.</summary>
    public async Task<DishVariantsResponse> GetPublicVariantsAsync(Guid familyId) =>
        await _httpClient.GetFromJsonAsync<DishVariantsResponse>($"saved-dishes/public/{familyId}/variants")
            ?? throw new InvalidOperationException("The public dish variants response was empty.");

    /// <summary>Copies a version of a public dish family into the household and returns the new saved dish.</summary>
    public async Task<SavedDishDto> CopyPublicDishAsync(Guid familyId, string contentHash)
    {
        var response = await _httpClient.PostAsJsonAsync("saved-dishes/copy", new CopyPublicDishRequest(familyId, contentHash, null));
        response.EnsureSuccessStatusCode();

        return await response.Content.ReadFromJsonAsync<SavedDishDto>()
            ?? throw new InvalidOperationException("The copy response was empty.");
    }

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
