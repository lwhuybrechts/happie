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
    private static readonly DateOnly ViewedMonth = new(2020, 1, 1);

    public CalendarGridTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;

        Services.AddSingleton(serviceProvider =>
            new LocaleService(serviceProvider.GetRequiredService<IJSRuntime>()));
    }

    [Fact]
    public void Render_DisableUnreturnedPastDays_ShowsUnreturnedPastDaysDisabledWithDayNumber()
    {
        // Act.
        var cut = RenderGrid(true, CreateDays());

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
    public void Render_DisableUnreturnedPastDays_KeepsReturnedPastDayClickable()
    {
        // Act.
        var cut = RenderGrid(true, CreateDays());

        // Assert.
        var buttonNumbers = cut.FindAll("button.calendar-grid__cell:not(.calendar-grid__cell--outside) .calendar-grid__cell-number")
            .Select(x => int.Parse(x.TextContent))
            .ToList();
        Assert.Contains(10, buttonNumbers);
        Assert.DoesNotContain(9, buttonNumbers);
    }

    [Fact]
    public void Render_NoDisableUnreturnedPastDays_RendersNoDisabledCells()
    {
        // Act.
        var cut = RenderGrid(false, []);

        // Assert.
        Assert.Empty(cut.FindAll(".calendar-grid__cell--disabled"));
    }

    private IRenderedComponent<CalendarGrid> RenderGrid(bool disableUnreturnedPastDays, List<CalendarDayDto> days) =>
        Render<CalendarGrid>(parameters => parameters
            .Add(x => x.Days, days)
            .Add(x => x.ViewedMonth, ViewedMonth)
            .Add(x => x.DisableUnreturnedPastDays, disableUnreturnedPastDays));

    private static List<CalendarDayDto> CreateDays() =>
        [new CalendarDayDto(new DateOnly(2020, 1, 10), [])];}
