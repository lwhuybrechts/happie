namespace Happie.Api.IntegrationTests.Guests;

/// <summary>Where an already stored password that equals the candidate guest password comes from.</summary>
internal enum GuestPasswordSource
{
    /// <summary>No stored password equals the candidate.</summary>
    None,

    /// <summary>The household password of another household.</summary>
    Household,

    /// <summary>The password of a guest in the same household.</summary>
    GuestInSameHousehold,

    /// <summary>The password of a guest in another household.</summary>
    GuestInOtherHousehold,
}
