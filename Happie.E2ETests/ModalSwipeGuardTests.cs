using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

/// <summary>Swipe navigation is touch-only, so these tests run on the phone device only.</summary>
[Collection(AppCollection.Name)]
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
        var dialog = await GetBoundingBoxAsync(page, ModalScenarios.DialogSelector);
        var startX = dialog.X + dialog.Width - 40;
        var startY = dialog.Y + 30;

        // Act.
        await TouchGestures.SwipeAsync(page, startX, startY, 60, startY);

        // Assert.
        await AssertStaysOnDayPlanAsync(page);
    }

    private static async Task AssertStaysOnDayPlanAsync(IPage page)
    {
        // A swipe navigation animates for about 300 ms, so wait longer than that before checking.
        await Task.Delay(1500);

        Assert.Equal(ModalScenarios.DayPlanPath, new Uri(page.Url).AbsolutePath);
        Assert.Equal(1, await page.Locator(ModalScenarios.DialogSelector).CountAsync());
    }
}
