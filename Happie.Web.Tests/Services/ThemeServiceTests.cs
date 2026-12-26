using Bunit;
using Happie.Web.Services;
using Happie.Web.Services.Caching;
using Happie.Web.Theme;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.JSInterop;
using Moq;

namespace Happie.Web.Tests.Services;

public class ThemeServiceTests : BunitContext
{
    private readonly ThemeService _sut;

    public ThemeServiceTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        _sut = new ThemeService(JSInterop.JSRuntime, NullLogger<ThemeService>.Instance);
    }

    [Fact]
    public void CurrentPreference_NewInstance_IsSystem()
    {
        // Arrange.
        // Act.
        var result = _sut.CurrentPreference;

        // Assert.
        Assert.Equal(ThemePreference.System, result);
    }

    [Fact]
    public async Task InitializeAsync_NothingStored_UsesSystem()
    {
        // Arrange.
        SetupStoredTheme(null);

        // Act.
        await _sut.InitializeAsync();

        // Assert.
        Assert.Equal(ThemePreference.System, _sut.CurrentPreference);
    }

    [Theory]
    [InlineData("light", ThemePreference.Light)]
    [InlineData("dark", ThemePreference.Dark)]
    [InlineData("system", ThemePreference.System)]
    [InlineData("garbage", ThemePreference.System)]
    public async Task InitializeAsync_StoredValue_SetsPreference(string storedValue, ThemePreference expected)
    {
        // Arrange.
        SetupStoredTheme(storedValue);

        // Act.
        await _sut.InitializeAsync();

        // Assert.
        Assert.Equal(expected, _sut.CurrentPreference);
    }

    [Fact]
    public async Task InitializeAsync_ReadFails_FallsBackToSystem()
    {
        // Arrange.
        JSInterop.Setup<string?>("localStorage.getItem", "theme").SetException(new JSException("Storage blocked."));

        // Act.
        await _sut.InitializeAsync();

        // Assert.
        Assert.Equal(ThemePreference.System, _sut.CurrentPreference);
    }

    [Fact]
    public async Task SetPreferenceAsync_Dark_WritesThemeKeyToLocalStorage()
    {
        // Arrange.
        // Act.
        await _sut.SetPreferenceAsync(ThemePreference.Dark);

        // Assert.
        var invocation = JSInterop.Invocations.Single(x => x.Identifier == "localStorage.setItem");
        Assert.Equal(new object?[] { "theme", "dark" }, invocation.Arguments.ToArray());
    }

    [Fact]
    public async Task SetPreferenceAsync_Light_CallsApplyWithStorageValue()
    {
        // Arrange.
        // Act.
        await _sut.SetPreferenceAsync(ThemePreference.Light);

        // Assert.
        var invocation = JSInterop.Invocations.Single(x => x.Identifier == "happie.theme.apply");
        Assert.Equal(new object?[] { "light" }, invocation.Arguments.ToArray());
    }

    [Fact]
    public async Task SetPreferenceAsync_Dark_UpdatesCurrentPreferenceAndRaisesEvent()
    {
        // Arrange.
        var raisedCount = 0;
        _sut.PreferenceChanged += () => raisedCount++;

        // Act.
        await _sut.SetPreferenceAsync(ThemePreference.Dark);

        // Assert.
        Assert.Equal((ThemePreference.Dark, 1), (_sut.CurrentPreference, raisedCount));
    }

    [Fact]
    public async Task SetPreferenceAsync_WriteFails_StillAppliesThemeAndKeepsPreference()
    {
        // Arrange.
        JSInterop.SetupVoid("localStorage.setItem", _ => true).SetException(new JSException("Quota exceeded."));

        // Act.
        await _sut.SetPreferenceAsync(ThemePreference.Dark);

        // Assert.
        var applied = JSInterop.Invocations.Any(x => x.Identifier == "happie.theme.apply");
        Assert.Equal((true, ThemePreference.Dark), (applied, _sut.CurrentPreference));
    }

    [Fact]
    public async Task ClearSessionTokensAsync_AnySession_DoesNotRemoveThemeKey()
    {
        // Arrange.
        var sessionService = CreateSessionService();

        // Act.
        await sessionService.ClearSessionTokensAsync();

        // Assert.
        var removedKeys = JSInterop.Invocations
            .Where(x => x.Identifier == "localStorage.removeItem")
            .Select(x => x.Arguments[0]?.ToString())
            .ToList();
        Assert.DoesNotContain("theme", removedKeys);
    }

    [Fact]
    public async Task LogoutAsync_AnySession_DoesNotRemoveThemeKey()
    {
        // Arrange.
        var sessionService = CreateSessionService();

        // Act.
        await sessionService.LogoutAsync();

        // Assert.
        var removedKeys = JSInterop.Invocations
            .Where(x => x.Identifier == "localStorage.removeItem")
            .Select(x => x.Arguments[0]?.ToString())
            .ToList();
        Assert.DoesNotContain("theme", removedKeys);
    }

    private void SetupStoredTheme(string? storedValue)
    {
        JSInterop.Setup<string?>("localStorage.getItem", "theme").SetResult(storedValue);
    }

    private SessionService CreateSessionService() =>
        new(
            JSInterop.JSRuntime,
            Services.GetRequiredService<NavigationManager>(),
            new Mock<ICacheStore>().Object);
}
