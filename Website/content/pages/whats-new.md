---
title: What's new in ChartForgeX
description: Changes in ChartForgeX 5.8 and earlier releases back to 4.0.3, with before and after renders of the same input where the output changed.
slug: whats-new
layout: page
---

<!-- RELEASE-TODO(release-date): on release day, add the release date to the "ChartForgeX 5.0.0" heading and link its GitHub release. -->

ChartForgeX packages ship together, so move them all to one version. 5.8 and 5.0 are breaking releases with their own upgrade notes: [5.7 to 5.8](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/v2/migration.md#upgrading-from-57-to-58) and [4.x to 5.0](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/v5/migration.md).

## ChartForgeX 5.8

**5.8 has breaking changes.** NuGet treats it as an ordinary minor update, so read the [upgrade notes](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/v2/migration.md#upgrading-from-57-to-58) first.

- Children are named by their noun: `chart.Line(...)`, `table.Row(...)`, `sequence.Message(...)`, without `Add`. Titled models start from `Chart`, `Diagram`, `Visual`, `Story` and `Graph`, as in `Chart.Line("CPU", c => c.Series("web-01", points))`.
- One `Save` writes every format by its extension, and `Render(OutputFormat)` returns the bytes and media type.
- Points made from `DateTime` put dates on the axis without further settings. See [common charts and diagrams](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/recipes.md).
- A theme can set the bar style, a pattern, marker and dash per series, the title alignment, the legend position and the size of a donut's hole. See [one theme for a set of charts](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/chart-styling.md).
- SVG and HTML follow forced colours, such as Windows High Contrast, in every chart, diagram and visual block.
- Charts with 100,000 bars or thousands of slices render several times faster and need less memory.

## ChartForgeX 5.1 to 5.7

- **5.7** lays out large Mermaid diagrams the way Mermaid does and sends less data for interactive charts ([#584](https://github.com/EvotecIT/ChartForgeX/pull/584)).
- **5.6** updates dense charts in place and adds linked date ranges and point timelines ([#571](https://github.com/EvotecIT/ChartForgeX/pull/571)), edits classic Gantt tasks and state segments and collapses Gantt sections ([#576](https://github.com/EvotecIT/ChartForgeX/pull/576)), exports charts with several measures to Excel ([#574](https://github.com/EvotecIT/ChartForgeX/pull/574)), adds shared legends and calendar ranges ([#572](https://github.com/EvotecIT/ChartForgeX/pull/572)), and applies Mermaid themes in every diagram family ([#575](https://github.com/EvotecIT/ChartForgeX/pull/575)).
- **5.5** makes layered topologies readable on narrow screens and dense maps ([#570](https://github.com/EvotecIT/ChartForgeX/pull/570)) and reduces allocations in large reports ([#566](https://github.com/EvotecIT/ChartForgeX/pull/566)).
- **5.4** draws step lines, step areas and stacked areas from chart data in the browser ([#560](https://github.com/EvotecIT/ChartForgeX/pull/560)).
- **5.3** shows values on hover for line and area charts drawn from data ([#558](https://github.com/EvotecIT/ChartForgeX/pull/558)).
- **5.2** draws data charts on the native value ticks and in other documents of the page ([#555](https://github.com/EvotecIT/ChartForgeX/pull/555)), and writes shorter static SVG ([#554](https://github.com/EvotecIT/ChartForgeX/pull/554)).
- **5.1** adds a wheel option for scrolling pages, a data block for standalone pages and default state colours, and writes large values in data tables in full.

## ChartForgeX 5.0.0

ChartForgeX 5.0.0 ships together in all nine ChartForgeX packages. It is a breaking release: before you move a project from 4.x, read the [5.0 upgrade guide](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/v5/migration.md), which puts the common changes first and shows 4.x and 5.0 code side by side. The libraries now target .NET Framework 4.7.2, .NET Standard 2.0 and .NET 10, without the separate .NET 8 build ([#522](https://github.com/EvotecIT/ChartForgeX/pull/522)). Code on this page uses the 5.0 API. Earlier versions are listed on [GitHub Releases](https://github.com/EvotecIT/ChartForgeX/releases).

### One way to write each thing

Fluent methods are now generated from the model properties and named after them: `chart.Title("Orders")`, `chart.XAxis(x => x.Title("Day"))`, `series.Color(color)`. Settings that belong together live in one settings object that you configure through a callback, such as `chart.Legend(l => l.Position(ChartLegendPosition.Bottom))` or `chart.Bars(b => b.Stacked())`, and an object initializer or a plain assignment sets the same property. The `With*`, `Use*` and `Configure*` setters are gone; `With*` stays only on immutable values that return a new copy, such as `ChartColor.WithAlpha` and `VisualSvgOptions.WithCompactMarkup`.

Duplicate names went with them. Every HTML renderer takes one `Nonce`, asset text is `StyleSheet` and `Script`, visual blocks use `Tone` where they had `Status`, and topology and flow diagrams take `ChartColor` values instead of colour strings. The [upgrade guide](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/v5/migration.md) and the [fluent API map](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/v2/fluent-api-map.md) list every rename.

### Theme mode, tone and icon types shared with HtmlForgeX

`ThemeMode`, `Tone` and `Icon` replace `VisualThemeMode`, `VisualStatus`, `TopologyTone`, `VisualIcon` and the terminal and canvas icon enums. They are the same types CanopyX and HtmlForgeX use, so a host maps them by name. `ThemeMode.Auto` is the new default: HTML output follows the reader's light or dark preference, and SVG and PNG still render light. See [following the viewer's colour scheme](/docs/embedding/#auto-theme-mode-in-html).

### Strict content security policy

Set `Nonce` on any HTML renderer and the output has no inline `style` attributes: styles move into one nonce'd stylesheet, and script elements carry the same nonce. `HtmlStrictStyles.Extract` does this for output you deliver yourself, and `HtmlExternalAssets.Split` turns a page into markup plus script and style files for a policy that allows no inline code at all. The graph explorer, topology reports and interactive flow and sequence diagrams work under the same policies. See [ID scopes, CSP and testing](/docs/embedding/#id-scopes-csp-and-testing).

### Report and dashboard charts

- `HtmlChartRenderer.RenderWidths(chart, scope)` writes one native drawing for each of 800, 600 and 390 pixels, and a container query shows the one that fits. See [dashboard widths](/docs/embedding/#dashboard-widths).
- `chart.ToDataTable()` reads the authored data as a typed table. Width sets can carry the same data once as an inert JSON block, and `Hover = true` shows values at the pointer and keyboard on line, step and area charts without the interactive runtime. See [data tables and SSR output](/docs/embedding/#data-tables-and-ssr-output).
- `VisualSvgOptions.WithCompactMarkup()` leaves out everything only scripts need, for print copies and SVG attached to email. See [compact SVG](/docs/embedding/#compact-svg-for-print-copies-and-email).
- [Mixed report charts](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/mixed-charts.md) place thresholds on the secondary axis and keep event captions, such as a deployment or an outage, readable next to the series.
- The core package has 23 built-in [region maps](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/region-maps.md): the world, the continents, the United States in four projections and ten countries. They work offline.

### Interactive charts

- [Category drill-down](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/interactivity.md#category-drill-down): a bar, column, line or area category opens a child chart, with breadcrumbs back. Configure it on `HtmlChartInteractionOptions.Drilldown`.
- The [X navigator](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/interactivity.md#saved-navigator), range presets and the Full range button work in saved reports with no connected host.
- [Nested lane groups](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/interactivity.md#nested-schedule-lanes): `LaneGroup(id, label, parentId, collapsed)` groups state timeline and Gantt lanes into collapsible groups that can nest. The browser keeps each group's state across updates, and exports and print include every row.
- Readers can [listen to a chart](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/interactivity.md#listening-to-a-chart): `ChartInteractionFeatures.Sonification` plays the visible values of line, area, scatter and bar charts as tones, with keyboard control and a screen-reader summary. It is off by default.
- Gantt lane editing is opt-in through `HtmlChartInteractionOptions.ScheduleEditing`. Readers add, move, resize, regroup and delete lane items with the pointer or the keyboard. Every edit goes to the host first, through the cancelable `cfxscheduleedit` event and an optional validator, and `HtmlScheduleEditState` applies the accepted state back to the chart for SVG, PNG and HTML.
- With the OfficeIMO ChartForgeX adapter on the page, the chart menu offers [Excel and PDF downloads](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/interactivity.md#excel-and-pdf-through-officeimo). `ChartForgeX.Interactivity.Html` ships the adapter as an opt-in asset. PDF text uses embedded Archivo by default, a page can supply its own font, and an export stops instead of changing text the font cannot show.
- `FrameAlignment` places an interactive chart at the start, centre or end of its container, so it can line up with static output. See [frame alignment](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/interactivity.md#frame-alignment).
- Chart menus and tooltips open above modal dialogs, and the crosshair value pills hide the axis tick captions underneath them.
- The [browser data renderer](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/browser-data-renderer.md) adds donut, gauge and state timeline charts, and keeps selection, focus and the tab stop through [sliding-window updates](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/browser-data-renderer.md#live-windows).

### Topology and graph explorer

- Topology nodes are the keyboard tab stops. The arrow keys reach a node's edges and groups, Enter follows a link, and a linked node takes the whole pointer target.
- The graph explorer draws [card nodes](/docs/graph-explorer/#card-nodes) with an image, title, subtitle, badge and status dot, and reports initial layout progress. Large layouts no longer stall the page, whether they run in a worker or on the main thread.
- [`VisNetworkMigration.Translate`](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/vis-network-migration.md) turns a vis-network document into a graph explorer scene with diagnostics. Hub, outlier and predicate cluster rules join the existing clustering modes.
- Readable dense topologies stay within the viewport width, and routes can pass over hidden nodes.

### Performance

Dense line and scatter charts bind one set of listeners, and hover no longer restyles every point. The [dense series scale](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/performance/benchmarks.md#dense-series-scale) runner measures raw and decimated line and scatter report charts at 1,000, 10,000 and 50,000 points. Responsive charts also cost less to serialize.

## ChartForgeX 4.0.3

Each pair below renders the same input with ChartForgeX 4.0.2 and with 4.0.3.

### Topology edges are solid unless something is wrong

An edge's default status is `Unknown`, which used to draw a dashed line. Most diagrams came out dashed, including hosts that map healthy, configured links to `Unknown` to keep them neutral. `Unknown` and `Healthy` edges are now solid. `Warning` and `Critical` edges keep their `8 5` dash and `Disabled` edges their `3 6` dash, and an explicit `LineStyle` or dash pattern still wins. SVG and PNG agree.

### Diagonal neighbours connect with one bend

The obstacle-avoiding router now also offers single-bend routes between nodes that sit diagonally from each other, scored with the same obstacle, caption and label rules as the two-bend routes. In the diagram below, Requests leaves the bottom of Client service and turns once, instead of sharing the arrow point of Lookup. Authored and named ports are unchanged, and readable dense layouts still use their own planner.

### Title-only cards centre their heading

A card without details or a badge now centres its heading and subtitle beside its glyph instead of leaving the lower half empty. Processing service below shows it; organisation charts get the same treatment.

{{< cfx-compare name="topology-edges" w="1057" h="457" alt="a service topology with two regions, four nodes and three labelled edges" caption="One service topology rendered with 4.0.2 and with 4.0.3. Dependency edges are solid, only the authored Lookup edge stays dashed, Requests turns once, and Processing service centres its title." >}}

### Topology grouping

Sibling grouping is an opt-in layout policy for wide fan-outs. Three or more leaves with the same parent, kind and group, linked the same way, become one card that lists them as compact rows with their icon, name, subtitle, badge and status. The card header shows the shared icon, a title and a count, and the card takes the worst member status. Large cards start collapsed; in interactive HTML the header opens and closes the card with a click, Enter or Space. In layered layouts, a parent with many leaf children lays them out in two offset rows so no link runs through a sibling. See [sibling grouping](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/topology.md#sibling-grouping).

### Striped links

`EdgeStripe(edgeId, color, label)` adds a colour band to a link. With two or more stripes, the link is drawn as repeating bands, one per colour, so a site link can show its transports or a trunk its VLANs. Labelled stripe colours appear in the legend.

### Link evidence and chips

A link can be marked as assumed or confirmed. An assumed link is drawn with a short even dash, so it reads apart from the longer warning and critical dash, and the evidence and its text are added to the tooltip and the selection panel. `EdgeChip(edgeId, text, tone, iconId)` adds small value pills along a route, such as replication cost, lag or PoE watts. Chips keep clear of nodes, labels and other chips; when there is no room, they are left out and the prepared scene reports it. The legend gains entries for assumed links. See [link evidence, stripes and value chips](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/topology.md#link-evidence-stripes-and-value-chips).

### Heatmap keys

Key captions now sit a few pixels below the colour strip instead of touching it, and middle captions keep a full spacing from the end captions. Cell values can be printed inside the cells with `Heatmap(h => h.ValueTextMode(ChartHeatmapValueTextMode.Always))` or data labels; each label picks a contrasting ink for its cell.

### Heatmap ramps

Sequential heatmap ramps step evenly in lightness. Each theme family keeps its end stops, and the middle three stops were retuned in OKLab lightness, from the shared design tokens. Heatmaps, calendar heatmaps, hexbins, region maps and tile maps use the new ramps.

### Mermaid pie colours

Pie charts apply `themeVariables.pie1` to `pie12` to their slices and `pieTitleTextColor` to the title. The [Mermaid support matrix](/docs/mermaid-support-matrix/#theme-mapping) now has a theme-mapping section that lists which variables map where and which don't yet.

{{< cfx-compare name="mermaid-pie" dark="false" w="820" h="460" alt="a Mermaid pie chart of pets with three slices" caption="A Mermaid pie that sets pie1 and pie2 in its init block. Dogs and Cats now take those colours; Fish keeps the theme colour." >}}
