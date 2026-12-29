using System.Text.RegularExpressions;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>Replaces or delays API responses, so states that depend on a failing or slow API can be shown.</summary>
public static class ScreenshotRoutes
{
    private static readonly Dictionary<string, string> CorsHeaders = new()
    {
        ["access-control-allow-origin"] = "*",
        ["access-control-allow-methods"] = "GET, POST, PUT, PATCH, DELETE, OPTIONS",
        ["access-control-allow-headers"] = "authorization, content-type, x-housemate-id, if-unmodified-since",
    };

    /// <summary>
    /// Answers the requests of the HTTP method to the API path with the status and JSON body. The app runs on another origin than the API,
    /// so preflight requests are answered too. Requests with another method reach the real API.
    /// </summary>
    public static Task RespondAsync(IPage page, string method, string apiPathPattern, int status, string body = "{}")
    {
        return page.RouteAsync(CreateUrlPattern(apiPathPattern), async route =>
        {
            if (route.Request.Method == "OPTIONS")
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 204, Headers = CorsHeaders });
                return;
            }

            if (route.Request.Method != method)
            {
                await route.ContinueAsync();
                return;
            }

            await route.FulfillAsync(new RouteFulfillOptions
            {
                Status = status,
                ContentType = "application/json",
                Headers = CorsHeaders,
                Body = body,
            });
        });
    }

    /// <summary>
    /// Answers the requests of the HTTP method to the API path with the status and a JSON body that is built from the request.
    /// Preflight requests are answered too. Requests with another method reach the real API.
    /// </summary>
    public static Task RespondAsync(IPage page, string method, string apiPathPattern, int status, Func<IRequest, string> createBody)
    {
        return page.RouteAsync(CreateUrlPattern(apiPathPattern), async route =>
        {
            if (route.Request.Method == "OPTIONS")
            {
                await route.FulfillAsync(new RouteFulfillOptions { Status = 204, Headers = CorsHeaders });
                return;
            }

            if (route.Request.Method != method)
            {
                await route.ContinueAsync();
                return;
            }

            await route.FulfillAsync(new RouteFulfillOptions
            {
                Status = status,
                ContentType = "application/json",
                Headers = CorsHeaders,
                Body = createBody(route.Request),
            });
        });
    }

    /// <summary>Makes the requests of the HTTP method to the API path fail like a lost connection. Requests with another method reach the real API.</summary>
    public static Task AbortAsync(IPage page, string method, string apiPathPattern)
    {
        return page.RouteAsync(CreateUrlPattern(apiPathPattern), async route =>
        {
            if (route.Request.Method == method)
                await route.AbortAsync();
            else
                await route.ContinueAsync();
        });
    }

    /// <summary>Holds the requests of the HTTP method to the API path until the returned source is completed, then lets them through.</summary>
    public static async Task<TaskCompletionSource> HoldAsync(IPage page, string method, string apiPathPattern)
    {
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        await page.RouteAsync(CreateUrlPattern(apiPathPattern), async route =>
        {
            if (route.Request.Method == method)
                await release.Task;

            await route.ContinueAsync();
        });

        return release;
    }

    // Matches the path after /api/ up to the end of the URL, so the query string is part of the pattern.
    private static Regex CreateUrlPattern(string apiPathPattern) => new($"/api/{apiPathPattern}$");
}
