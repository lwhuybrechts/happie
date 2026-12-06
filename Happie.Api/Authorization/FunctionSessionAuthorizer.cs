using Happie.Api.Constants;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;
using Microsoft.AspNetCore.Http;

namespace Happie.Api.Authorization;

/// <summary>
/// Makes the authorization decision for a function request the way the ASP.NET Core
/// authorization middleware does: it combines the declared <c>IAuthorizeData</c> into one
/// policy, authenticates and authorizes with <see cref="IPolicyEvaluator"/>, and then resolves
/// the Happie session identity. Kept free of FunctionContext so it can be tested with a plain
/// HttpContext.
/// </summary>
public sealed class FunctionSessionAuthorizer
{
    private const string HousemateIdHeader = "X-Housemate-Id";

    private readonly IAuthorizationPolicyProvider _policyProvider;
    private readonly IPolicyEvaluator _policyEvaluator;

    /// <summary>Initializes a new instance of <see cref="FunctionSessionAuthorizer"/>.</summary>
    public FunctionSessionAuthorizer(IAuthorizationPolicyProvider policyProvider, IPolicyEvaluator policyEvaluator)
    {
        _policyProvider = policyProvider;
        _policyEvaluator = policyEvaluator;
    }

    /// <summary>
    /// Authenticates and authorizes the request for a function with the given metadata. Functions
    /// that declare no authorization data get the default policy, so guests are denied by default.
    /// </summary>
    public async Task<SessionAuthorizationResult> AuthorizeAsync(HttpContext httpContext, FunctionAuthorizationMetadata metadata)
    {
        // The policy evaluator sets HttpContext.User as soon as authentication succeeds, even when
        // authorization or identity resolution fails afterwards, so restore it for failed requests.
        var originalUser = httpContext.User;
        var result = await EvaluateAsync(httpContext, metadata);

        if (!result.Succeeded)
            httpContext.User = originalUser;

        return result;
    }

    private async Task<SessionAuthorizationResult> EvaluateAsync(HttpContext httpContext, FunctionAuthorizationMetadata metadata)
    {
        // Anonymous functions, such as login, skip authentication and authorization.
        if (metadata.AllowAnonymous)
            return SessionAuthorizationResult.Anonymous();

        var policy = await CreateEffectivePolicyAsync(metadata);
        var authenticateResult = await _policyEvaluator.AuthenticateAsync(policy, httpContext);
        var policyResult = await _policyEvaluator.AuthorizeAsync(policy, authenticateResult, httpContext, resource: null);

        if (policyResult.Challenged)
            return SessionAuthorizationResult.Fail(401, "Missing or invalid Authorization header.", ApiErrorCodes.Unauthorized);

        if (!policyResult.Succeeded)
            return SessionAuthorizationResult.Fail(403, "This endpoint is not available to the current session.", ApiErrorCodes.Forbidden);

        var principal = authenticateResult.Principal;
        if (principal is null)
            return SessionAuthorizationResult.Fail(401, "Missing or invalid Authorization header.", ApiErrorCodes.Unauthorized);

        if (!SessionClaims.TryResolveHousehold(principal, out var householdId))
            return SessionAuthorizationResult.Fail(401, "Invalid or expired token.", ApiErrorCodes.Unauthorized);

        var housemateIdHeader = httpContext.Request.Headers[HousemateIdHeader].FirstOrDefault();
        if (!SessionClaims.TryResolveActingPerson(principal, housemateIdHeader, out var actingPersonId, out var headerMismatch))
        {
            return headerMismatch
                ? SessionAuthorizationResult.Fail(401, "X-Housemate-Id does not match the session person.", ApiErrorCodes.Unauthorized)
                : SessionAuthorizationResult.Fail(401, "Missing or invalid X-Housemate-Id header.", ApiErrorCodes.Unauthorized);
        }

        // Guest sessions carry a pinned personId and a role claim.
        var personIdClaim = principal.FindFirst(SessionClaims.PersonIdClaim);
        Guid? personId = personIdClaim is not null && Guid.TryParse(personIdClaim.Value, out var pinnedPersonId)
            ? pinnedPersonId
            : null;

        // Expose the authenticated principal like UseAuthentication does.
        httpContext.User = principal;

        return new SessionAuthorizationResult
        {
            Succeeded = true,
            HouseholdId = householdId,
            ActingPersonId = actingPersonId,
            PersonId = personId,
            Role = principal.FindFirst(SessionClaims.RoleClaim)?.Value,
        };
    }

    /// <summary>
    /// Combines the declared authorization data. Without any declared data,
    /// <see cref="AuthorizationPolicy.CombineAsync(IAuthorizationPolicyProvider, IEnumerable{IAuthorizeData})"/>
    /// returns the fallback policy (none is configured, so null), and the default policy applies.
    /// The JwtBearer scheme is added when missing, because <see cref="IPolicyEvaluator"/> only
    /// authenticates the schemes of the policy.
    /// </summary>
    private async Task<AuthorizationPolicy> CreateEffectivePolicyAsync(FunctionAuthorizationMetadata metadata)
    {
        var policy = await AuthorizationPolicy.CombineAsync(_policyProvider, metadata.AuthorizeData)
            ?? await _policyProvider.GetDefaultPolicyAsync();

        if (policy.AuthenticationSchemes.Contains(JwtBearerDefaults.AuthenticationScheme))
            return policy;

        return new AuthorizationPolicyBuilder(JwtBearerDefaults.AuthenticationScheme)
            .Combine(policy)
            .Build();
    }
}
