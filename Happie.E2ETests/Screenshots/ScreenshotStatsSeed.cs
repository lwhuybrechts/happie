using Happie.E2ETests.Infrastructure;
using Happie.Shared.Contracts;
using Happie.Shared.Domain;

namespace Happie.E2ETests.Screenshots;

/// <summary>
/// The data behind the statistics and recipe states. Every capture run empties the household first (<see cref="ScreenshotDataReset.ResetHouseholdAsync"/>),
/// then the saved dishes, the recipe and the guests are created before the first state, so every state of every run sees the same rows. The attendance, chef and dish link rows are day data: <see cref="ScreenshotDataReset"/> removes them
/// and <see cref="EnsureAsync"/> creates them again, once per device run, when the first state that needs them runs.
/// All days lie between 2025-11-12 and 2026-03-08, which is before the fixed browser date (2026-03-11) and before the real date of any run.
/// </summary>
public static class ScreenshotStatsSeed
{
    /// <summary>The name of the guest that has a password and cooked twice.</summary>
    public const string StatsGuestName = "Stats guest";

    /// <summary>The password of the guest that cooked twice. It is long enough for a guest password.</summary>
    public const string StatsGuestPassword = "stats-guest-password";

    /// <summary>The name of the saved dish that has a long name, so the timeline labels are cut off.</summary>
    public const string RoastName = "Sunday roast chicken with roasted potatoes and gravy";

    /// <summary>The name of the saved dish that is served most often and has a recipe.</summary>
    public const string SpaghettiName = "Spaghetti bolognese";

    /// <summary>The name of the saved dish that was never served and has no recipe.</summary>
    public const string RisottoName = "Mushroom risotto";

    /// <summary>The name of the saved dish that was last served more than 30 days before the fixed date.</summary>
    public const string PancakesName = "Pancakes";

    private const string CurryName = "Chicken curry with rice";
    private const string SoupName = "Tomato soup";
    private const string StirFryName = "Vegetable stir-fry";
    private const string FishAndChipsName = "Fish and chips";
    private const string IdleGuestName = "E2E guest 02";

    // Eating-in days of Alice without cooking. Together with her chef days and the calendar days, 20 eating-in days lie in the 30 days before the fixed date.
    private static readonly string[] AliceEatingInDays =
    [
        "2026-02-10", "2026-02-12", "2026-02-13", "2026-02-17", "2026-02-19", "2026-02-20", "2026-02-23", "2026-02-24", "2026-02-26", "2026-02-27",
        "2026-03-02", "2026-03-06", "2026-03-09",
    ];

    private static ScreenshotStatsIds? s_ids;
    private static bool s_daysSeeded;

    /// <summary>Marks the day data as removed, so the next <see cref="EnsureAsync"/> creates it again.</summary>
    public static void Invalidate() => s_daysSeeded = false;

    /// <summary>Forgets the persistent data too, after the whole household was removed, so the next <see cref="EnsurePersistentAsync"/> creates it again.</summary>
    public static void InvalidateAll()
    {
        s_ids = null;
        s_daysSeeded = false;
    }

    /// <summary>Creates the saved dishes, the recipe and the guests when they do not exist yet.</summary>
    public static async Task<ScreenshotStatsIds> EnsurePersistentAsync(HappieAppFixture fixture)
    {
        if (s_ids is not null)
            return s_ids;

        var api = fixture.Api;

        var spaghetti = await api.EnsureSavedDishAsync(SpaghettiName);
        var curry = await api.EnsureSavedDishAsync(CurryName);
        var soup = await api.EnsureSavedDishAsync(SoupName);
        var pancakes = await api.EnsureSavedDishAsync(PancakesName);
        var stirFry = await api.EnsureSavedDishAsync(StirFryName);
        var fishAndChips = await api.EnsureSavedDishAsync(FishAndChipsName);
        var roast = await api.EnsureSavedDishAsync(RoastName);
        var risotto = await api.EnsureSavedDishAsync(RisottoName);

        var statsGuest = await api.EnsureGuestWithPasswordAsync(StatsGuestName, StatsGuestPassword);
        var idleGuest = (await api.GetGuestsAsync()).First(x => x.Name == IdleGuestName);

        await SeedRecipeAsync(api, spaghetti.Id);

        s_ids = new ScreenshotStatsIds(spaghetti.Id, curry.Id, soup.Id, pancakes.Id, stirFry.Id, fishAndChips.Id, roast.Id, risotto.Id, statsGuest.Id, idleGuest.Id);
        return s_ids;
    }

    /// <summary>Creates the persistent data and the day data of the statistics states, unless the day data exists already on this device run.</summary>
    public static async Task<ScreenshotStatsIds> EnsureAsync(HappieAppFixture fixture)
    {
        var ids = await EnsurePersistentAsync(fixture);

        if (s_daysSeeded)
            return ids;

        var api = fixture.Api;
        var aliceId = Guid.Parse(HappieAppFixture.AliceId);
        var bobId = Guid.Parse(HappieAppFixture.BobId);

        // The calendar days are part of the 30 days window, so they are created here as well. That keeps the numbers the same in a filtered run.
        await CalendarScreenshotStates.SeedDotsAsync(fixture);

        foreach (var date in AliceEatingInDays)
            await api.SetAttendanceAsync(date, HappieAppFixture.AliceId, AttendanceStatus.EatingIn);

        foreach (var day in CreateAliceChefDays(ids))
            await SeedChefDayAsync(api, day, aliceId, HappieAppFixture.AliceId);

        foreach (var day in CreateBobChefDays(ids))
            await SeedChefDayAsync(api, day, bobId, HappieAppFixture.BobId);

        foreach (var day in CreateGuestChefDays(ids))
        {
            await api.AddGuestToDayAsync(day.Date, ids.StatsGuest);
            await api.SetGuestChefAsync(day.Date, ids.StatsGuest, true);
            await api.LinkDishesAsync(day.Date, [day.SavedDishId!.Value]);
        }

        await ResetIngredientChecksAsync(fixture, ids);

        s_daysSeeded = true;
        return ids;
    }

    private static IReadOnlyList<ScreenshotChefDay> CreateAliceChefDays(ScreenshotStatsIds ids) =>
    [
        new("2025-11-12", ids.Spaghetti),
        new("2025-11-26", ids.Curry),
        new("2025-12-10", ids.Soup),
        new("2025-12-17", ids.Spaghetti),
        new("2025-12-31", ids.Pancakes),
        new("2026-01-07", ids.Curry),
        new("2026-01-14", ids.StirFry),
        new("2026-01-17", null),
        new("2026-01-21", ids.Spaghetti),
        new("2026-01-28", ids.FishAndChips),
        new("2026-02-04", ids.Roast),
        new("2026-02-11", ids.Spaghetti),
        new("2026-02-16", null),
        new("2026-02-18", ids.Curry),
        new("2026-02-25", ids.Soup),
        new("2026-03-03", ids.Spaghetti),
        new("2026-03-04", ids.Roast),
        new("2026-03-05", ids.Curry),
    ];

    // Bob last cooked more than 30 days before the fixed date, so his 30 days range is empty while his timeline is not.
    private static IReadOnlyList<ScreenshotChefDay> CreateBobChefDays(ScreenshotStatsIds ids) =>
    [
        new("2026-01-10", ids.Spaghetti),
        new("2026-01-24", ids.Pancakes),
        new("2026-02-02", ids.Curry),
        new("2026-02-06", ids.Spaghetti),
        new("2026-02-08", ids.StirFry),
    ];

    private static IReadOnlyList<ScreenshotChefDay> CreateGuestChefDays(ScreenshotStatsIds ids) =>
    [
        new("2026-02-21", ids.Spaghetti),
        new("2026-03-01", ids.FishAndChips),
    ];

    // A chef day: the person eats in, cooks, and the dish of the day is linked, when there is one.
    private static async Task SeedChefDayAsync(HappieApiClient api, ScreenshotChefDay day, Guid personId, string personIdText)
    {
        await api.SetAttendanceAsync(day.Date, personIdText, AttendanceStatus.EatingIn);
        await api.SetChefAsync(day.Date, personId, true);

        if (day.SavedDishId is not null)
            await api.LinkDishesAsync(day.Date, [day.SavedDishId.Value]);
    }

    private static async Task SeedRecipeAsync(HappieApiClient api, Guid savedDishId)
    {
        await api.SetRecipeSummaryAsync(
            savedDishId,
            new UpdateSummaryRequest("A classic Italian meat sauce that simmers slowly, served over spaghetti with grated parmesan.", 45, 4));

        await api.SetRecipeIngredientsAsync(savedDishId, CreateIngredients());
        await api.SetRecipeInstructionsAsync(savedDishId, CreateInstructions());
    }

    /// <summary>Unticks every ingredient of the recipe, because the tick state is stored in the database.</summary>
    public static async Task ResetIngredientChecksAsync(HappieAppFixture fixture, ScreenshotStatsIds ids)
    {
        foreach (var ingredient in CreateIngredients())
            await fixture.Api.SetIngredientCheckAsync(ids.Spaghetti, ingredient.Id, false);
    }

    private static IReadOnlyList<IngredientDto> CreateIngredients() =>
    [
        new(CreateId(1), 400, UnitOfMeasurement.G, "Spaghetti", 0),
        new(CreateId(2), 500, UnitOfMeasurement.G, "Minced beef", 1),
        new(CreateId(3), 1, UnitOfMeasurement.Piece, "Onion", 2),
        new(CreateId(4), 2, UnitOfMeasurement.Clove, "Garlic", 3),
        new(CreateId(5), 400, UnitOfMeasurement.G, "Chopped tomatoes", 4),
        new(CreateId(6), 2, UnitOfMeasurement.Tbsp, "Tomato paste", 5),
        new(CreateId(7), 1, UnitOfMeasurement.Tsp, "Dried oregano", 6),
        new(CreateId(8), 50, UnitOfMeasurement.G, "Parmesan cheese", 7),
    ];

    private static IReadOnlyList<CookingInstructionDto> CreateInstructions() =>
    [
        new(CreateId(101), "Chop the onion and the garlic and fry them in olive oil until soft.", 0),
        new(CreateId(102), "Add the minced beef and fry it until it is brown all over.", 1),
        new(CreateId(103), "Stir in the tomatoes, the tomato paste and the oregano and let the sauce simmer for 25 minutes.", 2),
        new(CreateId(104), "Boil the spaghetti in salted water until it is al dente and drain it.", 3),
        new(CreateId(105), "Serve the sauce on the spaghetti and sprinkle the parmesan on top.", 4),
    ];

    // Fixed IDs keep the check rows of the ingredients the same in every run.
    private static Guid CreateId(int number) => Guid.Parse($"00000000-0000-0000-0000-{number:000000000000}");
}
