using Microsoft.JSInterop;

namespace Happie.Web.Services;

/// <summary>Provides access to the active housemate's identity (ID, name, color) by reading from localStorage.</summary>
public class ActiveHousemateService
{
    /// <summary>The localStorage key holding the session role. Absent for sessions created before guests existed, which are housemate sessions.</summary>
    public const string RoleStorageKey = "sessionRole";

    /// <summary>The role value stored for guest sessions.</summary>
    public const string GuestRole = "guest";

    private const string IdStorageKey = "activeHousemateId";
    private const string NameStorageKey = "activeHousemateName";
    private const string ColorStorageKey = "activeHousemateColor";

    private readonly IJSRuntime _jsRuntime;

    /// <summary>Whether the current session is a guest session. In a guest session the active ID is the pinned person ID from the token.</summary>
    public bool IsGuest { get; private set; }

    public Guid? Id { get; private set; }
    public string? Name { get; private set; }
    public string? Color { get; private set; }

    /// <summary>Raised when the active housemate changes so UI components can re-render.</summary>
    public event Action? OnChanged;

    public ActiveHousemateService(IJSRuntime jsRuntime)
    {
        _jsRuntime = jsRuntime;
    }

    /// <summary>Reads the active housemate data from localStorage.</summary>
    public async Task InitializeAsync()
    {
        var idString = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", IdStorageKey);

        if (!string.IsNullOrWhiteSpace(idString) && Guid.TryParse(idString, out var parsedId))
            Id = parsedId;

        Name = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", NameStorageKey);
        Color = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", ColorStorageKey);

        var role = await _jsRuntime.InvokeAsync<string?>("localStorage.getItem", RoleStorageKey);
        IsGuest = role == GuestRole;
    }

    /// <summary>Persists the active person's ID, name, color, and session role to localStorage.</summary>
    public async Task SetActiveHousemateAsync(Guid id, string name, string color, bool isGuest = false)
    {
        if (isGuest)
            await _jsRuntime.InvokeVoidAsync("localStorage.setItem", RoleStorageKey, GuestRole);
        else
            await _jsRuntime.InvokeVoidAsync("localStorage.removeItem", RoleStorageKey);

        await _jsRuntime.InvokeVoidAsync("localStorage.setItem", IdStorageKey, id.ToString());
        await _jsRuntime.InvokeVoidAsync("localStorage.setItem", NameStorageKey, name);
        await _jsRuntime.InvokeVoidAsync("localStorage.setItem", ColorStorageKey, color);

        IsGuest = isGuest;
        Id = id;
        Name = name;
        Color = color;

        OnChanged?.Invoke();
    }
}
