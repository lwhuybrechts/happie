using Azure.Data.Tables;
using FsCheck;
using FsCheck.Fluent;
using FsCheck.Xunit;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure;
using Happie.Api.Infrastructure.Mappers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.IntegrationTests.Infrastructure;
using Happie.Api.Results;
using Happie.Shared.Domain;

namespace Happie.Api.IntegrationTests.Guests;

/// <summary>Property-based tests for the guest password policy.</summary>
public class GuestPasswordPolicyPropertyTests
{
    private const string Letters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ";
    private const string PrintableCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789!@#$%^&*()-_=+ ";

    // Low work factor keeps the seeded hashes cheap. Verification works for any work factor.
    private const int SeedWorkFactor = 4;

    private readonly IHousemateRepository _housemateRepository;
    private readonly IHouseholdRepository _householdRepository;
    private readonly GuestHandler _sut;

    /// <summary>Initializes a new instance of <see cref="GuestPasswordPolicyPropertyTests"/> and truncates all relevant tables.</summary>
    public GuestPasswordPolicyPropertyTests()
    {
        var connectionString = Environment.GetEnvironmentVariable("AZURE_STORAGE_CONNECTION_STRING")
            ?? "UseDevelopmentStorage=true";

        var tableServiceClient = new TableServiceClient(connectionString);

        TableHelper.TruncateTable(tableServiceClient, "Housemates");
        TableHelper.TruncateTable(tableServiceClient, "Households");
        TableHelper.TruncateTable(tableServiceClient, "AttendanceRecords");
        TableHelper.TruncateTable(tableServiceClient, "Comments");

        var storageClient = new TableStorageClient(tableServiceClient);
        _housemateRepository = new HousemateRepository(storageClient, new HousemateMapper());
        _householdRepository = new HouseholdRepository(storageClient, new HouseholdMapper());

        _sut = new GuestHandler(
            _housemateRepository,
            _householdRepository,
            new AttendanceRepository(storageClient, new AttendanceRecordMapper()),
            new CommentRepository(storageClient, new CommentMapper()),
            new PushSubscriptionRepository(storageClient, new PushSubscriptionMapper()),
            new NotificationPreferencesRepository(storageClient, new NotificationPreferencesMapper()));
    }

    // Feature: happie, Property 6 (guest-attendance): Password policy
    /// <summary>
    /// For any password and any set of stored passwords, a password shorter than 12 characters is rejected, and a
    /// password of 12 or more characters is rejected if and only if it equals a household or guest password.
    /// Lengths around the 11/12 boundary are generated most often.
    /// Validates: Requirements 3.2, 3.3, 3.4
    /// </summary>
    [Property(MaxTest = 100)]
    public Property AddGuestAsync_AnyPassword_RejectedOnlyWhenTooShortOrAlreadyInUse()
    {
        var lengthGen = Gen.OneOf(Gen.Elements(11, 12), Gen.Choose(0, 30));
        var passwordGen = lengthGen.SelectMany(length => Gen.Elements(PrintableCharacters.ToCharArray()).ArrayOf(length).Select(x => new string(x)));
        var sourceGen = Gen.Elements(Enum.GetValues<GuestPasswordSource>());

        return Prop.ForAll(
            Arb.From(passwordGen.SelectMany(password => sourceGen.Select(source => (Password: password, Source: source)))),
            async scenario =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();
                var seededGuestIds = await SeedStoredPasswordAsync(householdId, scenario.Password, scenario.Source);
                var isTooShort = scenario.Password.Length < 12;
                var isDuplicate = scenario.Source != GuestPasswordSource.None;

                // Act.
                var result = await _sut.AddGuestAsync(householdId, "Guest", scenario.Password);

                // Assert.
                var expectedOutcome = isTooShort || isDuplicate ? GuestOutcome.ValidationError : GuestOutcome.Success;
                var storedPasswordMatches = result.Outcome != GuestOutcome.Success
                    || await StoredPasswordMatchesAsync(householdId, result, scenario.Password);

                await CleanUpAsync(householdId, result, seededGuestIds);

                return (result.Outcome == expectedOutcome && storedPasswordMatches)
                    .Label($"Password length {scenario.Password.Length}, source {scenario.Source}: expected {expectedOutcome} but got {result.Outcome}");
            });
    }

    // Feature: happie, Property 6 (guest-attendance): Password policy
    /// <summary>
    /// For any all-alphabetic password of 12 or more characters that is not in use, the guest is created. The policy
    /// has no character-class requirements.
    /// Validates: Requirements 3.2, 3.3
    /// </summary>
    [Property(MaxTest = 100)]
    public Property AddGuestAsync_AllAlphabeticPassword_Accepted()
    {
        var passwordGen = Gen.Choose(12, 30).SelectMany(length => Gen.Elements(Letters.ToCharArray()).ArrayOf(length).Select(x => new string(x)));

        return Prop.ForAll(
            Arb.From(passwordGen),
            async password =>
            {
                // Arrange.
                var householdId = Guid.NewGuid();

                // Act.
                var result = await _sut.AddGuestAsync(householdId, "Guest", password);

                // Assert.
                await CleanUpAsync(householdId, result, []);

                return (result.Outcome == GuestOutcome.Success)
                    .Label($"Expected the all-alphabetic password of length {password.Length} to be accepted but got {result.Outcome}");
            });
    }

    private async Task<List<(Guid HouseholdId, Guid GuestId)>> SeedStoredPasswordAsync(Guid householdId, string password, GuestPasswordSource source)
    {
        var seededGuests = new List<(Guid HouseholdId, Guid GuestId)>();
        var hash = BCrypt.Net.BCrypt.HashPassword(password, SeedWorkFactor);

        switch (source)
        {
            case GuestPasswordSource.None:
                break;
            case GuestPasswordSource.Household:
                await _householdRepository.UpsertAsync(new Household(Guid.NewGuid(), "Other household", hash));
                break;
            case GuestPasswordSource.GuestInSameHousehold:
                // The handler scans the guests of every stored household, so the household must exist.
                await _householdRepository.UpsertAsync(new Household(householdId, "Same household", BCrypt.Net.BCrypt.HashPassword("unrelated-" + Guid.NewGuid(), SeedWorkFactor)));
                seededGuests.Add(await SeedGuestAsync(householdId, hash));
                break;
            case GuestPasswordSource.GuestInOtherHousehold:
                var otherHouseholdId = Guid.NewGuid();
                await _householdRepository.UpsertAsync(new Household(otherHouseholdId, "Other household", BCrypt.Net.BCrypt.HashPassword("unrelated-" + Guid.NewGuid(), SeedWorkFactor)));
                seededGuests.Add(await SeedGuestAsync(otherHouseholdId, hash));
                break;
            default:
                throw new InvalidOperationException($"Unhandled {nameof(GuestPasswordSource)}: {source}");
        }

        return seededGuests;
    }

    private async Task<(Guid HouseholdId, Guid GuestId)> SeedGuestAsync(Guid householdId, string passwordHash)
    {
        var guest = new Housemate(Guid.NewGuid(), householdId, "Seeded guest", HousemateColors.Palette[5], false, 0, Kind: PersonKind.Guest, PasswordHash: passwordHash);
        await _housemateRepository.UpsertAsync(guest);

        return (householdId, guest.Id);
    }

    private async Task<bool> StoredPasswordMatchesAsync(Guid householdId, GuestResult result, string password)
    {
        var stored = await _housemateRepository.GetAsync(householdId, result.Guest!.Id);

        return stored?.PasswordHash is not null && BCrypt.Net.BCrypt.Verify(password, stored.PasswordHash);
    }

    // Removes the guests of this iteration, because FsCheck runs all iterations against the same tables.
    private async Task CleanUpAsync(Guid householdId, GuestResult result, List<(Guid HouseholdId, Guid GuestId)> seededGuests)
    {
        if (result.Guest is not null)
            await _housemateRepository.DeleteAsync(householdId, result.Guest.Id);

        foreach (var seededGuest in seededGuests)
            await _housemateRepository.DeleteAsync(seededGuest.HouseholdId, seededGuest.GuestId);
    }
}
