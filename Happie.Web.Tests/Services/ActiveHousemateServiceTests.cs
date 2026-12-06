using Bunit;
using Happie.Web.Services;

namespace Happie.Web.Tests.Services;

public class ActiveHousemateServiceTests : BunitContext
{
    private readonly ActiveHousemateService _sut;

    public ActiveHousemateServiceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _sut = new ActiveHousemateService(JSInterop.JSRuntime);
    }

    [Fact]
    public async Task SetActiveHousemateAsync_Guest_StoresGuestRoleAndSetsIsGuest()
    {
        // Arrange.
        var guestId = Guid.NewGuid();

        // Act.
        await _sut.SetActiveHousemateAsync(guestId, "Alice", "#FF0000", isGuest: true);

        // Assert.
        var roleInvocation = JSInterop.Invocations
            .Single(x => x.Identifier == "localStorage.setItem" && x.Arguments[0]?.ToString() == ActiveHousemateService.RoleStorageKey);
        Assert.Equal(ActiveHousemateService.GuestRole, roleInvocation.Arguments[1]?.ToString());
        Assert.True(_sut.IsGuest);
    }

    [Fact]
    public async Task SetActiveHousemateAsync_Housemate_RemovesStoredRoleAndClearsIsGuest()
    {
        // Arrange.
        await _sut.SetActiveHousemateAsync(Guid.NewGuid(), "Alice", "#FF0000", isGuest: true);

        // Act.
        await _sut.SetActiveHousemateAsync(Guid.NewGuid(), "Bob", "#00FF00");

        // Assert.
        Assert.Contains(JSInterop.Invocations, x => x.Identifier == "localStorage.removeItem" && x.Arguments[0]?.ToString() == ActiveHousemateService.RoleStorageKey);
        Assert.False(_sut.IsGuest);
    }

    [Fact]
    public async Task InitializeAsync_StoredGuestRole_SetsIsGuest()
    {
        // Arrange.
        SetupStoredRole(ActiveHousemateService.GuestRole);

        // Act.
        await _sut.InitializeAsync();

        // Assert.
        Assert.True(_sut.IsGuest);
    }

    [Fact]
    public async Task InitializeAsync_NoStoredRole_IsNotGuest()
    {
        // Arrange.
        SetupStoredRole(null);

        // Act.
        await _sut.InitializeAsync();

        // Assert.
        Assert.False(_sut.IsGuest);
    }

    private void SetupStoredRole(string? role)
    {
        JSInterop.Setup<string?>("localStorage.getItem", ActiveHousemateService.RoleStorageKey).SetResult(role);
    }
}
