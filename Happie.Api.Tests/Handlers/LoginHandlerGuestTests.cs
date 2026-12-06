using System.Text;
using Happie.Api.Domain;
using Happie.Api.Handlers;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Options;
using Happie.Shared.Domain;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Moq;
using MsOptions = Microsoft.Extensions.Options;

namespace Happie.Api.Tests.Handlers;

/// <summary>Unit tests for the guest login path of <see cref="LoginHandler"/>.</summary>
public class LoginHandlerGuestTests
{
    private const string TestSigningKey = "test-signing-key-that-is-long-enough-for-hmac-sha256";
    private const string GuestPassword = "guest-password-123";

    private readonly Mock<IHouseholdRepository> _householdRepositoryMock = new();
    private readonly Mock<IHousemateRepository> _housemateRepositoryMock = new();
    private readonly LoginHandler _sut;
    private readonly Guid _householdId = Guid.NewGuid();

    /// <summary>Initializes a new instance of <see cref="LoginHandlerGuestTests"/> with mocked dependencies.</summary>
    public LoginHandlerGuestTests()
    {
        _sut = new LoginHandler(
            _householdRepositoryMock.Object,
            _housemateRepositoryMock.Object,
            MsOptions.Options.Create(new JwtOptions { SigningKey = TestSigningKey }));
        _householdRepositoryMock
            .Setup(x => x.GetAllAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Household> { new(_householdId, "Home", BCrypt.Net.BCrypt.HashPassword("household-password")) });
    }

    /// <summary>A guest password issues a guest session with an empty housemate list and the guest profile.</summary>
    [Fact]
    public async Task HandleAsync_GuestPassword_ReturnsGuestSession()
    {
        // Arrange.
        var guest = Guest("Bob", GuestPassword);
        SetupPersons(guest);

        // Act.
        var result = await _sut.HandleAsync(GuestPassword);

        // Assert.
        Assert.NotNull(result);
        Assert.Equal("guest", result.Role);
        Assert.Empty(result.Housemates);
        Assert.Equal(guest.Id, result.Guest!.Id);
    }

    /// <summary>The guest token pins the household, person, and guest role.</summary>
    [Fact]
    public async Task HandleAsync_GuestPassword_TokenCarriesPinnedClaims()
    {
        // Arrange.
        var guest = Guest("Bob", GuestPassword);
        SetupPersons(guest);

        // Act.
        var result = await _sut.HandleAsync(GuestPassword);

        // Assert.
        var validationResult = await new JsonWebTokenHandler().ValidateTokenAsync(result!.Token, new TokenValidationParameters
        {
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey)),
            ValidateIssuer = false,
            ValidateAudience = false,
        });
        Assert.True(validationResult.IsValid);
        Assert.Equal(_householdId.ToString(), validationResult.ClaimsIdentity.FindFirst("householdId")?.Value);
        Assert.Equal(guest.Id.ToString(), validationResult.ClaimsIdentity.FindFirst("personId")?.Value);
        Assert.Equal("guest", validationResult.ClaimsIdentity.FindFirst("role")?.Value);
    }

    /// <summary>A household login carries neither a personId nor a role claim and lists only housemates.</summary>
    [Fact]
    public async Task HandleAsync_HouseholdPassword_ReturnsHousemateSessionWithoutGuests()
    {
        // Arrange.
        var housemate = new Housemate(Guid.NewGuid(), _householdId, "Alice", "#FF0000", false);
        SetupPersons(housemate, Guest("Bob", GuestPassword));

        // Act.
        var result = await _sut.HandleAsync("household-password");

        // Assert.
        Assert.Equal("housemate", result!.Role);
        Assert.Null(result.Guest);
        Assert.Equal([housemate.Id], result.Housemates.Select(x => x.Id));
        var validationResult = await new JsonWebTokenHandler().ValidateTokenAsync(result.Token, new TokenValidationParameters
        {
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(TestSigningKey)),
            ValidateIssuer = false,
            ValidateAudience = false,
        });
        Assert.Null(validationResult.ClaimsIdentity.FindFirst("personId"));
        Assert.Null(validationResult.ClaimsIdentity.FindFirst("role"));
    }

    /// <summary>A deleted guest's password no longer logs in.</summary>
    [Fact]
    public async Task HandleAsync_DeletedGuestPassword_ReturnsNull()
    {
        // Arrange.
        SetupPersons(Guest("Bob", GuestPassword, isDeleted: true));

        // Act.
        var result = await _sut.HandleAsync(GuestPassword);

        // Assert.
        Assert.Null(result);
    }

    /// <summary>A password that matches nothing returns null.</summary>
    [Fact]
    public async Task HandleAsync_UnknownPassword_ReturnsNull()
    {
        // Arrange.
        SetupPersons(Guest("Bob", GuestPassword));

        // Act.
        var result = await _sut.HandleAsync("something-else-entirely");

        // Assert.
        Assert.Null(result);
    }

    private Housemate Guest(string name, string password, bool isDeleted = false) =>
        new(Guid.NewGuid(), _householdId, name, "#F06292", isDeleted, Kind: PersonKind.Guest, PasswordHash: BCrypt.Net.BCrypt.HashPassword(password));

    private void SetupPersons(params Housemate[] persons) =>
        _housemateRepositoryMock
            .Setup(x => x.GetAllAsync(_householdId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(persons.ToList());
}
