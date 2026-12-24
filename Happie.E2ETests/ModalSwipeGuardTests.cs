using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

/// <summary>Swipe navigation is touch-only, so these tests run on the phone device only.</summary>
public class ModalSwipeGuardTests : E2ETestBase
{
    private const float SwipeY = 400;

    public ModalSwipeGuardTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    public static TheoryData<ModalScenario> DayPlanScenarios => new()
    {
        ModalScenario.Nudge,
        ModalScenario.AddGuest,
        ModalScenario.SavedDish,
    };

    [Fact]
    public async Task Swipe_NoModalOpen_NavigatesToAnotherDay()
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Phone);
        await ModalScenarios.GotoDayPlanAsync(page);

        // Act.
        await TouchGestures.SwipeAsync(page, 300, SwipeY, 60, SwipeY);

        // Assert.
        await page.WaitForFunctionAsync($"location.pathname !== '{ModalScenarios.DayPlanPath}'");
    }

    [Theory]
    [MemberData(nameof(DayPlanScenarios))]
    public async Task Swipe_StartedOnBackdrop_DoesNotNavigate(ModalScenario scenario)
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Phone);
        await ModalScenarios.OpenAsync(page, scenario);
        await WatchCarouselAsync(page);

        // Act.
        await TouchGestures.SwipeAsync(page, 300, 30, 60, 30);

        // Assert.
        await AssertStaysOnDayPlanAsync(page);
    }

    [Theory]
    [MemberData(nameof(DayPlanScenarios))]
    public async Task Swipe_StartedInsideDialog_DoesNotNavigate(ModalScenario scenario)
    {
        // Arrange.
        var page = await NewPageAsync(DeviceType.Phone);
        await ModalScenarios.OpenAsync(page, scenario);
        await WatchCarouselAsync(page);
        var dialog = await GetBoundingBoxAsync(page, ModalScenarios.DialogSelector);
        var startX = dialog.X + dialog.Width - 40;
        var startY = dialog.Y + 30;

        // Act.
        await TouchGestures.SwipeAsync(page, startX, startY, 60, startY);

        // Assert.
        await AssertStaysOnDayPlanAsync(page);
    }

    // The carousel handler moves the carousel through its inline style while it follows a drag, before any navigation.
    // Recording style changes therefore shows directly whether the handler reacted, without waiting for an animation.
    private static async Task WatchCarouselAsync(IPage page)
    {
        await page.EvaluateAsync("""
            () => {
                window.__carouselMoved = false;
                const carousel = document.querySelector('.swipe-carousel');
                new MutationObserver(() => { window.__carouselMoved = true; })
                    .observe(carousel, { attributes: true, attributeFilter: ['style'] });
            }
            """);
    }

    private static async Task AssertStaysOnDayPlanAsync(IPage page)
    {
        // The handler applies drag offsets in an animation frame, so let two frames pass before reading the result.
        await page.EvaluateAsync("() => new Promise(resolve => requestAnimationFrame(() => requestAnimationFrame(resolve)))");

        Assert.False(await page.EvaluateAsync<bool>("window.__carouselMoved"), "The carousel followed the swipe.");
        Assert.Equal(ModalScenarios.DayPlanPath, new Uri(page.Url).AbsolutePath);
        Assert.Equal(1, await page.Locator(ModalScenarios.DialogSelector).CountAsync());
    }
}
