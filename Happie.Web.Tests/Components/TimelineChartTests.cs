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
    public async Task OnScrolledToLeftEdge_StartDateGrowsDuringCallback_CallsAdjustScrollOnceWithElementOnly()
    {
        // Arrange.
        IRenderedComponent<TimelineChart>? cut = null;
        var onLoadMore = EventCallback.Factory.Create(this, () => RenderWithStartDate(cut!, StartDate.AddDays(-7)));
        cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, onLoadMore);

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());

        // Assert.
        var adjustInvocations = GetAdjustScrollInvocations();
        Assert.Equal(1, adjustInvocations.Count(x => x.Arguments.Count == 1));
        Assert.Single(adjustInvocations);
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_StartDateGrowsAfterCallback_CallsAdjustScrollOnceWithElementOnly()
    {
        // Arrange.
        var cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, EventCallback.Empty);

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());
        RenderWithStartDate(cut, StartDate.AddDays(-7));

        // Assert.
        var adjustInvocations = GetAdjustScrollInvocations();
        Assert.Equal(1, adjustInvocations.Count(x => x.Arguments.Count == 1));
        Assert.Single(adjustInvocations);
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_NoDaysAdded_DoesNotCallAdjustScroll()
    {
        // Arrange.
        var cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, EventCallback.Empty);

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());
        RenderWithStartDate(cut, StartDate);

        // Assert.
        Assert.Empty(GetAdjustScrollInvocations());
    }

    [Fact]
    public async Task OnScrolledToLeftEdge_DuringScrollCompensation_IgnoresEdgeNotification()
    {
        // Arrange.
        var loadMoreCount = 0;
        IRenderedComponent<TimelineChart>? cut = null;
        var onLoadMore = EventCallback.Factory.Create(this, () =>
        {
            loadMoreCount++;
            RenderWithStartDate(cut!, StartDate.AddDays(-loadMoreCount * 7));
        });
        var adjustScrollHandler = JSInterop.SetupVoid("happie.timelineChart.adjustScroll", _ => true);
        cut = RenderTimelineChart(CreateRows(), StartDate, EndDate, true, onLoadMore);
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());

        // Act.
        await cut.InvokeAsync(() => cut.Instance.OnScrolledToLeftEdge());

        // Assert.
        Assert.Equal(1, loadMoreCount);
        adjustScrollHandler.SetVoidResult();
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

    private static void RenderWithStartDate(IRenderedComponent<TimelineChart> cut, DateOnly startDate) =>
        cut.Render(parameters => parameters.Add(x => x.StartDate, startDate));

    private List<JSRuntimeInvocation> GetAdjustScrollInvocations() =>
        JSInterop.Invocations
            .Where(x => x.Identifier == "happie.timelineChart.adjustScroll")
            .ToList();

    private static List<TimelineChart.TimelineChartRow> CreateRows() =>
        new()
        {
            new("Alice", "#FF5733", new HashSet<DateOnly> { new(2025, 6, 1), new(2025, 6, 3) }),
            new("Bob", "#33FF57", new HashSet<DateOnly> { new(2025, 5, 30) }),
        };
}
