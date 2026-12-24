using Microsoft.Playwright;

namespace Happie.E2ETests.Infrastructure;

/// <summary>Real touch gestures through the Chrome DevTools Protocol, because Playwright only offers taps.</summary>
public static class TouchGestures
{
    private const int MoveSteps = 12;

    /// <summary>Drags one finger from the start point to the end point.</summary>
    public static async Task SwipeAsync(IPage page, float startX, float startY, float endX, float endY)
    {
        var session = await page.Context.NewCDPSessionAsync(page);

        await SendTouchAsync(session, "touchStart", startX, startY);

        foreach (var step in Enumerable.Range(1, MoveSteps))
        {
            var progress = (float)step / MoveSteps;
            await SendTouchAsync(session, "touchMove", startX + (endX - startX) * progress, startY + (endY - startY) * progress);
            await Task.Delay(16);
        }

        await session.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = "touchEnd",
            ["touchPoints"] = Array.Empty<object>(),
        });

        await session.DetachAsync();
    }

    private static async Task SendTouchAsync(ICDPSession session, string type, float x, float y)
    {
        await session.SendAsync("Input.dispatchTouchEvent", new Dictionary<string, object>
        {
            ["type"] = type,
            ["touchPoints"] = new[] { new Dictionary<string, object> { ["x"] = x, ["y"] = y } },
        });
    }
}
