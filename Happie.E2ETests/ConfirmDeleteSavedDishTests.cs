using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

[Collection(AppCollection.Name)]
public class ConfirmDeleteSavedDishTests : E2ETestBase
{
    public ConfirmDeleteSavedDishTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    [Theory]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task CancelClick_ConfirmationOpen_KeepsDishAndUnlocksScroll(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        var description = await CreateThrowawayDishAsync();
        await OpenConfirmationAsync(page, description);

        // Act.
        await page.Locator(".modal-btn--cancel").ClickAsync();

        // Assert.
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await WaitForScrollUnlockedAsync(page);
        Assert.Equal(1, await page.Locator(".saved-dishes-page__name", new() { HasTextString = description }).CountAsync());
    }

    [Theory]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task ConfirmClick_ConfirmationOpen_DeletesDishAndUnlocksScroll(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        var description = await CreateThrowawayDishAsync();
        await OpenConfirmationAsync(page, description);

        // Act.
        await page.Locator(".modal-btn--danger").ClickAsync();

        // Assert.
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await WaitForScrollUnlockedAsync(page);
        await page.Locator(".saved-dishes-page__name", new() { HasTextString = description }).WaitForAsync(new() { State = WaitForSelectorState.Detached });
    }

    [Theory]
    [InlineData(DeviceType.Phone)]
    [InlineData(DeviceType.Desktop)]
    public async Task DeleteClick_Always_DoesNotDeleteBeforeConfirmation(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        var description = await CreateThrowawayDishAsync();

        // Act.
        await OpenConfirmationAsync(page, description);

        // Assert.
        Assert.Equal(1, await page.Locator(".saved-dishes-page__name", new() { HasTextString = description }).CountAsync());
    }

    private async Task<string> CreateThrowawayDishAsync()
    {
        var description = $"E2E throwaway {Guid.NewGuid():N}"[..30];
        await Fixture.Api.CreateSavedDishAsync(description);
        return description;
    }

    private static async Task OpenConfirmationAsync(IPage page, string description)
    {
        await page.GotoAsync("/saved-dishes");
        await page.Locator($"button[aria-label='Delete {description}']").ClickAsync();
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();
    }
}
