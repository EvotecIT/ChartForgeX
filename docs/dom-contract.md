---
description: "Use supported ChartForgeX DOM roles, accessible mark links and validated host hooks without depending on generated IDs or element order."
---

# DOM contract

Rendered SVG and HTML carry many `data-cfx-*` attributes. Most of them are renderer details and can change between releases. The names on this page are the supported contract for hosts such as HtmlForgeX, CanopyX and report composers. They are published as constants in `ChartForgeX.Rendering.ChartDomRoles`, and `ChartDomContractTests` fails when one of them stops being emitted.

Select these names in host scripts and styles. Don't select other roles, element order or generated ids. Text roles sit on a `<g>` that wraps the `<text>`, so select `[data-cfx-role="schedule-row-label"] text` rather than `text[data-cfx-role=…]`.

## Attributes

| Attribute | Where | Value |
|---|---|---|
| `data-cfx-role` | Any rendered element with a role | One of the roles below, or an unsupported renderer role. |
| `data-cfx-lane-id` | `schedule-row` groups, `state-timeline-segment` and `gantt-lane-item` marks, and mixed-schedule range marks when groups are registered | The lane's series identifier. Pass `id: new ChartSeriesId("dc/DC1")` to `StateTimelineLane` or `GanttLane` to use your own key, for example a drawer route. |
| `data-cfx-lane-group` | `schedule-row` groups inside a group, and a `<g>` enclosing the group header | The row carries the value passed as `group:`. Each header carries its own group ID or its legacy group text. |
| `data-cfx-lane-group-id` | The `<g>` enclosing a registered group header, and `schedule-row` groups and lane marks whose innermost group is registered. On interactive pages also classic Gantt sections and their rows and tasks | The `ChartLaneGroup` ID registered with `LaneGroup`, or the name of a classic Gantt section. It stays the same across renders, so browser collapse state follows it. |
| `data-cfx-lane-group-parent` | The `<g>` enclosing a nested group header | The enclosing group's ID. |
| `data-cfx-lane-group-level` | The `<g>` enclosing a registered group header | The one-based nesting level. |
| `data-cfx-lane-group-collapsed` | The `<g>` enclosing a registered group header | `true` when the group is authored as initially collapsed. The adapter retains the reader’s choice across updates. Use `getLaneGroups()` for the current state. Static output always lists every lane. |
| Caller `data-*` attributes and `class` | Mark, series or row configured with `ChartMarkOptions` | Written verbatim after validation. `data-cfx` and `data-cfx-*` are reserved; values are escaped. |
| `aria-current` | An authored current or selected mark or row | `true`. Current uses a dashed outline; selected uses a solid outline. |
| `data-cfx-current`, `data-cfx-selected` | Authored current/selected mark or row | `true` for each enabled visual state. Navigation remains a link, without selection-widget roles or aria-selected. |
| `href`, `target`, `rel`, `tabindex`, `aria-label` | Linked mark or row | A semantic target becomes `<a role="link" tabindex="0" focusable="true">`. New-context links use `_blank` and `noopener noreferrer`; other authored links use `_self`. |

### Mark identity and readouts

These attributes identify data marks in every family and carry the display text the chart already formatted. Hosts and the enhance runtime read them instead of re-formatting values.

| Attribute | Where | Value |
|---|---|---|
| `data-cfx-series` | Series groups and marks | The series ordinal. |
| `data-cfx-point` | Point-like marks | The mark's ordinal in its series. |
| `data-cfx-series-key` | Series groups, marks and legend entries | The series identifier (`ChartSeriesId`). |
| `data-cfx-series-name` | Series groups | The series display name. |
| `data-cfx-x` | Cartesian and radial marks | The raw category coordinate; an OLE date on time axes. |
| `data-cfx-x-instant` | Time-axis marks | The coordinate as an ISO 8601 instant. |
| `data-cfx-formatted-value` | Marks | The value as the chart formats it, with its unit. |
| `data-cfx-formatted-x` | Marks | The category coordinate as the axis formats it. |
| `data-cfx-display-label` | Marks | What a reader sees for the category: the authored label or the formatted coordinate. |
| `data-cfx-range-label` | Range, schedule and bucket marks | A formatted interval such as `Jan 26 – May 26`. |
| `data-cfx-keys` | Marks with `ChartMarkOptions.Keys` | The record keys the mark represents, as a JSON array of strings (for example grid row ids). |
| `data-cfx-fields` | Marks with `ChartMarkOptions.Fields` (or series fields) | The values that define the mark, as a JSON object of strings, numbers and booleans; dates are ISO 8601 UTC instants. An item's fields extend its series' fields. |

### Marks on interactive pages

Interactive HTML writes a run of 16 or more neighbouring marks once, as columns in `<g data-cfx-marks>`, with their painted children after it. The runtime rebuilds one element per mark before the chart is bound, with the roles, attributes and accessible names on this page, so host scripts and styles find them as before. Downloaded SVG and `Prepare(...)` followed by `ToSvg` always carry the marks as elements; `ToSvg` on the chart does too, except for the [plain points of dense series](#dense-series-in-static-drawings).

Read marks, `data-cfx-prepared-chart` or their accessible names after the chart's `data-cfx-runtime-bound` attribute is `true`. The runtime mounts the charts on the page when it starts; for a chart you insert later, call `ChartForgeXCharts.mount(root)` first. `data-cfx-marks` and its contents are not part of the contract. Without JavaScript the drawing is complete, but the marks in such a run have no accessible names of their own; the chart's title and description still do.

### Dense series in static drawings

`chart.ToSvg()`, `chart.ToCompactSvg()`, `chart.ToHtmlFragment()`, `chart.ToHtml()`, their file variants and the same exports of chart grids and artifacts draw a series of 4,096 or more points without an element for each plain point. A plain point has no marker settings, colour, pattern, label, tooltip, observation ID or mark options of its own; all others keep their element and attributes. A marker on a line keeps the element of its point, so a line that marks only its last point keeps that one, and a line that marks each point keeps them all. A series also keeps every point when it shows data labels, has series mark options or an item style, maps values to colours, or is a histogram. The series group still states its point counts.

A scatter still draws every plain marker at its place, but writes neighbouring ones together. Opaque markers without an outline, ring or hole are one `<path data-cfx-role="marker">` with a subpath each; only markers at exactly the same place become one. Markers whose overlaps show, those painted with a CSS custom property, which a page can define as translucent, and those of a drawing with a fluid width, are one `<use>` each of a shared marker in `<defs>`. A point with an element of its own ends the path before it and starts another after it, so markers keep their painting order.

Straight and stepped lines and areas of such a series keep the first, lowest, highest and last point of each eighth of a pixel along the axis, so nothing moves by as much as that. Smooth and dashed lines keep every vertex.

Vertical and horizontal bars of such a series that are thinner than one pixel are one `<path data-cfx-role="bar">` (or `horizontal-bar`). Bars in the same eighth of a pixel become the area they cover together, so the lowest and highest values stay visible. Stacked bars, and bars with a pattern, a gradient or the solid or capsule style, keep an element each.

Outputs made to be read describe every point at any length: `chart.ToSvg(new VisualSvgOptions().WithEnhanceHooks(), idScope)` at the chart's own size and theme, the SVG and regions of `Prepare(context)` for a chart or a grid, and interactive HTML.

### Enhance hooks

`VisualSvgOptions.WithEnhanceHooks()` adds the hooks the [enhance runtime](enhance.md) reads. Without it the SVG is byte-for-byte what it was. With it the SVG gains attributes and, optionally, one inert `<metadata>` element; it never gains script.

| Attribute | Where | Value |
|---|---|---|
| `data-cfx-enhance` | Root `<svg>` | The hook version, `1`. |
| `data-cfx-view` | Root | The view id used in linked-view payloads: the export's ID namespace. |
| `data-cfx-size` | Root | The logical width and height. Fluid roots have no viewBox, so the runtime maps logical X by the rendered width. |
| `data-cfx-plot` | Root of Cartesian and schedule charts | The logical plot rectangle: x, y, width, height. |
| `data-cfx-x-domain` | Root | The category-axis minimum and maximum. |
| `data-cfx-x-kind` | Root | `linear`, `time`, `log` or `symlog`. |
| `data-cfx-orientation` | Root | `horizontal` when categories run vertically. |
| `data-cfx-crosshair` | Root | `true` for vertical line and area charts: a shared-X crosshair applies. |
| `data-cfx-brush` | Root | `true` when the crosshair axis is linear or time: dragging selects a range. |
| `data-cfx-mark` | Every interaction target in every family | `true`. The innermost series group that identifies one datum: points, bars, slices, cells, tiles, flow and hierarchy nodes and links, schedule items, single-value gauges and rows. Legend entries are never marks. |
| `data-cfx-bounds` | Marks | The logical semantic extent (x, y, width, height), so marks without painted geometry, such as line points without markers, still have an anchor. |
| `data-cfx-legend-for` | Legend entries | The series ordinal the entry controls. Entries that also carry `data-cfx-point` control one slice. |
| `data-cfx-enhance-data` | `<metadata>` element (with `WithEnhanceHooks(includeData: true)`) | `true`; its text is JSON: `{ v, series: [{ i, key, name, color }], points: [{ s, p, x, xi, l, v, k }] }`, points sorted by X. |

### Chart data block

`HtmlWidthSetOptions` adds one `<script type="application/json" data-cfx-chart-data>` as the last child of `.chartforgex-widths`. Select it by that attribute, and read it with `CfxEnhance.data` (see [enhancing static charts](enhance.md#values-on-script-free-width-sets)) rather than directly: the fields are compact and change with the version. Every `<` in it is escaped. `HtmlChartRenderer.TryRenderData` writes the same block as the only child of a `.chartforgex-data` element (see [charts written as their data](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/browser-data-renderer.md#charts-written-as-their-data)). Version 1, or 2 when a scatter's positions have a decimal exponent, holds:

| Field | Value |
|---|---|
| `v`, `k`, `n`, `total`, `omitted`, `gap` | Version, kind, chart name, row count, rows left out, and the text for gaps |
| `x` | `kind` (`time` or `category`), `title`, `zone`, date patterns `p` and zone offsets `o` (Unix milliseconds, minutes) |
| `t`, `f` | The shared text dictionary, and number rules: prefix, suffix, decimals, power of ten, trim, decimal and group mark |
| `xs` | Sample positions shared by series: a start `s` and steps `d` in units of `u`, or plain numbers `a`. The positions of a scatter's numbers are divided by 10 to the power `e` |
| `s` | Series: `key`, `name`, `kind`, `axis`, position list `x`, values `y` (`null` is a gap) divided by 10 to the power `e`, total finite `count` if truncated, breaks `b`, texts `t`, paint `c`, and for a scatter point labels `l` and tooltips `tt` as text references and observation ids `id`. A break at a sliced vector's edge preserves gaps inside the kept window. |
| `states`, `lanes` | Period tables: state key, text and quiet flag; lanes with starts, lengths (`null` while open), optional elapsed durations for open periods (tenths of a millisecond), states, texts, labels `l`, details `i` and links `h` |
| `u` | Series without tabular data: key, name, kind |
| `h` | With hover, per drawing: width, plot rectangle, and the sample positions in the drawing (`null` outside its plot) |
| `d` | In a data chart: `type`, height `h`, `title`, `desc`, where lines and areas `step` (`start`, `middle` or `end`), and the paints of text, axis text and grid lines `ink`; for a heatmap also column labels `cols`, `gap`, radius `r` (`rr` when authored), `latest`, `nocols`, `norows`, `states` as `[key, label, colour, fill opacity, pattern, outline opacity, line colour]`, followed in an Auto chart by its fill, outline and hatch line paints, `legend`, and `rows` with name `n`, group `g`, state indexes `k` and text references for tooltips `tt`, links `hr` and cell text `x`; for a `timeline` also its period `span`, `states`, `legend`, summary header `sh`, axis title `at` and `lanes` as `[level, summary, [[header level, header]]]`; limits and bands `refs` as `[from, to, label, paint, opacity]`, with a final `1` when the label is hidden; for a `scatter` the ends, ticks and captions of x (`xd`, `xv`, `xt`; no ticks over time) and of the value axis (`yd`, `vv`, `vt`), axis titles `xn` and `yn`, point radii `r`, `nolegend`, the number rules of zoomed ticks `xf` and `yf`, and a fourth paint in `ink` for the rings; the `live` window `max` and `span` (milliseconds); and `range` with its `group` and reset `label` |

A list of whole numbers has one `[value, count]` pair for repeated entries, or is a packed text of differences, whichever is shorter. A series without `kind` is a line. A text reference of zero or more is a dictionary entry; `-1` is the first number rule, the time pattern or no text.

## Roles

| Role | Element | Notes |
|---|---|---|
| `schedule-row` | `<g>` or linked `<a>` around one lane's label and summary | Carries `data-cfx-lane-id` and, when grouped, `data-cfx-lane-group`. It identifies the lane; it is not a numeric chart interaction target. `RowOptions` adds a link, host hooks or state. |
| `schedule-row-label` | `<g>` wrapping the lane label `<text>` | The complete name is in the chart's semantic regions when the drawn text is shortened. |
| `lane-summary` | `<g>` wrapping the right-hand lane summary `<text>` | Present only when a lane has a summary. |
| `state-timeline-group` | `<g>` wrapping a group header in a state timeline | An enclosing `<g>` carries `data-cfx-lane-group`. |
| `gantt-lane-group` | `<g>` wrapping a group header in Gantt lanes | An enclosing `<g>` carries `data-cfx-lane-group`. |
| `schedule-group` | `<g>` wrapping a group header in a mixed schedule | An enclosing `<g>` carries `data-cfx-lane-group`. |
| `state-timeline-segment` | `<g>` or linked `<a>` segment target | Carries `data-cfx-status`, `data-cfx-start`, `data-cfx-end`, `data-cfx-series`, `data-cfx-point` and `data-cfx-lane-id`. |
| `state-timeline-segment-shape` | Painted shape inside a segment | |
| `gantt-lane-item` | `<g>` or linked `<a>` Gantt-lane item target | Carries the same identity attributes as a segment. An item at one instant also carries `data-cfx-milestone="true"`, has equal `data-cfx-start` and `data-cfx-end`, and has no duration. |
| `point` | Cartesian data point target | |
| `legend-entry` | `<g>` chart legend entry | Carries `data-cfx-series-key` (the series identifier). Static entries carry `data-cfx-description`; labelled explorable entries carry `aria-label` instead. A custom entry (`ChartLegendItem`) carries `data-cfx-legend-custom="true"` and an empty series key, and never toggles a series. |
| `axis-y-label` | Primary value-axis tick label | |
| `topology-node` | Topology node | |
| `topology-edge` | Topology edge | |
| `strip-axis` | Group in an axis-only strip | Uses the same `ChartStripScale` as its plot strips. |
| `strip-axis-line` | Horizontal axis line | The full strip width. |
| `strip-axis-tick` | Tick line | Source positions map to the shared horizontal domain. |
| `strip-axis-label` | Group wrapping tick text | Boundary captions align into the strip. |

Families that render other target roles (for example `heatmap-cell`, `radial-point`, `sankey-node`, `treemap-tile` or `gantt-task`) are not separate contract roles: select `[data-cfx-mark]` under enhance hooks, or `[data-cfx-series][data-cfx-point]` without them.

## Navigation, state and host styling

Use `WithMarkOptions` on points and typed items, `MarkOptions` on a series, and `RowOptions` on a series for independent row metadata. A non-null item policy replaces the series default. `Tooltip` supplies a plain-text `<title>`; `AccessibleLabel` overrides the generated name. A chart containing links uses a `graphics-document` root role so its links remain available to assistive technology. Each linked mark has one focus target; the renderer does not nest links.

Class tokens use ASCII CSS identifiers separated by single spaces. Complete host `data-*` names start with a lowercase letter after `data-` and then contain lowercase letters, digits, underscores or hyphens. Invalid names throw without sanitization. Attribute values remain text, including quotes and angle brackets.

Fluid-width output can place text and marker shapes inside nested SVG viewports. Continue selecting the contract role and your authored hooks rather than assuming a direct child or a `<g>` element. The outer SVG has `width="100%"`, a fixed logical height and no viewBox; stretched strokes have `vector-effect="non-scaling-stroke"`. Proportional responsive output retains its existing viewBox contract.

Current and selected schedule rows paint a band and left accent behind their label and track, with semibold row text. The band roles are `schedule-current-row-band` and `schedule-selected-row-band`; the accent roles use the corresponding `-accent` suffix instead of `-band`. The `schedule-row` group retains the row's hooks and navigation around its label and summary. Hosts style keyboard focus separately through `svg a:focus-visible`.

See [embedding charts in server-rendered pages](https://chartforgex.com/docs/embedding/) for links, shared-scale strips, page fonts and colours, data tables, CSP and ID scopes.

## Accessible SVG semantics

Static charts use `role="img"` with their title and description references. Generic descendant groups carry their complete scene description in `data-cfx-description`, alongside the existing labels, coordinates and identity attributes; they do not carry `aria-label`. Hosts can read these facts for tooltips without treating every mark as an accessible control.

Keyboard-enabled HTML charts, SVGs with enhance hooks, and SVG scenes containing focusable links use a `graphics-document` root. Labelled generic groups receive `role="group"` and retain their `aria-label`; links retain native link semantics. Explicit semantic roles remain intact, while `generic`, `none` and `presentation` groups are not named. Decorative SVGs remain hidden from assistive technology.

## Migration

- `chart.ToSvg()` and static HTML no longer write an element for each plain point of a series with 4,096 or more points, scatters included (see [dense series in static drawings](#dense-series-in-static-drawings)). Code that reads those points should use `chart.ToSvg(new VisualSvgOptions().WithEnhanceHooks(), idScope)`, or the chart's own data. Shorter series are unchanged.
- Long mark runs in interactive HTML arrive packed (see [marks on interactive pages](#marks-on-interactive-pages)). Code that reads marks from the HTML text on a server, or in a page before the runtime has run, finds none in those runs. Read the marks from the bound chart, or from an SVG [with every point](#dense-series-in-static-drawings). The HTML and the runtime must come from the same ChartForgeX version.
- HtmlForgeX selected `[data-cfx-role="state-lane-label"]` for lane links. ChartForgeX has emitted `schedule-row-label` since the shared schedule layout, so those links never attached. Select `[data-cfx-role="schedule-row"]` and read `data-cfx-lane-id` instead of matching lanes by position.
- Topology legends use their own `legend-item` role, which is not part of this contract yet.
- A contract role is renamed only with a release note and, where practical, one release in which both names are emitted.

## Responsive heatmap layout 3

Rectangular heatmaps use `chartforgex/layout-3`, which adds matrix column count, cell gap and row-gutter information to layout 2. The mounted SVG moves row labels, group captions and legend entries into a `matrix-sticky-labels` group; hosts should continue selecting the documented roles rather than relying on their former parent. The plot scrolls within the responsive host when cells would become narrower than 14 px, while the row gutter and legend stay in view. The link role and accessible-name contract from layout 2 is unchanged. Pie and donut charts use layout 4; remaining chart families use layout 2.

The matrix tuple is `[columnCount, cellGap, gutterStart, rowCount, headerBands]`; each header band is `[sourceTop, height]`, ordered by its position in the native plot. The last two fields extend layout 3 and are optional when reading earlier specifications. Responsive screen layout preserves header heights and cell gaps, chooses a row pitch between the readable floor and 32 px (bounded by 1.6 times cell width), and fits the card to its painted content. Print and script-free fallback retain the native frame.

Explicit layout widths and automatic host measurements use CSS layout pixels, so a scaled container keeps the same gutter and captions through resize and print passes.

The optional `matrixWindow` field retains the caller's `HeatmapColumnWindow` policy (`Latest` by default); `matrixReversed` retains the X-axis direction. A scrolling heatmap initially exposes its latest source column, at the right edge unless the axis is reversed. `Squeeze` opens at the left edge. Resizing keeps readers at the end when they were pinned there, otherwise it preserves the first visible column, including through a temporarily non-scrolling width or a print pass. Programmatic scrolling also updates the pinned-label transform.

Missing positions render as `heatmap-missing-cell` outlines in both static and responsive output. They carry no value, link or `heatmap-cell` identity. A categorical key includes one hatched, outlined “No data” entry when any position is missing. Numeric keys use the same missing-data swatch. Fixed frames retain every row and report `matrix.cell-density` when their cell height is below 12 px; `Heatmap(h => h.NaturalHeight())` remains the opt-in for a taller static frame.

## Responsive layout 2

`HtmlResponsiveChartRenderer` uses the `chartforgex/layout-2` specification (layout 3 for rectangular heatmaps, layout 4 for pie and donut charts) and
one inline base SVG. A linked heatmap cell is an `<a data-cfx-role="heatmap-cell">`
with its native `<title>` as the link name and hover tooltip. It retains row,
column, status and non-default pattern metadata; the former wrapper,
`heatmap-cell-link` role and repeated point, series, value, source and label
attributes are not present on that link. Hosts should select the link by its role
and use its `href` for navigation, instead of assuming a nested anchor or generated
ID. Static SVG and the interactive adapter retain their own existing contracts.

The layout JSON includes `series` by default. Setting `HtmlResponsiveChartRenderer.IncludeSeriesData` to `false` omits this member. The projection still reads the original SVG, bar slots and other layout fields. Consumers that need the series array should keep the default.

Responsive drawings with links use an SVG group role so that links remain exposed
to assistive technology. Generated definition IDs are implementation details;
the mounted runtime namespaces each chart independently.

## Responsive radial layout 4

Pie and donut charts use `chartforgex/layout-4`. Its `radial` payload adds native frame constraints, text measurements, complete legend captions and numeric columns, and typed slice geometry to layout 2. The browser flows the legend at the current width, recalculates the ring radius and center text, and fits the card to its content. It retains every legend entry, including Other, and grows the screen frame when the legend needs more room. An explicit native legend row budget still applies to static rendering; it does not hide entries in the responsive screen layout. Rendering a fragment does not change that caller option.

Slice elements, point identities and Other contributor indices survive resizing. Hosts should keep selecting documented roles and identities rather than reading transforms or relying on parent groups. A shortened legend caption has its complete name in a native SVG `title`; values and percentages remain complete. The radial initializer is included only in pie and donut fragments. Static SVG and PNG rendering keep their native layout; printing and script-free fallback use the native print frame.

Frame measurements use the resolved native title, subtitle and legend styles, including configured overrides and fitted paint styles. Shared concentric-ring callouts retain their series/slice association and move with their connectors and halos. Overflow totals use complete native scientific bounds; if no complete bound fits the hole, the painted value is omitted while its complete semantic value remains available.

`RenderFragmentWithoutAssets` emits the drawing and inert layout data without any script or style elements. Use it when a host section forbids embedded scripts. Include `HtmlResponsiveChartRenderer.StyleSheet` and `Script` once outside that section. The initializer supports the ordinary JSON script payload and the assetless hidden-span payload, including compressed data. See `ResponsiveRadialExamples` for composition with the interactive renderer: its native interaction metadata and responsive drawing use the same maximum-width source frame.
