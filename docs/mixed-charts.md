# Mixed report charts

Monitoring reports combine several measures on one time axis: latency as a line, request volume as
columns, warning and critical thresholds, and the events that explain a spike, such as a deployment,
a reboot or an outage. This page lists the combinations that render the same in SVG, PNG, saved
interactive HTML and a connected .NET host, and the ones that are rejected with an explicit error.
[Chart combinations](v2/chart-combinations.md) covers the general mixing rules and
[axis ticks and grids](axes.md) the axis options.

The [mixed report recipe](../ChartForgeX.Examples/Recipes/MixedReportRecipe.cs) builds every shape
below; the gallery shows each one in both themes and at compact width.

## Supported combinations

| Report shape | Series | Thresholds | Events |
| --- | --- | --- | --- |
| Latency and volume | Line on the primary Y axis, columns on the secondary Y axis | Lines and bands on the primary (latency) axis | Vertical lines and bands on the time axis |
| Volume with latency limits | Columns on the primary Y axis, line on the secondary Y axis | Lines and bands on the secondary axis with `ChartAxisSide.Secondary` | Vertical lines and bands |
| Stacked volume and latency | Stacked columns (per site) on one axis, line on the other | Either axis | Vertical lines and bands |
| Area against operating bands | Area or stacked area | Horizontal bands and lines on the area's axis | Vertical lines and bands |
| Fleet latency (100–200 series) | Lines on one axis; turn the legend off and name the series in a table | Primary axis | Vertical lines and bands |

All of these use a vertical Cartesian chart with a linear or time X axis. Columns, lines, areas,
step forms, scatter and the other vertical Cartesian families listed in
[chart combinations](v2/chart-combinations.md) can share the chart; each series picks the primary
or secondary Y axis.

```csharp
var chart = Chart.Create()
    .XAxis(x => x.TimeScale(timeZone: TimeZoneInfo.Utc))
    .YAxis(y => y.Title("Requests per hour"))
    .SecondaryYAxis(y => y.Title("Latency (ms)"))
    .AddSeries(ChartSeries.CreateBar(new ChartSeriesId("requests"), "Requests", volume))
    .AddSeries(ChartSeries.CreateLine(new ChartSeriesId("latency"), "Latency", latency).SecondaryAxis())
    .AddHorizontalLine(100, ChartAxisSide.Secondary, "Warning 100 ms", ChartColor.FromHex("#B45309"))
    .AddHorizontalBand(150, 250, ChartAxisSide.Secondary, "Critical", ChartColor.FromHex("#B91C1C"), .1)
    .AddVerticalLine(deployedAt, "Deploy 2026.11.2")
    .AddVerticalBand(outageStart, outageEnd, "DC01 outage", ChartColor.FromHex("#B91C1C"), .1);
```

## Thresholds

`AddHorizontalLine` and `AddHorizontalBand` draw on the primary Y axis. The overloads that take a
`ChartAxisSide` place them on the secondary Y axis instead, in that axis's units, so a latency limit
can sit over volume columns that own the primary axis. A secondary threshold widens the secondary
domain when it lies outside the data, and leaves the primary axis unchanged. The same choice is
available on an authored annotation through `ChartAnnotation.ValueAxis`, for example when it also
carries a `ChartAnnotationId`.

`AddMeanLine`, `AddMedianLine` and `AddStandardDeviationBand` describe the points you pass in and
take the same choice. Pass the side the series uses, and the statistic is drawn in its units:

```csharp
chart.AddMeanLine("Mean error share", errorShare, ChartAxisSide.Secondary)
     .AddStandardDeviationBand("Usual range", errorShare, ChartAxisSide.Secondary);
```

Without a side they use the primary axis. Trend and moving-average lines are series, so
`ChartSeries.ValueAxis` places them. Plot regions take their own `YAxis` side as well.

## Event overlays

`AddVerticalLine(DateTime, ...)` and `AddVerticalBand(DateTime, DateTime, ...)` mark events on a time
axis. They normalize local and unspecified times the same way as `ChartPoint(DateTime, double)`, so
an event lines up with the observations it explains. The numeric overloads remain for linear and
category axes.

Bands paint behind the series and lines above them. When a native window (zoom or a connected
host's viewport) starts or ends inside an event range, the band is clipped to the plot and its
caption stays inside it.

## Paint order and readable captions

Series paint in the order they are added. Add the columns before the line, or use `MoveSeries`, so
the line stays visible above them.

Captions of lines and bands are measured against the series marks, the axis captions on both sides
and each other. A caption that can't be placed beside its guide moves to a free lane with a short
leader. When no complete placement exists, it is shortened or left out and preparation reports a
`cartesian.annotation-label-overflow` diagnostic; the complete text stays in the annotation's
accessible description. Every shape in the table keeps all its captions complete at 900 and 390
pixels wide.

A fleet chart with 100–200 series reuses palette colours (`palette.extended`) and, with a legend,
overflows it (`frame.legend-overflow`). Turn the legend off with `Legend(false)` and identify the
series in a table or the interactive readout instead.

## Saved and connected HTML

Saved interactive pages keep the same thresholds and events. Secondary thresholds carry
`data-cfx-value-axis="Secondary"`, and their accessible description says "secondary axis". Hovering
a column or the line reads out that series' own value. A connected host that prepares a native window
(`HtmlInteractiveChartRenderer.PrepareSection(chart, viewport)`) keeps a secondary threshold on the
secondary scale and clips event bands to the new window. Saved-page zoom also follows each overlay's
axis, clipping bands and hiding guides outside the visible window. A connected window fitted to the
visible categories hides secondary thresholds outside the fitted scale.

## Rejected combinations

These are reported when the chart is prepared or exported, instead of drawing on the wrong scale:

| Combination | Error |
| --- | --- |
| A secondary threshold on a chart with no series on the secondary Y axis | `InvalidOperationException`: requires a series owning that axis |
| A secondary threshold whose only other scale is an additional value axis (`AddValueAxis`) | `InvalidOperationException`, as above; additional axes don't carry thresholds |
| A secondary threshold on a horizontal-orientation, sparkline or non-Cartesian chart | `NotSupportedException`: requires a vertical Cartesian chart |
| `ValueAxis = Secondary` on a vertical line or band | `NotSupportedException` when it is set; events follow the X axis |
| A schedule, map, matrix, radial or other exclusive family mixed with line or column series | `InvalidOperationException` from the existing combination rules |

Use a chart grid when measures need their own coordinate systems, for example latency per domain
controller as small multiples.
