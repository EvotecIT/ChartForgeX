---
description: "Upgrade from ChartForgeX 4.x to 5.0: the renamed and removed APIs, the defaults that changed, and what to write instead."
---

# Upgrading to ChartForgeX 5.0

ChartForgeX 5.0 is a breaking release. The fluent methods are now generated from the model properties, related settings moved into settings objects, and each concept has one name across charts, topology, visual blocks and stories. There are no forwarding aliases or `[Obsolete]` members, so the compiler finds every removed or renamed member. A few calls still compile but need a change, such as positional `AddStateTimelineLane` arguments; [changes the compiler does not catch](#changes-the-compiler-does-not-catch) lists them.

**Going straight to 5.8?** This guide gives the names of 5.0, and 5.8 renamed the methods that add a child (`AddLine` is `Line`), the save methods and `Create()`. Make the changes here, then follow [upgrading from 5.7 to 5.8](../v2/migration.md#upgrading-from-57-to-58).

This guide covers the changes most projects hit, in the order you are likely to meet them. Two reference pages hold the rest:

- the [fluent API map](../v2/fluent-api-map.md) lists every 4.x method and property that was renamed or moved, by type;
- the [consumer migration notes](../v2/migration.md) explain each change in more detail, including older upgrades.

## Before you start

- Move every ChartForgeX package to 5.0.0 together: `ChartForgeX`, `ChartForgeX.Visuals`, `ChartForgeX.Stories`, `ChartForgeX.Mermaid`, `ChartForgeX.Markup`, `ChartForgeX.Markup.Mermaid`, `ChartForgeX.Interactivity` and `ChartForgeX.Interactivity.Html` (and the `ChartForgeX.Markup.Cli` tool if you use it). Mixing 4.x and 5.0 packages does not work.
- Rebuild everything that references ChartForgeX. Assemblies compiled against 4.x fail at run time with missing methods.
- The libraries target .NET Framework 4.7.2, .NET Standard 2.0 and .NET 10; the .NET 8 target is gone. A .NET 8 or .NET 9 project still installs the packages but gets the .NET Standard 2.0 build, without the trimming and Native AOT annotations, so move it to .NET 10 for those. The `ChartForgeX.Markup.Cli` tool needs the .NET 10 runtime. The core `ChartForgeX` package still has no runtime dependencies, and the fluent methods are generated at build time. The other packages depend only on other ChartForgeX packages (for example `ChartForgeX.Markup` brings `ChartForgeX` and `ChartForgeX.Visuals`), which NuGet installs with them.
- Add `using ChartForgeX;` where you use `ThemeMode`, `Tone` or `Icon` from outside a `ChartForgeX.*` namespace.

## Chart methods drop `With`, `Use` and `Configure`

A fluent method now has the name of the property it sets. Settings that belong together live in one settings object, configured through a callback named after it. This is the change that touches the most lines.

4.x:

```csharp
var chart = Chart.Create()
    .WithTitle("Weekly orders")
    .WithSubtitle("Completed orders across the working week")
    .WithSize(800, 440)
    .WithXAxis("Day")
    .WithYAxis("Orders")
    .WithYAxisBounds(0, 60)
    .WithXLabels("Mon", "Tue", "Wed", "Thu", "Fri")
    .WithLegendPosition(ChartLegendPosition.Bottom)
    .WithLegendBudget(0.3, 2)
    .WithDataLabels()
    .WithStackedBars()
    .AddBar("Completed", ChartPoints.FromValues(28, 34, 41, 48, 32))
    .AddBar("Returned", ChartPoints.FromValues(2, 3, 1, 4, 2));
```

5.0:

```csharp
var chart = Chart.Create()
    .Title("Weekly orders")
    .Subtitle("Completed orders across the working week")
    .Size(800, 440)
    .XAxis(x => x.Title("Day"))
    .YAxis(y => y.Title("Orders").Bounds(0, 60))
    .XLabels("Mon", "Tue", "Wed", "Thu", "Fri")
    .Legend(l => l.Position(ChartLegendPosition.Bottom).MaxHeightFraction(0.3).MaxRows(2))
    .DataLabels()
    .Bars(b => b.Stacked())
    .AddBar("Completed", ChartPoints.FromValues(28, 34, 41, 48, 32))
    .AddBar("Returned", ChartPoints.FromValues(2, 3, 1, 4, 2));
```

The common renames:

| 4.x | 5.0 |
| --- | --- |
| `WithTitle`, `WithSubtitle`, `WithSize`, `WithXLabels` | `Title`, `Subtitle`, `Size`, `XLabels` |
| `WithXAxis("Day")`, `WithYAxis("Orders")` | `XAxis(x => x.Title("Day"))`, `YAxis(y => y.Title("Orders"))` |
| `WithYAxisBounds(0, 100)` | `YAxis(y => y.Bounds(0, 100))` |
| `ConfigureXAxis(axis => ...)`, `ConfigureYAxis(...)` | `XAxis(x => ...)`, `YAxis(...)` |
| `WithLegend(false)`, `WithDataLabels()` | `Legend(false)`, `DataLabels()` |
| `WithLegendPosition(position)`, `WithLegendBudget(fraction, rows)` | `Legend(l => l.Position(position).MaxHeightFraction(fraction).MaxRows(rows))` |
| `WithDataLabelPlacement(placement)` | `DataLabels(d => d.Placement(placement))` |
| `WithStackedBars()`, `WithPlainLineStyle()` | `Bars(b => b.Stacked())`, `Lines(l => l.PlainStyle())` |
| `WithHeatmapCellGap(2)` and the other `WithHeatmap*`, `WithMap*`, `WithPie*`, `WithGantt*` methods | `Heatmap(h => h.CellGap(2))`, `Map(...)`, `Pie(...)`, `Gantt(...)` |
| `ConfigureGauge`, `ConfigureSankey`, `ConfigureTreemap` and the other `Configure*` methods | `Gauge`, `Sankey`, `Treemap`: the method is named after the settings object |
| `ConfigureTitleStyle`, `ConfigureLegendStyle` and the other style callbacks | `TitleStyle`, `LegendStyle` and so on |
| `WithValueFormatter(f)` | `FormatValuesBy(f)` |
| `AsDecorative()` | `Accessibility(a => a.Decorative())` |

A method whose property holds a delegate ends in `By`: `FormatValuesBy`, `LabelBy`, `DataLabelBy`, `TooltipBy`. Methods that do more than set one property keep their names: `Size`, `Padding`, `Bounds`, `PointColor`, `DashboardPanelStyle`, `Sparkline` and the `Add*` methods. Immutable values keep `With*`, because they return a new value: `ChartColor.WithAlpha`, `VisualTheme.WithPalette`, `ChartColorScale.WithLabels`.

## Series methods

4.x:

```csharp
orders.WithColor(ChartColor.FromHex("#2563EB"))
    .WithSmooth()
    .ConfigureMarkers(m => m.Radius = 4)
    .UseSecondaryValueAxis()
    .WithPointColor(2, "#DC2626")
    .WithTooltipFormatter(context => $"{context.Value:N0}");
```

5.0:

```csharp
orders.Color(ChartColor.FromHex("#2563EB"))
    .Smooth()
    .Markers(m => m.Radius(4))
    .SecondaryAxis()
    .PointColor(2, ChartColor.FromHex("#DC2626"))
    .TooltipBy(context => $"{context.Value:N0}");
```

`UseThemeColor()` is `ThemeColor()`, `WithDataLabelFormatter` is `DataLabelBy`, and `ConfigureTrendLine(...)` is `TrendLine(...)`. The overloads that took colours as hex strings (`WithPointColor(index, "#hex")`, `WithPointColorRange(start, count, "#hex")`, `WithPalette(params string[])`) are gone; pass `ChartColor.FromHex("#hex")` to the `ChartColor` overloads.

## Chart options are grouped

`ChartOptions` used to have about 180 flat properties. They now sit in settings objects: `Legend`, `DataLabels`, `Bars`, `Lines`, `Heatmap`, `Map`, `Pictorial`, `Progress`, `Circle`, `Pie`, `WordCloud`, `Raster`, `Gantt`, `Polar` and `StateTimeline`, next to the axes and the per-family options that were already there. Axis titles moved onto the axis, and `ChartAxis.Minimum` and `Maximum` are now `Min` and `Max`.

4.x:

```csharp
chart.XAxisTitle = "Day";
chart.Options.LegendPosition = ChartLegendPosition.Right;
chart.Options.ShowDataLabels = true;
chart.Options.HeatmapCellGap = 2;
chart.Options.YAxis.Minimum = 0;
chart.Options.YAxis.Maximum = 100;
```

5.0:

```csharp
chart.Options.XAxis.Title = "Day";
chart.Options.Legend.Position = ChartLegendPosition.Right;
chart.Options.DataLabels.Visible = true;
chart.Options.Heatmap.CellGap = 2;
chart.Options.YAxis.Min = 0;
chart.Options.YAxis.Max = 100;
```

`Chart` exposes each group directly, so `chart.Heatmap(h => h.CellGap(2))` needs no `Options` step. The [fluent API map](../v2/fluent-api-map.md#chartoptions) lists where every flat property went.

## Theme mode, tone and icon types

The ChartForgeX-specific enums were replaced by the `ThemeMode`, `Tone` and `Icon` types shared with the other Evotec rendering engines. They live in the `ChartForgeX` namespace.

| 4.x | 5.0 |
| --- | --- |
| `VisualThemeMode.Light`, `VisualThemeMode.Dark` | `ThemeMode.Light`, `ThemeMode.Dark` (plus the new `ThemeMode.Auto`) |
| `WithTheme(theme, VisualThemeMode.Dark)` | `Theme(theme).ThemeMode(ThemeMode.Dark)` |
| `WithThemeMode(mode)`, `ConfigureTheme(builder => ...)` | `ThemeMode(mode)`, `Theme(builder => ...)` |
| `VisualStatus.Positive`, `VisualStatus.Negative` | `Tone.Success`, `Tone.Danger` |
| `VisualStatus.None`, `Neutral`, `Warning`, `Info` | `Tone.None`, `Tone.Neutral`, `Tone.Warning`, `Tone.Info` |
| `TopologyTone.Automatic`, `Good`, `Warn`, `Bad` | `Tone.None` (follows the health status), `Tone.Success`, `Tone.Warning`, `Tone.Danger` |
| `TerminalTextTone.Default`, `Accent`, `Error` | `Tone.None`, `Tone.Info`, `Tone.Danger` |
| `VisualIcon.Flame` and the other metric card icons | `MetricCardIcons.Flame` and so on; `VisualIcon.None` is `Icon.None` |
| `TerminalTabIcon.PowerShell` and the other tab icons | `TerminalTabIcons.PowerShell` and so on; `TerminalTabIcon.None` is `Icon.None` |
| `VisualCanvasInfoTileIconKind`, `VisualCanvasInfoTileLayer.IconKind` | `Icon` keys from `VisualCanvasIcons` on `VisualCanvasInfoTileLayer.Icon`; the text badge is `IconText` |
| `TreeViewIcon` | `Icon?` on `TreeViewItem.Icon`, with `TreeViewIcons.File` and `TreeViewIcons.Folder` |
| `HtmlGraphExplorerTheme.System`, `Light`, `Dark` and `options.Theme` | `ThemeMode.Auto`, `Light`, `Dark` and `options.ThemeMode` |

4.x:

```csharp
chart.WithTheme(VisualTheme.Graphite(), VisualThemeMode.Dark)
    .WithPngOutputScale(2);
```

5.0:

```csharp
chart.Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Dark)
    .Raster(r => r.OutputScale(2));
```

`Tone` and `Icon` are value types rather than enums, so a `switch` over them becomes a comparison or a `switch` on `Tone.Name` and `Icon.Key`. A tone is never null; `Tone.None` means unset.

## Visual blocks, canvases and stories

Tone-valued `Status` properties are now called `Tone`: on metric cards and their details, list items, table rows and cells, strip items, timeline events, workload rows, segmented items, and flow steps, lanes and connectors. `ChartTableCell.BadgeStatus` is `BadgeTone`, and `status` parameters are `tone`.

The renderer classes are internal. Use the `ToSvg`, `ToPng`, `ToRgbaImage`, `ToHtmlFragment` and `ToHtmlPage` extensions on the block, grid, canvas or story instead of `SvgVisualBlockRenderer`, `PngVisualBlockRenderer`, `HtmlVisualBlockRenderer`, the grid, canvas, story and terminal renderers, `SvgFactBlockRenderer` and `PngFactBlockRenderer`. `VisualStoryTranscriptRenderer` is replaced by `story.ToTranscript()`.

4.x:

```csharp
var card = new MetricCard()
    .WithStatus(VisualStatus.Positive)
    .WithIcon(VisualIcon.Flame);
string svg = new SvgVisualBlockRenderer().Render(card);
byte[] png = new PngVisualBlockRenderer().Render(card);
```

5.0:

```csharp
var card = new MetricCard()
    .Tone(Tone.Success)
    .Icon(MetricCardIcons.Flame);
string svg = card.ToSvg();
byte[] png = card.ToPng();
```

Other renames in these packages:

| 4.x | 5.0 |
| --- | --- |
| `VisualArtifactSize` | `VisualSize` |
| `WardleyMapBlock.SetStages(...)` | `Stages(...)` |
| `AddInfoTileWithTextOptions(...)` | `AddInfoTile(..., textOptions: ...)`; the icon argument is now `iconText` |
| `Accent` with `AccentOverride` on info tiles and hero badges | one nullable `Accent`; null uses the theme accent |
| `VisualStoryStyleOptions.MacOS(light: true)`, `Windows(...)`, `Linux(...)` | `MacOS(ThemeMode.Light)` and so on |
| `PngOutputScale`, `PngSupersamplingScale`, `PngTextHinting` on grids, blocks, canvases, stories and topology options | `RasterScale`, `RasterSupersampling`, `RasterTextHinting` |

## Topology

Keyed edits go through the item models: about 30 `WithNode*`, `WithEdge*` and `WithGroup*` methods became `UpdateNode`, `UpdateEdge`, `UpdateGroup`, `UpdateNodes(kind, ...)` and `UpdateEdges(kind, ...)` with the generated methods of `TopologyNode`, `TopologyEdge` and `TopologyGroup`. Colours are typed: every `string` colour on nodes, groups, edges, details, stripes, legend items, hierarchy items and icons is a `ChartColor?`, and so are the `color` and `backgroundColor` parameters of `AddNode`, `AddGroup`, `AddEdge`, `AddNodeDetail` and `TopologyLegend.Add*`. `AddEdgeStripe` takes a `ChartColor`.

`TopologyRenderOptions` groups its HTML switches under `Html` and its geographic settings under `Geography`.

4.x:

```csharp
var topology = new TopologyChart()
    .AddNode("api", "API", 120, 80, color: "#2563EB")
    .AddNode("db", "Database", 360, 80)
    .AddEdge("api-db", "api", "db", "reads")
    .WithNodeColor("db", "#16A34A")
    .WithEdgeLabelAnchor("api-db", 240, 60)
    .WithEdgeRouteLane("api-db", 1);
var options = new TopologyRenderOptions()
    .WithHtmlScenarioPanel()
    .WithHtmlSelectionPanel()
    .WithSelectedNode("api");
options.EnableHtmlViewportControls = true;
```

5.0:

```csharp
var topology = new TopologyChart()
    .AddNode("api", "API", 120, 80, color: ChartColor.FromHex("#2563EB"))
    .AddNode("db", "Database", 360, 80)
    .AddEdge("api-db", "api", "db", "reads")
    .UpdateNode("db", n => n.Color(ChartColor.FromHex("#16A34A")))
    .UpdateEdge("api-db", e => e.LabelAnchor(new ChartPoint(240, 60)).RouteLane(1));
var options = new TopologyRenderOptions()
    .Html(h => h.ScenarioPanel().SelectionPanel().ViewportControls())
    .SelectedNodeId("api");
```

| 4.x | 5.0 |
| --- | --- |
| `WithNodeColor(id, color)`, `WithNodeBadge(id, badge)` and the other `WithNode*` methods | `UpdateNode(id, n => n.Color(color))`, `UpdateNode(id, n => n.Badge(badge))` |
| `WithEdgeLineStyle(id, style)`, `WithEdgeEvidence(...)` and the other `WithEdge*` methods | `UpdateEdge(id, e => e.LineStyle(style))`, `UpdateEdge(id, e => e.Evidence(...).EvidenceText(...))` |
| `TopologyEdge.LabelAnchorX`, `LabelAnchorY`, `HasLabelAnchorOverride`; `WithEdgeLabelAnchor`, `ClearEdgeLabelAnchor` | `TopologyEdge.LabelAnchor`, a `ChartPoint?`; null clears it |
| `WithEdgeLabelAnchorNode(id, nodeId)` | `UpdateEdge(id, e => e.LabelAnchor(null).LabelAnchorNodeId(nodeId))` (4.x also cleared a point anchor) |
| `WithEdgeRouteLane(id, lane)` | `UpdateEdge(id, e => e.RouteLane(lane))` |
| `WithLayout(mode, direction)` | `LayoutMode(mode).LayoutDirection(direction)` |
| `WithViewport(width, height, padding)` | `Viewport(new TopologyViewport(width, height, padding))` |
| `WithSiblingGrouping(...)` | `SiblingGrouping(new TopologySiblingGrouping { ... })` |
| `EnableHtmlScenarioPanel`, `EnableHtmlSelectionPanel` and the other `EnableHtml*` properties; `WithHtml*` methods | `Html.ScenarioPanel`, `Html.SelectionPanel` and so on; `.Html(h => h.ScenarioPanel())` |
| `GeographicCalloutMaxItems`, `IncludeGeographicRegionHulls` and the other `Geographic*` properties | `Geography.CalloutMaxItems`, `Geography.IncludeRegionHulls` and so on |
| `WithSelectedNode`, `WithSelectedEdge`, `WithSelectedGroup` | `SelectedNodeId`, `SelectedEdgeId`, `SelectedGroupId` |
| `WithActiveScenario(id)`, `WithoutActiveScenario()` | `ActiveScenarioId(id)`, `ActiveScenarioId(null)` |
| `WithTheme(theme, mode)` | `Theme(theme).ThemeMode(mode)` |

For a colour with a CSS variable, use `ChartColor.FromHex("#2563EB").WithCssVariable("--brand")`, which writes `var(--brand, #2563EB)`. `ChartColor.Transparent` replaces `none`.

## HTML output and content security policy

Every HTML renderer and options type now takes one `Nonce`. It marks the script elements and moves every inline style into one stylesheet with the same nonce, so the output works under a strict policy for both scripts and styles. The asset accessors that returned script or stylesheet text are static properties named after what they return.

4.x:

```csharp
string html = chart.ToInteractiveHtmlFragment(options => options.ScriptNonce = nonce);
string style = HtmlInteractiveChartRenderer.BuildFragmentStyle();
string script = HtmlInteractiveChartRenderer.BuildInteractionScript();
string responsive = HtmlResponsiveChartRenderer.Stylesheet + HtmlResponsiveChartRenderer.InitializationScript;
```

5.0:

```csharp
string html = chart.ToInteractiveHtmlFragment(options => options.Nonce = nonce);
string style = HtmlInteractiveChartRenderer.StyleSheet;
string script = HtmlInteractiveChartRenderer.Script;
string responsive = HtmlResponsiveChartRenderer.StyleSheet + HtmlResponsiveChartRenderer.Script;
```

| 4.x | 5.0 |
| --- | --- |
| `ScriptNonce` on `HtmlChartInteractionOptions`, `HtmlInteractiveDashboardOptions`, `HtmlGraphExplorerOptions` | `Nonce` (also on `HtmlChartRenderer`, `HtmlResponsiveChartRenderer`, `HtmlInteractiveDiagramOptions` and `TopologyRenderOptions.Html`) |
| `HtmlInteractiveChartRenderer.BuildFragmentStyle()`, `BuildInteractionScript()`, `BuildFeatureScript()` | `HtmlInteractiveChartRenderer.StyleSheet`, `Script`, `FeatureScript` |
| `HtmlGraphExplorerRenderer.BuildFragmentStyle()`, `BuildInteractionScript()` | `HtmlGraphExplorerRenderer.StyleSheet`, `Script` |
| `HtmlInteractiveTopologyRenderer.BuildInteractionScript(options)` | `HtmlInteractiveTopologyRenderer.Script(options)` |
| `TopologyHtmlRenderer.BuildFragmentStyle(...)` | `TopologyHtmlRenderer.StyleSheet(...)` |
| `HtmlResponsiveChartRenderer.InitializationScript`, `Stylesheet` | `HtmlResponsiveChartRenderer.Script`, `StyleSheet` |
| `HtmlEnhanceAssets.Style`, `StyleFile` | `HtmlEnhanceAssets.StyleSheet`, `StyleSheetFile` |
| `flow.ToInteractiveHtmlPage(context, localization => ...)`, and the fragment and sequence variants | `flow.ToInteractiveHtmlPage(context, options => ...)` with `HtmlInteractiveDiagramOptions`, whose `Localization` holds the same settings |

`ThemeMode.Auto` pages need one more stylesheet when you register assets yourself: `HtmlInteractiveChartRenderer.AutoThemeStyleSheet(chart)`, `HtmlResponsiveChartRenderer.AutoThemeStyleSheet(chart)` or `TopologyHtmlRenderer.AutoThemeStyleSheet(topology, options)`.

## Raster output

The PNG settings apply to every raster format, so they are named after raster output.

| 4.x | 5.0 |
| --- | --- |
| `chart.WithPngOutputScale(2)`, `ChartPngOutputScale` | `chart.Raster(r => r.OutputScale(2))`, `ChartRasterScale` |
| `chart.WithPngFont(path, faceName)` | `chart.Raster(r => r.FontPath(path).FontFaceName(faceName))` |
| `ChartOptions.PngOutputScale`, `PngSupersamplingScale`, `PngTextHinting`, `PngFontPath` | `ChartOptions.Raster.OutputScale`, `SupersamplingScale`, `TextHinting`, `FontPath` |
| `GetPngFontInfo()`, `PngFontInfo`, `PngFontSource` | `GetRasterFontInfo()`, `RasterFontInfo`, `RasterFontSource` |
| `PreparedVisual.ToRgba()`, `SvgRasterizer.ToImage(...)`, `CapturedVisualLayer.ToImage()`, `VisualMask.ToImage()`, `ImageComposition.ToImage()` | `ToRgbaImage(...)` |
| `PreparedVisual.ToSvg(idPrefix)`, `VisualSvgOptions.IdPrefix` | `ToSvg(idScope)`, `VisualSvgOptions.IdScope` |
| `ChartOptions.PictorialPngFallbackShape` and the shape argument of `WithPictorialSvgPath` | removed; SVG and native PNG both draw the custom path |

## Removed aliases and other renames

| 4.x | 5.0 |
| --- | --- |
| `AddMapRoute`, `AddMapRouteBetweenPoints` | `AddMapConnector`, `AddMapConnectorBetweenPoints` |
| `AddRadarArea` | `AddRadar` |
| `AddColumnLineCombo`, `AddColumnAreaCombo` | `AddBarLineCombo`, `AddBarAreaCombo` |
| `AddTimelineRange(name, start, end)` | `AddTimelineItem(name, start, end)` |
| `TextStyleOverride.FontWeight = "700"` | `FontWeight = 700`: an `int?` from 1 to 1000 |
| `ChartForgeXMarkdown.ExtractTopologyBlocks(text)` and the other `ChartForgeXMarkdown` methods | `VisualMarkupScanner.ExtractBlocks(text)` filtered to `VisualMarkupKind.Topology` |

4.x:

```csharp
chart.ConfigureTitleStyle(style => style.FontWeight = "700");
chart.AddMapRoute("Route", new[] { new ChartMapPoint("Warsaw", 21.0, 52.2), new ChartMapPoint("Berlin", 13.4, 52.5) });
chart.AddRadarArea("Coverage", ChartPoints.FromValues(3, 4, 5));

foreach (var block in ChartForgeXMarkdown.ExtractTopologyBlocks(markdown))
    Console.WriteLine(block.StartLine + ": " + block.Payload);
```

5.0:

```csharp
chart.TitleStyle(style => style.FontWeight(700));
chart.AddMapConnector("Route", new[] { new ChartMapPoint("Warsaw", 21.0, 52.2), new ChartMapPoint("Berlin", 13.4, 52.5) });
chart.AddRadar("Coverage", ChartPoints.FromValues(3, 4, 5));

foreach (var block in VisualMarkupScanner.ExtractBlocks(markdown).Where(b => b.Kind == VisualMarkupKind.Topology))
    Console.WriteLine(block.StartLine + ": " + block.Payload);
```

## Changes the compiler does not catch

These compile unchanged, or after a rename, but behave differently.

- **State timeline lane arguments swapped.** `AddStateTimelineLane(name, segments, summary, group)` and `ChartSeries.CreateStateTimelineLane(id, name, segments, summary, group)` now take `group` before `summary`, the same order as `AddGanttLane`. Both are strings, so positional calls still compile and put each value in the other slot. Use named arguments (`group: ..., summary: ...`) or swap them.
- **`ThemeMode.Auto` is the default** for charts, chart grids, topology, visual blocks and sequence diagrams; canvases and stories still start dark. SVG, PNG and other raster output paint `Auto` as light, so files that never set a mode look the same. HTML output of an `Auto` model now follows the viewer's `prefers-color-scheme`; set `ThemeMode.Light` to keep a light-only page. See [following the viewer's colour scheme](../embedding.md#auto-theme-mode-in-html).
- **Interactive sequence and flow diagrams.** The drawing of an `Auto` sequence now follows the page too; before, only its card did, so set `ThemeMode.Light` for a light-only page. A render context with `ThemeMode.Auto` follows as well, where it was painted light. A sequence without a render context uses its natural width. Its height grows when the messages need more room than it asked for, where it threw before. A width you set in a render context still has to fit the participants, 64 pixels each at least. Narrow hosts scroll the drawing at 87.5% of its size, where they shrank it to 560 pixels. `Accessibility.Name` of a sequence names the diagram before its title does.
- **`ThemeMode` values are renumbered**: `Auto` is 0, `Light` 1 and `Dark` 2, where `VisualThemeMode` had `Light` 0 and `Dark` 1. Map stored numbers again; stored names still read.
- **Stored tones use lowercase names.** Interchange documents and topology metadata write `success` and `danger` where they wrote `Positive`, `Negative`, `Good` or `Bad`. Flow documents with the old names are rejected, and old table and topology values paint neutral. Regenerate such documents from the model.
- **One nonce means strict styles too.** Setting `Nonce` also moves inline styles into a nonce'd stylesheet. A page that only wanted a script nonce now gets strict styles as well; the output works under both policies.
- **Configure callbacks edit a copy.** `chart.Bars(b => ...)` and the other callbacks install the copy when the callback returns, as `Configure*` did, so a settings object captured before the call does not see later changes. Passing a settings object (`chart.Bars(new ChartBarOptions { ... })`) stores that object.
- **Null restores the default.** A nullable property's setter accepts `null` where some `With*` methods threw; `TextStyleOverride.FontFamily(null)` inherits the family again. Validation moved into the setters, so an initializer, an assignment and the fluent call reject the same values, and the exception's parameter name is now `value`.
- **Topology HTML panels turn on what they need.** Turning on `Html.ScenarioPanel`, `FindControls` and the other panels and controls also turns on the interactions they depend on.
- **`RouteLane` always applies.** Setting `TopologyEdge.RouteLane`, including to zero, fixes the lane and survives interchange export.
- **`ChartColor` is compared by value** and implements `==`, `!=` and `IEquatable<ChartColor>`; `ToString()` returns its CSS form. Exported hex colours are uppercase, and a CSS variable always carries its fallback colour.
- **Unknown icon keys** on metric cards draw a small default ring instead of the lightning bolt the old enum fell back to. `MetricCardIcons.All` lists the keys that draw a glyph.

## Getting help

If a call is not covered here, look it up by type in the [fluent API map](../v2/fluent-api-map.md). For questions, use [GitHub Issues](https://github.com/EvotecIT/ChartForgeX/issues).
