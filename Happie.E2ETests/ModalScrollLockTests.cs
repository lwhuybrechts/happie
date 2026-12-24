using Happie.E2ETests.Infrastructure;
using Microsoft.Playwright;

namespace Happie.E2ETests;

[Collection(AppCollection.Name)]
public class ModalScrollLockTests : E2ETestBase
{
    public ModalScrollLockTests(HappieAppFixture fixture) : base(fixture)
    {
    }

    public static TheoryData<ModalScenario, DeviceType> AllScenarios => CreateTheoryData(Enum.GetValues<ModalScenario>());

    public static TheoryData<ModalScenario, DeviceType> ScenariosWithCloseButton => CreateTheoryData(Enum.GetValues<ModalScenario>().Where(ModalScenarios.HasCloseButton));

    [Theory]
    [MemberData(nameof(AllScenarios))]
    public async Task Open_Always_LocksBodyScroll(ModalScenario scenario, DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);

        // Act.
        await ModalScenarios.OpenAsync(page, scenario);

        // Assert.
        await WaitForScrollLockedAsync(page);
    }

    [Theory]
    [MemberData(nameof(AllScenarios))]
    public async Task BackdropTap_Always_ClosesModalAndUnlocksScroll(ModalScenario scenario, DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await ModalScenarios.OpenAsync(page, scenario);
        await WaitForScrollLockedAsync(page);

        // Act.
        await page.Locator(ModalScenarios.OverlaySelector).ClickAsync(new() { Position = new() { X = 5, Y = 60 } });

        // Assert.
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await WaitForScrollUnlockedAsync(page);
    }

    [Theory]
    [MemberData(nameof(ScenariosWithCloseButton))]
    public async Task CloseButtonClick_Always_ClosesModalAndUnlocksScroll(ModalScenario scenario, DeviceType device)
    {
        // Arrange.
        var page = await NewPageAsync(device);
        await ModalScenarios.OpenAsync(page, scenario);
        await WaitForScrollLockedAsync(page);

        // Act.
        await page.Locator(ModalScenarios.CloseButtonSelector).ClickAsync();

        // Assert.
        await page.Locator(ModalScenarios.DialogSelector).WaitForAsync(new() { State = WaitForSelectorState.Detached });
        await WaitForScrollUnlockedAsync(page);
    }

    private static TheoryData<ModalScenario, DeviceType> CreateTheoryData(IEnumerable<ModalScenario> scenarios)
    {
        var theoryData = new TheoryData<ModalScenario, DeviceType>();

        foreach (var scenario in scenarios)
        {
            foreach (var device in Enum.GetValues<DeviceType>())
                theoryData.Add(scenario, device);
        }

        return theoryData;
    }
}
