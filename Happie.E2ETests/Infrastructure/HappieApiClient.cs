using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Happie.Shared.Contracts;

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

    public void Dispose()
    {
        _httpClient.Dispose();
    }
}
