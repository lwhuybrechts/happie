using Happie.Api.Authorization;
using Happie.Api.Constants;
using Happie.Shared.Contracts;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Azure.Functions.Worker.Extensions.Http.AspNetCore;
using Microsoft.Azure.Functions.Worker.Middleware;
using Microsoft.Extensions.DependencyInjection;

namespace Happie.Api.Middleware;

/// <summary>
/// Worker middleware that applies ASP.NET Core authorization to every HTTP function invocation,
/// like <c>UseAuthorization</c> does for endpoints. The AspNetCore integration runs no
/// authorization middleware and exposes no method attributes, so the middleware resolves the
/// function's <c>Authorize</c> and <c>AllowAnonymous</c> attributes from its entry point and
/// delegates the decision to <see cref="FunctionSessionAuthorizer"/>. After a successful
/// decision it maps the session identity into FunctionContext.Items so handlers stay unchanged.
/// </summary>
public sealed class FunctionsAuthorizationMiddleware : IFunctionsWorkerMiddleware
{
    private readonly FunctionAuthorizationMetadataResolver _metadataResolver;

    /// <summary>Initializes a new instance of <see cref="FunctionsAuthorizationMiddleware"/>.</summary>
    public FunctionsAuthorizationMiddleware(FunctionAuthorizationMetadataResolver metadataResolver)
    {
        _metadataResolver = metadataResolver;
    }

    /// <inheritdoc/>
    public async Task Invoke(FunctionContext context, FunctionExecutionDelegate next)
    {
        // Pass through when there is no HTTP context (non-HTTP triggers).
        var httpContext = context.GetHttpContext();
        if (httpContext is null)
        {
            await next(context);
            return;
        }

        var metadata = _metadataResolver.Resolve(context.FunctionDefinition.Id, context.FunctionDefinition.EntryPoint);

        // The authorizer is scoped (it depends on scoped authentication services), while the
        // middleware is a singleton, so resolve it from the invocation's service scope.
        var sessionAuthorizer = context.InstanceServices.GetRequiredService<FunctionSessionAuthorizer>();
        var result = await sessionAuthorizer.AuthorizeAsync(httpContext, metadata);

        if (!result.Succeeded)
        {
            // Short-circuit the pipeline by setting the invocation result to the error envelope.
            context.GetInvocationResult().Value = new ObjectResult(new ApiErrorResponse(result.Message, result.Code))
            {
                StatusCode = result.StatusCode,
            };

            return;
        }

        if (result.IsAnonymous)
        {
            await next(context);
            return;
        }

        // Claims shim: handlers keep reading FunctionContext.Items, unchanged.
        context.Items[FunctionContextKeys.HouseholdId] = result.HouseholdId;
        context.Items[FunctionContextKeys.HousemateId] = result.ActingPersonId;

        if (result.PersonId.HasValue)
            context.Items[FunctionContextKeys.PersonId] = result.PersonId.Value;

        if (result.Role is not null)
            context.Items[FunctionContextKeys.Role] = result.Role;

        await next(context);
    }
}
