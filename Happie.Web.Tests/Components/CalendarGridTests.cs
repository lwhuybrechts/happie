using Bunit;
using Happie.Shared.Contracts;
using Happie.Web.Components;
using Happie.Web.Services;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.JSInterop;

namespace Happie.Web.Tests.Components;

/// <summary>Tests for <see cref="CalendarGrid"/>.</summary>
public class CalendarGridTests : BunitContext
{
    private static readonly DateOnly ViewedMonth = new(2030, 1, 1);

    public CalendarGridTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddSingleton(serviceProvider =>
            new LocaleService(serviceProvider.GetRequiredService<IJSRuntime>()));
    }

    [Fact]
    public void Render_EarliestVisibleDate_ShowsEarlierDaysDisabledWithDayNumber()
    {
        // Act.
        var cut = RenderGrid(new DateOnly(2030, 1, 10));

        // Assert.
        var disabledCells = cut.FindAll(".calendar-grid__cell--disabled");
        Assert.All(disabledCells, x =>
        {
            Assert.Equal("span", x.TagName.ToLowerInvariant());
            Assert.Contains("calendar-grid__cell--outside", x.ClassList);
            Assert.False(string.IsNullOrWhiteSpace(x.QuerySelector(".calendar-grid__cell-number")?.TextContent));
        });
        Assert.Contains(disabledCells, x => x.QuerySelector(".calendar-grid__cell-number")!.TextContent == "9");
    }

    [Fact]
    public void Render_EarliestVisibleDate_KeepsLaterDaysClickable()
    {
        // Act.
        var cut = RenderGrid(new DateOnly(2030, 1, 10));

        // Assert.
        var buttonNumbers = cut.FindAll("button.calendar-grid__cell:not(.calendar-grid__cell--outside) .calendar-grid__cell-number")
            .Select(x => int.Parse(x.TextContent))
            .ToList();
        Assert.Contains(10, buttonNumbers);
        Assert.DoesNotContain(9, buttonNumbers);
    }

    [Fact]
    public void Render_NoEarliestVisibleDate_RendersNoDisabledCells()
    {
        // Act.
        var cut = RenderGrid(null);

        // Assert.
        Assert.Empty(cut.FindAll(".calendar-grid__cell--disabled"));
    }

    private IRenderedComponent<CalendarGrid> RenderGrid(DateOnly? earliestVisibleDate) =>
        Render<CalendarGrid>(parameters => parameters
            .Add(x => x.Days, new List<CalendarDayDto>())
            .Add(x => x.ViewedMonth, ViewedMonth)
            .Add(x => x.EarliestVisibleDate, earliestVisibleDate));
}
