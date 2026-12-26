using Microsoft.Playwright;

namespace Happie.E2ETests.Infrastructure;

/// <summary>Opens each known dialog the way a user does and exposes the selectors the dialogs share.</summary>
public static class ModalScenarios
{
    /// <summary>The dialog element of the shared modal shell.</summary>
    public const string DialogSelector = ".modal-shell";

    /// <summary>The backdrop of the shared modal shell.</summary>
    public const string OverlaySelector = ".modal-shell__overlay";

    /// <summary>The header close button of the shared modal shell.</summary>
    public const string CloseButtonSelector = ".modal-shell__close-btn";

    /// <summary>The scrollable body of the shared modal shell.</summary>
    public const string BodySelector = ".modal-shell__body";

    /// <summary>The pinned footer of the shared modal shell.</summary>
    public const string FooterSelector = ".modal-shell__footer";

    /// <summary>The header of the shared modal shell.</summary>
    public const string HeaderSelector = ".modal-shell__header";

    /// <summary>The visible day in the day plan carousel.</summary>
    public const string ActivePanelSelector = ".swipe-carousel__panel--active";

    /// <summary>Today's date in the format used by the day plan route.</summary>
    public static string Today => DateTime.Today.ToString("yyyy-MM-dd");

    /// <summary>The path of the day plan page for today.</summary>
    public static string DayPlanPath => $"/day/{Today}";

    /// <summary>Whether the dialog is opened from the day plan page, which supports swiping between days.</summary>
    public static bool IsOnDayPlanPage(ModalScenario scenario) => scenario is ModalScenario.Nudge or ModalScenario.AddGuest or ModalScenario.SavedDish;

    /// <summary>Whether the dialog has a close button in its header.</summary>
    public static bool HasCloseButton(ModalScenario scenario) => scenario != ModalScenario.ConfirmDelete;

    /// <summary>Navigates to the page of the scenario, opens the dialog and waits until it is visible.</summary>
    public static async Task OpenAsync(IPage page, ModalScenario scenario)
    {
        switch (scenario)
        {
            case ModalScenario.Nudge:
                await OpenOnDayPlanAsync(page, "button[aria-label='Send a reminder']");
                break;
            case ModalScenario.AddGuest:
                await OpenOnDayPlanAsync(page, "button[aria-label='Add guest']");
                break;
            case ModalScenario.SavedDish:
                await OpenOnDayPlanAsync(page, ".dish-panel__edit-btn");
                await page.Locator($"{ActivePanelSelector} .dish-panel__mode-toggle").ClickAsync();
                break;
            case ModalScenario.ColorPicker:
                await page.GotoAsync("/housemates");
                await page.Locator("button[aria-label='Change color for Alice']").First.ClickAsync();
                break;
            case ModalScenario.ConfirmDelete:
                await page.GotoAsync("/saved-dishes");
                await page.Locator($"button[aria-label='Delete {HappieAppFixture.SavedDishPrefix} 01']").ClickAsync();
                break;
            default:
                throw new InvalidOperationException($"Unhandled modal scenario '{scenario}'.");
        }

        await page.Locator(DialogSelector).WaitForAsync();

        // The add guest dialog opens with loading dots when its guests take longer than 200 ms, which happens when
        // tests run in parallel. Wait for the list so tests never measure a half-loaded dialog.
        if (scenario == ModalScenario.AddGuest)
            await page.Locator(".guest-modal__loading").WaitForAsync(new() { State = WaitForSelectorState.Detached });
    }

    /// <summary>
    /// Opens today's day plan and waits until its swipe handler is registered. Registering sizes the date slider track
    /// with an inline width, so a swipe made before that is silently ignored and would make swipe tests pass for the wrong reason.
    /// </summary>
    public static Task GotoDayPlanAsync(IPage page) => GotoDayPlanAsync(page, DayPlanPath);

    /// <summary>Opens the day plan at the given path and waits until its swipe handler is registered.</summary>
    public static async Task GotoDayPlanAsync(IPage page, string path)
    {
        await page.GotoAsync(path);
        await page.Locator($"{ActivePanelSelector} #attendance-section").WaitForAsync();
        await page.WaitForFunctionAsync("(() => { const track = document.querySelector('.date-nav__slider-track'); return !!track && track.style.width !== ''; })()");
    }

    // The day plan carousel also renders the previous and next day, so triggers are looked up in the visible panel only.
    private static async Task OpenOnDayPlanAsync(IPage page, string triggerSelector)
    {
        await GotoDayPlanAsync(page);
        await page.Locator($"{ActivePanelSelector} {triggerSelector}").ClickAsync();
    }
}
