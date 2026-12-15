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

The supported types are `line`, `area`, `stacked-area`, `bar` (horizontal), `column`, `stacked` (vertical), `win-loss`, `bullet`, `donut`, `gauge`, `state-timeline` and `heatmap`. Bullet accepts a measure series and an optional target series. Win/loss draws the sign and returns the original numeric value when selected.

Lines, areas and stacked areas take an optional `step` of `start`, `middle` or `end`, which joins each pair of values with a horizontal and a vertical run instead of a straight segment, changing value at the earlier value, halfway between them or at the later value, as `ChartStepPosition` does. As in the native drawing, a series' first start step and last end step also draw the outer run the steps leave out, half the neighbouring interval long and kept inside the plot. A stacked area stacks each category's values in series order, positive values up from zero and negative values down from it, as stacked columns do; a series without a value at a category leaves the stack there to the others and breaks its own area.

```javascript
const chart = ChartForgeXRenderer.create(host, {
  type: "stacked-area", step: "end", label: "Open incidents",
  categories: [{ id: "mon", label: "Mon" }, { id: "tue", label: "Tue" }, { id: "wed", label: "Wed" }],
  series: [{ id: "p1", name: "P1", values: [2, 3, null] }, { id: "p2", name: "P2", values: [5, 4, 6] }]
});
```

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

Each category has a unique nonempty `id` and a visible `label`. Each series has a unique nonempty `id`, a visible `name` and exactly one finite number or `null` per category. A series may add `texts`, one string or `null` per category, which its mark titles show in place of the plain number, and a line, area, stacked-area, column, bar or stacked chart may add `valueTicks`, two to twenty-one increasing numbers its value axis is drawn on (without them it draws five even steps over the data), and `valueLabels`, one string per value tick from the lowest to the highest. A chart written as data carries the clean ticks its native drawing ends its value axis on. Texts and labels describe the values as given, so a later `update` or `append` draws plain numbers again. Null observations leave gaps in lines and areas. Zero observations retain zero ink and have a separate pointer target when selection is enabled. Strings are limited to 2,000 characters (a `description` to 1,000,000, since a generated one names every row), categories to 10,000 and series to 32. Sparse arrays and numeric domains whose span overflows are rejected.

For line, area and stacked-area charts, optional ISO date strings in category `instant` fields give proportional time spacing. Every category must then have a valid instant, strictly increasing in the supplied order. Other chart types use category bands. `compact: true` omits headings, legends and axes for chart cells.

Selection supports click, Enter and Space. Arrow keys, Home and End move between marks. Stable category and series IDs preserve focus across updates. If a focused mark disappears, focus moves to the first remaining mark of its series, then the first mark, or the empty drawing. The selected mark keeps an outline across redraws. `onSelect` receives an immutable `{ categoryId, seriesId, value }` record.

## Charts written as their data

`HtmlChartRenderer.TryRenderData(chart, options, scope, out html)` writes a .NET chart as its data instead of as drawings. The fragment is one `<div class="chartforgex-data" role="figure">` with the chart's accessible name, a reserved height and the inert `<script type="application/json" data-cfx-chart-data>` block that `RenderWidths` writes for tables, with a `d` member that says how to draw it. The browser draws it at the width of its host, so one page carries the data once instead of three drawings. A 200-row, 30-column heatmap with a tooltip and a link in every cell is about 43 KB (8 KB gzipped) as data, against about 4.7 MB (330 KB gzipped) as a width set.

```csharp
var renderer = new HtmlChartRenderer { Nonce = nonce };
var options = new HtmlWidthSetOptions { IncludeData = true, Hover = true };
var html = renderer.TryRenderData(chart, options, "availability", out var data)
    ? data
    : renderer.RenderWidths(chart, options, "availability");
```

It covers categorical heatmaps (`AddHeatmapCategoryRow`) and line, step-line, area, step-area, stacked-area, column, stacked column and horizontal bar charts whose series share one kind and one value axis. Lines, areas and stacked areas may use a time axis; the others need one category per position. Columns stacked by `Bars.Mode` draw stacked. Step lines and step areas, and lines, areas and stacked areas set to `ChartInterpolation.Step`, draw with their `StepPosition`; a step line and a line that steps at the same position can share a chart. Each series is judged as the native drawing resolves it: an authored curve, step position or dash, else the theme's defaults for its kind (`VisualThemeBuilder.Series`, or `curve` and `dash` in a theme file), so a theme that makes lines smooth keeps the width set and one that makes them step draws stepped. A stacked area draws one stacked-area group, stacked in series order with positive and negative values on their own sides of zero, as `ToSvg` and the width set draw it. `CanRenderData(chart)` returns false, and `TryRenderData` writes nothing, for every other chart, and for charts with mark options, item styles or point colours, annotations, plot regions, additional value axes, a reversed axis, a logarithmic category axis or one with set bounds, a logarithmic value axis or one with set bounds (a zero minimum is fine while no value is negative), smooth lines, series that step at different positions or a mix of straight and stepped series, dashed or restyled strokes, ordinal or session time spacing, normalized stacks, more than one stacked-area group, a `Gap` or `Zero` stacked-area missing-data policy with a missing value, horizontal bars stacked by `Bars.Mode`, a name, title, series, row, state, category label, tooltip or link longer than 2,000 characters, links with control characters, line breaks the data doesn't mark, samples one line skips between rows another line has, samples a series lists out of row order, time samples less than a millisecond apart, more than 32 series or 10,000 categories, heatmaps with point colours, grouped axes, more than 5,000 rows, 1,000 columns, 250,000 cells, no state or more than 64 states, and numeric heatmaps. `TryRenderData` also writes nothing for a series chart with more rows than `MaxRows`, so the browser never draws part of a chart. Those pages use `RenderWidths`.

The page loads `HtmlChartDataAssets.ReaderScriptFile` and then `HtmlDataChartAssets.ScriptFile`, as files or with the page's nonce; neither needs inline styles, `eval` or a request to the server, so pages opened from `file://` draw too. When the document is ready the renderer draws every `.chartforgex-data` element, and it watches the document, so a chart added later (a template, a deferred region) is drawn and one removed is released. `ChartForgeXRenderer.mount(scope)` draws the data charts in a scope that aren't drawn yet and returns how many it drew; it skips elements outside the document. The scope can be in another document of the page, such as a frame the page fills and prints from; the charts are drawn into that document. `unmount(scope)` releases them. Calling either again changes nothing.

The drawing comes from the data, so it follows the chart's palette, state colours and patterns, heatmap gap, radius and column window, and titles, but not every native layout rule or font measurement. Value ticks and mark titles use the chart's value format, so units, percentages and durations read as in the width set. Its paints are those of the width set: with `ThemeMode.Auto` the fragment carries the same scoped theme properties, and cells, series, text and grid lines are painted with the same `var(--cfx-auto-…)` and `color-mix()` expressions, so the drawing follows `prefers-color-scheme` and the page's shared `--hfx-*` colour roles. Light and Dark charts carry literal colours. `CfxEnhance.data(element)` reads the block of a data chart as it reads a width set's, so tables built from it keep working; a heatmap reads as a table of its rows, with one column per period and the state of each cell. Without scripts the element stays empty.

Set `HtmlWidthSetOptions.Hover` to show the same [hover values as a width set](enhance.md#values-on-script-free-width-sets) on a data-rendered line, area or stacked-area chart, straight or stepped, including time axes. A stacked area shows each series' own value, not its running total. Load `HtmlChartDataAssets.Files()` (the reader, hover script and stylesheet) and `HtmlDataChartAssets.ScriptFile`. Pointer and keyboard navigation read the series at the nearest sample, with the chart's formatting and gap labels. The hover runtime follows the current SVG when the host resizes or the accepted data changes. It uses SVG presentation attributes and the shared stylesheet under the same CSP as width-set hover. When mounting charts inside a same-origin frame, include the hover stylesheet in that frame to style the chart's guide and focus ring.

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

Each commit draws a fresh SVG and the host keeps one delegated click and keydown listener, so listener and node counts do not grow with the number of updates.

### Sustained-update measurement

`DataRendererSoakBrowserTests` (`Category=Performance`, Chromium) appends one period per update to a two-series line holding 1,000 periods per series, with a selected and a focused mark. A commit is the `append` call plus the style and layout it forces. Every 300 updates it checks the mark count, the newest period, focus and selection, then selects the newest point. Heap, DOM node and listener counts come from the Chromium protocol after a forced collection. By default it runs 1,800 updates back to back; `CFX_SOAK_REALTIME=1` paces them at one per second (30 minutes), `CFX_SOAK_UPDATES` changes the count and `CFX_SOAK_OUTPUT` keeps the JSON result.

```powershell
$env:HFX_TEST_ENABLE_PLAYWRIGHT = '1'; $env:CFX_SOAK_REALTIME = '1'
dotnet test ./ChartForgeX.Tests -c Release --filter "FullyQualifiedName~DataRendererSoakBrowserTests" --logger "console;verbosity=detailed"
```

Measured on 28 November 2026 on an Apple M5 Max with macOS 27.2, .NET 8 and headless Chromium. The machine was shared and heavily loaded: the 1-minute load average was about 430 at the start of the paced run and 260 at the end. These numbers are local evidence for that host, not guarantees.

| Run | Updates | Commit median | Commit p95 | Commit max | JS heap start → end | DOM nodes start → end | Listeners |
| --- | ---: | ---: | ---: | ---: | --- | --- | --- |
| Paced, 1 Hz for 30 minutes | 1,800 | 11.6 ms | 17.6 ms | 64 ms | 1.15 → 1.36 MiB | 8,073 → 8,073 | 2 → 2 |
| Fast-forward, back to back | 1,800 | 10.5 ms | 14.6 ms | 35.9 ms | 1.15 → 1.37 MiB | 8,073 → 8,073 | 2 → 2 |

Every retained-state check passed in both runs: 2,000 marks, the newest period last, focus on a DC2 mark and a selection consistent with `selection()`.

Set `--cfx-color-text`, `--cfx-color-border` and `--cfx-series-1` through `--cfx-series-32` on the host to inherit a page's theme. Labels are inserted as text. Titles expose complete labels when the axis or legend shortens them.

The resources under `Assets/cfx-renderer.*.js` are the parts of one template. Distribute the resolved `Script` or `ScriptFile` output so the browser receives the native policy from the same package version.
