# Chart paint and formatters

Style series with `Fill` and `StrokeStyle`. Use `ItemStyleBy<TDatum>`
when paint depends on a complete observation. Labels and tooltip text use
`DataLabelBy` and `TooltipBy` on the same series handle.
All callbacks run during `Prepare`; SVG and native PNG exports reuse the captured
scene without invoking application code or performing external I/O.

```csharp
var sales = ChartSeries.CreateBar(new ChartSeriesId("sales"), "Sales",
    ChartPoints.FromValues(62, 78, 71, 91));
sales.Fill(ChartFill.LinearGradient(new ChartPoint(0, 0), new ChartPoint(0, 1),
    new ChartGradientStop(0, ChartColor.FromHex("#8DC7F3")),
    new ChartGradientStop(1, ChartColor.FromHex("#3979C6"))));
sales.ItemStyleBy<ChartPoint>(item => item.Datum.Y >= 90
    ? new ChartItemStyle(color: ChartColor.FromHex("#CC7850"),
        stroke: new ChartStrokeStyle(width: 2, dash: new[] { 6d, 3d }))
    : null);
sales.DataLabelBy(item => item.Value?.ToString("0"));
sales.TooltipBy(item => $"{item.Category}: {item.Value:0} orders");
var chart = new Chart().XLabels("Jan", "Feb", "Mar", "Apr")
    .DataLabels(d => d.Visible(true)).Series(sales);
```

## Observation contexts and precedence

The generic datum type is the family's public observation type. Numeric series
use `ChartPoint`; bubbles use `ChartBubble`; ranges use `ChartRangeBand`;
interval bars use `ChartInterval`; hierarchies use `ChartHierarchyItem`;
Tree, Sankey and Chord nodes use `ChartNode`. Specialized financial, map,
calendar, schedule and progress families retain their corresponding typed data.
Categorical heatmaps use `ChartHeatmapCell?`, including absent cells.
The callback rejects a mismatched type when installed, even on an empty series.
Sankey/Chord links use `ChartFlowLink` and Tree branches use `ChartTreeLink`.
Configure node and link callbacks independently with the same generic method;
both remain installed. Link indexes address the authored link collection.

`Index` is the authored display observation ordinal, before sorting or clipping.
Derived histogram bins and fitted endpoints are display observations rather than
the original input samples. Aggregated marks retain aggregate presentation;
they do not borrow an arbitrary contributor's callback result.
`Series` contains immutable identity, display name, kind and semantic state;
`State` includes the effective node or flow override for relationship data.
`IsCurrent`, `IsSelected` and `IsHighlighted` describe static `ChartMarkOptions`
state. Interactive hover stays in the optional HTML adapter.

The family/theme default feeds series configuration, ordinal `Point*`
overrides, then the datum callback. Null callback fields inherit the previous
level. `ChartItemStyle.Color` chooses a solid base color; `Fill` chooses an
authored fill. Per-item fill overrides the series fill. Marker settings are
copied when a style is constructed. Bubble size continues to use its quantitative
size scale; a callback cannot replace it with a marker radius.

Keep callbacks pure and captured configuration immutable. They are evaluated once
per authored display observation for each preparation. Exceptions propagate
without installing resolved values on the authored series. Reprepare after
changing data, callbacks or themes; an existing prepared result stays detached.

## Fills and strokes

`ChartFill.LinearGradient` and `ChartFill.RadialGradient` use ordered
`ChartGradientStop` values. Coordinates are fractions of each mark's bounds;
radial radius is a fraction of its width and height. Stops include alpha.
`ChartFill.Image(rgbaImage)` stretches a detached pixel snapshot into the mark;
`ChartFill.Pattern(rgbaImage, tileWidth, tileHeight)` repeats it at a logical tile
size. Both embed their pixels in SVG and share the native PNG clipping geometry.
No image URL, file access or browser installation is required at render time.

`ChartStrokeStyle` supplies color, width, opacity and dash lengths for connected
lines, area edges, comparison stems, error bars and box outlines. For example,
`forecast.StrokeStyle(new ChartStrokeStyle(width: 2.5, dash: new[] { 7d, 4d }))`
creates a dashed forecast. Stroke style width overrides `StrokeWidth`, then the
family/theme width. Radar and polar family outlines retain their more specific
precedence. Marker outlines remain independent.

A series that holds actuals and forecast in one line changes its stroke from a
source X onward:

```csharp
demand.StrokeStyleFrom(lastActualX, new ChartStrokeStyle(dash: new[] { 6d, 5d }));
```

Each `ChartStrokeSegment` in `StrokeSegments` runs from its `FromX` (numeric or
`DateTime`) to the next one; stroke before the first uses `StrokeStyle`. Unset
color, width and dash inherit the series style, and opacity multiplies it. The
stroke is cut exactly at `FromX`, including inside a spline curve or a step
tread, so the solid and dashed pieces meet without a gap and the dash starts at
the join. Line, step-line, area, step-area and stacked-area series support
segments (area segments restyle the outline, not the fill); other kinds reject
them during preparation. Markers, fills and labels are unchanged. The legend key,
including a custom `ChartLegendKeyShape.Line` key, draws the series style
followed by the first segment's merged style (its colour, width, opacity and
dash), and a saved
interactive report keeps both pieces joined when it zooms or pans. The
[actual-and-forecast example](../ChartForgeX.Examples/StatisticalExamples.cs)
adds a widening interval band after the last actual.

## Give a theme its own character

One `VisualTheme` can make a set of charts recognisable without touching a chart.
Every setting below applies to SVG, HTML and native PNG, and round-trips through
`theme.ToJson()` and `VisualTheme.FromJson(json)`.

```csharp
var press = VisualTheme.Graphite().Configure(t => {
    t.Light.Palette = new[] { ChartColor.FromHex("#1B3A57"), ChartColor.FromHex("#B5482F"), ChartColor.FromHex("#5E7C4B") };
    t.Dark.Palette = new[] { ChartColor.FromHex("#9CC3E6"), ChartColor.FromHex("#F0937B"), ChartColor.FromHex("#B2D19C") };
    t.Typography = t.Typography.WithFamily("Georgia, serif");
    t.BarStyle = ChartBarStyle.Flat;
    t.BarRadius = 0;
    t.SeriesStrokeWidth = 1.5;
    t.SeriesStyles = new[] {
        new VisualSeriesStyle(),
        new VisualSeriesStyle(ChartFillPattern.DiagonalForward, ChartMarkerShape.Diamond, new[] { 6d, 3d }),
        new VisualSeriesStyle(ChartFillPattern.Crosshatch, ChartMarkerShape.Square, new[] { 2d, 3d })
    };
});
```

| Setting | What it changes |
| --- | --- |
| `Light.Palette`, `Dark.Palette` | Series colours per mode, in order. The other colours of a mode sit beside them on `Light` and `Dark` |
| `Typography`, or `theme.WithFontFamily(family)` | Text family and the size of every role |
| `BarStyle`, `BarRadius`, `MaximumBarWidth` | Solid, flat or segmented bars, their corners and their widest size. Gantt bars take the solid and flat styles; a segmented cap marks where a value ends, and on a Gantt bar the shading already marks progress |
| `SeriesStrokeWidth`, `MarkerRadius`, `AreaOpacity` | Line weight, marker size and area strength for all series |
| `SeriesStyles` | A fill texture, marker shape and dash per palette slot. The list repeats like the palette; slices and other per-point colours take the slot of their colour |
| `Series(kind, ...)` | Width, dash, curve, corners, markers and labels for one series kind, as described below |
| `GridStrokeWidth`, `AxisStrokeWidth`, `CardRadius`, `PlotRadius`, `CardShadowOpacity` | Lines and surfaces around the plot |
| `TitleAlignment` | Left, centred or right titles and subtitles on charts and chart grids. Override: `chart.Options.TitleAlignment`, `grid.TitleAlignment(...)` |
| `LegendPosition` | Where the legend of a chart goes. Override: `chart.Legend(l => l.Position(...))` |
| `DonutInnerRadiusRatio` | The size of a donut's hole, from 0 to below 1. Override: `chart.Pie(p => p.InnerRadiusRatio(...))` |
| `LightEffects`, `DarkEffects` | Background, glow, glass and strokes. See [visual effects](visual-effects.md) |

A setting on the series or chart wins over the theme. `SeriesStyles` comes next,
and the defaults of the series kind come after it. In a theme file the settings are
`"barStyle": "flat"`, `"titleAlignment": "center"`, `"legendPosition": "bottom"`,
`"donutInnerRadiusRatio": 0.8` and
`"seriesStyles": [{ "fillPattern": "diagonalForward", "marker": "diamond", "dash": [6, 3] }]`.

## Theme defaults per series kind

A theme can style every series of one kind, the way AG Charts `theme.overrides`
does. Set them in code with `VisualThemeBuilder.Series` inside
`VisualTheme.Configure`, or in the optional `series` object of a
`schemaVersion: 1` theme file loaded with `VisualTheme.FromJson`.
`theme.SeriesDefaults` returns independent copies keyed by kind:

```json
"series": {
  "line": {
    "strokeWidth": 3,
    "curve": "smooth",
    "dash": [6, 3],
    "marker": { "shape": "diamond", "radius": 4.5, "enabled": true, "strokeWidth": 1.5 },
    "dataLabel": { "fontSize": 11, "fontWeight": "600", "color": "#334155" }
  },
  "bar": { "cornerRadius": 10, "dataLabel": { "fontWeight": "700" } }
}
```

```csharp
var theme = VisualTheme.Graphite().Configure(builder => builder.Series(ChartSeriesKind.Line, line => {
    line.StrokeWidth = 3;
    line.Interpolation = ChartInterpolation.Smooth;
    line.Markers(markers => { markers.Shape = ChartMarkerShape.Diamond; markers.Enabled = true; });
}));
```

`marker` also takes `fill`, `stroke`, `strokeDashOffset`, an `outline` with
`color`, `width`, `opacity` and `dash`, and a custom `path`: a list of
`["moveTo", x, y]`, `["lineTo", x, y]` and `["cubicTo", x1, y1, x2, y2, x, y]`
commands between -1 and 1. `dataLabel` also takes `fontFamily`, `letterSpacing`,
`italic`, `underline`, `strikethrough`, `baseline`, `textCase`, `language`,
`colorPalette` and `variations`. `VisualTheme.ToJson` writes every one that is
set, so a saved theme loads back unchanged.

Keys are camel-case `ChartSeriesKind` names (`line`, `stepLine`, `area`,
`horizontalBar`, `rangeBar` and so on). Curves are `linear`, `smooth` or `step`;
marker shapes are the `ChartMarkerShape` names. An unknown kind, curve or shape
fails, and so does a setting the kind never draws: markers on bars, a curve on a
scatter, or a corner radius on anything other than bar, horizontal bar, range bar
and waterfall marks. Bubbles keep their size scale, so their marker radius is
rejected too. `ToJson` writes the object only when the theme has defaults, so
existing theme files and exports are unchanged.

Precedence, from highest to lowest:

1. An explicit series setting: `StrokeWidth`, `StrokeStyle` (width and dash),
   `Markers` fields, `Interpolation` or a step position, and `DataLabelStyle`
   fields. Each field wins on its own, so a series that only sets a marker radius
   still takes the theme's marker shape.
2. Explicit chart settings that already sit above the theme: chart-level
   `DataLabelStyle` fields and an authored bar corner radius.
3. The theme's defaults for the series kind.
4. The global theme: `SeriesStrokeWidth`, `MarkerRadius`, `BarRadius` and the
   typography scale.
5. The family's built-in default.

Per-kind defaults resolve once, when a chart is prepared, into a detached view of
each affected series. Renderers read ordinary series settings, so SVG, native PNG
and the HTML runtime agree. The authored series is never changed.

These defaults live in the ChartForgeX theme format rather than the generated
HtmlForgeX token document (`VisualTheme.FromPaletteJson`). That document carries
shared brand colours, typography and radii for several products; series-kind
styling is specific to ChartForgeX charts.

`ConfigurabilityExamples.cs` loads
[`series-defaults.theme.json`](../ChartForgeX.Examples/Assets/Themes/series-defaults.theme.json)
and renders `theme-series-defaults-line-*` and `theme-series-defaults-bar-*`.

## Labels and tooltip text

`ChartValueContext` exposes the scalar `Value`, category caption, series facts,
index and `Percent` where a total or declared scale has a meaningful fraction.
One is 100 percent. Compound data without one scalar reading has a null value;
use `GetDatum<TDatum>()` for its complete fields. A null formatter result retains
the existing authored label or family default; an empty label suppresses its
caption. Formatting does not enable hidden labels. Tooltip text is captured as
plain text in the SVG and its semantic metadata for the optional HTML adapter.
Specialized endpoint/statistic captions retain their distinct measured fields.

Run the examples with `--configurability-only` to write compact/wide, light/dark
SVG, PNG and HTML companions. The complete example is
[`ConfigurabilityExamples.cs`](../ChartForgeX.Examples/ConfigurabilityExamples.cs).

## Hosted and portable typography

Use `chart.Theme(VisualTheme.HtmlForgeX())` to match the system font stack in the embedded HtmlForgeX token export. The exact font depends on the platform. This preset needs no HtmlForgeX runtime. Host CSS can supply the interactive roles.

Use `VisualTheme.Graphite()` for portable files. It shares the same colours, sizes, weights and spacing and keeps the bundled Archivo family for reproducible text measurement. Both presets honour explicit font overrides. The updated export changes page backgrounds, borders and dark tooltip outlines.
