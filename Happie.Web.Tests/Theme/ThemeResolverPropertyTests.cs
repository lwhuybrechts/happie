using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Web.Theme;

namespace Happie.Web.Tests.Theme;

/// <summary>Property-based tests for <see cref="ThemeResolver"/>.</summary>
public class ThemeResolverPropertyTests
{
    // Feature: dark-mode, Property 1: Effective theme resolution
    /// <summary>
    /// For any ThemePreference and any device color scheme, Resolve returns the device scheme when the
    /// preference is System, and the matching theme otherwise, regardless of the device scheme.
    /// Validates: Requirements 3.1, 3.3
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Resolve_AnyPreferenceAndDeviceScheme_ReturnsExpectedTheme()
    {
        return Prop.ForAll(
            ThemePreferenceArb(),
            EffectiveThemeArb(),
            (preference, deviceScheme) =>
            {
                // Arrange.
                var expected = GetExpectedTheme(preference, deviceScheme);

                // Act.
                var result = ThemeResolver.Resolve(preference, deviceScheme);

                // Assert.
                return (result == expected)
                    .Label($"Expected {expected} for preference {preference} and device scheme {deviceScheme} but got {result}");
            });
    }

    // Feature: dark-mode, Property 2: Preference storage round trip
    /// <summary>
    /// For any ThemePreference, parsing the storage value of the preference returns the same preference.
    /// Validates: Requirements 2.1, 2.2
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Parse_StorageValueOfAnyPreference_ReturnsSamePreference()
    {
        return Prop.ForAll(
            ThemePreferenceArb(),
            preference =>
            {
                // Arrange.
                var storageValue = ThemeResolver.ToStorageValue(preference);

                // Act.
                var result = ThemeResolver.Parse(storageValue);

                // Assert.
                return (result == preference)
                    .Label($"Expected {preference} after round trip via \"{storageValue}\" but got {result}");
            });
    }

    // Feature: dark-mode, Property 3: Invalid stored values fall back to System
    /// <summary>
    /// For any string that is not "system", "light", or "dark" (including null and empty), Parse returns System.
    /// Validates: Requirements 2.3, 8.1
    /// </summary>
    [Property(MaxTest = 100)]
    public Property Parse_AnyInvalidStoredValue_ReturnsSystem()
    {
        return Prop.ForAll(
            InvalidStoredValueArb(),
            storedValue =>
            {
                // Arrange.
                var expected = ThemePreference.System;

                // Act.
                var result = ThemeResolver.Parse(storedValue);

                // Assert.
                return (result == expected)
                    .Label($"Expected {expected} for stored value {storedValue ?? "<null>"} but got {result}");
            });
    }

    private static Arbitrary<string?> InvalidStoredValueArb()
    {
        var arbitraryText = ArbMap.Default.GeneratorFor<string>().Select(x => (string?)x);
        var specialValues = Gen.Elements<string?>(null, string.Empty, " ", "System", "LIGHT", "Dark ", " light");

        return Gen.OneOf(arbitraryText, specialValues)
            .Where(x => x != "system" && x != "light" && x != "dark")
            .ToArbitrary();
    }

    private static Arbitrary<ThemePreference> ThemePreferenceArb() =>
        Gen.Elements(Enum.GetValues<ThemePreference>()).ToArbitrary();

    private static Arbitrary<EffectiveTheme> EffectiveThemeArb() =>
        Gen.Elements(Enum.GetValues<EffectiveTheme>()).ToArbitrary();

    private static EffectiveTheme GetExpectedTheme(ThemePreference preference, EffectiveTheme deviceScheme) =>
        preference switch
        {
            ThemePreference.Light => EffectiveTheme.Light,
            ThemePreference.Dark => EffectiveTheme.Dark,
            _ => deviceScheme
        };
}
