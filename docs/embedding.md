---
description: "Embed script-free charts with native mark links, page themes, fluid tracks, shared scales and accessible data tables."
---

# Charts in server-rendered pages

ChartForgeX can emit linked SVG and an optional data table from an ASP.NET Core page or a Blazor component using static server rendering. The output needs no client framework or script. The page keeps its navigation, row labels, filters and layout; ChartForgeX supplies the chart geometry.

## Links and host hooks

Attach immutable `ChartMarkOptions` to a point or typed item. The same options work on bars, stacked segments, scatter and sparkline points, comparison ranges, calendar cells and schedule items.

```csharp
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;

var point = new ChartPoint(1, 24).WithMarkOptions(new ChartMarkOptions(
    href: "/activity/2026-10-30",
    tooltip: "24 published updates",
    accessibleLabel: "30 October: 24 published updates; view this day",
    cssClass: "activity-day",
    dataAttributes: new Dictionary<string, string> { ["data-day"] = "2026-10-30" },
    current: true));

var chart = new Chart().Bar("Updates", new[] { point });
var svg = chart.Prepare(new VisualRenderContext()).ToSvg(
    new VisualSvgOptions(idScope: "activity-daily"));
```

Use `linkTarget: VisualSvgLinkTarget.NewContext` for a publisher's page. New-context links receive `target="_blank"` and `rel="noopener noreferrer"`. Other authored links use the current context, independently of the render-wide default. Links receive a keyboard tab stop, `role="link"` and an accessible name. `Tooltip` becomes a plain-text SVG `<title>`; `AccessibleLabel` takes precedence over the generated name.

Give keyboard focus a visible treatment in the host stylesheet. SVG links use the page's CSS; ChartForgeX does not inject a focus stylesheet. For example:

```css
svg a:focus-visible {
  outline: 3px solid var(--accent, #2563eb);
  outline-offset: 3px;
}
```

Choose a focus colour that contrasts with both page themes, and check the links using Tab. Keep this focus treatment distinct from the chart's current or selected state.

`series.MarkOptions(options)` supplies series hooks and defaults for its marks. An item's non-null options replace those defaults. `series.RowOptions(options)` independently decorates the schedule label/summary row or matrix row. Put row navigation on that row, or keep the label link in HTML when using strips. The renderer avoids nested SVG links.

State-timeline items with authored mark options retain their interval boundaries. Unadorned adjacent intervals may still merge into one run; a series default then applies to the run without assigning it one contributor's observation ID. Plot-only strips omit the SVG label/summary row, including its navigation.

Class names are ASCII CSS identifiers separated by single spaces. Complete `data-*` names must use lowercase ASCII letters, digits, underscores and hyphens after `data-`, beginning with a letter. `data-cfx` and `data-cfx-*` are reserved. Invalid hooks throw rather than being rewritten. Values are escaped as text; valid class names, attribute names and values retain their spelling. `Current` and `Selected` identify the page's active item with `aria-current="true"` and the `data-cfx-current` or `data-cfx-selected` hook. Schedule rows use a subtle band across the label and track, a left accent and semibold row text. Individual marks use a surface halo with a solid secondary-ink current outline or primary-ink selected outline; points use rings. These state treatments also appear in raster output. Links retain navigation semantics rather than becoming selection widgets.

## Shared scales and HTML row labels

A strip is a plot without axes, legend, surface or outer padding. `ChartStripScale` snapshots an existing `ChartAxis` with explicit increasing bounds, so every row and its axis use the same projection. This is useful for support windows, activity timelines and numeric tracks.

```csharp
var start = new DateTime(2026, 1, 1);
var end = new DateTime(2027, 1, 1);
var scale = new ChartStripScale(new ChartAxis { Min = start.ToOADate(), Max = end.ToOADate(), Scale = ChartScaleKind.Time, TickCount = 4, LabelFormatter = value => DateTime.FromOADate(value).ToString("MMM yyyy") });
var row = new Chart().GanttTask("Version 4", start.AddMonths(2), start.AddMonths(9));
var track = row.PrepareStrip(
    new VisualRenderContext(new VisualLayoutOptions(new VisualSize(800, 40), 0)), scale);
var axis = scale.PrepareAxis(
    new VisualRenderContext(new VisualLayoutOptions(new VisualSize(800, 32), 0)));

var trackSvg = track.ToSvg(new VisualSvgOptions("version-4-track").WithFluidWidth());
var axisSvg = axis.ToSvg(new VisualSvgOptions("support-axis").WithFluidWidth());
```

Give all tracks the same logical width and the same HTML track column. `PrepareStrip` leaves the source chart and scale unchanged. It supports Cartesian and schedule families; the horizontal domain is shared, while the chart's vertical-axis settings still control Cartesian values. Explicit endpoints clip marks without expanding the domain. Data-dependent ordinal time spacing is rejected because different rows would otherwise place the same date at different positions.

Keep the labels in ordinary HTML:

```html
<div class="chart-row">
  <a href="/versions/4">Version 4 — long-term support</a>
  <div class="chart-track"><!-- generated trackSvg --></div>
</div>
<div class="chart-row chart-axis">
  <span aria-hidden="true"></span>
  <div class="chart-track"><!-- generated axisSvg --></div>
</div>
```

```css
.chart-row { display: grid; grid-template-columns: 13rem minmax(0, 1fr); gap: 1rem; align-items: center; }
.chart-track { min-width: 0; }
@media (max-width: 600px) {
  .chart-row { grid-template-columns: minmax(0, 1fr); gap: .35rem; }
  .chart-axis > span { display: none; }
}
```

Labels then wrap above their tracks on phones. The SVG has no label column to shrink or reserve.

## Fluid width and proportional responsive SVG

`WithFluidWidth()` fills the container horizontally at the prepared logical height. Text stays at its prepared CSS size, circles stay round, marker paths keep their size and strokes use `vector-effect="non-scaling-stroke"`. Rectangles, paths and horizontal positions follow the container width. No resize observer or script runs.

Fluid output does not select fewer ticks, wrap labels again or change the number of rows. Choose the tick count for the smallest intended container, and use HTML labels for longer text. It supports Cartesian, schedule and strip scenes, including rectangular and rounded-rectangle clips and horizontal fades. Polar geometry, images, retained effects, pattern tiles, arbitrary path clips and rotated non-text geometry fail with `NotSupportedException`; use ordinary SVG for those scenes. The existing `responsive: true` mode scales the whole image proportionally and remains available. Fluid width takes precedence if both are selected.

## Page colours and fonts

Self-contained pages embed Archivo, and JetBrains Mono when their text uses it.
If your host already registers either face, set `HostFontHashes`
on the chart, dashboard, graph explorer or diagram page options, or on
`HtmlInteractiveTopologyRenderer`. Topology reports take the same dictionary as the last argument of
`ToInteractiveHtml(configureLocalization, hostFontHashes)`. Key the dictionary by `Archivo.woff2` and
`JetBrainsMono.woff2` and supply the SHA-256 hex digest of each hosted file.
ChartForgeX still embeds missing or different files. The host supplies the
matching font rules and license notices. If the host doesn't register a font it
promised, labels keep their drawn glyphs.

```csharp
var fonts = new Dictionary<string, string> {
    ["Archivo.woff2"] = Convert.ToHexString(SHA256.HashData(archivoBytes))
};
var html = chart.ToInteractiveHtml(options => options.HostFontHashes = fonts);
```

If the host already includes `ChartFontAssets.StyleSheet`, pass
`ChartFontAssets.WebFontHashes` for both faces. Hosts assembling their own
stylesheet can call `ChartFontAssets.StyleSheetForHost(fonts)` directly.
PDF exports still use their own TrueType files.

A standalone SVG embeds the font its text uses, which is most of the size of a small chart. When the page around it already loads the
fonts, leave them out:

```csharp
var svg = chart.Prepare(context).ToSvg(new VisualSvgOptions("latency").WithoutProductFonts());
```

The text still names Archivo, so register `ChartFontAssets.StyleSheet` once on the page. To use the page's own font instead, choose
`WithInheritedFonts()`, `WithFontVariables(...)` or `WithSharedDesignRoles()`, described below. None of them embeds a font either.

Name a custom property on the colour itself, with its channels as the fallback:

```csharp
var accent = ChartColor.FromHex("#2563EB").WithCssVariable("--accent");
var critical = ChartColor.FromHex("#2563EB").WithCssVariable("--critical");
chart.Series[0].Color = accent;
chart.Series[0].PointColor(0, critical);

var policy = new VisualSvgOptions("activity-daily")
    .WithFontVariables(familyVariable: "--body-font", sizeVariable: "--chart-font-size");
```

These colours keep separate variable names even when their fallbacks are identical. Alpha changes retain the variable and apply opacity to the browser-resolved colour. PNG uses the fallback channels. The older `SvgColorVariables` export map remains useful for existing theme-role mappings; a directly named variable takes precedence.

```css
:root { --accent: #2563eb; --critical: #c53636; --body-font: system-ui, sans-serif; --chart-font-size: 14px; }
@media (prefers-color-scheme: dark) {
  :root { --accent: #82adff; --critical: #ff9292; }
}
```

`WithInheritedFonts()` inherits both family and size from the page. `WithFontVariables()` can name either property and inherits the omitted one. Layout still uses the font metrics supplied during preparation. Choose matching preparation and page fonts when exact text fitting matters; changing CSS fonts does not remeasure or reflow the prepared chart. Native glyph contours, captured text images and raster exports retain their prepared fonts.

## Shared design roles

CanopyX and HtmlForgeX pages define the shared `--hfx-*` design roles (surfaces, text, series, ramps, severity and outcome colours, `--hfx-font-sans`). `WithSharedDesignRoles()` writes the chart's colours as those properties, with the chart theme's values as fallbacks, and sets text to `var(--hfx-font-sans, inherit)` while keeping its prepared sizes. The [design language](design-language.md) lists the roles.

```csharp
var chart = new Chart().Bar("Updates", updates).Bar("Fixes", fixes);
var svg = chart.Prepare(new VisualRenderContext()).ToSvg(
    new VisualSvgOptions("weekly-activity").WithSharedDesignRoles());
// fill="var(--hfx-color-chart-series-1, #2A78D6)", stroke="var(--hfx-color-surface-line, #E2E4E7)", ...
```

That is all the page needs. Inside a CanopyX or HtmlForgeX page, the chart follows the page's theme, including its dark mode, without further configuration. A page that defines none of the properties shows the default Graphite colours and its own font. For a chart prepared with another theme or mode, pass them: `WithSharedDesignRoles(theme, ThemeMode.Dark)`. `chart.SvgColorVariables(SvgColorVariables.SharedRoles(theme, mode))` applies the same colours to `chart.ToSvg()`, and visual blocks accept them through `SvgColorVariables(...)`. PNG, email and Office output use the resolved theme colours.

Series keep their chart palette slot: series 3 writes `--hfx-color-chart-series-3`. Automatic allocation gives different series distinct colours, extending the base palette with shades when needed; explicit colours retain precedence. Light and dark are separate token sets selected by `ThemeMode`; nothing is inverted automatically. A brand theme is token values only:

```csharp
var brand = VisualTheme.Graphite()
    .WithPalette(ThemeMode.Light, ChartPalettes.FromHex("#0b5cad", "#00897b", "#6a4fd8", "#a0522d", "#b03a8c", "#4f7a00"))
    .WithPalette(ThemeMode.Dark, ChartPalettes.FromHex("#4d8fe0", "#26a69a", "#8f7bf0", "#c06a42", "#cc5aa6", "#73a12a"));
chart.Theme(brand);
// Or load a complete light/dark token document: VisualTheme.FromPaletteJson(File.ReadAllText("brand.tokens.json"))
```

Validate a new categorical set in both modes before you ship it. The default order is the validated set from the design language. Status colours are kept out of the series cycle.

## Auto theme mode in HTML

A model whose `ThemeMode` is `Auto` (the default for charts, chart grids, topology, visual blocks and sequence diagrams; a flow asks for it through its render context) follows the viewer's `prefers-color-scheme` in HTML output, with no script. The SVG writes its colours as `--cfx-auto-*` properties with the light colours as fallbacks, and a stylesheet scoped to the output's root defines them: light by default, dark inside `@media (prefers-color-scheme: dark)`. The root keeps its usual class and carries `data-cfx-theme-mode="auto"` and `data-cfx-auto-theme="cfx-auto-<hash>"`, which the stylesheet selects. Each property reads the matching shared role first, for example `--cfx-auto-color-surface-card: var(--hfx-color-surface-card, #FFFFFF)`, so a CanopyX or HtmlForgeX page that defines its roles keeps them. Chrome around the drawing (page background, tooltips, topology controls, region colours) switches with it.

Static images have no viewer: `ToSvg()`, `ToPng()`, `Save(...)` and raster output paint `Auto` as light. An explicit `ThemeMode.Light` or `Dark` writes the same literal HTML as before. Colour variables set on the model (`SvgColorVariables(...)`, `TopologyRenderOptions.SvgColorVariables`) take precedence, and no Auto stylesheet is written.

Self-contained fragments and pages include the stylesheet in a plain `<style>` element. Asset-free output leaves it to the host, like its other assets: register `HtmlChartSection.AutoThemeStyleSheet` or `HtmlInteractiveChartRenderer.AutoThemeStyleSheet(chart)` for interactive sections, `TopologyHtmlRenderer.AutoThemeStyleSheet(chart, options)` for topology fragments without assets, and `HtmlResponsiveChartRenderer.AutoThemeStyleSheet(chart)` for responsive fragments without assets. The scope is a hash of the stylesheet, so equal themes on one page share it and different themes never collide. Interactive SVG and PNG exports carry the colours the viewer currently sees.

## Time overlays and open support windows

Existing `GanttToday(...)` (`Gantt(g => g.Today(...))` for numeric schedules) and `GanttLaneNow(...)` supply an explicit current instant. `VerticalBand(start, end, ...)` highlights a selected interval behind schedule marks as well as Cartesian marks. Supply dates using the chart family's documented time convention; classic Gantt uses wall-clock OLE dates, while Gantt lanes use UTC instants.

```csharp
var support = ChartSeries.CreateGanttTask(new ChartSeriesId("version-4"), "Version 4", start, end);
support.ReplaceGanttItems(new[] { ChartGanttItem.OpenEnded(start) });
support.RowOptions(new ChartMarkOptions(href: "/versions/4", current: true));

var supportChart = new Chart().Series(support)
    .XAxis(x => x.Bounds(start.ToOADate(), end.ToOADate()))
    .Gantt(g => g.OpenEndStyle(ChartGanttOpenEndStyle.Fade))
    .GanttToday(start.AddMonths(6));
```

An open classic task requires an explicit X-axis maximum and fades or points toward that display endpoint. The endpoint is a rendering window, not an authored end date. A Gantt-lane item with `end: null` retains its existing current-time endpoint policy and can use the same fade style. Export never reads the clock; rendering the same prepared scene is deterministic.

## Data tables and SSR output

`HtmlChartRenderer` can place the chart's authored display data next to the SVG:

```csharp
using ChartForgeX.Html;

var fragment = new HtmlChartRenderer().RenderFragment(chart,
    new VisualSvgOptions("activity-daily"), ChartDataTableMode.Details);
// Use VisuallyHidden for a screen-reader table that becomes visible in print.
```

The table uses captions, column headers and row headers, with escaped labels and values. The first column is headed by the category axis title, or `ChartLabels.Category` (`chart.Labels(labels => labels.Category = "Browser")`) when the axis has none. Values use the chart's value format and unit; with the automatic format, a table writes large values in full with grouping (15,618) where the chart's own captions shorten them (15.6k). Fractions keep up to three decimals, as smaller values do, and from 10^15, where a double no longer holds every whole digit, a cell writes 15 significant digits (1E+18). The default `None` mode preserves the ordinary chart fragment. Tables describe the authored display observations; explicit decimation or aggregation still determines which observations the chart retains.

The fallback covers numeric point series, sparklines, schedules, comparison ranges, calendar heatmaps and numeric/categorical matrix rows. Requesting a fallback for another typed family throws `NotSupportedException` rather than silently omitting its observations.

For an MVC/Razor page, insert the generated fragment with `@Html.Raw(Model.ChartHtml)`. For a static Blazor component, use `@((MarkupString)ChartHtml)`. Treat only ChartForgeX-generated markup as trusted: keep page content in normal encoded bindings and provide navigation URLs from the host's own routing rules.

## Dashboard widths

A dashboard card that reflows from desktop to phone can carry one native drawing per width:

```csharp
var html = new HtmlChartRenderer().RenderWidths(chart, "latency"); // 800, 600 and 390 pixels
```

Each drawing is prepared at its own width, so ticks, captions and legends are laid out for it rather than scaled. A container query shows the widest drawing that fits the card, which then grows until the next one takes over, so a half-width card has no gap. The widest drawing keeps its native width, and below the narrowest width that drawing scales down. Print shows the widest. It needs no script, works for every chart family and honours `Nonce`. Pass other widths as extra arguments. For Cartesian, matrix, radial and state-timeline charts, `HtmlResponsiveChartRenderer` lays out one drawing at any width in the browser instead; interactive charts use `HtmlChartResponsiveLayout.Adaptive`.

The drawings are compact, because nothing on a static page reads interaction metadata. They keep the chart's name and description, one tooltip and one accessible name per mark, links, and every ID that is referenced. Repeated paints and text styles become `cfx-p-…` classes, named by their declarations so fragments can share one stylesheet; paint server references stay attributes. Fonts are written once per fragment, and hatches are pattern tiles. A clip is written only where it cuts something: content that lies inside it, text included, isn't clipped, and a line key whose clip only trimmed its round ends uses butt caps instead. Path data is rounded to hundredths of a pixel at the drawing's own size and written absolute or relative, whichever is shorter. Points on a straight run are left out, and a line drawn several times inside one half-pixel column keeps its first, lowest, highest and last points there. When the axis caption shows the time zone in full, the instants in tooltips don't repeat it; hours that occur twice keep their offset. Row labels and the schedule caption keep their prepared width, so a wider browser font can't push an ellipsis out of view, as in every static SVG (see [legends](legends.md#entry-text)).

**Migration:** the drawings of `RenderWidths` no longer contain `data-cfx-*` attributes, groups that only carry metadata, or IDs nothing refers to, and they use `cfx-` plus 12 hexadecimal digits as their ID scope. A mark is named by its `<title>` instead of an equal `aria-label`. Code that reads per-mark attributes should use `ToSvg()` or an interactive chart, whose output is unchanged. The `data-cfx-widths`, `data-cfx-width`, `data-cfx-from` and `data-cfx-until` attributes of the HTML wrapper stay. A drawing taken out of the page needs the fragment's stylesheet.

### Data for tables and scripts

`chart.ToDataTable(maxRows, includeState)` reads line, step, area, bar and column charts as rows with one cell per series, charts of scatters alone as a row for each x, and state timelines and Gantt lanes as periods. It returns raw values together with the texts the chart's own formatters write, so a host can build a table in its own markup and language. As in the `ChartDataTableMode` tables, the automatic value format writes large values in full (15,618 rather than 15.6k):

```csharp
var table = chart.ToDataTable(100);                                   // newest first on time axes
foreach (var row in table.Rows)
    Write(row.Text, row.Cells.Select(cell => cell.Text));             // Kind tells a gap from no sample
var notUp = timeline.ToDataTable(100, state => !state.IsQuiet);       // periods that need attention
WriteFooter(table.Rows.Count, table.TotalCount);                      // OmittedCount is the rest
```

The limit applies before anything is formatted. Positions authored as missing (`ChartPoints.FromXY` with `null`) are listed as gaps, and so are positions inside a line break. Other kinds are listed in `Unsupported` instead of throwing. Equal neighbouring state-timeline segments can form one period. Each Gantt item has its own period.

`RenderWidths(chart, new HtmlWidthSetOptions { IncludeData = true }, scope)` adds the same data to the fragment as one inert JSON block for scripts, and `Hover = true` also lets readers see values at the pointer. See [values on script-free width sets](enhance.md#values-on-script-free-width-sets). The block works in templates and under any content security policy. `HtmlStrictStyles` and `HtmlExternalAssets` leave it in place. `MaxRows` limits what it carries; by default it carries everything. The `ChartDataTableMode` tables are unchanged.

`TryRenderData(chart, options, scope, out html)` writes only that block, and the browser renderer draws the chart from it at the host's width. It covers categorical heatmaps, state timelines and single-kind line, step-line, area, step-area, stacked-area, column, stacked, bar and scatter charts, and returns false for the rest, so the page falls back to `RenderWidths`. See [charts written as their data](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/browser-data-renderer.md#charts-written-as-their-data). For a chart it doesn't cover, [one responsive drawing](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/browser-data-renderer.md#one-form-for-every-width) also serves every width for less than the three drawings cost.

## Compact SVG for print copies and email

A drawing that no script reads, such as a hidden print copy of an interactive chart or an SVG attached to an email, can leave out everything that only scripts need:

```csharp
var svg = chart.ToCompactSvg("latency-print");
var tableSvg = table.ToCompactSvg("table-print"); // ChartTable
var diagramSvg = diagram.ToCompactSvg("grammar-print"); // RailroadDiagramBlock
```

Use `ToCompactSvg` on a chart or an `IVisualBlock`. Built-in factual blocks and diagrams retain their own sizing, label placement and colour variables. Custom blocks receive the scope through their existing `RenderSvg` method and keep their original markup. For additional chart settings use `VisualSvgOptions.WithCompactMarkup()`.

It is one complete SVG, valid in an `<img>`, inline or as a file. It is reduced like the drawings of `RenderWidths`, but needs no stylesheet: marks can inherit repeated literal paints and text styles from their group. Paints that use CSS custom properties stay on the element that declares them. Fonts, themes, colour variables, links, focus, roles, tooltips and accessible names are those of `ToSvg`. Parallel hatch strokes share a vector path. Crossing hatch runs stay separate so translucent strokes retain their intersections. Browsers can print pattern tiles as low-resolution images. Add `WithPatternTiles()` where file size matters more than print fidelity. When the axis caption shows the time zone in full, the instants in tooltips don't repeat it.

Use ordinary `ToSvg()` where anything reads marks (for series of 4,096 or more points, see [dense series](https://chartforgex.com/docs/dom-contract/#dense-series-in-static-drawings)): `data-*` attributes, including those authored with `ChartMarkOptions`, and IDs nothing refers to are gone, and the remaining IDs use a namespace derived from the drawing, export surface and supplied scope. Different drawings and a raw SVG with its HTML fragment can share a scope. Give repeated identical exports on the same surface a distinct scope per occurrence. Fluid width and enhance hooks can't be combined with it and throw `NotSupportedException`. `PreparedVisual.ToSvg` and `HtmlChartRenderer.RenderFragment` accept the same policy.

## ID scopes, CSP and testing

Pass a unique, stable `idScope` for every occurrence on a page, including repeated equal charts. An automatic content namespace is deterministic, so two identical occurrences otherwise reuse definition IDs. Use a route-safe prefix such as `release-4-track`; keep source record identifiers in validated host data attributes.

Static SVG, native links, fluid tracks and data tables need no inline script. By default the output includes `style` attributes and scoped `style` elements. For a page whose policy allows styles only from nonce'd elements (`style-src 'nonce-…'` without `'unsafe-inline'`), set a nonce:

```csharp
var html = new HtmlChartRenderer { Nonce = nonce }.RenderFragment(chart, "activity-daily");
```

The output then has no `style` attributes. Each inline style becomes a generated `cfx-s-…` class, and its declarations, together with every `style` element, move into one `<style nonce="…">` element. The same option exists on `HtmlChartInteractionOptions`, `HtmlInteractiveDashboardOptions`, `HtmlGraphExplorerOptions` and `HtmlResponsiveChartRenderer`, on `TopologyRenderOptions` as `Html.Nonce`, and on `HtmlInteractiveDiagramOptions` for interactive flow and sequence diagrams. Script elements carry the same nonce. Interactive runtimes move the generated classes back to inline styles through the CSS object model when they mount, which a strict policy allows, so tooltips, resizing and updates behave as before.

Hosts that deliver styles themselves call `HtmlStrictStyles.Extract(html)` on any ChartForgeX output, including `HtmlChartSection.Html`. It returns the `Markup` without inline styles and the `StyleSheet` to register once in their own nonce'd element or stylesheet file. Equal declarations get the same class name in every fragment, so the stylesheets of several fragments can be concatenated. `controller.update(html)` accepts a strict section that starts with its own `style` element.

### Scripts and styles from files only

For a policy that allows no inline script or style at all, not even with a nonce, split the page into markup and asset files:

```csharp
var assets = new HtmlAssetReferences("assets/");
var page = HtmlExternalAssets.Split(chart.ToInteractiveHtml(), assets);
File.WriteAllText("report.html", page.Html);
HtmlInteractiveAssetFiles.WriteTo("assets", page.Files);
```

`Split` takes the output of any renderer: static and interactive charts, dashboards, topology reports and diagrams, interactive flow and sequence diagrams, and the graph explorer. Style attributes and `style` elements become one stylesheet linked at the end of `head`, as `HtmlStrictStyles.Extract` describes. Each inline script becomes a script file loaded from the same place, so scripts still run in order. Data blocks stay inline. Topology report drawings become inert templates, so their styles also move into the stylesheet before the report mounts them. File names carry a content hash, so pages that share a runtime share one file. Pages rendered with `ExternalAssets` already reference the shared runtimes. Write those files too (for example `HtmlInteractiveAssetFiles.GraphExplorer()`) and split the page for its own styles. Chart, dashboard, topology and graph explorer SVG downloads carry rules from the split stylesheet when the browser exposes its rules, as it does for same-origin assets.

The supported policy is:

```text
default-src 'none'; script-src 'self'; style-src 'self'; worker-src 'self'; img-src 'self' data: blob:; font-src 'self' data:
```

In a split page, the graph explorer loads its worker from the URL on the runtime script (`data-cfx-graph-physics-worker-src`). Serve the worker from the page's origin. `Split` selects this file even when `IncludeIntegrity` is enabled. Browsers apply subresource integrity to the script and stylesheet links, while the worker relies on the page's same-origin policy. Graph runtimes rendered without `Split` still use the blob worker. Under a nonce policy that disallows blob workers, set `PhysicsThread = HtmlGraphPhysicsThread.Main` for those pages. `img-src data: blob:` covers PNG export and embedded images. `font-src data:` covers embedded fonts. Add `connect-src` for any requests made by the host.

If your policy allows a CDN for shared scripts and styles, set the CDN URL on the renderer's `ExternalAssets` and pass a same-origin asset folder to `Split`. Write the split page's files, including the graph worker, to that folder.

The runtimes still set positions, sizes and colours through `element.style` while they run. The policy allows those CSS object model writes. For `controller.update`, split a fragment rendered without assets, load its stylesheet in the host document, and pass only the chart section from `page.Html` to the controller. The stylesheet link goes in the host document alongside its other assets.

`ExternalCspBrowserTests` serve each surface with this policy as a real response header, record every violation, inline script and style element from the first byte, then hover, click, use the keyboard, zoom, export and print before scanning the document again.

Test links and hooks against the [DOM contract](https://chartforgex.com/docs/dom-contract/), not child order or generated definition IDs. Check each link's URL, target, accessible label and tab stop; check host attributes verbatim; resize the HTML track column and measure text and marker dimensions. Inspect desktop and phone output in both page themes, and test the actual rendered page's keyboard navigation and data disclosure. Try the [linked columns, support schedule and shared strips](https://chartforgex.com/examples/generated/embedding/light.html), or open their companion source-and-output story.

## Optional enhancement

The page stays complete without script. To add hover and focus states, tooltips, keyboard navigation, legend toggles and linked views (for example with a CanopyX grid), export with `WithEnhanceHooks()`, give marks record `keys` and `fields` in `ChartMarkOptions`, and include the [enhance runtime](enhance.md) once per page.

## Updating existing applications

`ChartPoint` and `ChartColor` now contain optional managed metadata, so they are no longer unmanaged memory records. Code that treated point or colour arrays as raw memory must use the public coordinates or packed/RGBA colour conversions instead. The existing `SparklineData` and `ChartGanttItem` constructor signatures remain available to previously compiled consumers.
