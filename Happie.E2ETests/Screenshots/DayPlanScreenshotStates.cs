using Happie.E2ETests.Infrastructure;
using Happie.Shared.Domain;
using Microsoft.Playwright;

namespace Happie.E2ETests.Screenshots;

/// <summary>The drivers of the DayPlanPage states.</summary>
public static class DayPlanScreenshotStates
{
    private const string CommentText = "Dinner at half past six, I will do the dishes.";

    private const string DishText = "Lasagna with a green salad";

    private const string DinnerTime = "18:30";

    public static IReadOnlyDictionary<string, Func<ScreenshotSession, Task>> Drivers { get; } = new Dictionary<string, Func<ScreenshotSession, Task>>
    {
        ["day-plan-empty"] = ReachEmptyAsync,
        ["day-plan-attendance-unknown"] = ReachAttendanceUnknownAsync,
        ["day-plan-attendance-eating-in"] = ReachAttendanceEatingInAsync,
        ["day-plan-attendance-not-eating-in"] = ReachAttendanceNotEatingInAsync,
        ["day-plan-attendance-mixed"] = ReachAttendanceMixedAsync,
        ["day-plan-attendance-row-expanded"] = ReachAttendanceRowExpandedAsync,
        ["day-plan-attendance-save-error"] = ReachAttendanceSaveErrorAsync,
        ["day-plan-chef-active"] = ReachChefActiveAsync,
        ["day-plan-comment-edit"] = ReachCommentEditAsync,
        ["day-plan-comment-saved"] = ReachCommentSavedAsync,
        ["day-plan-comment-save-error"] = ReachCommentSaveErrorAsync,
        ["day-plan-dish-edit"] = ReachDishEditAsync,
        ["day-plan-dinner-time-editor"] = ReachDinnerTimeEditorAsync,
        ["day-plan-dish-saved"] = ReachDishSavedAsync,
        ["day-plan-dish-save-error"] = ReachDishSaveErrorAsync,
        ["day-plan-history"] = ReachHistoryAsync,
        ["day-plan-guests"] = ReachGuestsAsync,
        ["day-plan-load-error"] = ReachLoadErrorAsync,
        ["day-plan-loading"] = ReachLoadingAsync,
    };

    private static Task ReachEmptyAsync(ScreenshotSession session) =>
        ModalScenarios.GotoDayPlanAsync(session.Page, $"/day/{ScreenshotDates.Today:yyyy-MM-dd}");

    private static async Task ReachAttendanceUnknownAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.SaveDishAsync(session, DishText);
    }

    private static async Task ReachAttendanceEatingInAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.SetAttendanceAsync(session, AttendanceStatus.EatingIn, AttendanceStatus.EatingIn);
    }

    private static async Task ReachAttendanceNotEatingInAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.SetAttendanceAsync(session, AttendanceStatus.NotEatingIn, AttendanceStatus.NotEatingIn);
    }

    private static async Task ReachAttendanceMixedAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.SetAttendanceAsync(session, AttendanceStatus.EatingIn, AttendanceStatus.NotEatingIn);
    }

    private static async Task ReachAttendanceRowExpandedAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.SetAttendanceAsync(session, AttendanceStatus.EatingIn, AttendanceStatus.NotEatingIn);

        // On the phone the rows collapse to the active button, so expand one. The desktop always shows every button.
        await DayPlanActions.ExpandRowAsync(DayPlanActions.GetAttendanceRow(session, "Alice"));
    }

    private static async Task ReachAttendanceSaveErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", "days/[^/]+/attendance/[^/]+", 500);
        await session.GotoDayPlanAsync();

        var row = DayPlanActions.GetAttendanceRow(session, "Alice");
        await DayPlanActions.ExpandRowAsync(row);
        await row.Locator("button[aria-label='Eating in']").ClickAsync();
        await session.InActivePanel(".attendance-section__toast").WaitForAsync();
    }

    private static async Task ReachChefActiveAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.SetAttendanceAsync(session, "Alice", AttendanceStatus.EatingIn);
        await DayPlanActions.SetChefAsync(session, "Alice");
    }

    private static async Task ReachCommentEditAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.StartCommentAsync(session, CommentText);
    }

    private static async Task ReachCommentSavedAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.StartCommentAsync(session, CommentText);
        await session.Page.RunAndWaitForResponseAsync(() => DayPlanActions.ClickSaveCommentAsync(session), x => x.Request.Method == "PUT" && x.Url.Contains("/comments/"));
        await session.InActivePanel(".comments-section__text").WaitForAsync();
    }

    private static async Task ReachCommentSaveErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", "days/[^/]+/comments/[^/]+", 500);
        await session.GotoDayPlanAsync();
        await DayPlanActions.StartCommentAsync(session, CommentText);
        await DayPlanActions.ClickSaveCommentAsync(session);
        await session.InActivePanel(".comments-section .toast--error").WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Attached });
    }

    private static async Task ReachDishEditAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.StartDishEditAsync(session, DishText);
    }

    private static async Task ReachDinnerTimeEditorAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.StartDishEditAsync(session, DishText, DinnerTime);
        await session.InActivePanel(".dish-panel__clear-text-btn").WaitForAsync();
    }

    private static async Task ReachDishSavedAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.SaveDishAsync(session, DishText, DinnerTime);
        await session.InActivePanel(".dish-panel__time-value").WaitForAsync();
    }

    private static async Task ReachDishSaveErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "PUT", "days/[^/]+/dish", 500);
        await session.GotoDayPlanAsync();
        await DayPlanActions.StartDishEditAsync(session, DishText, DinnerTime);
        await DayPlanActions.ClickSaveDishAsync(session);
        await session.InActivePanel(".dish-panel__toast").WaitForAsync();
    }

    private static async Task ReachHistoryAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.SetAttendanceAsync(session, "Alice", AttendanceStatus.EatingIn);
        await DayPlanActions.SetAttendanceAsync(session, "Bob", AttendanceStatus.NotEatingIn);
        await DayPlanActions.SaveDishAsync(session, DishText, DinnerTime);

        var history = session.InActivePanel(".history-section");
        await session.InActivePanel(".history-section__entry").First.WaitForAsync();
        await history.ScrollIntoViewIfNeededAsync();
    }

    private static async Task ReachGuestsAsync(ScreenshotSession session)
    {
        await session.GotoDayPlanAsync();
        await DayPlanActions.AddGuestsAsync(session, 1, 2);
        await session.InActivePanel(".attendance-section__row--guest").First.WaitForAsync();
    }

    private static async Task ReachLoadErrorAsync(ScreenshotSession session)
    {
        await ScreenshotRoutes.RespondAsync(session.Page, "GET", $"days/{session.Date}", 500);
        await session.Page.GotoAsync(session.DayPlanPath);
        await session.InActivePanel("p[role='alert']").WaitForAsync();
    }

    private static async Task ReachLoadingAsync(ScreenshotSession session)
    {
        var release = await ScreenshotRoutes.HoldAsync(session.Page, "GET", $"days/{session.Date}");
        session.RunAfterCapture(() =>
        {
            release.TrySetResult();
            return Task.CompletedTask;
        });

        await session.Page.GotoAsync(session.DayPlanPath);
        await session.InActivePanel(".loading-delayed").WaitForAsync();
    }
}
