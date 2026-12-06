using System.Security.Claims;
using System.Text;
using Happie.Api.Authorization;
using Happie.Api.Results;
using Happie.Api.Options;
using Happie.Api.Infrastructure.Repositories;
using Happie.Api.Domain;
using Happie.Shared.Domain;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Happie.Api.Handlers;

/// <summary>Handles household login by verifying the password and issuing a signed JWT.</summary>
public class LoginHandler : ILoginHandler
{
    private readonly IHouseholdRepository _householdRepository;
    private readonly IHousemateRepository _housemateRepository;
    private readonly JwtOptions _jwtOptions;

    /// <summary>Initializes a new instance of <see cref="LoginHandler"/>.</summary>
    public LoginHandler(
        IHouseholdRepository householdRepository,
        IHousemateRepository housemateRepository,
        IOptions<JwtOptions> jwtOptions)
    {
        _householdRepository = householdRepository;
        _housemateRepository = housemateRepository;
        _jwtOptions = jwtOptions.Value;
    }

    /// <inheritdoc/>
    public async Task<LoginResult?> HandleAsync(string password, CancellationToken ct = default)
    {
        // Fetch all households and find the one whose password hash matches.
        var households = await _householdRepository.GetAllAsync(ct);

        var household = households.FirstOrDefault(x => BCrypt.Net.BCrypt.Verify(password, x.PasswordHash));
        if (household is null)
            return await HandleGuestLoginAsync(households, password, ct);

        // Fetch all active (non-deleted) housemates for the matched household. Guests never appear in this list.
        var allHousemates = await _housemateRepository.GetAllAsync(household.Id, ct);
        var activeHousemates = allHousemates
            .Where(x => !x.IsDeleted && x.Kind == PersonKind.Housemate)
            .ToList();

        var token = IssueToken(household.Id);

        return new LoginResult(token, activeHousemates);
    }

    /// <summary>
    /// Finds the active guest whose password matches and issues a guest session pinned to that guest.
    /// Returns null when no guest matches.
    /// </summary>
    private async Task<LoginResult?> HandleGuestLoginAsync(IReadOnlyList<Household> households, string password, CancellationToken cancellationToken)
    {
        foreach (var household in households)
        {
            var persons = await _housemateRepository.GetAllAsync(household.Id, cancellationToken);
            var guest = persons.FirstOrDefault(x =>
                x.Kind == PersonKind.Guest
                && !x.IsDeleted
                && x.PasswordHash is not null
                && BCrypt.Net.BCrypt.Verify(password, x.PasswordHash));

            if (guest is null)
                continue;

            var token = IssueToken(household.Id, guest.Id, SessionClaims.GuestRoleValue);

            return new LoginResult(token, [], SessionClaims.GuestRoleValue, guest);
        }

        return null;
    }

    /// <summary>
    /// Issues a signed JWT scoped to the given household ID. Guest sessions additionally pin a
    /// personId and carry a role claim.
    /// </summary>
    private string IssueToken(Guid householdId, Guid? personId = null, string? role = null)
    {
        var keyBytes = Encoding.UTF8.GetBytes(_jwtOptions.SigningKey);
        var securityKey = new SymmetricSecurityKey(keyBytes);
        var credentials = new SigningCredentials(securityKey, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim> { new(SessionClaims.HouseholdIdClaim, householdId.ToString()) };
        if (personId.HasValue)
            claims.Add(new Claim(SessionClaims.PersonIdClaim, personId.Value.ToString()));
        if (role is not null)
            claims.Add(new Claim(SessionClaims.RoleClaim, role));

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Issuer = _jwtOptions.Issuer,
            Audience = _jwtOptions.Audience,
            Expires = DateTime.UtcNow.AddDays(30),
            SigningCredentials = credentials,
        };

        return new JsonWebTokenHandler().CreateToken(tokenDescriptor);
    }
}
