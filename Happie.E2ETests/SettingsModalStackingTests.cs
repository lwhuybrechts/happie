using Happie.E2ETests.Infrastructure;

namespace Happie.E2ETests;

public class SettingsModalStackingTests : E2ETestBase
{
    private const string SettingsButtonSelector = "button[aria-label='Open settings']:visible";

    public SettingsModalStackingTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    public static TheoryData<DeviceType> Devices => new(Enum.GetValues<DeviceType>());

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task Open_FromDayPlan_DialogIsTopmostAtItsCenter(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await ModalScenarios.GotoDayPlanAsync(page);

        // Act.
        await page.Locator(SettingsButtonSelector).First.ClickAsync();
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();

        // Assert.
        var topmostIsDialog = await page.EvaluateAsync<bool>(
            @"() => {
                const box = document.querySelector('.modal-shell').getBoundingClientRect();
                const top = document.elementFromPoint(box.left + box.width / 2, box.top + box.height / 2);
                return top !== null && top.closest('.modal-shell') !== null;
            }");
        Assert.True(topmostIsDialog);
    }

    [Theory]
    [MemberData(nameof(Devices))]
    public async Task Open_FromDayPlan_OverlayIsTopmostOutsideDialog(DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await ModalScenarios.GotoDayPlanAsync(page);

        // Act.
        await page.Locator(SettingsButtonSelector).First.ClickAsync();
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync();

        // Assert.
        // Samples a grid over the whole viewport, so the sidebar, the header, the bottom nav and the page content are all checked.
        var uncoveredPoints = await page.EvaluateAsync<string[]>(
            @"() => {
                const dialog = document.querySelector('.modal-shell').getBoundingClientRect();
                const uncovered = [];
                for (let x = 5; x < window.innerWidth; x += 40) {
                    for (let y = 5; y < window.innerHeight; y += 40) {
                        const inDialog = x >= dialog.left && x <= dialog.right && y >= dialog.top && y <= dialog.bottom;
                        if (inDialog)
                            continue;

                        const top = document.elementFromPoint(x, y);
                        if (top === null || !top.classList.contains('modal-shell__overlay'))
                            uncovered.push(x + ',' + y + ' ' + (top ? top.tagName + '.' + top.className : 'null'));
                    }
                }

                return uncovered;
            }");
        Assert.Empty(uncoveredPoints);
    }
}
