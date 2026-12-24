using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

[Collection(AppCollection.Name)]
public class ModalLongListTests : E2ETestBase
{
    // Allows for sub-pixel rounding between layout boxes.
    private const float Tolerance = 1;

    public ModalLongListTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    [Theory]
    [InlineData(ModalScenario.AddGuest, DeviceType.Phone, 844)]
    [InlineData(ModalScenario.AddGuest, DeviceType.Phone, 500)]
    [InlineData(ModalScenario.AddGuest, DeviceType.Desktop, 800)]
    [InlineData(ModalScenario.AddGuest, DeviceType.Desktop, 600)]
    [InlineData(ModalScenario.SavedDish, DeviceType.Phone, 844)]
    [InlineData(ModalScenario.SavedDish, DeviceType.Phone, 500)]
    [InlineData(ModalScenario.SavedDish, DeviceType.Desktop, 800)]
    [InlineData(ModalScenario.SavedDish, DeviceType.Desktop, 600)]
    public async Task Open_LongList_KeepsDialogInsideViewportAndBodyScrollable(ModalScenario scenario, DeviceType device, int viewportHeight)
    {
        // Arrange.
        var page = await NewPageAsync(device, viewportHeight);

        // Act.
        await ModalScenarios.OpenAsync(page, scenario);
        await ShowFooterAsync(page, scenario);

        // Assert.
        var dialog = await GetBoundingBoxAsync(page, ModalScenarios.DialogSelector);
        Assert.True(dialog.Y >= -Tolerance, $"The dialog starts above the viewport at {dialog.Y}.");
        Assert.True(dialog.Y + dialog.Height <= viewportHeight + Tolerance, $"The dialog ends below the viewport at {dialog.Y + dialog.Height}.");

        var hiddenBodyHeight = await page.Locator(ModalScenarios.BodySelector).EvaluateAsync<double>("element => element.scrollHeight - element.clientHeight");
        Assert.True(hiddenBodyHeight > 0, "The body has no overflow, so the list is not long enough to test scrolling.");
    }

    [Theory]
    [InlineData(ModalScenario.AddGuest, DeviceType.Phone, 844)]
    [InlineData(ModalScenario.AddGuest, DeviceType.Phone, 500)]
    [InlineData(ModalScenario.AddGuest, DeviceType.Desktop, 800)]
    [InlineData(ModalScenario.AddGuest, DeviceType.Desktop, 600)]
    [InlineData(ModalScenario.SavedDish, DeviceType.Phone, 844)]
    [InlineData(ModalScenario.SavedDish, DeviceType.Phone, 500)]
    [InlineData(ModalScenario.SavedDish, DeviceType.Desktop, 800)]
    [InlineData(ModalScenario.SavedDish, DeviceType.Desktop, 600)]
    public async Task ScrollBody_LongList_KeepsHeaderAndFooterInPlace(ModalScenario scenario, DeviceType device, int viewportHeight)
    {
        // Arrange.
        var page = await NewPageAsync(device, viewportHeight);
        await ModalScenarios.OpenAsync(page, scenario);
        await ShowFooterAsync(page, scenario);
        var headerBefore = await GetBoundingBoxAsync(page, ModalScenarios.HeaderSelector);
        var footerBefore = await GetBoundingBoxAsync(page, ModalScenarios.FooterSelector);

        // Act.
        await page.Locator(ModalScenarios.BodySelector).EvaluateAsync("element => { element.scrollTop = element.scrollHeight; }");

        // Assert.
        var scrollTop = await page.Locator(ModalScenarios.BodySelector).EvaluateAsync<double>("element => element.scrollTop");
        var headerAfter = await GetBoundingBoxAsync(page, ModalScenarios.HeaderSelector);
        var footerAfter = await GetBoundingBoxAsync(page, ModalScenarios.FooterSelector);
        Assert.True(scrollTop > 0, "The body did not scroll.");
        Assert.Equal(headerBefore.Y, headerAfter.Y, 1);
        Assert.Equal(footerBefore.Y, footerAfter.Y, 1);
        Assert.True(footerAfter.Y + footerAfter.Height <= viewportHeight + Tolerance, "The footer is pushed below the viewport.");
    }

    // The add guest dialog only has a footer once the new guest form is shown.
    private static async Task ShowFooterAsync(IPage page, ModalScenario scenario)
    {
        if (scenario == ModalScenario.AddGuest)
            await page.Locator(".guest-modal__new-btn").ClickAsync();

        await page.Locator(ModalScenarios.FooterSelector).WaitForAsync();
    }
}
