# Axis ticks, grids and breaks

Axes choose readable "nice" ticks on their own. These options fix or steer the ticks, add minor
grid lines, style each axis's grid, and invert, transpose or break an axis. Configure them on the axis, usually through
`chart.XAxis(...)`, `chart.YAxis(...)` or `chart.SecondaryYAxis(...)`. Every option paints the same
geometry in SVG, HTML and native PNG, and an axis without them keeps its automatic ticks unchanged.

The gallery's Line page shows each option in both themes and at compact width; the examples come
from [AxisControlRecipe](../ChartForgeX.Examples/Recipes/AxisControlRecipe.cs).

## Fixed step

```csharp
chart.XAxis(axis => axis.TickStep(6))     // 0, 6, 12, 18, 24
     .YAxis(axis => axis.TickStep(15));   // 0, 15, 30, …
```

Linear ticks sit on whole multiples of the step. An automatic value axis ends on the next multiple
beyond its data, as it does for automatic steps. On a logarithmic axis the step counts whole powers
of the base, so `TickStep(2)` marks 1, 100, 10,000, and an automatic range ends on the stepped
powers around the data (0.01 and 1,000,000 for data from 0.8 to 72,000), so both plot edges carry a tick. Time axes take a calendar interval:

```csharp
chart.XAxis(axis => axis.TimeScale()
    .TickStep(new ChartTimeTickInterval(ChartTimeTickUnit.Week, 2)));
```

Steps shorter than a second show their milliseconds. Where the clocks go back, an hour shown twice adds
its offset: `02:00 +02:00`, then `02:00 +01:00`.

A time axis rejects a numeric step, other axes reject a calendar step, and a symmetric logarithmic
axis rejects any step, because its spacing is not uniform. These rejections happen when the chart is
prepared. A step that would place more than 1,000 ticks across the axis also throws.

## Explicit values

```csharp
chart.YAxis(axis => axis.TickValues(0, 20, 50, 80));
```

Only these values get ticks, captions and grid lines inside the visible domain. Captions still come
from the axis formatter. An automatic range keeps its zero baseline, drawn as the axis rule without a
caption unless 0 is listed, and ends on the nearest listed value beyond the data, without extra padding. Use `Labels` instead when each position needs its own authored text; labels take
precedence over tick values. An axis accepts up to 1,000 values. Duplicates are merged, and
non-finite values throw. A step and explicit values cannot be combined: call `AutomaticTicks()`
to clear one before setting the other.

## Tick spacing

```csharp
chart.XAxis(axis => axis.TickSpacing(minimum: null, maximum: 45))
     .YAxis(axis => axis.TickSpacing(minimum: 90, maximum: null));
```

Spacing bounds steer the automatic search, in drawing units, on Cartesian axes. The minimum rejects
any denser step. The maximum starts the search at the sparsest nice step that meets it. Captions
still need their room, so a crowded axis can end up wider apart than the maximum. Spacing bounds
only steer automatic ticks, so they cannot be combined with a fixed step or explicit values.

## Minor ticks

```csharp
chart.YAxis(axis => axis.TickStep(20).MinorTickCount(4));
```

Each major interval is divided evenly in data units, including the partial intervals at both ends of
the domain. On a logarithmic decade this gives the familiar 2…9 lines. Minor ink keeps half the major
line's lightness step from the background; a pale light-theme grid keeps a just-visible floor instead,
so minor lines read in both themes. `ChartAxisGridStyle.MinorOpacity` sets an exact opacity. ChartForgeX axes draw no tick
marks, so minor ticks appear as lighter grid lines (`grid-y-minor`, `grid-x-minor`) wherever the
axis draws grid lines. The X axis draws no grid lines by default; call
`Grid(grid => grid.ShowLines(true))` to show them.

## Axis grid style

```csharp
var teal = ChartColor.FromHex("#2E8B8B");
chart.YAxis(axis => axis.Grid(grid => grid
    .Color(teal).Opacity(.55).StrokeWidth(1).Dash(5, 4)
    .ShowBands()));                       // neutral bands; BandColor(color) tints them
```

`ChartAxisGridStyle` overrides the chart's `ChartGridLineStyle` for one Cartesian axis: line
visibility, colour, opacity, width, dash and minor-line opacity. Unset values inherit the chart style.
`ShowBands()` fills every other interval between adjacent major ticks, starting with the first, with a
neutral tint of the theme grid colour; `BandColor(color)` and `BandOpacity(opacity)` use an authored colour instead. The chart's `ShowGrid` switch still hides every grid.

## Inverted and transposed axes

`Reversed()` turns one axis around: ranks can start with 1 at the top, or depth can grow downward. Ticks, bars,
bands and reference lines turn with it, and hover and brushing in the browser still read source values.

`Transpose()` puts a complete chart on its side:

```csharp
var chart = Chart.Create()
    .XLabels("Search", "Orders", "Billing")
    .AddBar("Requests", points)
    .YAxis(axis => axis.Title("Requests per second"))
    .Transpose();                         // categories down the left side, values across
```

Call it after adding the series. Bar, HorizontalBar, Line, StepLine, Waterfall, RangeBar, BoxPlot, Lollipop,
Dumbbell and Slope series work in both directions. The data stays as it was: source X is still the category and
source Y the value. Axis settings, titles, breaks, reference lines and bands, and plot regions move with their
axis. Names written for values stay on the value axis. Named categories of a horizontal chart read from the top. A second call restores the first direction.

A chart with any other family is refused with that series' name, and nothing changes. So are histogram bars,
time buckets, a logarithmic category axis, sparklines, additional value axes, time sessions and spacing,
highlighted X labels, annotations drawn between data points, and references on the secondary Y axis.

## Axis breaks

A break cuts a range out of an axis, so one very large value or a long pause doesn't flatten everything else:

```csharp
chart.YAxis(axis => axis.Break(120, 1100));                         // numeric
chart.XAxis(axis => axis.Break(shutdownStart, shutdownEnd));        // time
```

The range closes to a gap 12 drawing units wide (less when several gaps would take over 40% of the axis), marked by two zigzag lines across the plot. The mark can't be
turned off. The automatic accessible description names every visible break; a custom one replaces it
and has to mention them itself. Both ends stay on the axis; only values strictly between them are cut. The scale is the same on both sides, and automatic ticks use one step throughout.
An axis takes up to 20 breaks that don't touch each other. They work on linear, logarithmic, symmetric
logarithmic and time scales, and together with `Reversed()`. `ClearBreaks()` removes them.

Nothing that carries a value may disappear, so a chart is refused, with the axis, range and value in the message,
when a break would cut out:

- an observation, a range or box-plot value, or an outlier;
- the zero baseline of bars or areas, unless the scale is logarithmic;
- the start or end of a stacked segment, or a running total of a waterfall;
- a reference line, the end of a band, the edge of a plot region, or an axis crossing;
- an authored axis minimum or maximum.

These checks cover the whole chart, not only its visible range. A stacked value is checked where its segment starts
and ends, not at its own size.

What passes over a break is drawn and interrupted by the mark: a tall bar, a band, or the straight line between
two points on either side. The slope of such a line says nothing about the time or values left out. Authored ticks
and labels inside a break are left out. A break outside the visible range draws nothing.

| Combination | What happens |
| --- | --- |
| Break on the value axis | Every Cartesian family except trend lines and difference areas |
| Break on the category or time axis | Line, step line, area, step area, stacked area, scatter, bubble, error bar, range band and range area. Bars, candles and other marks with a width are refused |
| Weekends and nights | Use `TimeSessions`, which keep only the hours you include, or `ChartTimeSpacing.Ordinal`, which closes dates without data. `ChartTimeSpacing.Unit` keeps a band for every calendar unit, weekends included. Time sessions don't accept bars, range bars, box plots or waterfalls. None of them can be combined with breaks |
| A value-axis break with several value axes in use | Refused: one gap would mean a different range on each axis. The category axis can still have breaks |
| Sparklines, and annotations drawn between data points | Refused |
| Prepared X zoom | Refused. A native viewport window works, and re-applies the breaks inside it |
| Saved interactive page | Hover, crosshair and brushing work. Zoom, pan and the navigator are declined |
| `HtmlChartRenderer.TryRenderData` | Returns `false`; use the ordinary drawing |

## More value axes on one side

A vertical chart has a primary value axis on the left and a secondary one on the right. When a chart
needs more scales than that, add value axes that stack outward on either side:

```csharp
var chart = Chart.Create().YAxis(y => y.Title("IT load (kW)")).SecondaryYAxis(s => s.Title("Supply air (°C)"))
    .AddArea("IT load", load)
    .AddLine("Supply air", temperature);
chart.Series[1].SecondaryAxis();

var humidity = chart.AddValueAxis(ChartAxisPlacement.End, "Humidity (%)",
    axis => axis.Bounds(30, 70).TickStep(10));
chart.AddLine("Humidity", readings);
chart.Series[2].ValueAxis(humidity);
```

`AddValueAxis` returns a `ChartAdditionalValueAxis`, the typed reference series bind to with
`ValueAxis`. `ChartAxisPlacement.Start` stacks the axis outside the primary axis, `End` outside
the secondary one. Axes on one side stack in the order they were added, each in its own column with
the same gap, rule and caption spacing. An axis that no series uses draws nothing.

Each axis has its own `ChartAxis` (`Axis`, or `Axis(a => ...)`) and takes the same controls as any other
value axis: bounds, scale, formatter, `TickStep`, `TickValues`, `TickSpacing`, minor
ticks and `Grid`. Only the primary axis draws grid lines by default; an additional axis
draws its own grid, minor lines included, when its grid style asks for lines with
`Grid(grid => grid.ShowLines(true))`. Captions, rule and title take the axis `Color`, or the
colour of the first series bound to it, so a reader can match the axis to its line. On a side that
carries an added axis, the primary or secondary axis there takes its first series colour the same way,
so every column on that side reads alike; a side without added axes stays neutral. Titles share the
row above the plot in the same order as the columns, so the outermost title sits at the outer edge.

Each column needs room. Columns are admitted inner to outer while their side stays within 35% of the
chart width and both sides together within half of it. An axis that doesn't fit is left out, with a
`cartesian.additional-axis-omitted` diagnostic, instead of crowding the plot; its series still keep
their own scale. The gallery's compact stacked-axis example shows that fallback.

Additional axes take line, step line, area, step area, scatter and unstacked bar series on vertical
Cartesian charts. They support linear and logarithmic scales, but not time scales or axis crossings.
Annotations and plot regions still target the primary or secondary axis. Viewport windows, prepared X
zoom and saved-page zoom decline charts that use them; see [interactivity](interactivity.md).

## Value lines and bands

Lines and ranges on an axis value already exist as annotations and plot regions, each with an
optional label:

```csharp
chart.AddHorizontalLine(80, "Latency objective")
     .AddVerticalBand(9, 17, "Business hours", opacity: .08)
     .AddPlotRegion(new(ChartColor.FromHex("#AC9148"), yMinimum: 65, yMaximum: 80, label: "High load", showLabel: true));
```

`AddHorizontalLine`, `AddVerticalLine`, `AddHorizontalBand` and `AddVerticalBand` follow the
physical axes. Horizontal lines and bands use the primary Y axis unless an overload with
`ChartAxisSide.Secondary` places them on the secondary one; vertical lines and bands also accept
`DateTime` values on a time axis. Plot regions take any combination of X and Y ranges. Both have
stable IDs for interactive scenarios. [Mixed report charts](mixed-charts.md) lists the threshold and
event combinations for latency and volume reports.

## Saved interactive pages

When a saved HTML page zooms, it re-ticks the window with the same step, explicit values, minor ticks
and spacing bounds. Thinned captions keep their grid lines, as they do natively. The page can't
re-project calendar steps, tick policies on a time axis, or grid bands, so zoom declines visibly for
those charts. A connected .NET host prepares every window natively instead. See
[interactivity](interactivity.md).
