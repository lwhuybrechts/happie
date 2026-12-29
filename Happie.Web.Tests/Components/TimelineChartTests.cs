using Bunit;
using Happie.Web.Components;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;

namespace Happie.Web.Tests.Components;

public class TimelineChartTests : BunitContext
{
    private static readonly DateOnly StartDate = new(2025, 5, 28);
    private static readonly DateOnly EndDate = new(2025, 6, 10);

    public TimelineChartTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        Services.AddLocalization();
    }

    [Fact]
    public void Render_FirstRender_CallsInitOnce()
    {
        // Arrange.
        var rows = CreateRows();

        // Act.
        RenderTimelineChart(rows, StartDate, EndDate, true, EventCallback.Empty);

        // Assert.
        var initInvocations = JSInterop.Invocations
            .Where(x => x.Identifier == "happie.timelineChart.init")
            .ToList();
        Assert.Single(initInvocations);
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_CanLoadMore_InvokesOnLoadMoreOnce()
    {
        // Arrange.
        var loadMoreCount = 0;
        var onLoadMore = EventCallback.Factory.Create(this, () => loadMoreCount++);
        var cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, onLoadMore);

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());

        // Assert.
        Assert.Equal(1, loadMoreCount);
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_CannotLoadMore_DoesNotInvokeOnLoadMore()
    {
        // Arrange.
        var loadMoreCount = 0;
        var onLoadMore = EventCallback.Factory.Create(this, () => loadMoreCount++);
        var cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, false, onLoadMore);

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());

        // Assert.
        Assert.Equal(0, loadMoreCount);
    }

    [Fact]
    public void Render_DateRange_RendersOneColumnPerDay()
    {
        // Arrange.
        var expectedDayCount = EndDate.DayNumber - StartDate.DayNumber + 1;

        // Act.
        var cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, EventCallback.Empty);

        // Assert.
        var dayNumbers = cut.FindAll(".timeline-chart__day-row .timeline-chart__day-number")
            .Select(x => x.TextContent.Trim())
            .ToList();
        var expectedDayNumbers = Enumerable.Range(0, expectedDayCount)
            .Select(x => StartDate.AddDays(x).Day.ToString())
            .ToList();
        Assert.Equal(expectedDayNumbers, dayNumbers);
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_StartDateGrows_CallsNoScrollFunction()
    {
        // Arrange.
        IRenderedComponent<TimelineChart>? cut = null;
        var onLoadMore = EventCallback.Factory.Create(this, () => RenderWithStartDate(cut!, StartDate.AddDays(-7)));
        cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, onLoadMore);

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());
        RenderWithStartDate(cut, StartDate.AddDays(-14));

        // Assert.
        var identifiers = JSInterop.Invocations.Select(x => x.Identifier).ToList();
        Assert.Equal(new List<string> { "happie.timelineChart.init" }, identifiers);
    }

    [Fact]
    public void Render_FloorDateBeforeStartDate_RendersPlaceholderWithDaysTimesCellWidth()
    {
        // Arrange.
        var floorDate = StartDate.AddDays(-14);
        var expectedStyleWidth = 14 * 18;

        // Act.
        var cut = RenderTimelineChartWithFloor(CreateRows(), StartDate, floorDate);

        // Assert.
        var placeholderWidths = cut.FindAll(".timeline-chart__placeholder")
            .Select(x => GetInlineWidth(x))
            .ToList();
        var expectedWidths = Enumerable.Repeat(expectedStyleWidth, 2 + CreateRows().Count).ToList();
        Assert.Equal(expectedWidths, placeholderWidths);
    }

    [Fact]
    public void Render_FloorDateNull_RendersNoPlaceholder()
    {
        // Arrange.
        var rows = CreateRows();

        // Act.
        var cut = RenderTimelineChartWithFloor(rows, StartDate, null);

        // Assert.
        Assert.Empty(cut.FindAll(".timeline-chart__placeholder"));
    }

    [Fact]
    public void Render_FloorDateEqualToStartDate_RendersNoPlaceholder()
    {
        // Arrange.
        var rows = CreateRows();

        // Act.
        var cut = RenderTimelineChartWithFloor(rows, StartDate, StartDate);

        // Assert.
        Assert.Empty(cut.FindAll(".timeline-chart__placeholder"));
    }

    [Fact]
    public void Render_StartDateMovesEarlier_KeepsTotalContentWidthConstant()
    {
        // Arrange.
        var floorDate = StartDate.AddDays(-28);
        var cut = RenderTimelineChartWithFloor(CreateRows(), StartDate, floorDate);
        var widthBefore = GetDayRowContentWidth(cut);

        // Act.
        RenderWithStartDate(cut, StartDate.AddDays(-7));

        // Assert.
        Assert.Equal(widthBefore, GetDayRowContentWidth(cut));
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_LoadCompleted_AllowsNextLoad()
    {
        // Arrange.
        var loadMoreCount = 0;
        var onLoadMore = EventCallback.Factory.Create(this, () => loadMoreCount++);
        var cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, onLoadMore);

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());

        // Assert.
        Assert.Equal(2, loadMoreCount);
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_LoadThrows_AllowsNextLoad()
    {
        // Arrange.
        var loadMoreCount = 0;
        var onLoadMore = EventCallback.Factory.Create(this, () =>
        {
            loadMoreCount++;
            if (loadMoreCount == 1)
                throw new InvalidOperationException("Load failed.");
        });
        var cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, onLoadMore);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge()));

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());

        // Assert.
        Assert.Equal(2, loadMoreCount);
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_LoadStillRunning_IgnoresSecondNotification()
    {
        // Arrange.
        var loadMoreCount = 0;
        var loadCompletion = new TaskCompletionSource();
        var onLoadMore = EventCallback.Factory.Create(this, () =>
        {
            loadMoreCount++;
            return loadCompletion.Task;
        });
        var cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, onLoadMore);
        var firstNotification = cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());
        loadCompletion.SetResult();
        await firstNotification;

        // Assert.
        Assert.Equal(1, loadMoreCount);
    }

    private IRenderedComponent<TimelineChart> RenderTimelineChart(
        IReadOnlyList<TimelineChart.TimelineChartRow> rows,
        DateOnly startDate,
        DateOnly endDate,
        bool canLoadMore,
        EventCallback onLoadMore) =>
        Render<TimelineChart>(parameters => parameters
            .Add(x => x.Rows, rows)
            .Add(x => x.StartDate, startDate)
            .Add(x => x.EndDate, endDate)
            .Add(x => x.CanLoadMore, canLoadMore)
            .Add(x => x.OnLoadMore, onLoadMore));

    private IRenderedComponent<TimelineChart> RenderTimelineChartWithFloor(
        IReadOnlyList<TimelineChart.TimelineChartRow> rows,
        DateOnly startDate,
        DateOnly? floorDate) =>
        Render<TimelineChart>(parameters => parameters
            .Add(x => x.Rows, rows)
            .Add(x => x.StartDate, startDate)
            .Add(x => x.EndDate, EndDate)
            .Add(x => x.FloorDate, floorDate));

    private static int GetInlineWidth(AngleSharp.Dom.IElement placeholder)
    {
        var style = placeholder.GetAttribute("style") ?? "";
        var match = System.Text.RegularExpressions.Regex.Match(style, @"width:\s*(\d+)px");
        return int.Parse(match.Groups[1].Value);
    }

    private static int GetDayRowContentWidth(IRenderedComponent<TimelineChart> cut)
    {
        var placeholders = cut.FindAll(".timeline-chart__day-row .timeline-chart__placeholder");
        var placeholderWidth = placeholders.Sum(x => GetInlineWidth(x));
        var dayCount = cut.FindAll(".timeline-chart__day-row .timeline-chart__header-cell").Count;
        return placeholderWidth + dayCount * 18;
    }

    private static void RenderWithStartDate(IRenderedComponent<TimelineChart> cut, DateOnly startDate) =>
        cut.Render(parameters => parameters.Add(x => x.StartDate, startDate));

    private static List<TimelineChart.TimelineChartRow> CreateRows() =>
        new()
        {
            new("Alice", "#FF5733", new HashSet<DateOnly> { new(2025, 6, 1), new(2025, 6, 3) }),
            new("Bob", "#33FF57", new HashSet<DateOnly> { new(2025, 5, 30) }),
        };
}
