# Bugfix Requirements Document

## Introduction

On the housemate statistics page (`HousemateStatsPage`), the history chart (`TimelineChart`) loads one earlier month whenever the user scrolls near the left edge. Before, the visible days stayed in place and the loaded month simply added room to scroll further left. Now the chart jumps to the left after a month is loaded, so the user skips a large number of days. The same `TimelineChart` is used on `DishStatsPage`, so that page is affected as well.

## Bug Analysis

### Current Behavior (Defect)

1.1 WHEN the user scrolls to within the load threshold of the left edge and an earlier month is loaded and prepended THEN the system moves the visible area to the left, so the days that were on screen disappear and many days are skipped.

1.2 WHEN a loaded earlier month contains no cooking days THEN the system still prepends the month and moves the visible area to the left, so the user lands in an unrelated, empty part of the chart.

1.3 WHEN the scroll position after a month is loaded is still within the load threshold of the left edge THEN the system loads further months in succession, so the visible area moves left by several months in one gesture.

### Expected Behavior (Correct)

2.1 WHEN an earlier month is loaded and prepended THEN the system SHALL keep the same days visible at the same horizontal position on screen, so that the extra room appears to the left of the visible area.

2.2 WHEN a loaded earlier month contains no cooking days THEN the system SHALL keep the same days visible at the same horizontal position on screen, exactly as for a month with cooking days.

2.3 WHEN a month has been loaded THEN the system SHALL not start another load until the loaded month has been rendered, so that months are loaded one at a time and the visible days never move.

### Unchanged Behavior (Regression Prevention)

3.1 WHEN the chart is first shown THEN the system SHALL CONTINUE TO scroll to the right edge so the most recent dates are visible.

3.2 WHEN the user scrolls near the left edge and more history is available THEN the system SHALL CONTINUE TO load the previous month and merge it into the existing rows.

3.3 WHEN the start date has reached the first cooking month (the timeline floor) THEN the system SHALL CONTINUE TO stop loading further months.

3.4 WHEN the user scrolls vertically, expands or collapses the chart, or long-presses a label THEN the system SHALL CONTINUE TO behave as before.

3.5 WHEN the chart is shown on `DishStatsPage` THEN the system SHALL CONTINUE TO load earlier months and keep the visible days in place.

3.6 WHEN a stats page with a timeline chart has loaded, before the user scrolls THEN the system SHALL CONTINUE TO show the row labels and month labels in the sticky label column.
