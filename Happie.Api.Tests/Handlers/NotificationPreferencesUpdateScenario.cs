using Happie.Api.Domain;
using Happie.Shared.Contracts;

namespace Happie.Api.Tests.Handlers;

/// <summary>A stored preferences state and a valid update for the property tests of <see cref="Happie.Api.Handlers.NotificationPreferencesHandler"/>.</summary>
/// <param name="Stored">The preferences that are stored before the update.</param>
/// <param name="Update">The valid update: unique types, a scope only on automatic types.</param>
public record NotificationPreferencesUpdateScenario(
    NotificationPreferences Stored,
    IReadOnlyList<NotificationTypePreferenceDto> Update);
