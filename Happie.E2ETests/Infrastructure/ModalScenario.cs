namespace Happie.E2ETests.Infrastructure;

/// <summary>The dialogs the end-to-end tests know how to open.</summary>
public enum ModalScenario
{
    // The nudge dialog on the day plan page.
    Nudge,

    // The add guest dialog on the day plan page.
    AddGuest,

    // The saved dish picker on the day plan page.
    SavedDish,

    // The color picker on the housemates page.
    ColorPicker,

    // The confirmation before deleting a saved dish.
    ConfirmDelete,
}
