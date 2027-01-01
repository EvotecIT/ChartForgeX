# Browser data charts

`HtmlDataChartAssets.ScriptFile` emits a standalone, content-addressed browser renderer. Load it when a reader first opens a data chart. It includes the native Graphite surface policy and palette and has no runtime package dependencies.

This entry point serves hosts that obtain raw numeric data in the browser, such as a grid selection or a pivot result. Charts authored in .NET use the prepared chart interaction adapter.

```csharp
var asset = HtmlDataChartAssets.ScriptFile;
File.WriteAllText(asset.FileName, asset.Content);
```

```html
<button id="update-chart">Show next period</button>
<button id="close-chart">Close chart</button>
<div id="chart"></div>
```

```javascript
const lifetime = new AbortController();
const data = {
  type: "column",
  label: "Orders by region",
  categories: [{ id: "north", label: "North" }, { id: "south", label: "South" }],
  series: [{ id: "orders", name: "Orders", values: [12, 8] }]
};
const chart = ChartForgeXRenderer.create(document.getElementById("chart"), data, {
  signal: lifetime.signal,
  onSelect(mark) { console.log(mark.categoryId, mark.seriesId, mark.value); }
});
document.getElementById("update-chart").addEventListener("click", () => {
  data.series[0].values = [13, 9];
  chart.update(data);
}, { signal: lifetime.signal });
document.getElementById("close-chart").addEventListener("click", () => {
  lifetime.abort(); // Equivalent to chart.destroy().
}, { once: true });
```

## Data contract

The supported types are `line`, `area`, `stacked-area`, `scatter`, `bar` (horizontal), `column`, `stacked` (vertical), `win-loss`, `bullet`, `donut`, `gauge`, `state-timeline` and `heatmap`. Bullet accepts a measure series and an optional target series. Win/loss draws the sign and returns the original numeric value when selected.

Lines, areas and stacked areas take an optional `step` of `start`, `middle` or `end`, which joins each pair of values with a horizontal and a vertical run instead of a straight segment, changing value at the earlier value, halfway between them or at the later value, as `ChartStepPosition` does. As in the native drawing, a series' first start step and last end step also draw the outer run the steps leave out, half the neighbouring interval long and kept inside the plot. A stacked area stacks each category's values in series order, positive values up from zero and negative values down from it, as stacked columns do; a series without a value at a category leaves the stack there to the others and breaks its own area.

```javascript
const chart = ChartForgeXRenderer.create(host, {
  type: "stacked-area", step: "end", label: "Open incidents",
  categories: [{ id: "mon", label: "Mon" }, { id: "tue", label: "Tue" }, { id: "wed", label: "Wed" }],
  series: [{ id: "p1", name: "P1", values: [2, 3, null] }, { id: "p2", name: "P2", values: [5, 4, 6] }]
});
```

A scatter takes numbers on both axes. Each series has its own `x` and `values`, one of each per point, and no `categories`:

```javascript
const chart = ChartForgeXRenderer.create(host, {
  type: "scatter", label: "Latency by payload",
  series: [{ id: "eu", name: "Europe", x: [1.2, 3.4, 8], values: [21, 25, 48], labels: ["web-01", "web-02", "web-03"] }]
});
```

`x` needs a finite number per point; a `null` value leaves the point out. Optional `ids` name the points across updates (without them a point is named by its place in the series), `labels` are shown instead of `x` in tooltips and accessible names, and `texts` replace the plain number of the value. Both axes fit the data on clean steps and don't start at zero; one over time ends just beyond its first and last point, or half a minute around a single instant. Points that share little room lose their surface ring, by the rule native scatters use, so a crowd stays readable; the ring takes `--cfx-color-surface`. Scatters take `valueTicks`, `valueLabels` and `references`. They change with `update`, `replaceSeries` and [`append`](#live-windows). Readers can [zoom into an area](#part-of-a-chart).

A scatter also takes `xTitle` and `valueTitle`, the same ticks across as up (`xTicks`, `xLabels`), `xDomain` and `valueDomain` as `[low, high]` when the axes end somewhere other than their data (points outside aren't drawn; `replaceSeries` keeps these ends, and for a .NET chart each end you set, while the others follow the new points), `formatX(value, step)` and `formatValue(value, step)` for ticks of a zoomed axis, and a `clock` (`{}` for UTC) when `x` holds instants in Unix milliseconds. A series takes a `radius` and `tooltips`, which stand in place of a point's x and value when it is hovered.

A donut takes one series of nonnegative values, one per category; each category is a slice and a legend entry, and the total sits in the centre. A gauge takes one category, a value series and an optional target series, plus optional `minimum` (default 0) and `maximum` (default the larger of 1 and the values). Its arc and hole follow the native gauge and donut defaults.

A state timeline draws each series as a lane over the categories, which are periods. It needs `states`, up to 32 of `{ id, label, color? }`, and each value is a state index or `null` for no data. Consecutive periods in one state form one mark, named by its first period. Without a `color`, state `n` uses `--cfx-state-n`, then the palette; colours must be hexadecimal.

```javascript
const chart = ChartForgeXRenderer.create(host, {
  type: "state-timeline", label: "Site health",
  states: [{ id: "up", label: "Up", color: ChartColor.FromHex("#2f9e44") }, { id: "down", label: "Down", color: ChartColor.FromHex("#d6336c") }],
  categories: hours,                                  // [{ id, label, instant }]
  series: [{ id: "dc1", name: "DC1", values: [0, 0, 1] }]
});
```

A heatmap draws rows of cells over labelled columns, one state per cell, with a tooltip and a link each. It's the shape of a monitoring report: hundreds of targets, a cell a day.

```javascript
const chart = ChartForgeXRenderer.create(host, {
  type: "heatmap", label: "Availability",
  columns: ["Nov 1", "Nov 2", "Nov 3"],
  states: [{ id: "up", label: "Up", color: "#2f9e44" }, { id: "down", label: "Down", color: "#e03131", pattern: "cross-hatched" }],
  rows: [{ id: "dc1", name: "DC1", group: "Site 0", cells: [0, 1, null], tooltips: ["99%", "12%", null], links: ["/dc1", "/dc1", null] }]
});
```

A heatmap takes up to 1,000 `columns` (labels), up to 5,000 `rows` with unique ids, at most 250,000 cells in all, and 1 to 64 `states`. Links can't contain control characters. A state has a hexadecimal `color` and optional `line` colour, `fill` and `outline` opacities, and a `pattern` of `hatched`, `cross-hatched` or `outlined`, painted as the native state marks are. Each cell is a state index or `null`. Optional per-cell `tooltips`, `links` and `texts` are strings or `null`; links must be `http`, `https`, `mailto` or relative. Rows with a `group` get a group heading. A state's optional `paint` of `{ fill, outline, line }` replaces its colour and opacities with colour expressions, such as `color-mix(in srgb, var(--cfx-auto-color-outcome-pass-fill, #1D8A52) 38%, transparent)`. `gap`, `radius`, `latest` (keep the newest columns when the host is narrow), `columnLabels`, `rowLabels` and `legend` (how many states the legend lists) follow the native heatmap options.

Each cell is named by its row, column, state and tooltip, as its `<title>` and accessible name. Linked cells are links in one keyboard stop: arrow keys move through the grid, and Enter follows the link. Heatmaps have no `onSelect`, `append` or `replaceSeries`.

Any chart takes an optional `paint` of `{ text, muted, grid, series }`: colours or colour expressions for titles and legends, axis labels, grid lines and each series. Expressions may use `var()`, `color-mix()`, `rgb()`, `hsl()`, `oklch()` and `oklab()`; they are written as presentation attributes, so no style attribute is needed.

Each category has a unique nonempty `id` and a visible `label`. Each series has a unique nonempty `id`, a visible `name` and exactly one finite number or `null` per category. A series may add `texts`, one string or `null` per category, which its mark titles show in place of the plain number, and a line, area, stacked-area, column, bar or stacked chart may add `valueTicks`, two to twenty-one increasing numbers its value axis is drawn on (without them it draws clean steps such as 0, 20, 40 that cover the data), and `valueLabels`, one string per value tick from the lowest to the highest. A chart written as data carries the clean ticks its native drawing ends its value axis on. Texts and labels describe the values as given, so a later `update` or `append` draws plain numbers again. Null observations leave gaps in lines and areas. Zero observations retain zero ink and have a separate pointer target when selection is enabled. Strings are limited to 2,000 characters (a `description` to 1,000,000, since a generated one names every row), series to 32 and categories to 10,000, except in [long lines and scatters](#long-lines-and-scatters). Sparse arrays and numeric domains whose span overflows are rejected.

For line, area and stacked-area charts, optional category `instant` fields, as ISO date strings or milliseconds since 1970, give proportional time spacing. Milliseconds spare a long series the parsing. Every category must then have a valid instant, strictly increasing in the supplied order. Other chart types use category bands. Lines, areas, stacked areas and columns also take `references`, up to 16 of `{ value, to?, label?, showLabel?, paint?, opacity? }`: a limit at `value`, or a band from `value` to `to`. With `showLabel: false` the label only names the limit for assistive technology. The value axis always reaches them.

`compact: true` omits headings, legends and axes for chart cells.

### Long lines and scatters

Lines, areas and stacked areas take up to 250,000 categories, and scatters up to 250,000 points a series, with at most 1,000,000 values in all: ten series of 100,000, for example. Other types draw an element per value and keep the limit of 10,000 categories. `TryRenderData` accepts lines and areas up to the same size. `append` counts against the same limits, so give a feed a `maximum` or `span`.

A line or area with more observations than the plot has room for draws one shape per series instead of an element per observation, so its element count follows the width of the drawing and not the length of the data. Once it holds more than two samples per pixel, each device pixel column keeps its first, last, lowest and highest sample and both sides of every gap, so a single spike or a missing sample never vanishes. A stacked area keeps the same samples for every series, so neighbouring areas still share their boundary. Zooming samples the full data again for the period on show. A scatter that is crowded or has more than 500 points draws one shape per series too, leaving out points another covers in the same device pixel.

Only the drawing is reduced. Tooltips, hover values, `onSelect`, `selection()` and the accessible names report the values as given, and each observation is still reachable: a click selects the nearest one, and the arrow keys, Home and End read them one by one through a single mark that moves. A scatter is read by series, then from left to right. The observation under the pointer is found in an ordered index, not by looking at every point.

Measured on 27 December 2026 on an Apple M5 Max in headless Chromium at 1200 by 360 pixels, with other work running on the machine. Each number is the median of five pages. *Drawn* is `create` and two animation frames, so 33 ms is the least it can be; the other columns are script time for one pointer move, one arrow key and one `append` to a full window.

| Chart | Drawn | `create` alone | Pointer move | Arrow key | `append` |
| --- | ---: | ---: | ---: | ---: | ---: |
| Line, 10,000 samples | 33 ms | 13 ms | 0.1 ms | 1.2 ms | 0.8 ms |
| Line, 100,000 samples | 44 ms | 36 ms | 0.2 ms | 2.8 ms | 3.0 ms |
| Four lines, 100,000 samples each | 59 ms | 46 ms | 0.3 ms | 8.3 ms | 7.1 ms |
| Three stacked areas, 100,000 samples each | 75 ms | 57 ms | 0.3 ms | 12.5 ms | 10.7 ms |
| Scatter, 10,000 points | 33 ms | 13 ms | 0.1 ms | 1.9 ms | |
| Scatter, 100,000 points | 50 ms | 37 ms | 0.1 ms | 10.1 ms | |

Zooming redraws from the full data: at 100,000 points a scatter takes about 13 ms of script for half of each axis and 7 ms for a tenth.

Selection supports click, Enter and Space. Arrow keys, Home and End move between marks. Stable category and series IDs preserve focus across updates. If a focused mark disappears, focus moves to the first remaining mark of its series, then the first mark, or the empty drawing. The selected mark keeps an outline across redraws. `onSelect` receives an immutable `{ categoryId, seriesId, value }` record; for a scatter `categoryId` is the point's id and the record adds its `x`.

## Charts written as their data

`HtmlChartRenderer.TryRenderData(chart, options, scope, out html)` writes a .NET chart as its data instead of as drawings. The fragment is one `<div class="chartforgex-data" role="figure">` with the chart's accessible name, a reserved height and the inert `<script type="application/json" data-cfx-chart-data>` block that `RenderWidths` writes for tables, with a `d` member that says how to draw it. The browser draws it at the width of its host, so one page carries the data once instead of three drawings. A 200-row, 30-column heatmap with a tooltip and a link in every cell is about 43 KB (8 KB gzipped) as data, against about 4.7 MB (330 KB gzipped) as a width set.

```csharp
var renderer = new HtmlChartRenderer { Nonce = nonce };
var options = new HtmlWidthSetOptions { IncludeData = true, Hover = true };
var html = renderer.TryRenderData(chart, options, "availability", out var data)
    ? data
    : renderer.RenderWidths(chart, options, "availability");
```

It covers categorical heatmaps (`HeatmapCategoryRow`), state timelines (`StateTimelineLane`) with their nested group headers, summaries, state patterns and legend, and line, step-line, area, step-area, stacked-area, column, stacked column and horizontal bar charts whose series share one kind and one value axis. It also covers [scatters](#net-scatters). Lines, areas and stacked areas may use a time axis; the others need one category per position. Columns stacked by `Bars.Mode` draw stacked. Step lines and step areas, and lines, areas and stacked areas set to `ChartInterpolation.Step`, draw with their `StepPosition`; a step line and a line that steps at the same position can share a chart. Each series is judged as the native drawing resolves it: an authored curve, step position or dash, else the theme's defaults for its kind (`VisualThemeBuilder.Series`, or `curve` and `dash` in a theme file), so a theme that makes lines smooth keeps the width set and one that makes them step draws stepped. A stacked area draws one stacked-area group, stacked in series order with positive and negative values on their own sides of zero, as `ToSvg` and the width set draw it. `CanRenderData(chart)` returns false, and `TryRenderData` writes nothing, for every other chart, and for charts with a subtitle, mark options, item styles or point colours, for series charts with visible data labels, a tooltip formatter, hidden axes or grid, a sparkline or a legend that is custom, per point or leaves out some series, and for charts with annotations other than horizontal limits and bands on lines, areas and columns, plot regions, additional value axes, a reversed axis, a logarithmic category axis or one with set bounds, a logarithmic value axis or one with set bounds (a zero minimum is fine while no value is negative), smooth lines, series that step at different positions or a mix of straight and stepped series, dashed or restyled strokes, ordinal or session time spacing, normalized stacks, more than one stacked-area group, a `Gap` or `Zero` stacked-area missing-data policy with a missing value, horizontal bars stacked by `Bars.Mode`, a name, title, series, row, state, category label, tooltip or link longer than 2,000 characters, links with control characters, line breaks the data doesn't mark, samples one line skips between rows another line has, samples a series lists out of row order, time samples between two milliseconds, more than 32 series, 10,000 categories (250,000 for lines and areas) or 1,000,000 values, heatmaps with point colours, grouped axes, more than 5,000 rows, 1,000 columns, 250,000 cells, no state or more than 64 states, numeric heatmaps, and state timelines with an initially collapsed group, authored axis labels, a culture whose dates or times aren't numeric and 24-hour, an annotation, more than 1,000 lanes or 20,000 periods. `TryRenderData` also writes nothing for a series chart or timeline with more rows than `MaxRows`, so the browser never draws part of a chart.

### One form for every width

A chart in a drawer or a resizable panel doesn't need a drawing per width. Write it as its data where `TryRenderData` accepts it, and as one responsive drawing, which the browser fits between two widths, where it doesn't:

```csharp
var html = renderer.TryRenderData(chart, options, scope, out var data)
    ? data
    : new HtmlResponsiveChartRenderer { IncludeSeriesData = false, Nonce = nonce }.RenderFragment(chart, 240, 1600);
```

`RenderWidths` stays the choice for pages without scripts, such as email. Time to write one chart, allocations and size, measured by `ReportWriteBudgetTests` on 22 December 2026 on an Apple M5 Max. Other work was running, so each time is the lowest median of four runs:

| Chart | Three widths | One responsive drawing | As data |
| --- | --- | --- | --- |
| Two lines, 96 samples | 9.5 ms, 8.8 MiB, 31 KB | 4.9 ms, 5.4 MiB, 212 KB | 1.0 ms, 1.0 MiB, 15 KB |
| Two lines with a limit | 12.7 ms, 9.6 MiB, 33 KB | 7.8 ms, 6.0 MiB, 213 KB | 1.1 ms, 1.0 MiB, 15 KB |
| State timeline, 8 lanes | 20.9 ms, 20.3 MiB, 204 KB | 9.7 ms, 7.2 MiB, 153 KB | 0.9 ms, 0.9 MiB, 16 KB |
| State timeline, 60 lanes | 36.6 ms, 78.7 MiB, 510 KB | 23.4 ms, 44.4 MiB, 716 KB | 1.5 ms, 3.7 MiB, 23 KB |
| Donut | 9.6 ms, 13.9 MiB, 150 KB | 4.2 ms, 3.0 MiB, 85 KB | not covered |

The budget is that the single form takes at most half the time of the three widths, and that a chart written as data is at most half their size.

### .NET scatters

A chart of scatter series alone is drawn from its data with the axes of its native drawing: the same ends, ticks, captions, axis titles and units, minimum and maximum, horizontal limits and bands, series colours and radii, and the same rule for leaving out the rings of crowded points. The horizontal axis holds numbers or instants; over time the browser picks round times for the width it has. Point labels, tooltips and observation ids (when every point of the series has one) go with their points, and `TooltipFormatter` and label formatters run once, while the block is written. A series holds up to 250,000 points and a chart 1,000,000. Values with a few decimals pack into about three characters a point, values with every digit of a double into about 37. The tables of a scatter have a row for each x.

`CanRenderData` returns false when any of these would look different, so the page keeps the width set:

- series of another kind beside the scatter, more than 32 series, or no points;
- markers with a shape, fill or outline of their own, a radius of zero or above 100, points with their own marker, colour or pattern, value-mapped colours, item styles, mark options, semantic roles or series states;
- visible data labels, tooltips that suppress one point's, labels or tooltips longer than 1,800 characters, and labels or tooltips on a decimated series;
- a secondary or additional axis, one that is hidden, reversed, logarithmic or crossed elsewhere, named positions along x, and authored grid styles, axis lines, minor ticks, tick spacing, caption density, angles or groups;
- over time: authored tick formats, tick counts or spacing, ordinal or session time, and instants between two milliseconds;
- a subtitle, a hidden grid, sparklines, marks drawn outside the plot, custom legend items, a legend per point or one that leaves out a series, plot regions, and annotations other than horizontal limits and bands.

With `RangeNavigation` readers can zoom, unless the value axis has authored labels or either axis has a format that no number rule can continue for other ticks, such as one that returns words. Such a chart is still drawn from its data.

### Loading and drawing

The page loads `HtmlChartDataAssets.ReaderScriptFile` and then `HtmlDataChartAssets.ScriptFile`, as files or with the page's nonce; neither needs inline styles, `eval` or a request to the server, so pages opened from `file://` draw too. When the document is ready the renderer draws every `.chartforgex-data` element, and it watches the document, so a chart added later (a template, a deferred region) is drawn and one removed is released. `ChartForgeXRenderer.mount(scope)` draws the data charts in a scope that aren't drawn yet and returns how many it drew; it skips elements outside the document. The scope can be in another document of the page, such as a frame the page fills and prints from; the charts are drawn into that document. `unmount(scope)` releases them. Calling either again changes nothing.

The drawing comes from the data, so it follows the chart's palette, state colours and patterns, heatmap gap, radius and column window, and titles, but not every native layout rule or font measurement. Value ticks and mark titles use the chart's value format, so units, percentages and durations read as in the width set. Its paints are those of the width set: with `ThemeMode.Auto` the fragment carries the same scoped theme properties, and cells, series, text and grid lines are painted with the same `var(--cfx-auto-…)` and `color-mix()` expressions, so the drawing follows `prefers-color-scheme` and the page's shared `--hfx-*` colour roles. Light and Dark charts carry literal colours. `CfxEnhance.data(element)` reads the block of a data chart as it reads a width set's, so tables built from it keep working; a heatmap reads as a table of its rows, with one column per period and the state of each cell. Without scripts the element stays empty.

Set `HtmlWidthSetOptions.Hover` to show the same [hover values as a width set](enhance.md#values-on-script-free-width-sets) on a data-rendered line, area or stacked-area chart, straight or stepped, including time axes, or on a scatter. A stacked area shows each series' own value, not its running total. Load `HtmlChartDataAssets.Files()` (the reader, hover script and stylesheet) and `HtmlDataChartAssets.ScriptFile`. Pointer and keyboard navigation read the series at the nearest sample, with the chart's formatting and gap labels. A scatter shows the nearest point within reach, with a ring around it, whether .NET or the page made it. The hover runtime follows the current SVG when the host resizes or the accepted data changes. It uses SVG presentation attributes and the shared stylesheet under the same CSP as width-set hover. When mounting charts inside a same-origin frame, include the hover stylesheet in that frame to style the chart's guide and focus ring.

## Layout and lifetime

The renderer measures its host and redraws through `ResizeObserver`. Category band fill, grouped gaps, bar caps, stack separators, palette, line width, marker radius and area opacity come from native ChartForgeX policy when the asset is emitted. Browser conformance tests compare slot bounds against native layout across narrow and wide hosts.

`update` validates a complete descriptor before replacing the accepted drawing. `replaceSeries(series)` replaces one series by id, or adds it, and validates the resulting chart like `update`. Host-authored siblings remain in place. Creating another controller for the same host disposes the prior drawing. `destroy` is idempotent and releases the observer, pending animation frame, event listeners and owned SVG. Updates after disposal throw.

## Live windows

`append({ categories, values }, { maximum, span })` adds periods to the accepted chart, with one value per new category for each series named in `values` (other series get `null`). `maximum` keeps at most that many periods. `span` drops periods whose instant is more than `span` milliseconds older than the newest one. Using `span` requires unique category IDs and strictly increasing instants across the existing window and the new periods. It validates incoming categories and readings before trimming. With both limits, the stricter one wins. The oldest periods leave first, so the window and its DOM stay bounded.

```javascript
const chart = ChartForgeXRenderer.create(host, latency, { onSelect: showDetails });
feed.onmessage = event => {
  const sample = JSON.parse(event.data);          // { at, dc1, dc2 }
  chart.append({
    categories: [{ id: sample.at, label: sample.at.slice(11, 19), instant: sample.at }],
    values: { dc1: [sample.dc1], dc2: [sample.dc2] }
  }, { maximum: 1000, span: 15 * 60 * 1000 });
};
```

A scatter takes `append({ points }, { maximum, span })`, where `points` holds the new points of any of its series by series id, written as in the chart. Give the series of a .NET chart a `ChartSeriesId` so the page knows their ids. `maximum` counts the points of each series. `span` needs a `clock` and is measured from the newest point of all series. Over time the points with the earliest `x` leave first, even when they arrived late; over numbers, those that came first. Points without ids keep the name they started with (`"0"`, `"1"` and so on) as the window moves, so a selection stays on its point; replacing them later goes on counting, so the old names don't pass to new points. A series has `ids` for all of its points or for none, and a new point can't take the id of one that leaves with the same append or `batch`. Points keep their labels, texts and tooltips, new ones without them show plain numbers, and the axes follow the points except at the ends you chose.

```javascript
chart.append({ points: {
  warsaw: { x: [Date.now()], values: [21.4], texts: ["21.4 ms"] }
} }, { maximum: 5000 });
```

The window can be written with the chart, so the page only sends new values. `ChartForgeXRenderer.get(element)` returns the chart drawn in a `.chartforgex-data` element, or `null`:

```csharp
var options = new HtmlWidthSetOptions()
    .LiveMaximumPoints(5000).LiveMaximumAge(TimeSpan.FromMinutes(15))
    .RangeNavigation().RangeGroup("servers").Hover();
```

```javascript
ChartForgeXRenderer.get(document.querySelector("#latency .chartforgex-data")).append(period);
```

In a page's own `create` call the same settings are `live: { maximum, span }` and `range: { group, label }`. A second argument to `append` replaces the written window for that call.

Marks keep their category and series IDs (`data-cfx-category`, `data-cfx-series`) as the window moves, so selection, keyboard focus and the roving tab stop follow the same observation across commits:

- A selected mark stays selected while its period is in the window; `selection()` returns its `{ categoryId, seriesId, value }` with the current value, or `null`. When the period leaves the window the selection is released without calling `onSelect`.
- A focused mark keeps focus. When its period leaves, focus moves to the first remaining mark of the same series, then to the first mark, then to the empty drawing.
- The mark holding the tab stop keeps it while focus is elsewhere on the page, with the same fallback. If an update leaves no marks, the drawing keeps the tab stop until marks return.

`batch(callback)` runs several `update`, `append` and `replaceSeries` calls in a synchronous callback and draws the result once. Each change is validated as it is made. If a change throws, the callback can catch the error and continue with the last valid change. Nested batches join the outer one. If an error leaves the outer callback, the batch discards all its changes and propagates the error.

```javascript
chart.batch(live => {
  for (const sample of samples) live.append(toPeriod(sample), { maximum: 1000 });
  live.replaceSeries({ id: "target", name: "Target", values: targets });
});
```

A dense line or area takes new values in its existing elements: `append` and `replaceSeries` check only what they add, and the drawing, its focus and a gesture in progress stay. Smaller charts and other types draw a fresh SVG. Listeners belong to the host in both cases, so listener and node counts do not grow with the number of updates. A hover readout under a resting pointer follows the new values.

### Sustained-update measurement

`DataRendererSoakBrowserTests` (`Category=Performance`, Chromium) appends one period per update to a two-series line holding 5,000 periods per series, with a selected and a focused observation. An update is the `append` call plus the style and layout it forces. Every 300 updates it checks the tab stop, focus and selection, then selects the newest observation. Heap, DOM node and listener counts come from the Chromium protocol after a forced collection. By default it runs 3,000 updates back to back; `CFX_SOAK_REALTIME=1` paces them at five per second (10 minutes), `CFX_SOAK_UPDATES` changes the count and `CFX_SOAK_OUTPUT` keeps the JSON result.

```powershell
$env:HFX_TEST_ENABLE_PLAYWRIGHT = '1'; $env:CFX_SOAK_REALTIME = '1'
dotnet test ./ChartForgeX.Tests -c Release --filter "FullyQualifiedName~DataRendererSoakBrowserTests" --logger "console;verbosity=detailed"
```

The budgets are an update p95 of 16 ms, at most one task over 50 ms per 1,000 updates, at most 2,000 DOM nodes, no added listeners and a heap that ends within 1.5 times its start.

Measured on 21 and 23 December 2026 on an Apple M5 Max with .NET 10 and headless Chromium, with other work running on the machine. *Before* drew an element per observation and a fresh SVG per update.

| Run | Updates | Median | p95 | Max | Tasks over 50 ms | JS heap start → end | DOM nodes |
| --- | ---: | ---: | ---: | ---: | ---: | --- | ---: |
| Before | 40 | 48.3 ms | 67.6 ms | 92.1 ms | 24 | | 40,077 |
| Back to back | 3,000 | 1.5 ms | 1.8 ms | 6.5 ms | 0 | 2.33 → 2.66 MiB | 409 |
| Five per second for 10 minutes | 3,000 | 1.7 ms | 2.1 ms | 5.1 ms | 0 | 2.34 → 2.62 MiB | 409 |
| Five per second for 30 minutes | 9,000 | 1.9 ms | 4.7 ms | 7.1 ms | 0 | 2.34 → 2.63 MiB | 409 |

## Part of a chart

### A period

A line, area, stacked area or state timeline over time can show part of its period. Set `RangeNavigation` in `HtmlWidthSetOptions`, or `range: true` in `create`:

- Drag across the plot to zoom into that period. Escape cancels the drag.
- With the chart focused, `+` and `-` zoom, Shift with the left or right arrow moves, and `0` returns to all of it.
- A **Reset range** button is on the chart while it is zoomed; a double-click does the same. `ChartLabels.ResetRange` translates it.

Charts with the same `RangeGroup` (`range: { group }`) always show the same period, whichever one the reader used, and a chart added later joins at that period. The value axis keeps its scale, so periods compare directly. Values that arrive meanwhile leave the reader's period alone; when it has slid out of the window, the charts return to all of it.

`range()` returns `{ from, to }` as ISO instants, or `null` for all of it, and `setRange({ from, to } | null)` changes it. Each change raises a bubbling `cfxrange` event whose detail is `{ from, to, group, linked }`; `linked` is true on the charts that followed. Interactive charts prepared in .NET link among themselves through `Interaction.GroupName` and `ChartInteractionFeatures.SynchronizedCharts`; use `cfxrange` and `setRange` to join the two kinds on one page.

### An area of a scatter

The same options, controls and calls zoom a scatter, on both axes:

- Drag over an area to zoom into it. A drag that runs along one axis zooms that axis and leaves the other as it is. Escape cancels the drag.
- `+` and `-` zoom both axes about the point being read, or the middle; Shift with an arrow moves in its direction.
- `0`, a double-click or **Reset range** returns to the whole chart.

Every zoom draws from the full data: the axes get clean ticks with the decimals their step needs, points spread out regain their rings, and hover, selection, arrow keys and accessible names cover the points in view with their values as given. A selected point outside the view stays selected.

`range()` returns `{ from, to, low, high }`: the ends of x and of the value axis as numbers, with `from` and `to` as ISO instants when x is time. `setRange` takes the same, and a pair left out shows that whole axis:

```javascript
const chart = ChartForgeXRenderer.create(host, data, { range: true });
chart.setRange({ from: 10, to: 20, low: 40, high: 90 });
chart.setRange({ low: 40, high: 90 }); // All of x.
chart.setRange(null);
```

An area isn't a period, so a scatter never joins a range group: its `RangeGroup` is ignored, and its `cfxrange` events have `group: null` and `linked: false`.

Set `--cfx-color-text`, `--cfx-color-border`, `--cfx-color-surface` (scatter rings) and `--cfx-series-1` through `--cfx-series-32` on the host to inherit a page's theme. Labels are inserted as text. Titles expose complete labels when the axis or legend shortens them.

While the reader uses forced colours, such as Windows High Contrast, every series, category and state gets a texture or a dash in the order native drawings use, and the chart draws itself again when the reader switches the mode.

The resources under `Assets/cfx-renderer.*.js` are the parts of one template. Distribute the resolved `Script` or `ScriptFile` output so the browser receives the native policy from the same package version.
