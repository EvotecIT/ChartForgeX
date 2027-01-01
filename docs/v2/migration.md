---
description: "Upgrade to the current ChartForgeX packages: what changed in preparation, data editing, annotations and presentation, and what to change in your code."
---

# ChartForgeX consumer migration

Upgrading an existing project? Move every ChartForgeX package to the same version, build, and then work through the changes below. Each one names what changed and what to write instead. The newest changes come first, and each section names the release that made the change, so skip the ones your project is already past. Samples, and the names to write instead, are those of 5.8 in every section, except samples marked 4.x or 5.7. Before 5.8 the methods that add a child still start with `Add`: `chart.Line(...)` was `chart.AddLine(...)`.

Coming from 4.x? Start with the [5.0 upgrade guide](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/v5/migration.md). It puts the changes most projects hit first, with 4.x and 5.0 code side by side, and lists the behaviour changes the compiler does not catch.

## Upgrading from 5.7 to 5.8

**5.8 has breaking changes.** Move every ChartForgeX package to 5.8 together and rebuild everything built against 5.7. NuGet treats this as an ordinary minor update and does not warn you. There are no forwarding aliases, and the compiler finds nearly every change.

**Packages that use ChartForgeX need a build made for 5.8.** A package compiled against any earlier 5.x version installs beside 5.8 without a warning and your project still compiles. A call to anything that changed then fails at run time with `TypeLoadException` or `MissingMethodException`. Check every package that depends on ChartForgeX, also indirectly, and stay on 5.7 until each has a build for 5.8. Two examples:

- HtmlTinkerX 4.0.1 fails when it takes a screenshot. The exception names `RasterImageFormat` or `RasterStoryExtensions.ToGif`.
- OfficeIMO.ChartForgeX.Markdown 4.1.0 also brings in `ChartForgeX.Markup`, `ChartForgeX.Markup.Mermaid` and `ChartForgeX.Drawio`. Reference all three at 5.8 yourself, because they fail the same way when they stay behind the core package.

### Children drop `Add`

A child method is now named by its noun alone, in every package: charts, topology, sequence and flow diagrams, tables, canvases, stories and graph scenes. Bare `Add(item)` stays where you put a finished object into a container, such as `grid.Add(chart)`.

| 5.7 | 5.8 |
| --- | --- |
| `chart.AddLine("Used", points)`, `AddBar`, `AddPie`, `AddGanttTask` | `chart.Line("Used", points)`, `Bar`, `Pie`, `GanttTask` |
| `chart.AddSeries(series)` | `chart.Series(series)` |
| `chart.AddHorizontalLine(80, "Limit")`, `AddNote`, `AddAnnotation` | `chart.HorizontalLine(80, "Limit")`, `Note`, `Annotation` |
| `chart.AddLegendItem(item)` | `chart.Legend(l => l.Item(item))` |
| `sequence.AddParticipant(...).AddMessage(...)` | `sequence.Participant(...).Message(...)` |
| `table.AddColumn(...).AddRow(...)` | `table.Column(...).Row(...)` |
| `grid.UsePanelThemes()`, `options.UseResponsiveSvg`, `options.UseForceGraphPresentation` | `grid.PanelThemes()`, `options.ResponsiveSvg`, `options.ForceGraphPresentation` |
| `options.UseGroupsAsClusterIds`, `options.UseSuperTopologyDefaults` | `options.GroupsAsClusterIds`, `options.SuperTopologyDefaults` |
| `canvas.AddRasterImage(x, y, width, height, image, fit, opacity)`, also with a placement | `canvas.Image(image, x, y, width, height, opacity, fit)`: the image comes first, and opacity before fit |
| `canvas.AddImage(image, x, y, width, height)`, `AddHeroBadge`, `AddInfoTile`, `AddImageFile` | `canvas.Image(image, x, y, width, height)`, `HeroBadge`, `InfoTile`, `ImageFile`, with the arguments in the same order |
| `catalog.AddPack(pack)`, `AddJsonPackFile`, `AddOrReplacePack` | `catalog.Pack(pack)`, `JsonPackFile`, `ReplacePack` |

### Topology nodes, groups and edges take a callback

`AddNode` had eighteen parameters. The identity and position stay as arguments and everything else is set by name.

5.7:

```csharp 5.7
topology.AddNode("db", "Orders", 60, 80, TopologyNodeKind.Database, TopologyHealthStatus.Healthy, groupId: "core", subtitle: "SQL")
    .AddAutoNode("api", "API", status: TopologyHealthStatus.Warning)
    .AddEdge("api-db", "api", "db", "reads", status: TopologyHealthStatus.Healthy);
```

5.8:

```csharp
topology.Node("db", "Orders", 60, 80, n => n.Kind(TopologyNodeKind.Database).Status(TopologyHealthStatus.Healthy).GroupId("core").Subtitle("SQL"))
    .Node("api", "API", n => n.Status(TopologyHealthStatus.Warning))
    .Edge("api-db", "api", "db", "reads", e => e.Status(TopologyHealthStatus.Healthy));
```

`AddIconNode` is `Node(id, label, x, y, n => n.Icon("azure.sql"))`, and `AddArtworkNode` is `n.Artwork(artwork, TopologyNodeDisplayMode.Artwork)` in the same callback. `AddGroup` follows the same pattern. Leave out the coordinates where you used `AddAutoNode`, `AddAutoGroup`, `AddAutoIconNode` or `AddAutoArtworkNode`.

### Models start from a facade

`Create()` is gone from the models. `Chart`, `Diagram`, `Visual`, `Story` and `Graph` create titled models, and `new` creates an untitled one.

5.7:

```csharp 5.7
var chart = Chart.Create()
    .Title("CPU")
    .AddLine("web-01", points)
    .AddLine("web-02", others);
```

5.8:

```csharp
var chart = Chart.Line("CPU", c => c
    .Series("web-01", points)
    .Series("web-02", others));
```

| 5.7 | 5.8 |
| --- | --- |
| `Chart.Create().Title("Sales and target").AddBar(...).AddLine(...)` | `Chart.Create("Sales and target", c => c.Bar(...).Line(...))` |
| `Chart.Create()` | `new Chart()` |
| `ChartGrid.Create().Title("Report")` | `Chart.Grid("Report", g => ...)` |
| `TopologyChart.Create().Title("Services")` | `Diagram.Topology("Services", d => ...)` |
| `MetricCard.Create().Title("Uptime")` | `Visual.Metric("Uptime", m => ...)` |
| `VisualCanvas.Create(1200, 630)` | `Visual.Canvas("Release", 1200, 630, c => ...)`, or `new VisualCanvas(1200, 630)` without a title |
| `VisualCanvas.CreateSocialPreview()`, `CreateDesktopWallpaper()` | `Visual.SocialPreview("Release", c => ...)`, `Visual.DesktopWallpaper("Release", c => ...)` |
| `VisualGrid.CreateMetricStrip("KPIs", cards, 3, 300, 160)` | `Visual.MetricStrip("KPIs", cards, g => g.Columns(3).PanelSize(300, 160))` |

The other models follow the same rule. An `id` or a first day that `Create` took stays an argument, and `new` takes the same arguments `Create` did.

| Model | Facade |
| --- | --- |
| `FlowArtifact`, `SequenceArtifact` | `Diagram.Flow(id, title, ...)`, `Diagram.Sequence(id, title, ...)` |
| `BlockLayoutBlock`, `FishboneDiagramBlock`, `GitGraphBlock`, `JourneyDiagramBlock`, `PacketLayoutBlock` | `Diagram.Blocks`, `Fishbone`, `GitGraph`, `Journey`, `Packet` |
| `RailroadDiagramBlock`, `TimelineDiagramBlock`, `TreeViewBlock`, `VennDiagramBlock`, `WardleyMapBlock` | `Diagram.Railroad`, `Timeline`, `Tree`, `Venn`, `Wardley` |
| `VisualGrid`, `ChartTable`, `ChartList`, `RadialMetricCard`, `SegmentedMetricBlock`, `HeatmapInsightCard` | `Visual.Grid`, `Table`, `List`, `RadialMetric`, `SegmentedMetric`, `HeatmapInsight` |
| `ActivityTimelineBlock`, `ScheduleTimelineBlock`, `DateStripBlock`, `EntityStripBlock`, `SectionHeaderBlock`, `WorkloadListBlock` | `Visual.ActivityTimeline`, `ScheduleTimeline`, `DateStrip`, `EntityStrip`, `SectionHeader`, `Workload` |
| `WeekCalendarBlock` | `Visual.WeekCalendar(title, firstDay, ...)` |
| `VisualStory`, `TerminalStory` | `Story.Visual(title, ...)`, `Story.Terminal(title, ...)` |
| `GraphScene` | `Graph.Scene(id, title, ...)` |
| `TableArtifact`, `VisualArtifact`, `TextStyle`, `TopologyLegend`, `ChartRadialLayers`, `TerminalTable`, `VisualMotionTimeline`, `VisualStoryAnimationOptions`, `TerminalStoryAnimationOptions`, `VisNetworkGraph` | No facade: `new` with the arguments `Create` took |

`TopologyLegend.Create("Health")` is `new TopologyLegend("Health")`, and its `AddStatus`, `AddNodeKind` and `AddEdgeKind` are `Status`, `NodeKind` and `EdgeKind`.

`TextStyle.Create(13, color)` is `new TextStyle(13, color)`. The compiler error for it is misleading: in a project with implicit usings it can be CS7036 about a missing argument of `FileSystemAclExtensions.Create`, which has nothing to do with ChartForgeX. Any missing static `Create` can point at an unrelated extension method like this.

An error early in a chain of calls can also hide the ones after it. Build again after each round of fixes until no errors are left; several rounds are normal.

```csharp
using ChartForgeX.Composition;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Typography;

var caption = new TextStyle(13, ChartColor.FromHex("#475569"));
var picture = chart.ToRgbaImage();
var card = Visual.Canvas("Release", 1200, 630, c => c.Image(picture, 40, 120, 560, 320, opacity: 0.9));
card.Save("release.png");
byte[] still = picture.Render(OutputFormat.Gif).ToBytes();
```

### One way to save

`Save` and `Render` replace the method per format on every model.

| 5.7 | 5.8 |
| --- | --- |
| `chart.SaveSvg("cpu.svg")`, `SavePng`, `SaveHtml`, `SaveBmp`, `SaveTiff`, `SavePpm` | `chart.Save("cpu.svg")`, with the extension of the format you want |
| `chart.SavePng("cpu.dat")` | `chart.Save("cpu.dat", OutputFormat.Png)` |
| `chart.WriteTiff(stream)`, `WriteBmp`, `WritePpm`, `WriteRasterImage(stream, RasterImageFormat.Jpeg)` | `chart.Save(stream, OutputFormat.Tiff)`, `OutputFormat.Jpeg` |
| `chart.ToBmp()`, `ToTiff()`, `ToPpm()`, `ToRasterImage(RasterImageFormat.Jpeg)` | `chart.Render(OutputFormat.Bmp).ToBytes()`, `OutputFormat.Tiff`, `OutputFormat.Ppm`, `OutputFormat.Jpeg` |
| `image.ToJpeg(options)` on an `RgbaImage` or `ImageComposition` | `image.Render(OutputFormat.Jpeg, options).ToBytes()` |
| `image.ToGif()`, `SaveGif(path)`, `WriteGif(stream)` on one `RgbaImage` | `image.Render(OutputFormat.Gif).ToBytes()`, `image.Save("still.gif")`, `image.Save(stream, OutputFormat.Gif)`. `ToGif` and `ToApng` on a list of frames stay |
| `chart.ToHtmlPage()` | `chart.ToHtml()` |
| `chart.ToInteractiveHtmlPage()`, `charts.ToInteractiveHtmlDashboardPage()`, `scene.ToGraphExplorerHtmlPage()` | `chart.ToInteractiveHtml()`, `charts.ToInteractiveHtmlDashboard()`, `scene.ToGraphExplorerHtml()` |
| `scene.ToGraphSvg()`, `ToGraphPng()` | `scene.ToSvg()`, `ToPng()` |
| `topology.WithMotion(motion)` | `topology.Motion(motion)` |
| `topology.ToGif(options, motion)`, `SaveGif(path, options, motion)`, `WriteGif(stream, options, motion)` and the three `Apng` methods | `topology.Motion(motion, options).ToGif()`, `.Save("routes.gif")`, `.Save(stream, OutputFormat.Gif)`, and the same with `Apng`. The motion now comes first; `Motion()` without arguments is the route pulse, as before |
| `story.SaveGif("story.gif")`, `SaveApng(...)` | `story.Save("story.gif")`, `story.Save("story.apng")` |
| `story.SaveTranscript("story.txt")` | `story.Save("story.txt")`, or `OutputFormat.Text` for another extension |
| `prepared.WriteAnimation(stream, RasterAnimationFormat.Gif, frames)` on a `PreparedVisualStory` | `prepared.Save(stream, OutputFormat.Gif, frames)` |
| `chart.Save(path, rasterOptions: o)`, `topology.Save(path, options: r, imageOptions: o)` | `chart.Save(path, options: o)`, `topology.Save(path, renderOptions: r, options: o)`. Only named arguments change |
| `RasterImageFormat`, `format.GetMimeType()`, `format.IsSupported()` | `OutputFormat`, `format.GetMediaType()`, `format.IsRasterImage()` |
| `RasterImageFormatExtensions.GetSupportedFormats()`, `GetFileExtensions()` | Removed; `GetFileExtension()` and `FromFileExtension(...)` stay, on `OutputFormatExtensions` |
| `TopologyIconValidationSeverity`, `VisualCanvasLayoutDiagnosticSeverity` | `VisualDiagnosticSeverity` |
| `VisualDiagnosticSeverity.Information` | `VisualDiagnosticSeverity.Info`, in `ChartForgeX.Diagnostics` |
| `TopologySeverity` | Removed; nothing used it |
| Your own `IVisualBlock` class | Also implements `RenderedOutput Render(OutputFormat format, RasterImageOptions? options = null)`: return `new RenderedOutput(format, text)` or `new RenderedOutput(format, bytes)` |

Text files are UTF-8 without a byte order mark, and a missing folder is created instead of throwing. A chart is encoded completely before its file opens, so a format that cannot hold it leaves the existing file as it was. A disk that fills up while the file is written can still leave it incomplete. Draw.io documents and shared page assets are still replaced as whole files.

### Smaller removals

| 5.7 | 5.8 |
| --- | --- |
| `annotation.StrokeStyle(style)`, `annotation.ValueAxis(side)` on a `ChartAnnotation` | Assign the properties: `annotation.StrokeStyle = style`, `annotation.ValueAxis = side` |
| `policy.MaximumPointCount(500)` and the other fluent methods of `ChartResolutionPolicy`: `DecimationMode`, `MaximumMarkerCount`, `MinimumPointCount`, `PointsPerPixel` | Assign the properties, for example `new ChartResolutionPolicy { MaximumPointCount = 500 }` |
| `chart.PlotRegions(regions)` | `chart.PlotRegions.AddRange(regions)`, or `chart.PlotRegion(region)` for each |
| `chart.PlotRegion(item: region)` | `chart.PlotRegion(region)`; the parameter is now called `region` |
| `MermaidIshikawaNode.AddChild`, `MermaidWardleyPipeline.AddComponent` | Removed; the parser fills `Children` and `Components`, which are read-only |

### Changes the compiler does not catch

- **Forced colours.** SVG and HTML output now gives each categorical colour its own texture or dash when the reader uses a forced-colours mode such as Windows High Contrast. Every family follows, also gauges, one-line charts, diagrams and visual blocks: surfaces take the page colour and the first series the text colour. SVG files contain an extra `<style>` rule set, and pattern definitions from the second colour on. Nothing changes in ordinary light and dark rendering or in PNG. Page charts follow too: `RenderWidths` writes one set of rules and patterns for all its widths, and the browser renderer draws textures while the mode is on. `ToCompactSvg()` and stories leave them out.
- **Picture sizes of layered diagrams.** A layered topology with icon nodes no longer keeps an empty margin around the drawing, so the picture can be smaller: one example went from 1390x700 to 1280x510. Check pages and documents that reserve a fixed space for it.
- **SVG in Office documents.** OfficeIMO reads the new SVG style rules from version 4.1.0. Earlier versions refuse the picture, so move OfficeIMO to 4.1.0 or later together with ChartForgeX 5.8.
- **Dates on an axis.** An axis nobody configured writes dates when all its points were made from `DateTime`; it used to write day numbers such as 46,040. A scale, value format, numeric tick step or label of your own still wins, and one numeric point keeps the axis numeric. `x.Scale(ChartScaleKind.Linear)` brings the numbers back. The rows of a horizontal chart follow the same rule: without names they are dates on a time axis, which reads upwards and does not zoom on a saved page, while rows you name, for example with `XDateLabels`, stay categories with the first at the top.
- **Brushing a saved page.** A brush on a zoomed or narrow page now ends at the ticks on screen and reads their captions, also where the page leaves a caption out for lack of room. It used to end at the ticks of the full axis. A narrow page also keeps the labels and formatted ticks of an axis instead of adding numbers between them.
- **Stacks on a saved page.** The readout and the legend now group stacked bars by the stacks the drawing shows. Two bars of one series at the same position keep separate totals, and bars at 0.3 and 0.1 + 0.2 share one. Hiding a series of a 100% stack shares the whole among the others; a share that was too small to draw has its value in the readout, but still no bar.
- **Theme character.** `VisualTheme` can now set the bar style, a pattern, marker and dash per series, the title alignment, the legend position and the size of a donut's hole. The built-in themes keep the earlier look.
- **Markers of a themed line.** A marker shape from the theme or the series now shows on the line and in the legend. It used to show in the legend alone. `Lines(l => l.MarkerMode(ChartLineMarkerMode.None))` removes both.
- **Card shadows** take at most half the padding, so titles keep their distance from the card's edge and the card is larger.
- **Unfilled ranges.** The track of a gauge, ring or progress bar takes a tint of the text colour when the theme's neutral can hardly be told from what lies behind it. In Graphite this shows on light progress bars without a card.
- **A slow mouse click.** On an interactive chart a mouse press held for more than 0.7 seconds now selects the mark like any click. It used to do nothing. Touch and pen keep the long press for the context menu.
- **Two Paretos** in one chart draw their cumulative lines in different colours.
- **Interchange version 3.** `VisualArtifactInterchangeEnvelope.CurrentVersion` is 3. Only topology with containment markers on its edges is written as version 3, and 5.7 and earlier reject such a document. Everything else keeps version 1 or 2.
- **Stored enum numbers.** `TopologyIconValidationSeverity` and `RasterImageFormat` members have other numbers in `VisualDiagnosticSeverity` and `OutputFormat`, so convert stored numbers to names before you upgrade.
- **Local references on schedules.** Classic Gantt charts and timelines draw authored clock times. `VerticalLine`, `VerticalBand` and `XDateLabels` with `DateTimeKind.Local` values now do the same there, instead of being shifted to UTC. Other charts still treat them as instants. In timeline markup a date with an offset is read as UTC instead of the machine's time zone.
- **References outside the axis.** A line or band wholly outside an authored axis range is no longer drawn at the edge of the plot. Its group stays, says so in its description, and preparation reports `annotation.outside-scale`. A band that crosses the edge is cut there.
- **An authored maximum below the data** stays the upper end of the axis. The automatic minimum moves below it.
- **A second Pareto** joins the categories already on the X axis by label. One with other categories throws `ArgumentException` before the chart changes.
- **Equal values** draw a line at the mean instead of failing in `StandardDeviationBand`.
- **Values below zero.** A radar axis starts at its lowest value, so negative values keep their distances instead of meeting at the centre. `y.Bounds(0, maximum)` brings the earlier scale back. A stacked area with only negative values meets the axis at a zero instead of jumping to the top of the positive stack, also on a saved page where a series is hidden.
- **Histogram boundaries.** A value on a bin's published lower bound now always counts in that bin. Rounding used to put some of them one bin lower.
- **Times on an axis.** Steps shorter than a second show their milliseconds. Where the clocks go back, an hour shown twice adds its offset: `02:00 +02:00`, then `02:00 +01:00`.
- **Slices closer than a millionth.** Pie and donut slices take the label at their exact position first, so two slices at nearly equal positions keep their own names and colours.
- **Dense bars.** Static drawings write 4,096 or more bars thinner than a pixel as [one path](https://chartforgex.com/docs/dom-contract/#dense-series-in-static-drawings). They render darker than before, because the path covers a pixel once instead of blending many faint bars.

## Mermaid diagrams keep ranks on one line

*Changed in 5.7.*

Layered Mermaid diagrams now look the way Mermaid.js draws them. If a host relied on the earlier defaults:

- **Ranks no longer wrap.** Nodes sit under the ones that lead to them and a wide source gives a wide drawing. To fold wide ranks into the requested width again, set `RankPlacement = TopologyRankPlacement.Wrapped` on the chart from `ToTopologyChart()`. Topology charts built in code still wrap by default; `TopologyRankPlacement.Aligned` opts them in.
- **Class, state and ER diagrams run top to bottom** when the source states no `direction`. Add `direction LR` to keep a horizontal drawing.
- **An untitled source draws no heading.** `VisualArtifact.Title` is empty instead of `Mermaid flowchart` and the like. The family name moved to `Accessibility.Name`, so the SVG `<title>` still names the drawing. Set the family option `Title` to show a heading.
- **`MermaidResourceLimits.MaximumRasterPixels` defaults to 64000000** (was 16777216), so that a flowchart of a few hundred nodes exports to PNG. Set the old value to keep the tighter limit.
- **Topology SVG leaves out empty attributes** on nodes and edges, such as `data-edge-label=""` or `data-scenario-ids=""`, together with zero label offsets, a zero routing priority and a rank span of one. Read a missing attribute as empty. Host metadata (`data-cfx-meta-*`) is written as given, but the `mermaid.curve.*` facts appear only when the source or its configuration names a curve.
- **Sequence lifelines and fragment frames** use the theme's muted text colour instead of its border colour, and Mermaid lifelines are one pixel wide.
- **Attached notes stand beside what they describe** instead of in a gutter outside the diagram. This applies to every topology chart with aligned ranks; wrapped and manual layouts and unattached notes keep the gutter.
- **Requirement boxes grow with their fields** and wrap rows longer than 260 units. Set `FitLabelToContent = false` on the nodes from `ToTopologyChart()` for the fixed 170-unit boxes.
- **Class boxes and ER columns fit their text** up to 260 units and wrap beyond that. Class nodes with long names carry `MaximumTextWidth = 260`; clear it on the nodes from `ToTopologyChart()` for boxes without a limit.
- **An edge between a group and something inside it** runs inside the group, from its border inwards, instead of around the nested group. This applies to every topology chart with aligned ranks.
- **Text on a node's own `BackgroundColor`** changes to black or white when the theme's text colour falls below 4.5:1 on that fill. So does an edge label on a group's own `BackgroundColor`. Set `LabelColor` to choose the colour yourself.

## Fluent methods named after properties

*Changed in 5.0.*

ChartForgeX 5.0 generates its fluent methods from the model properties, the way CanopyX, ConsoleMonster and HtmlForgeX do. A method has the property's name and no `With` prefix, settings that belong together live in one settings object you configure through a callback, and an object initializer or a plain assignment sets the same property. `Configure*` methods are gone: the callback method is named after the settings object.

| 4.x | 5.0 |
| --- | --- |
| `chart.WithTitle("Orders").WithSubtitle("Weekly")` | `chart.Title("Orders").Subtitle("Weekly")` |
| `chart.WithSize(800, 440)` | `chart.Size(800, 440)` |
| `chart.WithXAxis("Day").WithYAxis("Orders")` | `chart.XAxis(x => x.Title("Day")).YAxis(y => y.Title("Orders"))` |
| `chart.WithYAxisBounds(0, 100)` | `chart.YAxis(y => y.Bounds(0, 100))` |
| `chart.ConfigureXAxis(axis => axis.Minimum = 0)` | `chart.XAxis(x => x.Min(0))` |
| `chart.WithLegend(false)` | `chart.Legend(false)` |
| `chart.WithLegendPosition(position).WithLegendBudget(0.3, 2)` | `chart.Legend(l => l.Position(position).MaxHeightFraction(0.3).MaxRows(2))` |
| `chart.WithDataLabels()` | `chart.DataLabels()` |
| `chart.WithDataLabelPlacement(placement)` | `chart.DataLabels(d => d.Placement(placement))` |
| `chart.WithStackedBars()` | `chart.Bars(b => b.Stacked())` |
| `chart.WithPlainLineStyle()` | `chart.Lines(l => l.PlainStyle())` |
| `chart.WithTheme(theme, ThemeMode.Dark)` | `chart.Theme(theme).ThemeMode(ThemeMode.Dark)` |
| `chart.ConfigureTheme(builder => ...)` | `chart.Theme(builder => ...)` |
| `chart.WithPngOutputScale(2)` | `chart.Raster(p => p.OutputScale(2))` |
| `chart.WithHeatmapCellGap(2)` | `chart.Heatmap(h => h.CellGap(2))` |
| `chart.WithValueFormatter(f)` | `chart.FormatValuesBy(f)` |
| `series.WithColor(color).WithSmooth()` | `series.Color(color).Smooth()` |
| `series.UseThemeColor()`, `series.UseSecondaryValueAxis()` | `series.ThemeColor()`, `series.SecondaryAxis()` |
| `series.WithPointColor(2, color)` | `series.PointColor(2, color)` |
| `series.ConfigureMarkers(m => m.Radius = 4)` | `series.Markers(m => m.Radius(4))` |
| `series.WithDataLabelFormatter(f)`, `WithTooltipFormatter(f)` | `series.DataLabelBy(f)`, `series.TooltipBy(f)` |
| `topology.WithNodeColor(id, color)` | `topology.UpdateNode(id, n => n.Color(color))` |
| `options.LegendPosition`, `options.HeatmapCellGap` | `options.Legend.Position`, `options.Heatmap.CellGap` |
| `chart.XAxisTitle` | `chart.Options.XAxis.Title` |
| `axis.Minimum`, `axis.Maximum` | `axis.Min`, `axis.Max` |

`ChartOptions` now groups its settings: `Legend`, `DataLabels`, `Bars`, `Lines`, `Heatmap`, `Map`, `Pictorial`, `Progress`, `Circle`, `Pie` (pie and donut), `WordCloud`, `Png`, `Gantt`, `Polar` and `StateTimeline`, next to the existing axes and family options. `Chart` exposes each group directly (`chart.Heatmap(...)`), so you rarely need `Options` in a chain. `TopologyRenderOptions` groups its HTML switches under `Html` and its geographic settings under `Geography`.

Methods that do more than set one property keep their own names: indexed and keyed edits (`PointColor`, `UpdateNode`), pairs with a cross-check (`Bounds`, `TickSpacing`, `SizeDomain`), multi-group presets (`DashboardPanelStyle`, `Sparkline`, `Overlay`) and shortcuts that read better than a callback (`Size`, `Padding`, `Legend(bool)`, `DataLabels(bool)`). Immutable values keep `With*`, because they return a new value: `color.WithAlpha(128)`, `theme.WithPalette(colors)`, `colorScale.WithLabels(...)`.

What behaves differently:

- A configure callback edits a copy and installs it only when the callback returns, as `Configure*` did. A generated setter that takes a settings object (`chart.Bars(new ChartBarOptions { ... })`) stores that object.
- A nullable property's setter accepts `null` and restores the default, where some `With*` methods threw: for example `TextStyleOverride.FontFamily(null)` now inherits the family again.
- Validation moved from methods into the property setters, so an invalid value throws the same exception whichever way you set it. The exception's parameter name is now `value`.
- `Underline` and `Strikethrough` keep their style in sync: setting `Underline = true` selects a single underline, and setting `UnderlineStyle` sets `Underline`.

The [fluent API map](fluent-api-map.md) lists every renamed method and moved property.

## One name for each thing

*Changed in 5.0.*

5.0 also settles names and removes duplicate routes, so each task has one spelling. Rename as follows; the compiler finds every call. The names on the right are those of 5.8.

| Old | New |
| --- | --- |
| `ScriptNonce` on `HtmlChartInteractionOptions`, `HtmlInteractiveDashboardOptions` and `HtmlGraphExplorerOptions` | `Nonce`, which marks script elements and moves inline styles into one nonce'd stylesheet. `HtmlChartRenderer` and `HtmlResponsiveChartRenderer` have the same `Nonce` |
| `HtmlInteractiveChartRenderer.BuildFragmentStyle()`, `BuildInteractionScript()`, `BuildFeatureScript()` | `HtmlInteractiveChartRenderer.StyleSheet`, `Script`, `FeatureScript` |
| `HtmlGraphExplorerRenderer.BuildFragmentStyle()`, `BuildInteractionScript()` | `HtmlGraphExplorerRenderer.StyleSheet`, `Script` |
| `HtmlInteractiveTopologyRenderer.BuildInteractionScript(options)` | `HtmlInteractiveTopologyRenderer.Script(options)` |
| `TopologyHtmlRenderer.BuildFragmentStyle(...)` | `TopologyHtmlRenderer.StyleSheet(...)`; the stylesheet for `ThemeMode.Auto` is `AutoThemeStyleSheet(...)` |
| `HtmlResponsiveChartRenderer.InitializationScript`, `Stylesheet` | `HtmlResponsiveChartRenderer.Script`, `StyleSheet`; the stylesheet for `ThemeMode.Auto` is `AutoThemeStyleSheet(chart)` |
| `HtmlEnhanceAssets.Style`, `StyleFile` | `HtmlEnhanceAssets.StyleSheet`, `StyleSheetFile` |
| `flow.ToInteractiveHtmlPage(context, configureLocalization)` (and fragments, and sequences) | `flow.ToInteractiveHtml(context, o => o.Localization...)` with `HtmlInteractiveDiagramOptions`, which also has `Nonce` |
| `HtmlGraphExplorerTheme` and `options.Theme` on `HtmlGraphExplorerOptions` and `GraphSceneStaticRenderOptions` | `ThemeMode` and `options.ThemeMode`; `System` is `ThemeMode.Auto` |
| `TerminalTextTone` | `Tone`: `Default` is `Tone.None`, `Accent` is `Tone.Info`, `Error` is `Tone.Danger` |
| `TerminalTabIcon` | `Icon` keys from `TerminalTabIcons`; `TerminalTabIcon.None` is `Icon.None` |
| `VisualCanvasInfoTileIconKind`, `VisualCanvasInfoTileLayer.IconKind` | `Icon` keys from `VisualCanvasIcons` on `VisualCanvasInfoTileLayer.Icon`; the tile's text badge is `IconText`, and `InfoTile` takes `iconText` and `icon` |
| `AddInfoTileWithTextOptions(...)` | `InfoTile(..., textOptions: ...)` |
| `Accent` with `AccentOverride` on info tiles and hero badges | one nullable `Accent`; null uses the theme accent |
| `TreeViewIcon` | `Icon?` on `TreeViewItem.Icon`: null follows the item kind, `Icon.None` paints nothing, `TreeViewIcons.File` and `TreeViewIcons.Folder` draw the outlines, other keys draw a question mark |
| `Status` (a `Tone`) on metric cards, card details, list items, table cells, strip items, timeline events, workload rows, segmented items, flow steps, lanes and connectors and table rows and cells; `ChartTableCell.BadgeStatus` | `Tone`, `BadgeTone`; the `status` parameters are now `tone` |
| `TopologyEdge.LabelAnchorX`, `LabelAnchorY`, `HasLabelAnchorOverride`; `WithEdgeLabelAnchor`, `ClearEdgeLabelAnchor` | `TopologyEdge.LabelAnchor` (a `ChartPoint?`), set through `UpdateEdge(id, e => e.LabelAnchor(point))`; `null` clears it |
| `WithEdgeLabelAnchorNode(id, nodeId)` | `TopologyEdge.LabelAnchorNodeId`, set through `UpdateEdge(id, e => e.LabelAnchor(null).LabelAnchorNodeId(nodeId))`. 4.x cleared a point anchor; setting `LabelAnchorNodeId` alone keeps it, so clear `LabelAnchor` as shown when the point should not come back after the node anchor is removed |
| `WithEdgeLabelAnnotationOffset(id, x, y)` | `UpdateEdge(id, e => e.LabelOffsetX(x).LabelOffsetY(y).LabelAnchor(null))` |
| `WithEdgeRouteLane(id, lane)` | `UpdateEdge(id, e => e.RouteLane(lane))`; setting `RouteLane` now always fixes the lane, including zero |
| `EnableHtmlScenarioControls`, `EnableHtmlScenarioPanel`, `EnableHtmlSelectionPanel`, `EnableHtmlFindControls` and the other `EnableHtml*` and `Html*` properties on `TopologyRenderOptions`, and the matching `WithHtml*` methods | `.Html(h => h.ScenarioPanel())` and so on; turning a panel or control on also turns on the interactions it needs |
| `WithSelectedNode`, `WithSelectedEdge`, `WithSelectedGroup` | `SelectedNodeId`, `SelectedEdgeId`, `SelectedGroupId` |
| `topology.WithTheme(theme, mode)` | `topology.Theme(theme).ThemeMode(mode)` |
| `AddMapRoute`, `AddMapRouteBetweenPoints` | `MapConnector`, `MapConnectorBetweenPoints` |
| `AddRadarArea` | `Radar` |
| `AddColumnLineCombo`, `AddColumnAreaCombo` | `BarLineCombo`, `BarAreaCombo` |
| `AddTimelineRange(name, start, end)` | `TimelineItem(name, start, end)` |
| `WithPalette(params string[])`, `WithPointColor(index, "#hex")`, `WithPointColorRange(start, count, "#hex")` | the `ChartColor` overloads, with `ChartColor.FromHex("#hex")` |
| `ChartOptions.PictorialPngFallbackShape` and the shape argument of `WithPictorialSvgPath` | removed; SVG and native PNG both draw the custom path |
| `TextStyleOverride.FontWeight` as a string (`"700"`, `"bold"`) | an `int?` from 1 to 1000 (`700`) |
| `VisualArtifactSize` | `VisualSize` |
| `PreparedVisual.ToRgba`, `SvgRasterizer.ToImage`, `CapturedVisualLayer.ToImage`, `VisualMask.ToImage`, `ImageComposition.ToImage` | `ToRgbaImage` |
| `PreparedVisual.ToSvg(idPrefix)`, `VisualSvgOptions.IdPrefix` | `ToSvg(idScope)`, `VisualSvgOptions.IdScope` |
| `string` colours on topology nodes, groups, edges, details, stripes, legend items, hierarchy items and icons (`Color`, `BackgroundColor`, `BorderColor`, `LabelColor`, `LabelBackgroundColor`), on flow steps, lanes and connectors and artifact legend items, `TopologyIconSvgPackImportOptions.DefaultColor`, and the `color`/`backgroundColor` parameters of `EdgeStripe`, `NodeDetail`, `Lane`, `Connector`, the `TopologyLegend` methods and `TopologyIconPack.Icon` | `ChartColor?` (`ChartColor` for stripes): `ChartColor.FromHex("#2563EB")`, `ChartColor.Transparent` for `none`, and `ChartColor.FromHex("#2563EB").WithCssVariable("--brand")` for `var(--brand, #2563EB)`. A CSS variable now always carries its fallback colour |
| `ChartColor` equality through `ValueType.Equals` | `ChartColor` implements `IEquatable<ChartColor>`, `==`, `!=` and `ToString()` (its CSS form) |
| `chart.WithPngOutputScale(...)`, `WithPngFont(...)`, `ChartOptions.PngOutputScale`, `PngSupersamplingScale`, `PngTextHinting`, `PngFont*`, `ChartPngOutputScale` | `ChartRasterOptions`, `chart.Raster(p => ...)`, `ChartOptions.Raster`, `ChartRasterScale`; the settings apply to every raster format |
| `PngOutputScale`, `PngSupersamplingScale`, `PngTextHinting` on grids, blocks, canvases, stories and topology options | `RasterScale`, `RasterSupersampling`, `RasterTextHinting` |
| `GetPngFontInfo`, `PngFontInfo`, `PngFontSource` | `GetRasterFontInfo`, `RasterFontInfo`, `RasterFontSource` |
| `AddStateTimelineLane(name, segments, summary, group)`, `ChartSeries.CreateStateTimelineLane(id, name, segments, summary, group)` | `StateTimelineLane(name, segments, group, summary)`, `ChartSeries.CreateStateTimelineLane(id, name, segments, group, summary)`, the same order as the Gantt lane methods |
| `WardleyMapBlock.SetStages(...)` | `Stages(...)` |
| `VisualStoryStyleOptions.MacOS(bool light)`, `Windows(bool light)`, `Linux(bool light)` | `MacOS(ThemeMode mode)` and so on |
| `ChartForgeXMarkdown.ExtractTopologyBlocks(...)` | `VisualMarkupScanner.ExtractBlocks(...)` filtered to `VisualMarkupKind.Topology` |
| `ChartSeries.ConfigureTrendLine(...)` | `ChartSeries.TrendLine(...)` |
| `SvgVisualBlockRenderer`, `PngVisualBlockRenderer`, `HtmlVisualBlockRenderer` and the grid, canvas, story, terminal and fact-block renderer classes | the `ToSvg`, `ToPng`, `ToRgbaImage`, `ToHtmlFragment` and `ToHtml` extensions |

## Shared theme mode, tone and icon types

*Changed in 5.0.*

ChartForgeX now uses the `ThemeMode`, `Tone` and `Icon` types that every Evotec rendering engine shares. They live in the `ChartForgeX` namespace, so code in a `ChartForgeX.*` namespace needs no new `using`; other code adds `using ChartForgeX;`. Rename the old types and values:

| Old | New |
| --- | --- |
| `VisualThemeMode.Light`, `VisualThemeMode.Dark` | `ThemeMode.Light`, `ThemeMode.Dark` |
| `VisualStatus.None`, `Neutral`, `Warning`, `Info` | `Tone.None`, `Tone.Neutral`, `Tone.Warning`, `Tone.Info` |
| `VisualStatus.Positive`, `VisualStatus.Negative` | `Tone.Success`, `Tone.Danger` |
| `TopologyTone.Automatic` | `Tone.None` (follows the health status, as before) |
| `TopologyTone.Good`, `Warn`, `Bad` | `Tone.Success`, `Tone.Warning`, `Tone.Danger` |
| `TopologyTone.Info`, `TopologyTone.Neutral` | `Tone.Info`, `Tone.Neutral` |
| `VisualIcon.None` | `Icon.None` |
| `VisualIcon.ForkKnife`, `Flame`, `Lightning`, `Droplet`, `Runner`, `Bicycle`, `Person` | `MetricCardIcons.ForkKnife`, `MetricCardIcons.Flame`, `MetricCardIcons.Lightning`, `MetricCardIcons.Droplet`, `MetricCardIcons.Runner`, `MetricCardIcons.Bicycle`, `MetricCardIcons.Person` |

What behaves differently:

- `ThemeMode` gains `Auto`, which is now the default for charts, chart grids, topology, visual blocks and sequence diagrams (canvases and stories still start dark). Static SVG, PNG and raster output paints `Auto` as light, so a file that never set a mode renders exactly as before. HTML output of an `Auto` model now follows the viewer's `prefers-color-scheme`, as CanopyX and HtmlForgeX pages do; see [following the viewer's colour scheme](../embedding/#auto-theme-mode-in-html). Set `ThemeMode.Light` to keep a light-only page. `ThemeMode` values are renumbered (`Auto` is 0, `Light` 1, `Dark` 2): code that stored the numeric value of the old enum must map it again. `VisualThemeBuilder.Colors(ThemeMode.Auto)` and `VisualTheme.WithPalette(ThemeMode.Auto, ...)` edit the light palette. `VisualRenderContext.ThemeMode` reports the resolved mode, so it is `Light` for an `Auto` request.
- `Tone` and `Icon` are value types, so `switch` statements over them become comparisons or a `switch` on `Tone.Name` and `Icon.Key`. A tone property is never null; `Tone.None` means unset.
- Visual blocks paint `Tone.Muted` with the muted text colour. A named tone such as `Tone.Named("accent")` or `Tone.Named("maintenance")` uses the theme colour role of that name (`VisualThemeColorToken`); a name the theme does not define paints as neutral. Topology rings, relationships and edge chips follow the same rules and keep their `tone-good`, `tone-warn` and `tone-bad` classes.
- `EdgeChip(edgeId, text, tone, iconId)` takes a `Tone?`; leaving it out still gives a neutral chip.
- Metric and radial metric cards draw the keys listed in `MetricCardIcons.All`. Any other key, such as `Icon.Named("tabler:server")`, draws a small default ring instead of the lightning bolt the old enum fell back to.
- Interchange documents and topology metadata store tones by their lowercase name: table rows and cells, flow steps, lanes and connectors write `success` and `danger` where they wrote `Positive` and `Negative`, and `chartforgex.region.tone` holds `success`, `warning` or `danger` where it held `Good`, `Warn` or `Bad`. Documents written by earlier versions keep the old spellings: flow documents with them are rejected, and table statuses and topology tones read them as unknown named tones that paint neutral. Regenerate such documents from the model. Theme modes keep their enum names (`Light`, `Dark`) and accept `Auto`.
- The markup language accepts `auto` for `theme` and `themeMode`, and `danger` and `muted` as table and flow statuses.

## One diagram theme

*Changed in 4.0.*

Mermaid's `default` and `dark` themes now select the native Graphite theme in light or dark mode, the same as source without a theme. Flowcharts no longer turn lavender with yellow clusters, Sequence participants no longer pick up Mermaid's pastel and grey preset paints or drop shadows, and the dark preset's `#333` canvas is gone. The named alternatives `base`, `forest`, `neutral`, `neo`, `neo-dark` and the `redux` family remain explicit opt-ins and render as before. Authored `themeVariables`, `classDef`, `style` and host themes still take precedence over the defaults.

Every diagram family draws on the theme's card surface, like a Graphite chart: white in light mode and the dark card in dark mode, instead of the page grey. Node surfaces step four percent from the card toward the ink, so cards read as raised in both modes. Diagram headings use the shared chart scale, 17 pixels wide and 15 compact, instead of a fixed 20-pixel minimum; node and edge captions keep their 13-pixel minimum.

Content-sized families trim their canvas to what they draw plus the standard padding when the host does not set a size:

- `MermaidTreeViewRenderOptions.Width` and `Height`, `MermaidRailroadRenderOptions.Width` and `Height`, and `MermaidIshikawaRenderOptions.Width` and `Height` are nullable and default to null. Tree views trim to their widest row and wrap no wider than 720 pixels; railroad grammars and Ishikawa cause lanes use their measured natural frame. Set a value to restore a minimum (railroad, tree view height) or a fixed frame (Ishikawa).
- `MermaidBlockRenderOptions.Height` and `MermaidPacketRenderOptions.Height` are nullable. Null ends the frame where rows stop growing, up to the former 420 pixels. Set a height to keep a fixed frame.

Venn set captions slide into their set's exclusive region and keep clear of the outlines of sets they do not belong to. A caption that would have to shrink noticeably to stay clear keeps its readable size inside its own sets instead.

This is a visible change for any output that relied on the Mermaid presets or the fixed frames. Regenerate visual baselines deliberately after reviewing both modes.

## Product typography

*Changed in 4.0.*

The shared product face is Archivo, replacing the Calibri/Carlito chart defaults and the separate gallery font alias. JetBrains Mono supplies technical text. Use `ChartFontStacks.ProductSans` and `ChartFontStacks.ProductMono` for the complete stacks. The core package bundles native TrueType and matching browser WOFF2 faces; consumers no longer need to register gallery Carlito files to reproduce the default typography. Custom font requests remain explicit.

All built-in sans presets, including Report, Editorial, Candy and the dashboard presets, use Archivo. Terminal uses JetBrains Mono. Each preset retains its palette and geometry choices; Graphite's revised type scale is listed below. The former system, humanist, geometric, rounded, serif and mono stacks remain available through `ChartFontStacks` for explicit `FontFamily(...)` choices. Ordinary example hosts share the bundled faces; typography demonstrations retain their authored fonts.

This is a visible change: glyph widths, line breaks, fitted label counts and content-sized diagram dimensions can differ. Inspect compact and wide output in both modes before accepting new visual baselines. Existing prepared artifacts retain their captured typography; prepare them again to adopt the new face. Numeric hosts should use `font-variant-numeric: tabular-nums`. See [product typography](typography.md) for font delivery, pinned OFL provenance, supported weights and fallback-script limitations.

Graphite uses the shared chart type scale: titles are 17 pixels wide and 15 compact; subtitles 13/12; ticks and data labels 12/11; legends 12.5/12. Compact means narrower than 480 logical pixels. Panel titles use 15/14 pixels, and centre values follow the radius-based 20–40 pixel clamp. Chart text below 10 logical pixels is hidden rather than painted as tiny text. See the [role mapping](typography.md#chart-roles-in-the-shared-type-ramp) for weights, the remaining roles and explicit-size precedence.

A prepared topology table retains its measured type scale when restored or placed in a new viewport, including the proportions of headings and cells. Compact captures carry the complete theme in a version 2 definition. Charts and source diagrams resolve their shared theme for the requested width. Reset to `VisualTheme.Graphite()` to restore the complete canonical scale; `new VisualTypography(...)` supplies an explicit custom scale.

### Categorical palette v2

The default categorical palette has ten slots: blue, teal, orange, violet, magenta, red, gold, green, cyan and charcoal. Orange is slot 3, and the sixth slot is red rather than another blue. Pie and donut colours follow value rank rather than source position; point-colour overrides still follow their source observations. Excess slices aggregate into a separate neutral grey Other. Unscaled hierarchy children inherit their parent's hue with lightness variation; an explicit colour scale continues to encode its supplied colour observations.

Automatic series colours stay distinct when the base palette is exhausted or identity hashes collide. Additional series use shade extensions and report `palette.extended` so crowded charts can be split or aggregated. Identity collisions resolve in identifier order: adding or removing a colliding identifier can recolour a series. Assign explicit colours when a linked application needs a fixed mapping. Explicit paint and semantic state colours keep their configured meaning.

Shared SVG categorical bindings use `--hfx-color-chart-series-1..10` and `--hfx-color-chart-other`. These data fills are separate from the UI series ink roles, whose text and control contrast requirements remain in effect. Use the generated contract and `SvgColorVariables.SharedRoles()` together when migrating a host.

## Layout and authoring changes

*Changed in 4.0.*

In Layered layouts a `TopologyGroup` with a width and height but no coordinates is now placed automatically, with that size as its minimum. Earlier versions drew every such group at the origin, on top of each other. Set `X` and `Y` on the group to fix it in place. Automatic nodes also follow their edges when only part of the chart has authored coordinates.

Automatic Swimlane layouts now honor existing `TopologyGroup.LayoutDirection` when it differs from the inherited direction. Such diagrams use the existing recursive native group composer: the local region follows its authored direction and preserves membership/containment, while process ranks are no longer globally aligned across every responsibility. Leave the direction null, or equal to its inherited/global direction, to retain the incumbent shared-rank lane path. Source links from a member to outside the group retain the existing parent-direction inheritance; a shell-to-shell handoff does not erase a local direction.

`TopologyRenderOptions.LayeredNodeSpacing` and `LayeredRankSpacing` now apply to automatic Swimlane layouts as well as Layered layouts; null retains the old Swimlane 24/96 spacing constants. The new nullable `SwimlaneIgnoreCrossLaneRankConstraints` changes ranking only when true, through the existing native rank owner, and preserves real edges/ports and authored rank minima. It is host render policy, not a new portable editable-layout protocol. Use the source-owned `swimlane-native-layout-depth.mmd` and complete downloadable program for a before/after consumer example.

Charts, grids, topology, flow and sequence diagrams all render through the same native scene, so most changes below apply to every model. The [call mapping table](consumer-capabilities.csv) maps calls seen in real projects to their replacement and an example; it covers those calls, not every member of ChartForgeX.

The unified authoring API uses the coordinated 3.0.0 package family. Upgrade the ChartForgeX packages used by a consumer together, then migrate the calls below. The earlier 2.0.0 packages introduced the separate Visuals and Stories assemblies; they do not contain the later theme, observation and series-identity changes.

Treemaps display their group and leaf captions by default. An explicit `DataLabels(false)` on the chart or `ShowDataLabels = false` on its series still hides them. `Treemap(options => options.ShowValues = false)` keeps the names while hiding their numeric values.

Word cloud terms are horizontal by default; the previous default tilted some terms by 12°. Call `WordCloud(w => w.Angles(new double[] { -12, 0, 0, 12, 0 }))` to keep the old placement, or pass your own pattern such as `0, 90`.

Funnel and Pyramid charts now show their stage captions by default, because neither has a legend or axis to name its stages. This is a visible change: a chart that relied on the old opt-in default gains captions and gives its stages correspondingly less room. Call `DataLabels(false)` on the chart, or `ShowDataLabels(false)` on the series, to keep the previous caption-free output.

## Unified authoring contracts

*Changed in 3.0.*

### Series paint and text callbacks

`ItemStyleBy<TDatum>`, `Fill`, `StrokeStyle`,
`DataLabelBy` and `TooltipBy` add general series authoring
without replacing existing calls. `PointColor` and other ordinal overrides
remain useful for fixed source positions. A non-null datum callback field takes
precedence over them; null inherits their presentation. Use each family's typed
authored observation rather than its internal numeric projection.

For a dashed forecast, replace repeated segment workarounds with
`series.StrokeStyle(new ChartStrokeStyle(dash: new[] { 7d, 4d }))`.
Use the general label formatter for a primary observation caption and keep typed
endpoint/statistic formatters when their additional measured fields are needed.
No API removal is required for these capabilities. See
[chart paint and formatters](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/chart-styling.md) for the complete contracts.

Primary caption precedence is consistent across families: a general formatter's
non-null output, then an authored point label, then the family default. For
Pie/Donut, an authored point label therefore takes precedence over the pie-specific
label formatter. Funnel/Pyramid and Chord point labels replace the complete primary
caption, and single-ring center captions honor the resolved observation label. A
Chord caption such as `PointLabel(0, "North")` previously became `North 20`
under `LabelAndValue`; it now stays `North`. Leave the point label unset to retain
the family-composed name and totals, or return the complete caption from
`DataLabelBy`. Empty captions also remove their label geometry and
space reservation. Remove an
authored point label when the specialized family formatter should supply it.
Typed endpoint, statistic and secondary-caption formatters keep their separate
measured-field contracts.

Quadrant source endpoint names now populate separate `chart.Options.XAxis.Labels` and `YAxis.Labels`; they are no longer joined into `XAxisTitle` or `YAxisTitle`. Read the label at `.25`/`.75` for paired low/high names. Native chart callers can still author independent axis titles normally. Source `chartWidth`/`chartHeight` apply unless the corresponding host render option is explicitly assigned. Setting `Width = 960` intentionally overrides a different source width; leaving it unassigned retains source precedence. Existing render-option CLR property signatures are unchanged.

Scatter observations can capture detached `ChartMarkerOptions` through `PointMarkers`, inspect authored copies through `GetPointMarkers`, and clear a single override through `ResetPointMarkers`. Rebuild and reprepare artifacts after source edits; a previously prepared scene remains detached. The API does not add per-point marker ownership to other families.

`ChartFlowStyle` adds optional outline dash and phase parameters to its constructor. Existing source calls retain their defaults when recompiled; rebuild precompiled consumers because the constructor's CLR signature changed. Sankey and Chord share the same immutable style snapshot.

Numeric and typed transactions use the same `ChartObservationChange<T>` payload and `ChartObservationChangeKind`. Replace `ChartPointChange` with `ChartObservationChange<ChartPoint>` in factories, arrays, enumerables and helper signatures. Read its nullable `Value` instead of the former `Point` property. `Append`, `Replace` and `Remove` keep their names; removal has no value. Replace the former `ChartPointChangeKind` with `ChartObservationChangeKind` in switches and comparisons. Its operation values remain `Append = 0`, `Replace = 1` and `Remove = 2`.

`ApplyPointChanges` retains its bounded enumeration, cancellation, atomic validation, rolling source order, identity and presentation rules. It accepts the generic point payload directly; typed families keep their existing `ApplyBubbleChanges`, `ApplyFinancialChanges`, `ApplyRangeChanges` and `ApplyDifferenceChanges` methods. Rebuild compiled consumers after changing the public payload type.

Use the same immutable `VisualTheme` and explicit `ThemeMode` for every visual model. Replace `ChartTheme` and `TopologyTheme` with the paired `VisualTheme.Graphite()` theme (or `VisualTheme.Accessible()` for a colorblind-safe palette), then select `Dark` through `Theme(theme).ThemeMode(ThemeMode.Dark)`. Replace mutable theme and brand-kit edits with `theme.Configure(builder => ...)`; assign the returned snapshot. Palette colors live in `builder.Light` and `builder.Dark`, typography in `builder.Typography`, and geometry/effects in their named builder properties. Local canvas/story/window controls live in their owning style options.

Replace independent `VisualCanvasTheme` text paints with `canvas.Style(...)`: `TileLabelColor`, `TileValueColor`, `TileDetailColor` and `HeroBadgeTextColor` preserve independent authored roles. A null override inherits the selected shared theme; changing the canvas mode does not discard an explicit color. Title and other positioned text keep their existing text-layer color options.

Wrap mixed chart/factual grids with `grid.ToVisualArtifact(id)` from `ChartForgeX.VisualArtifacts` in the Visuals package. It measures the natural logical size through the native grid layout without rendering child visuals. Remove consumer helpers that parse SVG dimensions or rasterize a grid to discover its size. The envelope borrows the mutable grid; create a fresh envelope after changing its layout or headings.

Replace full-theme `FromThemeJson`/`ToThemeJson` with `FromJson`/`ToJson`. The former generated-color `FromJson` importer is `FromPaletteJson`. Version-1 full themes remain readable; independent plot border/radius, axis-title size and monospace family have explicit backward defaults. Shared effects apply to both modes. The Report preset uses shadow opacity 0.10 in both modes. Grids use their own theme and mode instead of inheriting the first child implicitly. Add `PanelThemes()` when independently authored panel themes must remain visible, such as preset comparisons. Each child then retains its mode, typography, native font request and SVG color mappings; the grid context's theme and font style the outer frame. See [theme ownership](api-conventions.md#one-theme-and-an-explicit-mode) for context precedence and pagination.

Keep a stable series handle instead of configuring by display name or collection position. Use `ChartSeries.CreateLine(new ChartSeriesId("orders"), "Orders", points)` and `chart.Series(series)`, or the corresponding typed factory. Direct numeric construction requires an explicit ID. Replace `InteractionKey`/`WithInteractionKey` with that construction-time ID. Duplicate labels are permitted; duplicate series IDs within one chart are rejected. Use `Name` to rename display text, and `MoveSeries`/`RemoveSeries`/`ClearSeries` for the read-only series view. Automatic IDs from fluent methods such as `chart.Line(...)` are local and do not synchronize across charts. The `cfx:auto:` prefix is reserved. Automatically identified series remain owned by their original chart; construct a series with an explicit ID when it must move between charts.

Series take their default categorical color from their position again, so the first series is always the theme accent. Charts that need colors to stay stable through reorder, reconstruction and membership changes, such as linked dashboards, opt in with `SeriesColorAssignment(ChartSeriesColorAssignment.Identity)`, which derives the palette slot from each explicit series ID. Explicit colors and semantic states retain precedence; palettes with finitely many entries can repeat. Set a series color when the report requires a particular or unique color. Series without an explicit ID and part-to-whole category palettes retain their ordinal behavior.

For chart scenario routes, use `SeriesStep(series.Id, ...)` with `ChartForgeX.Interactivity.Html` in scope. The string overload targets the exact stable ID, including numeric strings: `"0"` identifies a series whose ID is `new ChartSeriesId("0")`. Replace positional series targets with the intended handle's `Id`. See [series identity and scenario steps](../interactivity.md#semantic-series-identity) for synchronized charts and source observation IDs.

Replace `WithPointKey` with `ObservationId(index, new ChartObservationId("item-id"))` where a stable authored identity is needed. Typed-family source ordinals now count observations, not encoded members. Read `FinancialValues` for Candlestick/OHLC, `Bubbles` for Bubble, and the named range/error/box/dumbbell/difference collections for their families. Numeric `Points` is empty and read-only for these kinds. Replace tuple-member edits with `Update*` for one complete observation or `Replace*` for the entire sequence. Single-item updates preserve ID and point styling; whole replacements clear per-observation metadata after successful validation.

Slope sequences no longer require exactly two points. The collection overload `Slope(name, points)` and explicit-ID `ChartSeries` construction accept an empty retained series or two or more ordered stage observations; one point is rejected. The two-value `Slope` overloads retain their existing endpoint labels and defaults. Configure category labels explicitly for a collection. `BreakBefore` remains a gap; missing stages are not synthesized. Set `Options.SlopeOrientation` to `Horizontal` for physical Y categories with primary or secondary physical X values; existing vertical orientation remains the default. TrendLine still owns exactly two derived rendering endpoints, even when its fitting source contains more observations.

Ordinary numeric `Points` still implements `IList<ChartPoint>`, with owner-controlled insert/remove/clear operations. Existing observation identities and presentation now follow their points through structural edits; index replacement preserves them, and clearing removes them. `SourcePointCount` reflects the current ordinary point count. A cast to the former concrete `List<ChartPoint>` is unsupported.

Derived points from decimation, histograms and regressions are now read-only, including index replacement and `Clear`. Rebuild those series from the changed complete source observations, then replace the attached series with the same explicit series ID when the measure should retain its identity. This keeps reduced source indices, bin contributor facts and fitted-source snapshots consistent; point presentation remains configurable.

Calendar and map exports retain IDs assigned to their normalized observations. Duplicate dates and region aliases are combined during ingestion; assign IDs to the resulting `CalendarItems` or `RegionValues` indices. Each populated calendar cell represents one normalized observation. Missing days or regions have no authored observation ID. Native SVG and the HTML selection event expose the same captured observation ID.

Typed point metadata uses one `data-cfx-source-point` ordinal plus named raw facts such as `start`/`end` or `open`/`high`/`low`/`close`. Remove dependencies on `data-cfx-source-0-*` tuple-member fields. Raw-sample box plots retain their original sample count and raw samples; replacing or updating their summary clears stale sample provenance.

State timelines and Gantt lanes retain complete `StateTimelineSegments` and `GanttLaneItems`; their numeric `Points` view is empty and read-only. Replace interval/point-label edits with `UpdateStateTimelineSegment` or `UpdateGanttLaneItem`, and use the corresponding `Replace*` operation for a complete sequence. Factories and full replacements sort by time; an individual update preserves its observation index and ID while the renderer places it by time. Use `CreateStateTimelineLane` or `CreateGanttLane` to configure a retained handle with an explicit ID. Empty lanes export a no-data state.

Categorical `HeatmapCells` now exposes every column, including null masked cells. Replace edits to raw points or parallel labels with `UpdateHeatmapCell` or `ReplaceHeatmapCells`; the cell owns its state, text, tooltip and link. `ObservationCount`, `SourcePointCount` and categorical `data-cfx-point` indices include masked columns. Select a cell by its column index or authored observation ID rather than its previous position among visible cells. `CreateHeatmapCategoryRow` accepts a stable series ID; the lane and categorical-row `Add*` conveniences also accept a named `id`.

Relationship series and typed Waterfall series also expose an empty read-only `Points` view. Their nodes, links, hierarchy items or waterfall items own the data; incompatible raw-point mutation fails immediately. Numeric Waterfall series keep their editable XY observations.

Gantt dependencies belong to the chart and refer to retained series handles. Replace `AddGanttDependency(predecessorIndex, successorIndex)` with `GanttDependency(predecessor, successor)` after attaching both series. The `dependsOn` argument of the fluent `GanttTask` and `GanttMilestone` accepts an already attached predecessor handle and adds the same chart-owned relationship. `ChartGanttItem` and standalone Gantt factories describe schedule observations without dependencies. Read `PredecessorId` and `SuccessorId` from the detached `GanttDependencies` snapshot. Moving a series preserves its links; removing either endpoint removes the link, and `ClearSeries` clears every link. Clearing observations temporarily hides their connectors while retaining the attached series and its relationships; restoring observations on that handle restores those connectors.

Option callbacks now clone, configure and install an independent result. Callback exceptions leave the owner unchanged. Do not mutate a reference retained from a previous getter or from inside a callback to configure the newly installed state; use the current property or another callback. Constructors and owners share flat-bar/plain-line/horizontal-guide defaults. Assigning default values remains explicit, including false text-style overrides.

The [API conventions](api-conventions.md#one-theme-and-an-explicit-mode) contain current examples and ownership details. Upgrade and test your own application against the new packages before you ship; compiling against the source alone doesn't show how an installed host behaves.

For embedded ordinary charts, replace runtime re-execution and manual SVG replacement with `ChartForgeXCharts.mount(section)` and its retained controller. Pass fresh `ToInteractiveHtmlFragmentWithoutAssets` output to `controller.update(...)`; retain the generated section's prepared metadata with its SVG. Explicit series and observation IDs preserve appropriate selection through reordered data, while anonymous point ordinals clear on full replacement. Call `controller.dispose()` when removing a view, and mount it again after reconnecting. `controller.resize()` refreshes browser geometry; native design-size changes require another C# preparation and update. See [updating embedded charts](../interactivity.md#updating-embedded-charts).

Connected hosts can also use `HtmlInteractiveChartRenderer.PrepareSection(chart, viewport, configure)` to capture an asset-free section and its matching detached `PreparedVisual`. Register `controller.connectNative(callback, { basis: initialNativeToken, axes: ['x'] })`; the callback uses the request's committed basis to prepare the next section and returns `{ html, basis }`. The adapter advances that basis only when it accepts the section. `ChartAxisProjection.ConstrainViewport(...)` owns coordinate conversion, reversal and domain confinement. Reset prepares with a null viewport. See [connected native X windows](../interactivity.md#connected-native-x-windows) for the host bridge, supported families and advanced channel callbacks.

## Cartesian viewport preparation

*Changed in 3.0.*

Native and HTML preparation accept one nullable `ChartCartesianViewport` input. Wrap an X-only window instead of passing `ChartAxisWindow` directly:

```csharp
var viewport = new ChartCartesianViewport(x: new ChartAxisWindow(2, 8));
var detail = chart.Prepare(context, viewport);
var section = renderer.PrepareSection(chart, viewport, configure: Configure);
var full = chart.Prepare(context, null);
var resetSection = renderer.PrepareSection(chart, null, Configure);
```

The one-argument `chart.Prepare(context)` continues to implement `IVisualRenderable` and means the full view. `PrepareSection(chart, configure: Configure)` also prepares the full view. Remove casts such as `(ChartAxisWindow?)null`: plain null now has one meaning on both surfaces. An omitted axis inside a Cartesian viewport retains its full-data domain; the viewport constructor requires at least one explicit axis window, so use null rather than an empty viewport to reset.

`ChartAxisWindow` also carries `MaximumInclusive`, defaulting to true for existing two-argument authored windows. Preserve it when copying a projection/window or decoding native `sourceViewport`/bookmark JSON. Calendar gesture windows have exact canonical bounds and `MaximumInclusive == false`; dropping that property would include an extra band. Unit spacing accepts an exclusive maximum only at an exact captured calendar boundary; an interior exclusive maximum is rejected. Default inclusive raw Unit windows still select complete bands. Continuous, logarithmic and ordinal windows accept exclusive finite maxima normally. HTML uses optional boolean `maximumInclusive`, with omission meaning true. Native structured `setViewport` accepts false; the two-number X/Y conveniences remain inclusive.

`ChartAxisWindow` replaces the separate `ChartXViewport` and `ChartYViewport` bound types, and `ChartAxisProjection` replaces their projection types. A Cartesian request accepts four physical windows: X, Y, SecondaryX and SecondaryY. Primary and secondary value windows can coexist; horizontal mixtures use SecondaryX. `ChartValueDomain.FullData` remains the default; opt into `VisibleCategories` for independent automatic value fitting from the category window. See [Cartesian viewports](api-conventions.md#cartesian-viewports) for source membership, bounds and detached projections.

Rename the series property `YAxis` to `ValueAxis`, and `UsePrimaryYAxis()`/`UseSecondaryYAxis()` to `PrimaryAxis()`/`SecondaryAxis()`. Configure the physical X/SecondaryX value axes for horizontal charts and Y/SecondaryY for vertical charts. There are no aliases. Physical annotation and plot-region Y assignments keep their coordinate meaning.

Native JavaScript connection `axes` is a distinct array such as `['x', 'secondaryY']`; concatenated `'xy'` strings are removed. Programmatic source windows remain independent of gesture-axis selection. Captured chart bookmarks use version 2 with one `nativeViewport` keyed by physical axes, replacing separate `xWindow`/`yWindow` fields. Recreate older native-window bookmarks from the application source state.

A zoom request from `connectNative` or `connectViewport` now names only the axes it changes: the category axes for the toolbar buttons and the wheel, and the value axes for Shift-wheel. Before, it named every connected axis. After a pan has moved a fitted value range, the next category request also names that value axis so the host fits it again: a zoom sends its `top`/`bottom` (`left`/`right` on a horizontal chart) beyond the full range, where `ConstrainViewport` returns null, and a window request sends its full range in `sourceViewport`. `left`/`right` and `top`/`bottom` arrive only for a direction the request names, so check for them before reading, and keep the window you already have for an axis the request leaves out. A connection that covers one direction still zooms that one. `connectXViewport` requests keep their shape: `left` and `right`, without `axes`.

Construct uncertainty observations with `new ChartErrorBar(x, y, xBounds: new ChartErrorBounds(...), yBounds: new ChartErrorBounds(...))`. The four-number Y-only constructor and ambiguous `Lower`/`Upper` members are removed. For a former Y-only error bar use `new ChartErrorBar(x, y, yBounds: new ChartErrorBounds(lower, upper))`. Empty/default error bars reject on intake because an observation must declare an interval. Both supplied intervals are immutable and independently validated.

An explicit topology node `LabelColor` applies to its title and subtitle, including native subtitle chips, consistently with group captions. An unset value retains the normal foreground/muted theme roles. Explicit detail-row paints remain independent. This also preserves authored Mermaid class `color` and C4 `fontColor` on secondary captions.

## Explicit scale and time policies

*Changed in 3.1.*

`ChartAxis.LogarithmBase` applies to logarithmic and symmetric logarithmic transforms; base ten stays the default. `LogarithmicScale(base, ChartLogarithmicDomain.Negative)` explicitly selects a negative-only domain. Zero, opposite-sign values and incompatible bounds reject instead of disappearing under clipping. Clear old positive bounds before changing their sign. Source coordinates and reversal retain their existing meaning.

`ChartAxis.TimeSpacing` opts a time axis into ordinal observations or explicit calendar bands. Null preserves existing elapsed spacing and output. Remove this policy before switching to another mathematical scale, and remove `TimeSessions` before selecting it. `ChartTimeTickUnit.Year` is now available through the existing calendar interval owner. Unit-time projections intentionally return a canonical calendar boundary when inverted; applications requiring exact arbitrary-instant inversion should retain elapsed or ordinal time.

`ChartTimeSpacing.Unit(...)` does not aggregate observations: each series may contain at most one source instant in a calendar band. Distinct series can share that band. Unit spacing includes empty bands; ordinal spacing collapses omitted instants. Discrete spacing cannot combine with `TimeSessions` or authored time buckets. See [explicit time spacing](api-conventions.md#explicit-time-spacing) for domain limits, source preservation and inverse semantics.

## Explicit Pie and Donut composition

*Changed in 3.1.*

A single Pie or Donut with null `RadialBand` and null `RadialBandAllocation` keeps its existing output. Multiple Pie/Donut series use `RadialBand(new ChartRadialBand(innerRatio, outerRatio))` on every series, or `chart.RadialBandAllocation(new ChartRadialBandAllocation(innerRatio, gapRatio))` with all authored bands unset. Automatic bands follow source-series order, reserve empty rings and leave source `RadialBand` values null. Explicit bands must remain finite, positive-width, within zero through one, and disjoint. Each series retains its own total, IDs, labels and `MaximumPieSlices` aggregation. The innermost hole owns center text. Inner external captions now use shared measured lanes and haloed overlay leaders across enclosing bands. Positive slice offsets translate exact native sectors within one shared fitted frame; authored explosion may overlap another ring, retaining source-series paint order. Text or leaders that cannot fit without covering another caption are omitted with a diagnostic and complete source facts. Ordinary one-ring output is preserved.

`PointSliceRadiusRatio(index, ratio)` selects a finite zero-through-one fraction of the resolved band thickness, rather than an absolute radius or a value-derived scale. `ResetPointSliceRadius(index)` clears it; structural edits follow source observations and complete replacement clears overrides. Clear automatic allocation and radius overrides to restore previous geometry. An actual `Other` aggregate rejects materially differing radius policies instead of inventing a radius. Mutable artifact common metadata now follows subsequent band/radius edits and reset; already captured envelopes remain detached. Pie/Donut common facts still do not provide typed numeric-chart import. See [bands and observation radius](api-conventions.md#explicit-pie-and-donut-bands) for usage and limits.

## Annotation membership

*Changed in 3.0.*

`Chart.Annotations` exposes a stable `IReadOnlyList<ChartAnnotation>` in paint order. Move direct collection mutation to the chart's fluent methods:

| Previous edit | Current edit |
| --- | --- |
| `chart.Annotations.Add(annotation)` | `chart.Annotation(annotation)` |
| `chart.Annotations[index] = replacement` | `chart.ReplaceAnnotation(chart.Annotations[index], replacement)` |
| Replace an identified drawing | `chart.ReplaceAnnotation(replacement)` using its existing explicit ID |
| `chart.Annotations.Remove(annotation)` | `chart.RemoveAnnotation(annotation)` |
| `chart.Annotations.RemoveAt(index)` | `chart.RemoveAnnotation(chart.Annotations[index])` |
| `chart.Annotations.Clear()` | `chart.ClearAnnotations()` |

Replacement retains paint position and the same explicit or anonymous identity. To change identity, remove the old annotation and add a new one. `RemoveAnnotation` also accepts an explicit `ChartAnnotationId`. Missing targets, duplicate IDs, repeated instances and invalid replacements reject before changing membership or focus-guide tracking. A retained collection view reflects later successful edits. Rebuild compiled callers that expected a mutable list.

Anonymous guides remain supported through existing constructors, statistical/focus helpers and typed methods such as `HorizontalLine`. Keep an anonymous annotation's instance when it must be replaced or removed. Geometry and identity remain fixed, while `StrokeStyle` is mutable authoring state read by the next preparation. Already prepared SVG, PNG and semantic output stay detached. Annotation membership can be authored before the required series or axes exist; preparation checks the completed chart's coordinate-system compatibility.

## UseCase source captions and named associations

*Changed in 3.2.*

`MermaidUseCaseDocument.Notes` now holds attached source notes. Supported notes and stereotypes appear in native SVG/PNG through `TopologyAnnotation` and `TopologyNode.Subtitle`; callers that previously stored a nonempty Actor subtitle now see that caption, and its measured extent participates in sizing and automatic routes. Null or empty subtitles retain the existing Actor output.

`MermaidFlowchartEdge.Id` is optional. Leave it null to keep the existing `mermaid-edge-N` native identities, or assign a unique authored ID before conversion. UseCase source selectors resolve actual named associations; do not target an anonymous generated ID or reuse a node/group/edge ID. Those cases report located errors instead of creating a node. Authored edge IDs, classes and bounded source-token facts survive native selection and portable export. The Core native `usecase-source-depth` recipe and the parsed-source program are separate public consumers.

## Mermaid flowchart shapes

*Changed in 3.0.*

Plain Mermaid flowchart nodes use `TopologyNodeKind.Generic` with an explicit `Shape`. Use `Shape` to inspect diagram geometry instead of inferring process, hub or database meaning from `Kind`. Native topology callers can still author an infrastructure kind, icon or symbol explicitly.

Captions without card details use measured, centered placement inside the shape. The converter preserves complete source captions instead of imposing a fixed 28-character limit; supported `<br>`, `<br/>` and `<br />` spellings display as line breaks while the AST and `mermaid.label` metadata retain the original text. Authored badges, subtitles, details, icons, artwork and symbols retain their existing display layouts, including dedicated dot presentation.

## Mermaid headings and state notation

*Changed in 3.0.*

Mermaid renderers show a caller-supplied title first, then a supported diagram title statement, the top-level frontmatter `title`, or the family name. Pie titles may appear on the `pie [showData] title ...` header. The source keyword line no longer becomes a subtitle automatically. Set the family's render-option `Subtitle` explicitly when a subtitle is useful; the original header remains in `mermaid.header` metadata.

State nodes use plain native shapes with solid transitions. Start and end states use filled and ringed dots, and choices use diamonds. Code that inspects converted state nodes should use `Shape` and `DisplayMode` instead of the former inferred infrastructure `Kind` or `S`/`E` symbols. Fork/join bars, concurrent regions and complete composite layout remain recorded in the support matrix.

## Maps and calendar observations

*Changed in 3.0.*

Use `ChartSeries.CreateDottedMap`, `CreateCalendarHeatmap`, `CreateRegionMap` or `CreateTileMap` with an explicit ID when retaining a configurable series. Attach it through `chart.Series(series)`. Their `Points` view is empty and read-only; use complete `MapPoints`, `CalendarItems` or `RegionValues` instead of editing encoded numeric points and parallel labels, values or colors. `PointValues` is removed. An observation's optional color belongs to the typed item; `PointColor` remains a presentation override.

Region and tile series own their immutable `RegionMapDefinition` or `TileMapDefinition`. Remove assignments to the former `ChartOptions` geometry properties. Moving a detached explicit-ID series to another chart carries its geometry and values. Map viewport, layers, paint and color scales remain chart options. Axis labels no longer carry map keys or dotted-map labels.

Factories and full replacements normalize calendar and region inputs: duplicate dates or canonical regions are summed, the last explicit color wins, and items are sorted by key. Region names and aliases resolve through the series' definition. Counts, observation IDs and point overrides index these normalized items. Dotted maps retain every input item in order, including repeated coordinates.

Use `UpdateMapPoint`, `UpdateCalendarItem` or `UpdateRegionValue` for one complete observation. Updates preserve its index, ID and point styling; changing a date or region to one already owned by another observation is rejected. Use the corresponding `Replace*` operation for a complete sequence. Replacement clears observation metadata only after validation succeeds. Empty retained series export a no-data state and can be refilled; the map and calendar methods on `Chart` accept empty observations with their required geometry. Dotted-map route conveniences capture coordinates at the time the route is added.

`ChartMapConnector.RoutePoints` is a copied read-only list. Replace array `.Length` calls with `.Count`; create a new connector to change its retained route geometry. Map series may own routes through `ReplaceMapConnectors`. Geographic RegionMap and DottedMap datasets can share a declared projection with independent color scales and weighted-point size keys.

Read `ChartMapPoint.Weight` instead of `Value`, and rename a named constructor argument from `value:` to `weight:`. GeoJSON point imports use `ChartMapGeoJsonOptions.WeightPropertyName` instead of `ValuePropertyName`. Positional weighted construction keeps the same argument order. These are intentional public API changes; rebuild consumers that accessed the former field or property names.

`ChartMapPoint.ColorValue` remains independent of its finite nonnegative `Weight`. Missing weight is unweighted; zero is an observed weight. Color measurements may be signed, and missing color stays distinct from zero. With a numeric color scale, null uses its no-data paint unless explicit point paint overrides it. Maps without a numeric scale retain their existing default paint. Region and tile scalar values remain `ChartRegionMapItem.Value`. Generic exported `data-cfx-value` metadata continues to carry the dotted point's raw weight.

`ChartMapCatalogEntry` records the licence of its geometry in `License`, and its constructor takes an optional `license` argument after `notes`. Source callers compile unchanged; assemblies built against the previous constructor must be rebuilt. `ChartMapCatalog.EmbeddedEntries()` now lists every built-in region map (see [region maps](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/region-maps.md)), and the built-in `us-states` definition declares `ChartMapGeoJsonProjection.UnitedStatesAlbers`, so markers and routes compose on it.

Move the former `AddCalendarHeatmap` arguments `firstDayOfWeek`, `dayNames` and `monthNames`, and `WithCalendarHeatmapCells` settings, to `chart.Calendar(...)`. `chart.Options.Calendar` exposes the installed `ChartCalendarOptions`. Weekday names contain seven entries indexed by `DayOfWeek`, Sunday first; month names contain twelve entries, January first. Assign null to restore invariant names or automatic cell sizing. Unassigned callback properties retain their current settings, so explicitly assign null when resetting a former cell setting. Invalid names or a throwing callback leave the installed presentation unchanged.

```csharp
var activity = ChartSeries.CreateCalendarHeatmap(
    new ChartSeriesId("activity"), "Activity", items);
chart.Calendar(options => {
    options.FirstDayOfWeek = DayOfWeek.Monday;
    options.DayNames = new[] { "So", "Mo", "Di", "Mi", "Do", "Fr", "Sa" };
    options.MaximumCellSize = 18;
    options.Gap = 4;
});
chart.Series(activity);
activity.UpdateCalendarItem(0,
    new ChartCalendarHeatmapItem(activity.CalendarItems[0].Date, 12));
```

## Typed configuration callbacks

*Changed in 2.0.*

Replace `With*` calls that accepted typed configuration callbacks with the method named after the settings object. Rebuild callers compiled against the former methods; there are no forwarding aliases. The overload that takes a complete value or object has the same name.

| Previous callback | Current callback |
| --- | --- |
| `Chart.WithGauge`, `WithLabels`, `WithAccessibility` | `Gauge`, `Labels`, `Accessibility` |
| `Chart.WithTextStyle` | `TextStyle` |
| `Chart.WithTitleStyle`, `WithSubtitleStyle` | `TitleStyle`, `SubtitleStyle` |
| `Chart.WithAxisTitleStyle`, `WithTickLabelStyle`, `WithLegendStyle` | `AxisTitleStyle`, `TickLabelStyle`, `LegendStyle` |
| `Chart.WithDataLabelStyle` | `DataLabelStyle` |
| `Chart.WithBarVisualStyle`, `WithLineVisualStyle`, `WithGridStyle` | `Bars(b => b.VisualStyle(...))`, `Lines(l => l.VisualStyle(...))`, `GridLineStyle` |
| `ChartSeries.WithDataLabelStyle`, `WithPointDataLabelStyle` | `DataLabelStyle`, `PointDataLabelStyle` |
| `ChartGrid.WithTitleStyle`, `WithSubtitleStyle` | `TitleStyle`, `SubtitleStyle` |
| Chart, chart-grid, topology and visual-grid `WithTheme` callbacks | `Theme` |
| `TopologyChart.WithLabels`, `WithAccessibility` | `Labels`, `Accessibility` |
| `VisualCanvas.WithAccessibility` | `Accessibility` |
| `ChartTable.WithRow`, `TableArtifact.WithRow` | `UpdateRow(index, callback)` |
| `FlowArtifact.WithStep`, `WithConnector` | `UpdateStep(id, callback)`, `UpdateConnector(index, callback)` |

For example, use `chart.Labels(labels => labels.NoData = "Brak danych")` and `chart.Bars(bars => bars.VisualStyle(style => style.CornerRadius = 4))`. Supplying a complete style uses `chart.Bars(bars => bars.VisualStyle(style))`. `ChartColorScale.WithLabels("Low", "Middle", "High")` still returns an immutable scale copy.

Configuration callbacks now have one ownership rule: edit an isolated copy, then install a separate snapshot after success. Exceptions leave the current owner unchanged. A reference retained before or inside a callback cannot mutate the newly installed options. Theme configuration returns an immutable paired snapshot. See the [API conventions](api-conventions.md#configuration-callback-ownership) for the complete boundary and explicit override intent.

## Flow step sizing

*Changed in 3.0.*

Flow steps grow during preparation to keep their measured content inside their native shapes. `FlowArtifactStep.FitLabelToContent` defaults to `true`; `Width` and `Height` supply minimum dimensions. Growth happens on the detached rendering model before layout and connector routing, leaving the source step unchanged.

Set `flow.UpdateStep("approve", step => step.FitLabelToContent = false)` when authored dimensions must stay fixed. Fixed shapes fit or shorten crowded captions within their outline and report `topology.shape-content-overflow` when complete content cannot fit. The sizing policy survives configuration copies and semantic JSON. Native flow markup accepts `fitLabelToContent:false` as a step attribute or table column.

## Gauge readings and presentation

*Changed in 3.0.*

Move `ChartOptions.Gauge.Target` into the reading's `ChartGaugeValue.Targets`. Each immutable `ChartGaugeTarget` holds a numeric value and an optional label, and the reading snapshots the supplied targets in order. Pass one target to preserve a single threshold, or several for a reading with multiple reference values:

```csharp
var capacity = ChartSeries.CreateGauge(new ChartSeriesId("capacity"), "Capacity",
    new ChartGaugeValue(62, 0, 100, new[] {
        new ChartGaugeTarget(75, "Plan"),
        new ChartGaugeTarget(90, "Limit")
    }));
var gauge = new Chart().Series(capacity)
    .Gauge(options => options.Form = ChartGaugeForm.Needle);
```

Remove the former `options.Target = ...` assignment. Use `UpdateGaugeValue` or `ReplaceGaugeValues` to install a complete replacement reading, including its targets. The existing typed `CreateGauge` factory accepts the complete reading; adding targets does not require a different factory.

Rebuild consuming projects against the changed Gauge contracts. The `ChartGaugeValue` constructor now includes the optional targets parameter; previously compiled calls to its three-parameter form require recompilation. Replacing library DLLs alone does not update those calls.

Keep presentation in `chart.Gauge(...)`: `Orientation` selects horizontal or vertical linear gauges, while `StartAngleDegrees` and `SweepAngleDegrees` control Arc and Needle forms. Defaults remain horizontal, 150 degrees and 240 degrees. A null `TickCount` retains the form defaults of two radial ticks or five linear ticks. An explicit count is a preferred ceiling; crowded scales use fewer evenly spaced ticks, and full-circle scales avoid duplicating the seam tick. `TickLabels` accepts detached `ChartAxisLabel` values for authored tick text. Caption and semantic bands remain presentation options. See [gauge readings and scales](api-conventions.md#gauge-readings-and-scales) for ownership and formatting.

## Bubble size mapping

*Changed in 2.0.*

Bubble series share one chart-wide size domain. Previously, each series inferred its own domain, so equal source sizes could render at different radii. Single-series defaults retain their existing square-root radius mapping and responsive endpoints. A constant automatic domain retains the radius midpoint.

`SizeEncoding` makes that choice explicit. `SquareRootRadius` preserves existing geometry. Opt into `Area` to interpolate reference-circle area and normalize different built-in marker shapes to equal fill area. Use `SizeDomain(0, maximum)` and `MinimumRadius = 0` for proportional areas; nonzero endpoints describe an interpolated area range. Radius settings and the numeric size key use reference circles, so another marker shape may need a larger bounding radius. See [bubble sizing](api-conventions.md#bubble-size-scale) for the complete contract.

Replace bubble `Markers.Radius` or `MarkerRadius(...)` overrides with `ChartOptions.Bubble` endpoints. Any non-null series radius now throws during preparation, including zero. Clear an existing override with `MarkerRadius(null)` and configure the shared range:

```csharp
chart.Series[0].MarkerRadius(null);
chart.Bubble(bubble => {
    bubble.SizeDomain(0, 100);
    bubble.MinimumRadius = 3;
    bubble.MaximumRadius = 24;
});
```

Use `series.Markers(markers => markers.Enabled = false)` to hide one series' glyphs. Marker shape, fill, outline and point-label overrides remain available. Explicit domains clamp geometry while retaining raw source sizes; `Reversed = true` maps larger values to smaller radii. Pin the domain and both radius endpoints for stable sizing across data and layout changes. Source sizes remain finite and positive.

Name and format the shared size measurement independently from Y and color, and opt into its numeric key through the same callback:

```csharp
chart.Bubble(bubble => {
    bubble.SizeDimension.Name = "Requests";
    bubble.SizeDimension.ValueFormat = ChartValueFormat.Number("0.##");
    bubble.SizeDimension.ShowLegend = true;
});
```

The key is off by default. Enabling it keeps categorical series entries and color keys in one measured layout budget. Captured size captions also govern native default size labels and HTML size readouts; raw source sizes, shared geometry and selection IDs retain their existing meaning. Explicitly empty formatted text remains empty. Full size-key semantics survive a constrained layout, with `cartesian.size-scale-overflow` explaining an omitted key.

## Graph image sizing

*Changed in 3.0.*

Graph image nodes stretch the complete source image to the configured image rectangle before circular clipping. Native SVG/PNG, accelerated SVG, browser PNG and patched nodes use the same scaling. Earlier SVG paths could letterbox or crop a non-square source while Canvas stretched it. Supply an image with the intended mark's aspect ratio when its original proportions must be preserved; exports no longer choose a different fit based on the backend.

## Dense browser data charts

*Changed in 5.6.*

`ChartForgeXRenderer` draws a line or area with more observations than its plot has room for as one shape per series. Code that looked up `[data-cfx-category="…"]` for an arbitrary observation of such a chart no longer finds an element; use `selection()`, `onSelect` or the data the page already holds. `append` and `replaceSeries` on these charts keep the same `<svg>` element, so a page that re-read it after each change can stop.

A line, area, stacked-area or column chart created without `valueTicks` ends its value axis on clean steps (0, 20, 40) rather than on five equal parts of its largest value.

`TryRenderData` now accepts state timelines and horizontal limits and bands. It also accepts scatters whose points differ only in place, up to 250,000 points a series. Pages that relied on it returning false for them must load `HtmlDataChartAssets.ScriptFile`. `ToDataTable` returns the rows of a chart made of scatters alone, one for each x, instead of listing them as unsupported. It now returns false for charts with a subtitle, and for line, area, column and bar charts with visible data labels, a `TooltipFormatter`, hidden axes or grid, a sparkline or a custom or partial legend: the browser drew those without them. Write the width set when it returns false.

`ChartGanttLaneItem.End` can equal `Start` for an item made with `ChartGanttLaneItem.At`. Code that divides by an item's length checks `IsPoint` first. The constructor still rejects an end that isn't after the start.

## Plain points of dense series in static SVG

*Changed in 5.8.*

`chart.ToSvg()` and static HTML draw a series of 4,096 or more points without an element for each point that has no authored facts. The markers of such a scatter share a path, or are a `<use>` each where their overlaps show. Shorter series are unchanged. To read every point from the SVG, use `chart.ToSvg(new VisualSvgOptions().WithEnhanceHooks(), idScope)`, which draws the same chart; `Prepare(context)` also describes every point. See [dense series in static drawings](https://chartforgex.com/docs/dom-contract/#dense-series-in-static-drawings).

## Marks in interactive HTML

*Changed in 5.7.*

Interactive HTML carries long mark runs as columns, and the runtime rebuilds the mark elements when it mounts the chart. Bound charts and downloads are unchanged. Code that searches interactive HTML text for marks, or for the regions in `data-cfx-prepared-chart`, must read the bound chart or a static SVG instead. See [marks on interactive pages](../dom-contract.md#marks-on-interactive-pages).

## Interactive topology opening view

*Changed in 4.0.*

Interactive topology pages with `EnableHtmlViewportControls` no longer shrink a drawing until its node captions fall below 10 px. When the page width would do that, the viewport takes a bounded height inside a card and opens magnified at the top and reading-start edge of the diagram, with the title, subtitle and legend shown as an HTML heading above the plot instead of zooming with it; Fit gives the overview, and Reset now returns to this opening view rather than to zoom 1. The zoom ceiling grows with the opening zoom. Pages whose captions are already readable at their width open exactly as before. To keep a specific opening view, send `cfx-topology-set-viewport` after mount; a wrapper that already carries `data-cfx-topology-zoom` when the runtime mounts keeps that state. The viewport is now focusable with `+`, `-`, `0` and arrow-key shortcuts. Static SVG, PNG and non-interactive HTML are unchanged.

## HTML tooltip options

*Changed in 2.0.*

Configure tooltip content through `HtmlChartInteractionOptions.Tooltip.Mode` and `HtmlInteractiveDashboardOptions.Tooltip.Mode`; these replace the flat `TooltipMode` property. The existing `HtmlChartTooltipMode.Single` and `.SharedX` values are unchanged. Getter-owned `Tooltip` options also expose `Range`: `Exact`, `Nearest`, or `HtmlChartTooltipRange.WithinDistance(cssPixels)`.

The default range remains 120 CSS pixels. Enabling only `ChartInteractionFeatures.Tooltips` now also acquires nearby observations without requiring `Crosshair`. Choose `Exact` for direct pointer hits only. Crosshair labels default to visible for every palette; set `Crosshair.ShowLabel = false` to retain a compact label-free presentation. Keyboard and pinned readouts keep explicit target semantics.

## Range-bar endpoint captions

*Changed in 3.0.*

Existing range-bar models retain `LabelContent = Combined`, including custom point captions and lazy numeric formatting. Opt into `ChartRangeBarLabelContent.Endpoints` through `chart.RangeBar(...)` to render authored Start and End separately. Use `EndpointLabelFormatter` for endpoint-specific text or suppression; its readonly context carries the complete interval and the existing chart-formatted numeric value. This adds no ingestion or source-index migration.

In endpoint mode, `PointLabel` remains the observation heading rather than replacing both endpoint captions. Both captions share the original observation target and inherited label typography; their SVG element IDs are distinct. Callbacks run once per endpoint during preparation, including when labels are hidden or cannot fit, and exceptions propagate. Prepared exports remain detached. See [endpoint captions](api-conventions.md#range-bar-endpoint-captions).

## Box plot grouping and orientation

*Changed in 3.0.*

Multiple box plot series at the same category now appear side by side instead of overlapping. Category pitch controls their thickness, so dense plots can use narrower bodies. The `BoxPlot` overloads and five-number summaries retain their values and source order; `ChartBarMode` does not stack them.

Set `BoxPlot(options => options.Orientation = ChartOrientation.Horizontal)` for primary physical X values and Y categories. `ChartBoxPlot.X` remains the category coordinate. Move value bounds, scales, reversal and tick formatting to `XAxis`, and category bounds, reversal and formatting to `YAxis`. Explicit Y labels win; `XLabels` remains a fallback. Horizontal box plots accept other horizontally oriented Cartesian companions and either X value-axis slot. Vertical mixtures and secondary Y projection retain their support.

HTML tooltip rows now expose Category, Minimum, Q1, Median, Q3 and Maximum instead of a generic Y row containing only the minimum. Localize them through the corresponding `ChartLabels` properties. Default data labels still show the median, and custom point labels still win. Existing raw-sample overloads retain interpolated quartiles at `(n - 1) * p` and min/max whiskers. Grouped raw input uses `ChartBoxPlotSampleGroup`; opt into IQR whiskers/outliers through `ChartSeries.BoxPlotStatistics(...)`. Raw sample `ObservationIds` remain sample-indexed; identify derived summaries separately with `BoxPlotGroupIds`. To replace measurements while preserving provenance, use `UpdateBoxPlotSampleGroup` instead of `UpdateBoxPlot`; the latter converts the series to supplied summaries and clears source/group IDs. See [box plot conventions](api-conventions.md#grouped-box-plots-and-orientation).

## Waterfall opening balances and checkpoints

*Changed in 2.0.*

Use `Waterfall(name, IEnumerable<ChartPoint>)` for signed deltas with an automatically appended final total. For an explicit opening balance or intermediate checkpoints, pass `ChartWaterfallItem.OpeningBalance(x, value)`, `.Delta(x, value)`, `.Subtotal(x)` and `.Total(x)` to the typed overload. Include every desired display position explicitly; typed input appends no extra total. Items accumulate in input order with distinct X coordinates. An opening balance must be first and may occur only once; positive, negative, zero and opening-only input are valid. Subtotals sum changes since the opening balance or preceding checkpoint without resetting the running balance; totals include the opening balance and all changes. Input without an opening item still starts at zero. Use existing axis labels, point labels, point colors, fill patterns and label styles.

Replace `ChartWaterfallItem.DeltaValue` with nullable `Value`; the old member has no compatibility alias. `Value` holds an authored opening balance or delta and is null for calculated checkpoints. Default object serialization therefore writes `Value` instead of `DeltaValue`; update consumers of that member. Existing numeric enum values remain `Delta = 0`, `Subtotal = 1` and `Total = 2`; `OpeningBalance = 3` is appended.

For typed input, read the immutable `ChartSeries.WaterfallItems` snapshot instead of `Points`. `SourcePointCount` counts numeric observations, including the opening balance. Point overrides and point legends index every authored item, including checkpoints. A delta after a checkpoint therefore has different item and numeric-source ordinals. `ChartOptions.Labels.OpeningBalance` localizes the default opening caption and readout row.

Use `UpdateWaterfallItem(index, item)` to retain the item's ordinal, ID and presentation, or `ReplaceWaterfallItems(items)` to replace the full snapshot and clear its per-item metadata. Both operations reject invalid opening placement or duplicate coordinates before changing the source. Empty typed factories and replacements now create a no-data series with read-only `Points` and no appended total. Replacing numeric input through `ReplaceWaterfallItems` changes that series to typed authoring.

Observation IDs now follow authored item indices after checkpoints, including IDs explicitly assigned to a subtotal or total. `data-cfx-observation-index` exposes the authored ordinal; compact numeric contributor indices retain their existing meaning. A calculated checkpoint can therefore have its own authored ID alongside its derived identity and contributor facts. Automatically appended totals have no authored observation ID.

Checkpoint metadata, including the legacy appended total, exposes a derived identity and contributor ordinals in `data-cfx-source-points`. It omits `data-cfx-source-point` and `data-cfx-delta`; replace selectors that expected the appended total's former point/source index `-1` with a checkpoint-kind selector. `data-cfx-waterfall-kind` distinguishes `opening-balance`, `delta`, `subtotal` and `total`; `data-cfx-value`, `data-cfx-start` and `data-cfx-end` describe the displayed calculation. Opening balances retain a numeric `data-cfx-source-point` and omit `data-cfx-delta` and `data-cfx-derived`. Total contributors include the opening observation; subtotal contributors exclude it. The HTML adapter uses these facts for pointer, keyboard, caption and point-legend readouts.

Vertical orientation remains the default. Set `Waterfall(options => options.Orientation = ChartOrientation.Horizontal)` to use the physical X value axis and Y category axis. Item `X` coordinates and source order retain their meaning. Move value bounds, scales and tick formatters to `XAxis`, and category bounds, reversal and formatters to `YAxis`. Explicit Y labels win; existing `XLabels` remains a category-caption fallback. Horizontal waterfalls support either X value-axis slot. Native `data-cfx-category-label` supplies the resolved axis caption to marks, point legends and HTML readouts.

## Hierarchy and flow identities

*Changed in 2.0.*

Replace the label-based relationship overloads with explicit nodes and links:

| Previous call or member | Current contract |
| --- | --- |
| `AddSankey(name, links, color)` | `Sankey(name, nodes, links, color)` |
| `ChartSankeyLink(source, target, value)` | `ChartFlowLink(id, sourceId, targetId, value)` |
| `AddTree(name, links, color)` | `Tree(name, nodes, links, color)`, with `IEnumerable<ChartNode>` before the links. |
| `AddSunburst(name, nodes, links, color)` | `Sunburst(name, items, color)`, with `IEnumerable<ChartHierarchyItem>`; see [parent values](#sunburst-parent-values). |
| `ChartTreeLink(parent, child, value)` | `ChartTreeLink(parentId, childId, value = 1)` |
| `Chart.WithSankeyNodeState(...)` / `ChartOptions.SankeyNodeStates` | Use `chart.Series[0].NodeState(id, state)`; `ChartSeries.NodeStates` is a read-only view with ordinal ID comparison. |
| Endpoint/weight pairs in `ChartSeries.Points` | Read immutable `Nodes`, `FlowLinks`, or `TreeLinks`. `Points` is empty and `SourcePointCount` is zero. |

Every `ChartNode(id, label)` needs a non-empty, unique ID. Labels may repeat. Flow IDs are also non-empty and unique, including parallel flows between the same nodes. A tree child's ID identifies its one incoming branch. References, finite weights, and family graph constraints are validated before a series is added. Every Sankey node must participate in at least one positive flow; disconnected flow components remain supported. Invalid additions leave existing chart data unchanged. Empty relationship factories and replacements produce the native prepared no-data scene; nonempty raw point lists are rejected.

Replace graph rebuilding through a new series with `ReplaceFlowData(nodes, links)` for Sankey/Chord, `ReplaceTreeData(nodes, links)` for Tree, or `ReplaceHierarchyItems(items)` for Sunburst/Treemap. These operations snapshot and validate the complete graph atomically. Successful replacement retains the series handle, ID, name and configuration, and clears ordinal observation IDs, point styling, node states and flow states/styles. Reapply those overrides to the replacement when needed. Explicit node/flow IDs remain the target identities supplied by the new input. Clearing both node and edge sequences, or clearing hierarchy items, retains the series for later refill. Previously prepared visuals keep their old snapshot; a fresh export renders the new graph. See the [retained-handle example](api-conventions.md#stable-series-handles-and-observations).

Keep node order explicit when preserving an existing layout or ordinal styling. The former order was first endpoint appearance in the link list. `PointColor`, fill-pattern, and data-label style overrides use node input ordinals for these families; semantic node states use IDs and are scoped to their series. State assignment validates ID membership and enum values before mutation. The collections copy the supplied inputs, and prepared exports remain detached from later model changes. The Mermaid CSV adapter maps its language-defined endpoint identities into nodes and assigns separate flow IDs at the adapter boundary.

Tree weights remain authored values and affect link emphasis rather than node placement. Sunburst now uses the shared parent-linked item contract below; its default geometry still aggregates descendant leaves.

Sankey node totals must remain finite and are validated before adding a series. Tiny or large finite flows retain proportional node and ribbon thickness. SVG scale metadata uses `data-cfx-weight-reference` and `data-cfx-normalized-weight-scale` instead of an absolute `data-cfx-weight-scale`; divide a raw weight by the reference before multiplying by the normalized scale.

`chart.Sankey(...)` configures a copy of `ChartOptions.Sankey` and installs it after the callback succeeds. Its defaults preserve the existing geometry and paint. Alignment and node order affect layout only; input collections, IDs, source ordinals and point-style assignments retain their authored order. Explicit widths/gaps that cannot fit the viewport fail during preparation. See [Sankey layout](api-conventions.md#sankey-layout) for defaults and the exact `Center` policy.

Sankey label placement defaults to `LabelPlacement = Right` and `EdgeLabelPlacement = Outside`, preserving the existing caption policy. Choose `Left`, `Right` or `Center`, then set the nullable edge override to `Inside`, `Outside` or `null` to use the same placement at both edges. These settings affect measured captions without moving nodes, changing flow thickness or replacing authored facts.

`ChartFlowLink` accepts finite non-negative raw facts. Sankey still requires positive weights and an acyclic graph with distinct endpoints. `Chord(name, nodes, links, color)` accepts cycles, reciprocal/parallel flows, self flows, and zero values. Chord's combined incoming plus outgoing endpoint total must remain finite for each node; independent flows do not need a finite global raw sum. Zero or collapsed geometry retains authored identities without an inflated mark. Chord is explicitly appended as enum value 52; existing kind values remain unchanged. See [weighted chord charts](../chord.md) for options and native metadata.

Node and link groups retain authored IDs, labels, owning series, and actual `data-cfx-source-node-index` / `data-cfx-source-link-index` ordinals. SVG `data-cfx-target-kind` and `data-cfx-target-id` supply normalized node/link identities; HTML selection events expose those same IDs without invented `point` or `sourcePoint` ordinals. Parent, child, source, and target attributes now contain authored node IDs. Update selectors that assumed numeric node ordinals or labels as identities.

## Numeric radial series and progress rings

*Changed in 2.0.*

Replace former percent-ring `AddRadialBar` calls with `ProgressRing`. The ring renderer retains its 0–100 values, independent ring paints and center average. Rename `WithRadialBarCenterLabel` / `ShowRadialBarCenterLabel` to `Progress(p => p.ShowRingCenterLabel(...))` / `Progress.ShowRingCenterLabel`. Radius and thickness settings become `Progress(p => p.RadialRadiusScale(...))` / `Progress.RadialRadiusScale` and `Progress(p => p.RadialStrokeScale(...))` / `Progress.RadialStrokeScale`; these also size layered radial progress charts. `ChartSeriesKind.ProgressRing` retains the former enum value 24. The appended `RadialBar = 50` and `RadialColumn = 51` members identify numeric series. SVG role names for percent rings use `progress-ring-*`.

`RadialBar` now maps numeric values to angles in radial category bands. `RadialColumn` maps numeric values to radii in angular category bands. In both methods, `ChartPoint.X` identifies a category and `Y` holds the signed source value. Select `ValueAxis` on each series and configure the chart's `YAxis` or `SecondaryYAxis` for numeric bounds, scale and formatting; `XAxis` controls category labels and reversal. Categories are ordered by their numeric X identifiers; omitted observations remain absent, while authored zeros retain their identities and facts without painted sectors. Standalone numeric radial series retain distinct slots for repeated X observations.

`RadialColumn` also combines with `Radar` and `RadarLine`. Mixed charts require a full-turn viewport and unique categories within each series. Category-axis reversal keeps columns and radar vertices aligned. A populated radar needs at least three categories across the chart. Radar follows whole-category centers and selects its own primary or secondary numeric axis. `MissingCategoryPolicy.Zero` preserves derived zeros by default; choose `Gap` for open observed runs without incomplete fill or `Connect` to join existing vertices. Gap and Connect create no missing point targets. Column stacks and normalization retain their existing membership. Standalone Radar and Polar honor `SecondaryAxis()` and that axis's bounds, scale, formatter and numeric reversal.

Set start/end angles, inner radius and category/series spacing through immutable `ChartRadialGeometryOptions` and `RadialGeometry`. Default numeric series are grouped. Named `StackGroup` values or stacked bar mode share slots; normalization uses the existing positive/negative stack owner. `NormalizedTo` targets partition by kind, axis and group and must agree within each stack. Raw labels and `data-cfx-y` retain counts; rendered contribution, baseline, endpoint and source total remain separate metadata. An all-zero normalized stack reports `numeric-radial.stack-zero-total`.

Set the optional trailing `cornerRadius` constructor argument to round numeric radial bars and columns. It defaults to zero, preserving existing output. Rebuild compiled consumers because the constructor signature now includes this argument; existing source calls remain valid. The finite, nonnegative pixel radius is a maximum, clamped inside each painted segment. Stacked segments round separately. Full rings remain seamless, and sectors without an inner radius keep their central apex. Source values, projected extents and clipping facts are unchanged.

Numeric domains may start above or below zero. A baseline outside explicit bounds clips to the visible edge, while raw values stay intact and `data-cfx-clipped` records the clipped extent. Linear, positive logarithmic and symmetric logarithmic numeric axes are supported. Time value axes, explicit category bounds and logarithmic category spacing reject clearly. Empty series preserve their legend/slot alongside populated series; an entirely empty chart reports no data.

`ChartAxis.Reversed` and `axis.Reversed()` also apply to ordinary Cartesian numeric/time projections and horizontal category axes. Marks, grids and tick positions use the same transform; logarithmic bars retain their positive domain baseline. Radar and Polar support angular reversal and reversal of the selected numeric radius axis. Schedule reversal and polar-area radius reversal reject because those layouts have separate span or area contracts.

Numeric radial series honor existing X, Y and secondary Y axis titles, such as `chart.XAxis(x => x.Title("Region"))`. Horizontal titles reserve measured space inside the frame, so callers that already authored titles receive a smaller plot with visible titles. `ChartAxis.LabelOrientation` defaults to `Fixed`, preserving existing `LabelAngle` screen rotation. Choose `Parallel` or `Perpendicular` to follow the physical axis track, with `LabelAngle` as an offset and the resulting baseline kept upright. Relative orientation currently requires numeric radial bars or columns; other families reject it. Hidden and unused axes reserve no text space; `ShowLine = false` leaves text visible.

Numeric radial axes honor each axis's existing `LabelDensity`. `Auto` preserves its previous output, `Dense` permits tighter spacing, and `Relaxed` keeps more space around captions. `All` now accepts caption overlaps instead of applying automatic collision thinning. It still fits individual text within the viewport, avoids painted marks, and preserves one caption at a full-turn seam. Shortened or omitted captions retain their full descriptions; fitted captions still block later data labels and stack totals. See [chart combinations, orientation and axes](chart-combinations.md) for the supported mixed radial layout.

Native compact exports prepare the chart at compact dimensions. Text that cannot fit may be shortened or omitted with `numeric-radial.label-overflow`; descriptive regions retain the full observation. The HTML adapter's `Readable` layout preserves a minimum width in a contained horizontal viewport. `Fit` scales a fixed design, including its text, and may require a larger host viewport for legibility.
## Numeric color presentation

*Changed in 2.0.*

Color-scaled Scatter and Bubble markers use a neutral theme-foreground outline, including at the scale midpoint and for missing measurements. Remove redundant same-fill outline configuration when the default is suitable. Explicit marker strokes and widths, including zero, retain precedence; Bubble keeps its existing family and series-width defaults. This changes the outline only: mapped fills, fill opacity, raw measurements and source identity are unchanged. See [point markers](api-conventions.md#point-markers-and-radial-forms) for configuration.

Treemap and Sunburst replace `ColorLegendTitle` with `ColorDimension.Name`:

```csharp
chart.Treemap(options => {
    options.ColorDimension.Name = "Temperature";
    options.ColorDimension.ValueFormat = ChartValueFormat.Number("0.0 '°C'",
        System.Globalization.CultureInfo.GetCultureInfo("pl-PL"));
});
```

The owned `ChartColorDimensionOptions` instance keeps naming, formatting and numeric-key presentation together. Scatter and Bubble configure it with `series.ColorDimension(...)`; maps use `chart.Map(map => map.ColorDimension(...))`, and numeric matrices and calendars use `chart.Heatmap(heatmap => heatmap.ColorDimension(...))`. `ChartOptions.Map.ColorDimension` and `Heatmap.ColorDimension` expose the same owned instances. Categorical heatmaps reject this configuration.

Null name and format values restore their defaults independently. A supplied name must contain non-whitespace text. Independent color formatting leaves Cartesian Y, Bubble size, hierarchy size and authored secondary captions unchanged. Map and heatmap values encode color directly, so their default numeric labels and single Value row use the color format; explicit point labels remain authoritative. Missing data retains the localized no-data text and never calls a numeric formatter. A custom formatter's empty string remains empty in native semantics and browser readouts; it does not fall back to the raw number. An explicit format runs once per distinct finite measurement during preparation; exports reuse the captured text. Raw numeric metadata, scale mapping and selection identities remain unchanged.

Numeric key visibility now belongs to that same instance:

| Previous setting | Current setting |
| --- | --- |
| `Options.ShowMapScaleLegend` / `WithMapScaleLegend(false)` | `Map(map => map.ColorDimension(options => options.ShowLegend = false))` |
| Treemap/Sunburst `ShowColorScaleLegend` | `options.ColorDimension.ShowLegend` |
| Numeric `ShowHeatmapScale` / `WithHeatmapScaleLegend(false)` | `Heatmap(heatmap => heatmap.ColorDimension(options => options.ShowLegend = false))` |
| Categorical `ShowHeatmapScale` / `WithHeatmapScaleLegend(false)` | `Heatmap.ShowCategoryLegend` / `Heatmap(h => h.ShowCategoryLegend(false))` |

`ChartSeries.ShowInLegend` controls categorical entries only. Code that used it to hide Scatter/Bubble or hierarchy numeric keys must set the corresponding `ColorDimension.ShowLegend` instead. `Options.Legend.Visible` / `Legend(false)` remains the all-legends master for convenience exports. An explicit `Prepare(context)` retains the context frame's precedence. DottedMap has an independent numeric color key when its color scale is configured, and an opt-in size key through `MapPointSize(...)`; neither depends on a categorical entry being visible.

`LegendStyle.Auto` preserves the existing family presentation. Set `LegendStyle = ChartColorLegendStyle.Gradient` for a continuous key or `Swatches` for sampled continuous colors and exact discrete intervals. Explicit styles require a resolved `ChartColorScale`; legacy map/heatmap coloring supports `Auto`. `Gradient` rejects discrete bands. These controls leave raw values, mark paint, scale sampling semantics and interaction identities unchanged.

## Hierarchical Treemap

*Changed in 2.0.*

Replace `ChartTreemapItem` with the shared `ChartHierarchyItem(id, label, parentId, value, colorValue)` without changing those facts. For the earlier label-only constructor, supply an explicit ID and `parentId: null`. There is no label-derived identity overload. Flat items remain roots when `ParentId` is null. Preserve input order to retain ordinal point-color, pattern, and label-style overrides.

Add group items with null `Value` and reference their IDs from child items. A leaf requires finite `Value >= 0`; a group rejects supplied `Value` and aggregates its descendant leaves. IDs must be unique and non-empty, parent references must exist, and cycles, self-parenting, depth above 512, and non-finite group or forest sums are rejected before adding a series. Labels may repeat. Single leaves and multiple roots are supported. Zero sizes retain metadata without a fabricated positive area.

Replace `ChartSeries.TreemapItems` with `ChartSeries.HierarchyItems`; read that collection and `Nodes` rather than `Points` or `XAxisLabels`. `SourcePointCount` is zero and `TreeLinks` is empty: parent references are item facts, not authored weight-one links. Treemap groups and leaves expose normalized `node` targets, owning series, authored item IDs/labels, `data-cfx-source-node-index`, parent IDs, depth, and rendered aggregate or raw leaf `data-cfx-value`. Leaves also retain `data-cfx-authored-value`. Replace selectors based on `data-cfx-point` with `data-cfx-target-id`; HTML selection emits the same node IDs without fake point ordinals.

Supply optional finite `ColorValue` independently of size. `chart.Treemap(...)` or `ChartOptions.Treemap` configures `GroupPadding`, `Gap`, `ShowGroupLabels`, `ColorScale` and `ColorDimension`. The scale uses supplied color observations, honors fixed bounds, and retains missing values as missing rather than zero. Default independent color uses the theme's sequential ramp. A custom no-data color and discrete named bands use the generic scale owner. Native SVG/PNG share geometry and scale swatches; prepared exports are detached from later option or source changes.

`Legend(l => l.ShowPoints())` uses leaf keys when no numeric color legend is active; set `ColorDimension.ShowLegend = false` to use leaf keys with an independent color scale. Native keys retain `data-cfx-legend-target-kind="node"` and the authored ID in `data-cfx-legend-target-id`. HTML legend controls read the raw leaf value, toggle or isolate that item, and emit its `targetKind` / `targetId` alongside the owning series key. Synchronized charts resolve the ID rather than labels or input ordinals; a peer without that ID remains unchanged. Leaf keys retain their own distinct normalized `legend` identity and do not acquire Cartesian point facts.

Captions follow the chart-level `DataLabels(...)` setting. A series-level `ShowDataLabels(...)` overrides it; `ShowDataLabels(null)` restores the chart setting. Group headers reserve space only when labels and `ShowGroupLabels` are enabled. Use `DataLabels()` in examples that display node captions.

The Mermaid Treemap adapter retains section nodes and parent containment. Its language has no authored ID syntax, so it assigns distinct source-order IDs at the adapter boundary and keeps labels unchanged, including repeated labels.

## Sunburst parent values

*Changed in 2.0.*

Replace `AddSunburst(name, nodes, links, color)` with `Sunburst(name, items, color)`. Each `ChartHierarchyItem` carries the existing node ID and label, its incoming link's `ParentId` and weight as `Value`, and an optional independent `ColorValue`. The root has null `ParentId`; a root without children requires a finite non-negative `Value`. Keep group values when preserving supplied facts. No node/link overload or compatibility adapter remains. Tree continues to accept `ChartNode` and `ChartTreeLink`.

Preserve the old node input order for ordinal paint, pattern and label-style overrides. Sunburst siblings now follow their item input order; if the former link order differed, reorder the items and reapply ordinal styling deliberately. Parent items may appear after their children. IDs remain the interaction identity even when labels repeat or item order changes.

`ChartOptions.Sunburst.ParentValuePolicy` defaults to `ChartHierarchyValuePolicy.LeafAggregate`: groups sum descendant leaves and ignore provided group values for geometry. `AuthoredTotal` interprets a supplied group value as its inclusive total; a null value derives the resolved children. Children consume their proportion of the parent angle, and a positive remainder leaves an unpainted part of the next ring. A child total larger than a supplied parent fails ingestion or preparation after an option change. Only bounded representational closure is accepted; zero parents cannot contain positive children. A positive remainder stays in the facts even when its gap is too small to distinguish visually.

Both policies require one root, unique IDs, existing parents, acyclic relationships, depth at most 512 and finite sums. Leaves allow zero. Positive singleton roots render a full circle; zero and precision-collapsed positive nodes retain metadata and zero-size semantic bounds without painted sectors. Small positive values have no minimum clamp, and angle ratios normalize before multiplication.

Read copied `ChartSeries.HierarchyItems` and `Nodes`; `Points` and `TreeLinks` are empty. Replace `data-cfx-authored-weight` with `data-cfx-authored-value`. Groups and leaves retain the provided size when present, while `data-cfx-value` is the resolved geometry value. Groups retain `data-cfx-remainder-value` including zero. The owning series exposes `data-cfx-parent-value-policy`; targets retain item IDs, parents, depths, source item ordinals and geometry status. There is no authored incoming link or `data-cfx-source-link-index` on a Sunburst node.

`chart.Sunburst(...)` configures `CornerRadius`, `ColorScale`, `ColorDimension` and the parent policy. `CornerRadius` uses the same finite, nonnegative maximum pixel radius and inward clamping as numeric radial sectors, with a zero default. Every group's and leaf's nullable `ColorValue` is an independent observation, with no inheritance or aggregation. The generic scale honors fixed ranges, discrete bands and missing colors. Ordinal explicit colors override the scale; semantic states preserve numeric fill and add an outline. Prepared SVG/PNG and option values remain detached from later model changes.

HTML tooltips show size and numeric color separately, including color zero and localized missing values. A differing supplied group value uses `ChartLabels.AuthoredValue` (default `Provided value`), and a positive remainder uses `ChartLabels.Remainder`. Equal supplied values and leaf values retain raw metadata without duplicate tooltip rows.

Optional secondary text uses `Sunburst(options => options.SecondaryLabelFormatter = context => captions.TryGetValue(context.Item.Id, out var text) ? text : null)`. `ChartSunburstLabelContext` provides the copied `Item`, its resolved `Value` and the shared `FormattedValue`. This additive API does not change the hierarchy item constructor or Treemap behavior. Null, empty or whitespace results preserve existing primary-only output. `SecondaryLabelStyle` inherits node typography at 80% of the primary size, with a ten-pixel minimum no larger than the primary caption, before applying explicit overrides; `SecondaryLabelSpacing` defaults to two finite, nonnegative logical pixels. Captions keep fixed font sizes by default and fit the native sector with primary content taking priority. Optional `MinimumLabelFontSize` and `SectorGap` configure explicit primary shrinking and native spacing while preserving source allocation; see [hierarchy views](../hierarchy-views.md#sunburst-caption-size-and-sector-spacing). Full secondary text stays separate from numeric facts in node metadata, descriptive regions and plain-text HTML pointer/keyboard tooltips. See [secondary captions](api-conventions.md#sunburst-secondary-captions).

A positive radius on an incompatible populated family fails preparation. Numeric `RadialGeometry.CornerRadius` rounds RadialBar and RadialColumn, including columns combined with radar overlays; `Sunburst.CornerRadius` supports only Sunburst. Pie, Donut, PolarArea, Chord and progress-ring geometry keep their own contracts.

### HTML Sunburst branch emphasis

Use the adapter-owned `Highlight` group on chart or dashboard options to emphasize the hovered or focused item and its root branch:

```csharp
chart.SaveInteractiveHtml("allocation.html", options => {
    options.Highlight.Mode = HtmlChartHighlightMode.RootBranch;
    options.Highlight.HighlightedItem.Stroke = ChartColor.FromHex("#38bdf8");
    options.Highlight.HighlightedItem.StrokeWidth = 2;
    options.Highlight.UnhighlightedBranch.Opacity = .22;
});
```

`RootBranch` applies to Sunburst node targets. Other families and legend targets keep their existing emphasis, including mixed dashboards. `Default` preserves existing presentation and ignores the style overrides. Pointer, keyboard and synchronized hover share the same local target identity. A branch is the first ancestor below the authored central root; repeated labels and reordered items do not change membership. The central root belongs to no branch. Focusing it leaves surrounding branches at native strength. Zero and collapsed items retain membership and keyboard facts without gaining painted sectors.

The active item composes `HighlightedBranch` then `HighlightedItem`; other items in that branch compose `HighlightedBranch` then `UnhighlightedItem`. Other branches use `UnhighlightedBranch`. Null properties retain the preceding style. Default opacity is one for the active item, .82 for its other branch members and .38 for other branches; Graphite uses one and .3 for those last two groups. The neutral central root stays at native strength. Explicit styles replace these transient values rather than multiplying group opacity.

`Stroke` adds a separate outline behind the native primitive. Native fill, hatch and semantic stroke remain intact. `StrokeWidth` is its outward width in SVG units; a color without a width uses 2.5. Null retains the preceding color/width; a transparent color or zero width explicitly hides the added outline. `Opacity` accepts finite values from zero through one, and `StrokeWidth` accepts finite non-negative values. Transient opacity zero still permits another branch to be acquired; current authored or host-hidden paint and clipping remain unavailable. Selection keeps its existing full-strength emphasis and glow. Pinning retains its readout while hover follows another item. Escape dismisses the pin and branch emphasis; Reset view also clears selections.

These options affect browser presentation only. Native PNG bytes and native SVG geometry/paint are unchanged; Sunburst targets additionally expose `data-cfx-branch-root` when they belong to a branch. Pages, fragments, externally registered assets and dashboard children share the same runtime and options.

## Numeric color scales

*Changed in 2.0.*

Replace `ChartMapColorScale` with `ChartColorScale`. `Map(m => m.ColorScale(scale))`, `ChartOptions.Map.ColorScale`, `RegionHeatmap` and `TileHeatmap` accept the generic scale. Design-token conversion uses `VisualDivergingRamp.ToColorScale(midpoint)` and `VisualDesignTokens.ToSequentialColorScale()`.

`ChartColorScaleMode` distinguishes sequential, diverging, and discrete selection. Continuous factory and label calls retain their normal-domain interpolation and stop colors. Finite tiny ranges and extreme ranges keep their endpoints and midpoint without widening the domain. An inferred constant domain uses `LowColor` and reports that same constant throughout its legend; two fixed bounds still require the maximum to exceed the minimum. `ColorFor(value)` works with two fixed continuous endpoints or discrete bands, while partly or fully inferred continuous domains use `ColorFor(value, sourceMinimum, sourceMaximum)`. Values and source bounds must be finite and ordered.

`WithValueRange(double, double)` becomes `WithValueRange(double?, double?)`. Ordinary calls such as `scale.WithValueRange(0, 100)` remain source-compatible; rebuild compiled callers because the method's binary signature changes. Update typed method groups to accept nullable arguments, for example `Func<double?, double?, ChartColorScale> setRange = scale.WithValueRange`.

Use `WithValueRange(0, null)` to fix only the minimum, `WithValueRange(null, 100)` to fix only the maximum, and `WithValueRange(null, null)` to reset both endpoints to inference. An inferred endpoint is clamped to its fixed counterpart rather than crossing it. Observations below a sole fixed minimum use `LowColor`; observations above a sole fixed maximum use `HighColor`, including collapsed domains. Empty sources leave inferred endpoints unresolved; retained keys show missing data without inventing a zero extent. Positioned scales still require two supplied bounds and preserve their interior anchors. Discrete scales still reject value ranges.

`Discrete(bands)` copies immutable `ChartColorBand` instances. Finite upper bounds are strictly ascending and exclusive; the final band has a null upper bound. The first band has no lower limit, and equality with a boundary selects the next band. `Bands` exposes a read-only list, and optional band names appear with their intervals in map legends. Discrete scales use those bounds directly and reject `WithValueRange`, `WithMidpoint`, and continuous endpoint labels. Only diverging scales accept `WithMidpoint`. Missing data keeps the optional `NoDataColor` and renderer/theme fallback policy; non-finite numbers are rejected rather than treated as missing.

Map, Sunburst and Treemap discrete legends use `ChartLabels.AllValues` for a single unbounded band and `ChartLabels.Value` between interior bounds. For example, `chart.Labels(labels => { labels.AllValues = "Wszystkie wartości"; labels.Value = "wartość"; })` produces localized interval captions while their numeric metadata remains invariant. Band names and numeric value formatting remain independent choices.

## Raster image inputs and animation delays

*Changed in 2.0.*

Pass `RgbaImage` directly to `VisualCanvas.Image` or the image overload of `HeroBadge` for an independent pixel snapshot used by SVG and raster output. `RgbaImage` itself retains the supplied array; the typed canvas call copies it. The raw paired SVG href and RGBA contract remains available for vector producers. See [Visual Canvas](../visual-canvas.md) for ownership and bounded file-input options.

Explicit zero-duration image frames are preserved in GIF and APNG. Negative and excessive format durations fail instead of silently clamping through image-array `ToGif` or `ToApng` conveniences. Positive story transition timing is unchanged. `RasterAnimationOptions.PngCompressionLevel` controls APNG's stored, fastest, or optimal compression profile; [raster animation](../raster-animation.md) documents timing, limits, and caller-buffer lifetime.

## Shared visual defaults

*Changed in 2.0.*

Replace `VisualStoryTheme` and `TerminalTheme` with the shared immutable `VisualTheme` and an explicit mode, for example `.Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Dark)`. `VisualStoryThemes` and `TerminalThemes` provide authored paired palettes when a desktop or shell appearance is useful. Configure colors and typography with `theme.Configure(...)` and assign its returned snapshot; `tokens.ApplyTo(theme)` is removed. Move story window chrome, background gradients and syntax colors to `VisualStoryStyleOptions`, and terminal header and cursor overrides to `TerminalStyleOptions`. Desktop style factories such as `VisualStoryStyleOptions.MacOS(ThemeMode.Light)` configure local chrome separately from the theme's mode. Replay surfaces inherit the containing story's colors when their theme is null; pass a theme and `themeMode` for an independent replay palette. Prepared stories retain immutable themes and copy mutable styles. See [Stories](../stories.md) for current examples.

Default charts and diagrams use 24 logical units of outer padding, 17px bold titles, 13.5px subtitles, 13px legends and 12px axis/data labels. The paired theme owns these values; authored padding, text styles and model legend settings remain authoritative. Native compact exports lay out the data again instead of scaling a desktop chart and its text down.

`VisualFrame` accepts nullable legend visibility and placement. Omit them to use the producer's data-aware policy and the model's configuration; supply `showLegend: true` or a position to override that policy. Rebuild callers compiled against the former constructor signature. Single-series Cartesian legends and direct-label gauge/bullet legends are hidden by default. Explicit legends, slice lists, multiple series and meaningful state mappings remain available.

Pie and donut display lists descend by value, with an aggregate `Other` last. Original point indices, authored colors, formatter inputs and semantic model order remain unchanged. Their legend items show the raw value followed by a muted percentage. Bullet rows show `value / target`; format and culture settings apply to both numbers. Gauge values use the categorical palette unless declared warning/danger bands or an authored state/color supplies emphasis.

`VisualTypography` includes separate scalar and center-value sizes, defaulting to 34px and 20px. `VisualTheme.WithTypography(scale)` returns an independent paired theme and preserves its palettes, geometry and effects. Version 1 theme JSON accepts optional `scalarValueSize`, `centerValueSize`, `gaugeStrokeWidth` and `gaugeBandWidth`; older documents use the corresponding defaults. The curated gallery demonstrates full SVG/PNG exports, native compact layouts, paired themes and executable C# source for every chart kind.

`PreparedTopology.Analyze()` reports the coordinates and dimensions of the exported canvas, including its common frame and any output fit. Diagnostic nodes, ports, routes and labels therefore align with SVG/PNG and the interchange envelope. Remove consumer offsets that compensated for the former content-local report. Standalone `TopologyLayoutDiagnostics.Analyze(...)` retains its content-local layout contract; analysis does not change authored node positions or rerun routing.

## Optional package migration

*Changed in 2.0.*

Package separation was introduced in `2.0.0`; the unified authoring contracts use the coordinated `3.0.0` package family. Rebuild compiled callers against the same package family. Domain namespaces stay stable for canvas, factual blocks, stories and terminal models; add the owning package reference rather than copying types or using forwarding shims.

| Existing capability | Owning package and migration |
| --- | --- |
| Charts, topology, flow, sequence and the six genuine block diagrams | `ChartForgeX`; existing source models and shared prepared export remain core |
| `VisualCanvas`, `ImageComposition`, factual metric/table/list blocks and static `VisualGrid` | Add `ChartForgeX.Visuals`; keep the domain namespaces |
| `VisualArtifactRenderOptions.Watermarks` | Use the Visuals `artifact.Watermarks(...)` decorator; semantic `Model` remains available |
| `VisualStory`, `TerminalStory`, transcripts and GIF/APNG output | Add `ChartForgeX.Stories`; existing story/terminal export extension names remain |
| Timed RGBA animation frames | In 3.1, use core `RasterAnimationEncoder`, `RasterAnimationSource`, `RasterAnimationFrame`, `RasterAnimationFormat` and `RasterAnimationOptions`; the `ChartForgeX.Raster` namespace is unchanged. Rebuild consumers against 3.1.0; source calls still compile through Stories' dependency on core |
| `ImageComposition.ToGif()` or core GIF format dispatch | `composition.Render(OutputFormat.Gif).ToBytes()` or `chart.Render(OutputFormat.Gif).ToBytes()` for one still frame; the Stories `ToGif()` extension encodes a list of `RgbaImage` frames |
| `VisualGrid.WithMotion(...)` | Keep static target IDs and create a Stories `VisualMotionPresentation` over the grid's common static output |
| `TopologyRenderOptions.Motion` / `WithMotion(...)` | Use `chart.Motion(motion, staticOptions)` to create a Stories topology presentation; static topology options stay core |
| Decorative static menus, selection controls, navigation arrows and action buttons | Remove their configuration; preserve dates, trend text and status as ordinary content |

Factual completion checks, activity completion, progress handles, selected-period emphasis and identity initials remain meaningful marks. Markup takes a Visuals reference for its existing table preview producer. Mermaid, core-only charts and static topology do not require either optional package.

The core artifact renderer accepts `IStaticVisualSource` through `RenderSource` or a producer model. Optional packages own their concrete drawing; hosts can retain semantic table/diagram data in `Model` while choosing a different static presentation. This export contract does not convert legacy blocks into native prepared scenes.

Custom static producers used with raster preallocation policies implement the optional `IMeasuredStaticVisualSource` contract. Return exact destination pixel dimensions, including output scale, without allocating a raster canvas. Existing `IStaticVisualSource` producers remain usable without such a policy. Watermark decoration preserves captured policies and native options, including through nested layers; an unmeasured custom source is rejected only when a policy needs its dimensions. See [static producer measurement](../visual-artifacts.md#static-producers-and-raster-limits).

For a still artifact, apply the decoration before choosing its output format:

```csharp
using ChartForgeX;
using ChartForgeX.VisualArtifacts;

artifact.Watermarks(VisualWatermark.FromText("Draft"));
byte[] png = artifact.ToPng();
string svg = artifact.ToSvg();
```

The decorator copies watermark declarations and preserves their order. The overload accepting `VisualArtifactRenderOptions` captures topology and raster settings with the producer. Changing an already captured watermark object does not alter the decoration.

Use `artifact.ToWatermarkedArtifact(...)` when several exports share one artifact and each needs its own decoration. `artifact.Clone()` separates mutable host metadata, accessibility, regions and legend items; its semantic model and producer-owned render source remain shared. Use a prepared input when the host also needs detached geometry.

Visuals records the applied layer count as the invariant integer metadata value `presentation.watermarks`. The value travels through the neutral interchange envelope and JSON. A native host that cannot project those layers can report the loss without taking a Visuals dependency. Repeated decoration counts the producer's actual captured layers.

For animated topology, create one presentation from the static request:

```csharp
using ChartForgeX.Topology;

var motion = TopologyMotionOptions.RoutePulseForEdges("network");
var presentation = topology.Motion(motion, staticOptions);
byte[] gif = presentation.ToGif();
byte[] apng = presentation.ToApng();
string animatedHtml = presentation.ToHtml();
```

The presentation keeps the detached prepared geometry. It does not add animation policy to `TopologyRenderOptions` or repeat layout for each output. For a one-frame GIF from a composition, call `composition.Render(OutputFormat.Gif).ToBytes()` or `composition.Save("still.gif")`.

For animated SVG with marks, use `VisualWatermarkDecoration.ApplyToSvg(presentation.ToSvg(), marks)`. Animated HTML accepts the same optional SVG transformation through `presentation.ToHtml(svg => VisualWatermarkDecoration.ApplyToSvg(svg, marks))`. The decorator retains script-free SVG animation. A presentation's common static-source contract exports its configured progress sample; use its explicit animation exports when motion is required.

The HTML interaction adapter accepts a trusted SVG factory through `topology.ToInteractiveHtml(staticOptions, prepared => prepared.Motion(motion, staticOptions.ActiveScenarioId).ToSvg())`. The detached topology includes the content needed by scenario and label/group controls; the original options retain their initial selection and visibility. Stories uses the preferred scenario for route selection independently of static highlighting, including its normal fallback when that scenario has no route. Supply producer-generated SVG rather than untrusted arbitrary markup.

`prepared.ToArtifact()` derives kind and identity from captured semantics; `prepared.ToArtifact("host-id")` supplies a new host identity. A scene without captured semantics has kind `Unknown`; the adapter does not infer editable diagram data from drawing commands. To embed several artifacts in one HTML document, pass a distinct scope to `artifact.ToSvg(options, scope)`.

`VisualMotionPresentation.Create(grid, timeline)` adds SVG/HTML motion to the grid's static target IDs. Its PNG and common static-source exports retain the completed picture. VisualStory and TerminalStory artifact factories in `ChartForgeX.Stories` capture the completed display and transcript; rebuild the artifact after changing a story. `Model` retains the original semantic object independently of that captured picture.

## Static HTML embedding

*Changed in 2.0.*

`chart.ToHtmlFragment()` and `grid.ToHtmlFragment()` embed a responsive prepared SVG. The inline SVG shrinks to the host's width and preserves its aspect ratio without a page stylesheet. Its logical `width`, `height` and `viewBox` remain the prepared viewport; proportional scaling does not perform a new compact layout.

Prepared chart-grid children use the shared `data-cfx-role="panel"` group and a scoped `data-cfx-source-id="panel-N"` identity. Update selectors that used the legacy `grid-panel` role. Semantic panel regions retain the same source index and contain the translated child regions.

Hosts embedding a detached artifact can request the same policy explicitly: `prepared.ToSvg(new VisualSvgOptions(idScope: "capacity-left", colorVariables: hostVariables, responsive: true))`. Supply the host namespace and colour mapping when replacing an export policy. Standalone `prepared.ToSvg()` retains exact viewport sizing.

Topology convenience SVG exports retain `TopologyRenderOptions.ResponsiveSvg`, which defaults to true. Turning it off preserves the fixed logical viewport. Neither mode changes the prepared diagram layout.

## Package selection

*Changed in 2.0.*

| Workflow | Target dependency |
| --- | --- |
| Charts, diagrams, shared color/text/pixels, static export and semantic interchange | `ChartForgeX` |
| Wallpapers, social canvases, low-level image composition, factual tiles/tables/lists and watermark decoration | `ChartForgeX.Visuals` → core |
| VisualStory, TerminalStory, motion timelines, topology route/scenario animation and GIF/APNG output | `ChartForgeX.Stories` → core |
| Real browser interaction | Existing `ChartForgeX.Interactivity` / `.Html` and the host |

Visuals and Stories are peers. Stories consumes common renderable/static inputs; Visuals must not depend on Stories to render a still canvas. Core must not switch over optional concrete types, reference watermark options, or load animation assemblies for a chart. Core owns static GIF input/first-frame decoding and, starting with 3.1, GIF/APNG encoding of timed RGBA frames. Stories owns authored animation and its story-to-GIF/APNG extensions.

Do not move genuine diagrams solely because their current names end in `Block`. Wardley, Venn, packet, git graph, fishbone and block-layout diagrams remain core. Plain factual table layout belongs to Visuals; the neutral tabular semantic/interchange contract remains available to core adapters and markup parsers.

## Chart export and presentation changes

*Changed in 2.0.*

Native transition JSON uses a bounded destination observation. With Automatic owned-font delivery, normal section HTML contains the captured font bytes; the transition destination omits only the Base64 text inside its well-formed font-root templates. Root IDs, declared byte lengths, face aliases and weight/style/resource descriptors remain exact. The accepted destination section supplies the immutable bytes, and every other HTML field and captured SVG endpoint stays unchanged. Compare these bounded observations when inspecting transition payloads. The one MiB presentation limit remains in effect; this does not change PNG/SVG bytes or the scalar one-edit transition contract.


`chart.ToSvg()`, `chart.ToPng()` and `chart.ToRgbaImage()` resolve the model's size, padding, theme values, visible frame, font request and raster density into the common rendering contracts. HTML hosts and image composition use the same prepared chart output. `SvgChartRenderer`, `PngChartRenderer`, `SvgChartGridRenderer` and `PngChartGridRenderer` are removed; use the model convenience methods or `Prepare(context)`. There is no separate Graphite family renderer.

Use `Prepare(context)` when a host supplies an exact viewport, paired theme, frame and font. The context owns those presentation values; model data, axis configuration and explicit text overrides remain inputs to preparation. `VisualLayoutOptions` accepts uniform padding or `ChartPadding` with independent edges, plus an optional `fitHeightToContent` that lets row charts trim unused height. The two-argument constructors are gone: source calls compile unchanged because the new argument is optional, but a consumer compiled against 3.3 (such as OfficeIMO.ChartForgeX 3.5.3) throws `MissingMethodException` until it is rebuilt against 3.4. `VisualFrame` carries measured legend row and height budgets, and omitted legend entries retain their full semantic descriptions.

Preserve the distinction between the outer card and the plot when migrating theme or host settings:

| Existing model theme/input | Shared prepared contract |
| --- | --- |
| `ChartTheme.CornerRadius` | `VisualTheme.CardRadius` for the outer frame card |
| `ChartTheme.PlotCornerRadius` | `VisualTheme.PlotRadius` for the plot surface; set `BarRadius` separately for data marks when the authored style uses the same radius |
| `ChartTheme.CardBorder` / `PlotBorder` | `builder.Light.Border` / `builder.Light.PlotBorder` and the corresponding `Dark` palette fields; card and plot strokes remain independent |
| `ChartTheme.AxisTitleFontSize` / `TickLabelFontSize` | `VisualTypography.AxisTitleSize` / `AxisSize`; replacing the font family preserves both sizes |
| `ChartTheme.ShadowOpacity` / `ShadowColor` | `VisualTheme.CardShadowOpacity` / `CardShadowColor`, including authored color alpha |
| `ShowCard` with `Theme.UseCard` | Set the model's `ShowCard`; `VisualFrame.ShowCard` controls explicit preparation, and convenience exports respect `HostOwnsFrame` |
| `ShowPlotBackground` | `VisualFrame.ShowSurface`, independently of the card |

Convenience exports perform these mappings. Explicit contexts set the frame and theme directly. Card shadows are shared native layers constrained by outer padding; zero opacity remains flat, and exhausted padding omits the shadow with a diagnostic. They do not enlarge the output or move plot coordinates. Transparent canvas settings suppress the canvas background while an explicitly enabled card remains visible.

For a categorical legend heading, pass `legendTitle` to `VisualFrame`. Null permits a producer title, such as a topology legend title; an empty string suppresses it. The common frame measures it within the legend height budget and retains its full semantic text when it cannot fit. Chart and grid frame copies preserve the title, styles and row/height budgets, so hosts do not need a separate heading layer.

`VisualTheme.Graphite()` resolves the canonical paired color document. Themes are immutable, and preparation retains the resolved presentation independently of later model theme replacements. Explicit SVG color mappings retain paint roles; equal RGB values do not merge series, status, surface and text roles. Raster output uses the resolved static fallback colors.

Raster scale, supersampling and optional hinting are export settings in `VisualRenderOptions`; changing them does not repeat layout or change logical dimensions. Text decoration and superscript/subscript positioning are prepared numeric geometry shared by SVG and PNG, so old renderer-specific CSS selectors are not a stable integration contract.

When a host switches one exported SVG between themes, obtain its binding collection with `selectedThemeTokens.ToSvgColorVariables().GetVariablesForSvg(exportedSvg)`. The returned collection includes the base roles and only the derived contrast inks referenced by that SVG. Evaluate it separately for each theme using the same SVG. This preserves continuous heatmap colours and readable labels without a second layout pass. `Variables` alone contains the base roles and cannot supply every scene-dependent ink.

DateTime timeline and Gantt builders select a time axis by default. An explicitly configured scale, formatter, time zone or bounds remains in effect; numeric overloads retain linear axes. Heatmap, calendar and map scales require both their model visibility settings and the host frame's legend permission even though they have no categorical legend entries. Observed zero and missing data remain separate states.

`ChartAnnotation.ShowLabel` controls the visible caption and defaults to `true`. Setting the constructor's optional `showLabel` argument to `false` preserves `Label` in accessible descriptions and semantic metadata. `DashboardTrendFocus` uses this separation to retain its labeled crosshair with one measured point-callout caption. Rebuild compiled consumers for v2, including callers of the annotation constructor; existing six-argument source calls remain valid.

Replace `ChartForgeX.Core.ChartRadarForm` and `ChartForgeX.VisualBlocks.MetricCardSparklineStyle` with `ChartForgeX.Core.ChartLineAreaForm`. `ChartRadarOptions.Form` and `MetricCard.MiniSparklineStyle` use this shared core enum. Add `using ChartForgeX.Core;` to metric-card source files that imported only `ChartForgeX.VisualBlocks`, and rebuild compiled consumers. Both old enum types are removed.

`Area = 0` and `Line = 1` retain their numeric values. Radar series and metric mini sparklines keep their Area defaults and existing SVG/PNG behavior.

## Shared static handoff

*Changed in 2.0.*

The target adapter flow is typed model → common renderable → immutable prepared output → SVG/PNG or semantic artifact. Compile once when producing both backends. Keep IDs, alternative text, semantic regions and family data with the artifact; the display scene and its SVG cannot replace native topology/flow/sequence data.

Sequence `ToSvg()` and `ToPng()` use the shared native scene. Their default request uses the model's width and height as minimum dimensions, retains its padding, and expands the measured content to fit. Use `sequence.Prepare(context)` for an exact fixed viewport or a custom theme/font; insufficient space fails explicitly. Export both formats from that prepared result to reuse one layout.

Compact topology dot symbols retain their standard 8-pixel logical text size when a wider resolved font cannot fit the complete symbol. A fitting text-element prefix is drawn, `topology.label-truncated` reports the loss, and the complete `Symbol` remains in semantic interchange. Use a larger authored dot when the full symbol must be visible. Explicitly smaller dots retain their proportional typography.

`sequence.ToVisualArtifact()` remains a lazy source envelope with authored dimensions and source semantics. It does not calculate preview geometry or validate a render layout. For a detached display and semantic snapshot, use `sequence.Prepare(context).ToArtifact(id, VisualArtifactKind.Sequence)`. Its envelope dimensions, node bounds, message routes and label bounds describe the prepared viewport; `chartforgex.source.width` and `chartforgex.source.height` retain the authored dimensions. Source-only envelopes do not provide preview regions until a display is prepared.

The examples cover these adapter-shaped handoffs:

- A transparent chart with no card/header, explicit size, localized value formatting and an accessible name, exported to SVG and RGBA/PNG from one prepared result.
- A donut using the same frame/theme/size contract, including zero/missing data and a meaningful center value.
- A tiny topology and multiline sequence carrying stable entity IDs and retained semantic interchange.
- An artifact carrying SVG bytes, identity/title, alternative text and versioned interchange JSON without a Visuals or Stories concrete-type reference.
- Canonical light/dark token intake, explicit model overrides and an immutable theme snapshot.

Every chart family has a native producer. Check the result in your own host as well: Word, Excel, PowerPoint, PDF and Visio placement, PowerShell module packaging and full wallpapers each have their own behaviour.

The source handoff `chart.ToVisualArtifact("cpu-load")` stores the mutable chart and prepares it on demand when rendering. The detached route stores completed layout: call `chart.Prepare(context)`, then `prepared.ToArtifact(...)`, and retain the existing portable SVG/JSON handoff. Use the detached route to export several formats without repeating preparation. This example is also exercised by `PreparedVisualArtifactTests.StaticArtifactUsesPreparedOutputAndKeepsPortableHostMetadata`:

```csharp
using System.Text;
using ChartForgeX.Core;
using ChartForgeX.Primitives;
using ChartForgeX.Rendering;
using ChartForgeX.VisualArtifacts;

var chart = Chart.Create("CPU load", c => c
    .Accessibility(a => a.TextAlternative(
        "CPU load", "Synthetic CPU utilization.", "pl-PL"))
    .Line("CPU", new[] {
        new ChartPoint(0, 20), new ChartPoint(1, 35), new ChartPoint(2, 28)
    }));
var context = new VisualRenderContext(
    layout: new VisualLayoutOptions(new VisualSize(320, 200), padding: 16),
    frame: new VisualFrame(title: "CPU load", showLegend: false));
PreparedVisual prepared = chart.Prepare(context);
VisualArtifact artifact = prepared.ToArtifact("cpu-load", VisualArtifactKind.Chart);
byte[] officeVisualSvg = Encoding.UTF8.GetBytes(artifact.ToSvg());
byte[] officeVisualInterchangeJson = artifact.ToInterchangeUtf8Json();
byte[] png = artifact.ToPng();
string html = artifact.ToHtml();
```

The artifact copies prepared region bounds and accessibility, and declares the prepared viewport as its natural size. Its title/accessibility/metadata remain editable host-envelope fields. Artifact SVG/HTML exports apply current host text alternatives, language and decorative state, with generated SVG IDs scoped to the artifact identity. These overrides leave the immutable prepared SVG snapshot, geometry and pixels unchanged. To change visual content or dimensions, prepare again. Replacing `NaturalSize` with dimensions different from the prepared viewport is rejected during rendering/interchange export.

Prepared topology, flow and sequence producers carry their typed semantic snapshot. Calling `prepared.ToArtifact(id, kind)` retains that snapshot automatically, with the requested artifact ID and prepared dimensions. Node/group bounds, resolved routes and label bounds describe the displayed diagram; authored options and source metadata remain available through the versioned interchange. No diagram data is inferred from scene commands.

Layered flows advance in declared step order and the selected direction. Flows with lanes use the shared swimlane layout, keeping lane bounds disjoint and their member steps contained. Explicit dense and force modes retain their separate layout policies; flow declarations no longer inherit infrastructure-node ranking or lexical ID ordering.

Topology artwork retains its aspect-ratio policy, highlight dimming and selected outline. Embedded bitmap and inline SVG artwork become immutable pixels shared by both exporters. Safe host-managed image references remain references in SVG and HTML; native raster export uses the canonical glyph fallback and reports the unresolved external resource. Rendering does not fetch URLs or read image paths. Supply embedded artwork when a self-contained SVG/PNG pair must display the same image.

Topology surface tints use premultiplied sRGB mixing, preserving the authored accent alpha in both SVG paint expressions and native raster colors. A translucent accent therefore produces a lighter tint than an opaque accent with the same RGB channels. Highlight dimming applies once after tint resolution; regenerate stored image baselines that assumed an opaque accent blend.

The typed snapshot is copied during preparation, before lazy JSON serialization. Mutating an original semantic DTO or its nested collections after `Prepare` cannot change a later artifact or interchange export. Portable JSON size/depth/collection limits apply when that interchange is requested, including `ToArtifact(...)`; they do not prevent static SVG/PNG rendering of the prepared scene. If you need editable native semantics, test the portable JSON as well as the picture export.

Portable topology paths, subtitle-role overrides and captured nondefault topology title sizes require interchange version 2. The writer selects the minimum required version; ordinary envelopes with those fields absent remain byte-identical version 1. A `TopologyMarkerKind.Containment` endpoint requires version 3, because earlier readers do not know the marker. The reader accepts versions 1 to 3, requires the matching version when those typed values are present, and rejects future versions. `CurrentVersion` is the highest supported version rather than a promise that every writer emits it. Consumers that previously compared every payload to `CurrentVersion` should use the reader's version check and check the typed fields they support. Rebuild package/process/PowerShell consumers against the matching assembly before accepting version-2 snapshots. No separate visual-artifact JSON schema or second version service is introduced.

`TopologyPathDecoration.PathData` is a lossless public view of captured M/L/C numbers. JSON uses the existing G17 number writer and retains path order, IDs, closure, fill/stroke/dashes and logical stroke widths. Prepared snapshots transform commands, widths, dashes and explicit caption-role font sizes consistently. A retained raw hierarchy source keeps its authored values. Null styles, empty path collections and Graphite/omitted title sizes preserve ordinary renderer and wire output. A nondefault topology title size is captured as nullable `Presentation.Theme.TitleSize`, including Report/dashboard presets that previously lost it. This intentionally selects version 2 for those presets; other theme role sizes and explicit frame-style capture remain outside this addition.

When a host supplies its own envelope, pass it as the third argument to `prepared.ToArtifact(id, kind, semanticInterchange)`. The factory snapshots it through the versioned writer/reader, requires matching ID/kind and any supplied dimensions, and returns an independent envelope on each read. The host is responsible for matching those semantics to its visual. An unsupported ordinary chart without supplied semantics emits family `None` rather than fabricated diagram nodes or edges. Waterfall has its own typed editable family; it does not project numeric observations into diagram nodes.

`PreparedVisualArtifactTests.NativeDiagramSemanticsSurviveCallerAndReaderMutation` exercises explicit envelope capture and independent caller/reader mutation. `PreparedTopologyTests`, `PreparedSequenceTests` and the native diagram fixtures cover producer-owned prepared geometry and semantics. Use the automatically retained envelope when Office placement needs the prepared coordinate system; explicitly supplying an authored source envelope preserves the coordinates in that envelope. Check native Office projections against the retained bounds, routes, groups and fidelity diagnostics.

## PowerBGInfo: preserve the wallpaper engine

*Changed in 2.0.*

`BgInfoRasterImage.cs` uses ImageComposition for the main image, text measurement/drawing, image placement, resizing, RGBA handoff and file encoding. Adding only a VisualCanvas package reference cannot migrate it. Reference Visuals for composition and retain shared core `ChartColor`, text/font/measurement and pixel types.

Migrate the generic engine calls together: transparent/opaque surface creation and image loading; positioned images with fit/opacity; styled text and matching measurements; resize and RGBA export; still encoding with explicit JPEG background/quality. Preserve font weight, italic, underline/strikethrough, baseline and case rather than flattening text to plain strings. Keep extension dispatch such as `.jpe`/`.jfif` and `.pnm` in the consumer boundary or shared codec mapping as appropriate.

Keep PowerBGInfo's hero template, left/center/right lane policy, synthetic machine data and wallpaper placement in PowerBGInfo. Visuals supplies measured layers, hero text runs, badges/images, icons, key/value content, text fitting and safe placement. Preserve CenterRight, ContrastBox, MiniCharts, Raised3D and RaisedSections examples, including per-tile dimensions, independent sibling sizes, offsets, narrow-lane shrink/non-overlap, alpha and opt-in raised/glass/outline effects. Flat default charts do not remove these chosen wallpaper effects.

Map all consumed chart families: bar/horizontal bar; line/area/sparkline; gauge/circle/progress ring/bullet; numeric radial bar/column; pie/donut; progress; pictorial. Preserve formatter and font-role overrides, legend/point-legend/data-label settings, min/max/target/ranges, center/status labels, palette, smoothing, thickness/radius/columns and supersampling. Dense trends retain `ChartResolutionPolicy.Trend()` and provenance; categorical and short series remain exact.

These specialized models have native producers. Keep the caller's declared gauge/circle bounds and raw values; clamping the visible progress does not replace source values or formatted text. Bullet rows share one displayed domain while retaining their declared row bounds, targets and ranges. An explicit `ValueFormat(...)` or value formatter governs values, targets and generated numeric ticks; the default still uses grouped value labels and compact ticks. Gauge ticks use that chart-wide formatting or authored `ChartOptions.Gauge.TickLabels`; other axis families retain their axis-specific formatter precedence. Pie/donut aggregation uses `MaximumPieSlices` independently of theme and retains contributing indexes for `Other`. Zero pie values remain legend categories; zero polar-area values retain their angular slot. Donut center text, progress handles and pictorial partial fills remain explicit options. Custom pictorial paths become numeric geometry rendered by both backends; the legacy PNG fallback shape does not replace an accepted custom contour.

Check the remaining plot dimensions before preparing a nested chart. `BgInfoChartRenderer.Render` currently clamps the space after host padding and title/value text to one pixel, then supplies eight pixels of chart padding on every edge. A fixed `VisualLayoutOptions` request requires a positive interior; widths or heights of sixteen pixels or less cannot retain that padding. Keep the requested outer wallpaper dimensions and choose an explicit consumer policy: skip an exhausted plot, or reduce its internal padding to fit. Do not silently enlarge the chart to satisfy the layout constraint. Test a short tile with a tall title.

Topology overlays remain fixed-size transparent outputs, with viewport fit, groups, labels/status badges and chosen layout/style. The 560×310 bottom-right example with offset 34 must composite without silent content-size growth. Test wallpapers at 2560×1080 and 4K, on detailed, light and dark backgrounds, with direct RGBA composition and final JPEG flattening.

No menu, selection-checkbox, navigation-arrow or action-button use was observed in these wallpaper routes. Progress handles are currently explicit configurable marks and default on: retain or deliberately migrate that style option rather than deleting it as dashboard chrome.

## ImagePlayground: migrate types and the module together

*Changed in 2.0.*

The ChartForgeX integration belongs primarily to `ImagePlayground.PowerShell`; the base imaging library need not gain ChartForgeX references. Assign chart/diagram cmdlets to core, canvas/blocks/watermarks to Visuals and story/motion/animated-topology operations to Stories. Keep optional TreeSitter tokenization outside ChartForgeX: `ImagePlayground.Syntax.TreeSitter` follows the story tokenizer contract into Stories.

`New-ImageStory` produces VisualStory; `New-ImageVisualStory` currently produces VisualGrid plus VisualMotionTimeline. Preserve both operator workflows while sharing timing/export ownership. `New-ImageConsoleStory` retains terminal tabs, commands, output, tables, pauses, playback and transcript. Route `New-ImageTopology` GIF/APNG output through Stories; static topology and actual HTML controls retain their own owners.

Topology SVG motion uses the Stories `TopologyMotionSvgAdapter` over native prepared routes and node positions. It adds animation to the exported SVG without changing the static prepared scene; raster motion selects a sample from the same route plan. `NativeDiagramExportTests.TopologyMotionSamplesNativeResolvedRouteWithoutChangingBaseSceneOrSourceOptions` protects route sampling. `NativeTopologyMotionSizingTests` verifies that GIF/APNG and animated HTML share the ordinary natural-size policy, preserve an explicitly fitted viewport and leave source models/options unchanged. Add Stories for the adapter and GIF/APNG output. Test the installed ImagePlayground module in both PowerShell runtimes.

Package moves affect compiled parameter/output types, enums, type accelerators, assembly load context, binary bundling, namespace imports, generated help and examples. Update explicit-source, sibling-source and NuGet modes coherently. Test installed module imports and moved-type parameter binding in Windows PowerShell 5.1 and PowerShell 7, with no neighboring source projects available.

Replace the optional-concrete-type dispatch in `ConvertTo-ImageVisualArtifact` with package-owned producers/common contracts. Preserve these portable properties exactly or provide an explicit versioned migration: `OfficeVisualSvg`, `OfficeVisualInterchangeJson`, `OfficeVisualInterchangeSchema`, `OfficeVisualInterchangeVersion`, `OfficeVisualKind`, `OfficeVisualId`, `OfficeVisualTitle`, `OfficeVisualAlternativeText`. They are an assembly-load-context-safe handoff, not redundant copies of model objects.

Apply ordered watermark decorators from Visuals before static export; core render options no longer carry VisualWatermark. Preserve DPI, topology preset/diagnostic overlays, one artifact per path and pass-through behavior. Checked list and completed timeline entries are semantic completion data: retain accessible read-only markers. Remove only decorative static controls, preserving real interaction in HTML adapters.

## OfficeIMO: preserve pictures and editable semantics

*Changed in 2.0.*

Keep the base adapter dependent on the core common artifact and versioned interchange. Optional composition/story results arrive as common static artifacts or optional thin extensions. Office chart users should not acquire animation code through an overload.

Retain `ToOfficeVisual`, portable `OfficeVisualSource`, `ToOfficeDrawing`, Word/Excel/PowerPoint/PDF placement and `ToOfficeVisio`. Preserve exact resolved dimensions and pixel-to-point/DPI behavior, alpha, SVG and PNG fallback payloads, alternative text/decorative state and fidelity reports. Native Visio projections must keep topology/flow/sequence nodes, edges, groups, routes and semantic metadata; a screenshot is not an equivalent migration.

Existing fixtures cover SVG fidelity reject/rasterize/preserve policy, text/image watermarks, static tables, repeated placement, accessibility and exported document content. Reuse those observable contracts against packed v2 owner artifacts. Watermark application becomes a Visuals decoration step; native Visio must continue reporting presentation that it cannot project. Keep JSON ingestion across assembly load contexts; do not replace it with casts between consumer-local copies of moved types.

## Canonical visual-token import

*Changed in 4.0.*

HtmlForgeX supplies the canonical values; ChartForgeX owns its generic theme contract. Import the generated chart visual-token file, which has its own bounded contract:

| Item | Location |
| --- | --- |
| Canonical source | `HtmlForgeX/Resources/Tokens/evotec.tokens.json`, token version `1.6.0` |
| Generated export | `Generated/Tokens/ChartForgeX/evotec.chartforgex.tokens.json` |
| Generator / contract | `Tools/HfxTokens/Generator/DesignTokenTargetWriters.cs`, `Build/Build-HfxTokens.ps1`, `Docs/DESIGN_TOKENS.md` |

The export declares `contractVersion: 2` and a source `version`, alongside `name`, `decision`, `source`, `notes`, `light` and `dark`. Each mode supplies surfaces, text, accent, severity/outcome/state fill and ink pairs, ten ordered chart series colours, neutral Other, five sequential steps and diverging negative/neutral/positive steps. Series colours carry category identity; status colours retain their own semantic roles.

The full owner source defines aliases and treatments omitted from that palette export: fail uses severity when known, otherwise neutral; notEvaluated is neutral plus hatching; couldNotEvaluate is neutral plus dashed outline; up→pass, degraded→medium, down→critical, recovering→low, unknown/notObservable→neutral plus hatching. Preserve separate semantic keys and legend labels even when colors match. A shared presentation model does not collapse these vocabularies into one enum.

The generated contract also includes sans/mono families, the general and responsive chart type ramps, tabular numerals, radius roles, mode-specific elevation, tooltip surface/text/muted/line/shadow and focus-ring chrome. Graphite consumes those fields from its embedded copy without a runtime dependency. The build drift check compares version and hash with the generated HtmlForgeX file when a sibling or explicit package source is available, and reports an explicit skip otherwise. Spacing, motion and complete accessibility overlays remain outside this chart export; its importer does not accept the full source schema.

Color intake alone does not establish universal status-treatment rendering. Hatch patterns, dashed-outline outcomes, forced-colors behavior and status legend treatment require their own family and host fixtures. Matching neutral colors alone doesn't make sure that not-evaluated, could-not-evaluate, unknown and not-observable remain distinguishable.

## Financial mark options

*Changed in 2.0.*

`Candlestick` and `Ohlc` retain their default colors, body alpha, widths and legend appearance. Configure `ChartSeries.Financial.Rising` and `.Falling` through `Financial(...)` when body/wick or OHLC strokes need independent colors, alpha, widths or dash patterns and phase. Use `Rising.FillOpacity = 0` for hollow rising candles. Observation colors still override part colors; wick settings inherit the item stroke and item widths inherit an explicit series width. There is no new add-overload family or required caller migration. See [financial marks](api-conventions.md#financial-marks) for the inheritance and validation rules.

`DashPattern` and `DashOffset` are available on the existing financial item and candlestick wick options. Patterns are copied on assignment; null resets inheritance and an empty wick pattern means solid. Wick pattern and phase inherit independently. Each emitted stem, tick or wick segment starts its own phase; a body outline keeps continuous phase around its closed contour. Prepared exports capture these values and scale them in financial legends. Unconfigured marks retain solid strokes.

Observation regions cover the painted union, including the minimum-height doji body and stroke extents. Consumers using `PreparedVisual.Regions` for hit testing or label obstacles should use these bounds; source financial observations and axis domains are unchanged. HTML interaction continues to own pointer targets and controls. Trading sessions and datum style callbacks remain outside these options.

The HTML adapter shows Open, High, Low and Close rows for financial targets in ordinary and pinned tooltips, including zero prices. Shared-X mode retains the single-target fallback for financial observations. Hosts consuming raw `data-cfx-y` still receive the opening tuple member; rendered readouts use the explicit financial facts rather than duplicating that value as a generic Y row.

## Mermaid notation and host policy

*Changed in 3.0.*

`MermaidStyleDefinition` replaces `MermaidFlowchartClassDefinition` as the shared class-definition type. Update explicit constructors, variables and collection types; `MermaidFlowchartDocument.ClassDefinitions` now exposes `List<MermaidStyleDefinition>`. The `(string name, MermaidSourceSpan span)` constructor, mutable `Name`, `Styles` dictionary and inherited `Span` remain available. Rebuild compiled consumers against the new type; there is no compatibility alias.

Family render options share `MermaidDiagramRenderOptions` for identity, title, subtitle and optional `Presentation`. Existing object initializers for those properties still work. Mermaid topology output now defaults to natural measured size in a scrollable HTML region; explicit family dimensions set the minimum canvas. Set `Presentation.TopologySizing = MermaidTopologySizing.FixedViewport` to restore scaling into a fixed family frame. Set shared `MermaidRenderOptions.Presentation` once; use a family presentation only for exceptions. Native/source appearance remains the default when no host override is supplied. `MermaidRenderOptions.Clone()` captures configuration for long-lived hosts; the Markdown bridge takes that snapshot automatically.

Supported class and state notes are typed `Notes` with source spans, rather than retained raw statements. Generic class identities use the base ID (`Store`) while the display label retains `Store<Item>`. ER aliases are labels, not entity IDs. State composites map to native groups, so inspect `TopologyChart.Groups` for their geometry instead of expecting duplicate state cards. Group endpoints preserve authored identities in native interchange.

Sequence participant lifetimes and boxes are native semantic facts, not metadata-only decoration. Invalid sequence numbering and requirement enum values now fail parsing. Relative Kanban indentation preserves the column/task hierarchy. Unsupported requirement styling retains a warning; supported safe class/direct paints render natively. Hosts requiring complete source application can select `MermaidWarningPolicy.Reject`.

New default source/model/export limits reject excessive requests deterministically. Configure `MermaidParseOptions.ResourceLimits` deliberately for larger trusted diagrams, and handle deferred `MermaidResourceLimitException` from artifact export. A cancellation token is cooperative, not a hard layout timeout. See [Mermaid host policy](../mermaid.md#shared-host-presentation-and-resource-policy) for precedence and limits.

## Native Mermaid journey and categorical timeline models

*Changed in 3.1.*

Replace `MermaidJourneyDocument.ToChart()` with `ToJourneyDiagramBlock()` and `MermaidTimelineDocument.ToChart()` with `ToTimelineDiagramBlock()`. `ToVisualArtifact()`, `ToSvg()` and `ToPng()` retain their shared export entrypoints; the artifact models now retain visible diagram semantics rather than numeric chart approximations. Journey `SeriesName` and timeline `ShowEventDurations` are removed. Journey task and timeline period `Section` properties reference their typed section objects, preserving repeated labels as distinct phases.

Venn consumers can inspect `VennDiagramBlock.MeasureLayout()` before relying on quantitative overlap geometry. Invalid set memberships are rejected; arbitrary three-set fits expose their residual and may carry `CFXM009`. C4 nested boundaries now have real native parents, and supported color/label-offset updates affect native output.

## Mermaid directory-tree rendering

*Changed in 3.2.*

TreeView's default artifact model is `TreeViewBlock` with native directory rows. Replace `MermaidRenderOptions.TreeView = new MermaidTopologyRenderOptions(...)` and TreeView `ToVisualArtifact`/`ToSvg`/`ToPng` option arguments with `MermaidTreeViewRenderOptions`. Its integer `Width` is fixed; `Height` is a minimum natural height. Replace topology-node reads on the default artifact with `TreeViewBlock.Items` and immutable row metadata.

The explicit `MermaidTreeViewDocument.ToTopologyChart(MermaidTopologyRenderOptions)` conversion remains available for callers that choose a topology projection. It does not control the native row renderer. Portable JSON now carries the typed `TreeView` family in the existing version-1 envelope. Import with `VisualArtifactInterchangeEnvelope.FromJson(json).ToTreeViewBlock()`, then remeasure after edits. IDs remain exact and follow the existing interchange limit of 512 characters; longer native authoring IDs reject rather than being rewritten. Readers without this family reject it and can use the separately delivered SVG. Configured padding survives host-frame ownership changes in both TreeView and Railroad.


## Editable Waterfall data across process boundaries

*Changed in 3.2.*

Waterfall artifacts now emit the `Waterfall` family in the existing version-1 interchange envelope. Readers without that family reject it and may use the independently delivered SVG or PNG. Import through `VisualArtifactInterchangeEnvelope.FromUtf8Json(bytes).ToWaterfallChart()` rather than interpreting SVG rectangles or copying rendered totals into a new delta series.

The payload records which native overload authored the series. Numeric changes retain their one automatically appended derived total. Typed `ChartWaterfallItem` sequences retain an optional first opening balance and explicit subtotal/total checkpoints; checkpoint values remain calculated. Use `Points` for imported numeric changes and `UpdateWaterfallItem`/`ReplaceWaterfallItems` for imported typed data. Existing source and checkpoint IDs, local automatic-ID scope, orientation and the documented native presentation subset are retained.

Custom callbacks and process-local or unsupported presentation reject explicitly rather than being silently discarded. Reapply such configuration after import when appropriate. Envelope metadata/source-language facts remain on the portable envelope. Other chart families do not acquire a generic series serializer. See [editable Waterfall interchange](../api-conventions/#editable-waterfall-interchange) for the supported fields and limits.

## Event Modeling native timelines and data

*Changed in 3.2.*

Event Modeling now uses shared Swimlane ranks and measured generic factual cards. Source frame order controls X progression, including a return to an existing namespace lane; numbers retain identity rather than numeric ordering. A reset stops its own inferred incoming edge and remains a source for following frames. Repeated `->> number` sources replace default inference, and incompatible or unresolved explicit sources reject. Existing inferred/explicit edge IDs become stable `eventmodeling-edge-SOURCE-TARGET` identities; migrate code that inspected positional edge names. Reset state is a native badge instead of an inferred infrastructure shape/icon. Generated lane IDs now use `e` plus the band number (`0` for UI/Automation, `1` for Command/Read Model, `2` for Events) and the authored namespace; callers inspecting old lane names should use the retained namespace/band metadata.

Data bodies now paint through the existing factual detail owner. `document.ToDataTable(frameNumber)` and `block.ToDataTable()` return detached Core `TableArtifact` views with Field/Type/Value facts and explicit kind/path metadata. JSON remains finite and nested; schema words remain text. Unsupported external formats render literally with located diagnostics, and shared source/row/native detail/output limits apply. Keep native topology for portable save/load/edit; no new table interchange family or host dashboard is introduced. See [supported Event Modeling](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/mermaid.md#event-modeling-diagrams).

## Combined gauge anatomy, Bullet axes and Progress rows

*Changed in 3.2.*

`ChartGaugeForm.ArcWithNeedle = 3` combines the existing arc and needle anatomy. Existing `Arc = 0`, `Needle = 1` and `Linear = 2` values retain their identities. `ChartGaugeBand` accepts optional `Color` and `Opacity` independently of semantic `State`; `BandGap = 0` and `NeedleColor = null` retain the existing paint defaults. Rebuild compiled consumers: the former three-parameter `ChartGaugeBand(double, double, ChartSeriesState)` constructor becomes a five-parameter constructor with optional color and opacity arguments. Existing source calls keep their defaults after recompilation.

Bullet local axes require `Bullet(options => options.IndependentAxes = true)`. Configure each series through `series.BulletAxis(...)`; it captures a cloned `ChartAxis`, and reading the `BulletAxis` property returns a detached copy. `ChartOrientation` selects horizontal or vertical tracks. The default shared-domain horizontal workflow remains available; contradictory local/shared-axis settings reject explicitly.

`Chart.ProgressBars` now retains immutable `ChartProgressItem` observations. Its returned series exposes `ProgressItems`, an empty `Points` collection and one `ObservationCount`/`SourcePointCount` per row. Replace `series.Points.Add/Clear` after this factory with `ReplaceProgressItems`; replace point assignment with `UpdateProgressItem`. Updates preserve explicit observation IDs and presentation overrides; full replacement clears them, matching the other typed observation APIs. The direct numeric `new ChartSeries(id, name, ChartSeriesKind.ProgressBar, points)` workflow still uses `Points` and the shared `ChartOptions.ProgressMaximum`. Explicit `ChartProgressItem(label, value, minimum, maximum, color)` rows retain signed or out-of-range raw readings while geometry clamps to the row domain.

HTML Progress editing is off by default. Enable `options.ProgressEditing.Enabled`, then connect the existing controller with `connectNative(host, {basis, axes:null, progressEditing:true})`. The host resolves authored `seriesKey`/`observationId`, changes the source model and returns fresh native `{html,basis}`. Stale, cancelled, invalid and disposed replies never commit. The adapter does not mutate C# data through SVG geometry. Scalar interchange remains descriptive option/domain/style facts plus SVG fallback; it does not load editable Gauge/Bullet/Progress models.

## Editable topology from typed JSON

*Changed in 3.2.*

Parse with `VisualArtifactInterchangeEnvelope.FromJson(json)`, then call `envelope.ToTopologyChart()`. Edit the detached native groups, nodes, edges or detail rows and prepare/export again. There is no generic `envelope.ToArtifact()` rehydrator.

The imported chart uses Manual layout and the prepared group/node bounds saved in the envelope. These are scene coordinates: default Manual preparation preserves their origin and does not add the title/subtitle frame again. Natural export retains the saved canvas and can extend its right or bottom edge for edited content. Explicit output fitting may transform the geometry; ordinary authored Manual charts keep their existing content-coordinate frame placement. Raw `ToTopologyHierarchySource()` restoration retains authored coordinates and does not use the prepared-scene origin. To rearrange it, explicitly choose a native `LayoutMode`, for example `chart.LayoutMode = envelope.Topology!.LayoutMode`. Authored waypoints, anchors and lanes are restored; sampled resolved routes stay diagnostic facts on the original envelope.

Envelope IDs remain exact. IDs normalized or discarded before export cannot be reconstructed; opaque `chartforgex.sourceId` metadata never controls identity. Entity metadata is detached. Common source-language/extension metadata remains on the envelope. The resolved theme does not contain the original custom palette, paired modes, typography sizes, padding or render options, so loading does not promise identical pixels. Unsupported carried fields reject explicitly instead of disappearing.

## Hierarchical rectangular Heatmap axes

*Changed in 3.2.*

Use the existing `ChartAxisLabel.Groups` on rectangular numeric or categorical Heatmap axes. X labels bind to actual column coordinates; Y labels bind to one-based source row slots. Source order and series identity remain independent of visual mirroring, so reordering rows deliberately changes slot membership while setting `Reversed` does not.

Rectangular Heatmap now honors both axis reversal flags, including flat axes where those flags were previously ignored. Grouped Y captions cannot be combined with authored `LaneGroup` headers; grouped X plus `LaneGroup` remains supported. Numeric and categorical cells stay separate models. Missing cells do not become zero cells. Calendar and Hexbin Heatmap hierarchy is outside this contract.

## Categorical radial sector-area encoding

*Changed in 3.2.*

`ChartRadialGeometryOptions` appends the optional `ChartRadialValueEncoding valueEncoding` argument. Existing source calls keep `Radius` and the existing geometry after recompilation. Rebuild compiled consumers: the former six-parameter constructor becomes a seven-parameter CLR signature; replacing DLLs alone is insufficient.

Use `RadialColumn` with `valueEncoding: ChartRadialValueEncoding.Area` for categorical sector-area charts, including ordinary grouped, named-stack and normalized-series workflows. The default `Radius` law and legacy single-series `PolarArea` output remain unchanged. Area requires homogeneous RadialColumn series, linear selected value axes, and nonnegative bounds/observations. Unsupported families/scales reject rather than change meaning. Primary and secondary scales and reversal use the same area law.

Nominal sector area encodes the normalized visible interval. Raw-value proportionality needs a zero baseline and compatible normalization; an authored nonzero minimum clips the visible interval. Spacing, rounded corners and clipping can change painted pixel area. Raw observations and stable source IDs stay unchanged. The bounded metadata fact is descriptive, not editable radial JSON. Numeric radial navigation remains outside this contract; continuous Polar retains its separate captured-projection API.

## Canonical repeated Mermaid subgraphs

*Changed in 3.2.*

`MermaidFlowchartDocument.Subgraphs` contains one semantic group per ID in source first-ID order. The first actually completed declaration owns its title, direction and span; later declarations merge their raw node-reference lists in close order. A nested self declaration flattens, so its inner completed declaration owns those presentation facts. Inspect `SourceText` and `Statements` for every original header, direction and source occurrence. There is no second writable occurrence model or compatibility option.

Node and group parents use the same first-closed claims, including references before a group declaration and later wrapper membership. Genuine cycles reject with a located invalid-statement diagnostic. Resource limits count repeated opening allocations without refunds, while portable required member metadata checks its existing text ceiling before materialization. Existing unique-ID inputs keep their semantic counting order and default native path. Source support and authored comparison contracts do not establish upstream version or visual outcomes until executed.

## Git graph source policy and host overrides

*Changed in 3.2.*

`MermaidGitGraphRenderOptions.ShowBranchLabels` and `ShowCommitLabels` are now nullable host overrides. Assigning `true` or `false` still explicitly overrides the source. Leaving them null uses source configuration, then the previous visible default; code that reads these options as a non-nullable `bool` should resolve its intended fallback explicitly. `Direction`, `ParallelCommits` and `RotateCommitLabels` follow the same override rule.

Git graph `LR`/`TB`/`BT` headers now affect native geometry. Main-branch source configuration is applied before command intake, and source branch order is lowered to native display ranks while AST order remains authored. `GitGraphBlock.ShowBranchLabels = false` now honors its documented contract by hiding both lane lines and captions. Explicit source caption rotation is applied; absent rotation retains the native upright default. The direct native parallel mode requires parent-before-child source intake. Selected cherry-pick parents retain their existing AST and portable metadata representation; native placement continues to use the incumbent captured parent-edge list. Native commit constructors and `Commit` take the same arguments as before.

## Mermaid Architecture ordered alignment

*Changed in 3.2.*

Architecture `align row a b` and `align column a b` now map to one native `TopologyChart.Alignments` collection, including declarations before their services/junctions and repeated compatible occurrences. `MermaidArchitectureDocument.Alignments` retains typed kind, ordered members and the original span; raw `SourceText` and `Statements` retain every declaration. Shallow unaligned Architecture keeps its existing DenseGrouped path; an authored alignment selects Layered. Member IDs must name distinct services or junctions, rather than groups.

Rows share body center-Y and retain global left-to-right member order; columns share center-X and retain top-to-bottom order. RL/BT and local group directions affect native preferences without reversing these authored global axes. Actual nested parent shells and measured header/caption space participate in the solve. Conflicting order/containment rejects; bounded search exhaustion reports a resource diagnostic and does not imply the source is contradictory.

Nested compartment constraints now use the same nearest-ancestor direction as placement and separators. Feasible inherited Row/Column declarations no longer acquire a contradictory global-direction fallback. Final aligned/obstacle-aware routes also distinguish real node bodies from search padding when reconsidering an obstructed path, preserving named offsets, authored port sides, routing enums and waypoints. These corrections add no public or wire option; clear routes retain their existing points.

This is an additive native/AST/portable API. Empty alignment collections preserve the existing wire shape. Ordinary typed JSON import remains Manual with prepared coordinates and portable identities; raw hierarchy import restores exact source alignment identities through optional ordered `SourceAlignments`, using the existing source identity type. Native automatic constrained models currently reject mixed coordinate overrides, authored ranks and minimum-rank spans above one; Manual validates supplied geometry without inventing a typography gap. There is no compatibility branch, browser layout, serializer, external renderer or production dependency.

### Native block source grids

`BlockLayoutBlock` keeps its existing flat default layout. Nested blocks use the same `Items` and `Edges` owners with optional `ParentId`, `IsComposite`, local `Columns` and explicit `AutoColumns`; item IDs are global, including composite source cells. Use `Composite` and the parent-aware `Item`/`Space` overloads rather than flattening children or manufacturing aggregate nodes. The original four `BlockLayoutShape` numeric values remain unchanged; additional native contours are appended.

For Mermaid block source, explicit `columns auto` now creates one source-ordered row. Omit the statement to retain the caller's `MermaidBlockRenderOptions.Columns` default. Explicit declarations stay in source order even when connectors reference their IDs earlier. Duplicate declarations, missing parents/end delimiters and local span overflow are diagnosed instead of silently flattened or clamped. Default/class/direct native style application replaces the old retained-only style warning; unsupported CSS is still diagnosed. Existing unstyled flat rendering remains on its incumbent output path.

## Kanban source dimensions

*Changed in 3.2.*

Authored `kanban.padding` now maps to native viewport padding and takes precedence over the generic topology host padding; omission keeps the existing host option and output path. `kanban.sectionWidth` initializes each native group width and the task interior. Any finite positive section width is accepted, including values smaller than the native content minimum. The existing group minimum, side clearances and measured complete captions/details may enlarge the final column; source width is not a command to crop content or reduce font floors. Both requested source dimensions remain inert facts in the existing group metadata after preparation and portable restoration. No layout engine, browser dependency or separate Kanban serializer is introduced.


### Fishbone natural cause lanes

`FishboneDiagramBlock` keeps its fixed default. Call `MeasureNaturalSize()` or
`NaturalSize(minimumWidth, minimumHeight)` for complete measured cause captions
and real parent-connected nested lanes. Remeasure after changing the tree, padding
or typography; a measured block no longer accepts an undersized explicit frame.
Mermaid Ishikawa conversion selects these lanes only when the incumbent scene
cannot contain its complete captions or nested parent relationships. Requested
source width/height then act as minimum dimensions. Expanded natural scenes keep
their frame in scrollable HTML; `ishikawa.useMaxWidth: true` uses the existing
fit-to-width host policy without changing native SVG/PNG geometry. No per-node
CSS/class grammar or browser measurement engine is introduced.


### Wardley sourcing, pipeline identities and annotations

Existing simple native Wardley maps keep their default theme/grid/outline paint. Sourcing strategies now have distinct native glyphs; the supported values are `build`, `buy`, `outsource` and `market`. Unknown native strategy strings are rejected rather than painted as an indistinguishable generic ring. Inertia and default component captions clear the sourcing footprint; explicit label offsets keep their authored meaning.

Source pipelines now capture solid rail paint, child label offsets and real `Parent_Child` endpoint identities. Main node IDs resolve first. A short child label is accepted only when it identifies one child; use its explicit endpoint ID when a label is ambiguous. Source identity collisions are located errors. Anonymous children created by the existing native `Component(label, evolution)` overload keep their ordinary dashed output and are not link targets.

`annotations [visibility,evolution]` uses the original annotation records to create a native measured legend. The source permits one legend origin. Saved common artifact envelopes retain Wardley counts and host dimensions; they are not an editable typed Wardley serialization. `VisualArtifact.Clone()` retains the model's existing mutable producer semantics while the optional paint object itself is immutable.

### XY source overrides and datum captions

`MermaidXYChartRenderOptions.Width`, `Height` and `ShowDataLabels` now use nullable overrides, matching source-aware family options. Null inherits source configuration and existing native defaults; explicit `false` suppresses source labels. Integer and Boolean assignments still compile. Code reading the old non-null defaults should resolve a fallback or inspect the converted chart. The native default remains 900 by 520 with a visible legend. `ShowLegend` and `ShowTitle` are optional host overrides.

Quoted XY datum captions are exposed as `MermaidXYChartSeries.PointLabels`, retaining the datum index, decoded text, raw quoted token and source span. Line captions lower into existing native point labels; bar captions are retained only. No additional caption renderer or source-AST reconstruction API is introduced.


### Structured native topology captions

Safe Markdown in Flowchart node captions, Mindmap node labels and Requirement text values now preserves strong/italic emphasis. Those supported captions no longer emit the obsolete plain-text approximation warning. Unsupported code, links, images, HTML and math remain literal with located warnings; warning rejection still applies. Unwired edge/group and other-family captions retain their previous warnings.

`TextContent` is immutable and owns both runs and plain semantic text. `LabelContent`, `Content` and `ValueContent` are native authoring accessors; setting the incumbent string accessor intentionally resets that caption to plain content. Portable fields carry structured runs only when needed and validate their plain projection. Structured SVG exports use permanent self-contained glyph resources when outlines are available; edit through the native content owner. Automatic export falls back to visible browser `<text>` for color/bitmap-only rich glyphs that cannot supply outlines. This fallback may have neither an embedded font nor native paths and uses the browser's available faces; it is separate from ordinary text-line raster capture. Explicit `NativeContours` still rejects unsupported outlines. Native PNG paint and the built-in fontless TinyFont path stay available.


## Explicit bounded Gaussian SVG import

*Changed in 3.2.*

`SvgRasterizer.Rasterize` now accepts the optional trailing `SvgRasterFilterOptions? filters = null` parameter. Existing source calls retain their default unsupported-filter diagnostics and pixels. The CLR method signature changes, so already-compiled consumers must rebuild against this version; there is no compatibility overload or automatic filter opt-in. `ToRgbaImage` and `ToPng` keep their current best-effort behavior.

An explicit options instance enables only the finite, source-sRGB, user-space SourceGraphic Gaussian subset documented in [visual canvas](../visual-canvas.md). It uses the existing native three-box approximation and cumulative raster limits. Other filters, source scopes and unsupported input-edge cases retain `SFR002`; strict mode rejects them. This does not add a native SVG filter writer/profile or change the fixed pixels of an already-baked captured layer.


## Linked table content and UseCase JSON vertices

*Changed in 3.2.*

`TopologyNode.TableContent` is additive. Existing nodes without a table and ordinary authored Visuals tables retain their default path. Embedded finite table data requires typed envelope version 2; readers that support only version 1 must reject it and can use a separately delivered SVG/PNG. Restore with `ToTopologyChart()`, then edit the detached table through its ordinary Core API. Saved `PresentationScale` is captured table geometry, rather than an inferred source viewport or a general transform option.

UseCase `json ID @ { ... }` now creates that actual native graph vertex instead of an unsupported-statement error. Notes and supported solid associations refer to the same source ID. The canonical native table uses Property/Value headings. Ordered JSON pointers identify rows; type, number spelling, complete original JSON and raw spans remain facts. Nested objects and complex arrays flatten into native rows, scalar arrays keep the first visible property label and accessible path on later rows, and empty objects/arrays remain visible facts. Duplicate keys, nonobject roots, conflicting graph declarations, unsupported JSON relationships and finite limits reject with source diagnostics. Advanced actor contours are described in the finite actor presentation section below.


## Finite actor presentation and retained native glyphs

*Changed in 3.2.*

`TopologyNodeShape` appends `ActorHollow`, `ActorBusiness`, `ActorBusinessHollow`, `ActorSilhouette`, `ActorIcon` and `BusinessEllipse`; all earlier numeric enum values remain unchanged. Existing plain Actor geometry and null/empty subtitle behavior retain their default path. The variants use the same external caption, attachment and measured obstacle owners. A silhouette contains filled native head/body contours rather than a Person glyph.

`TopologyNode.IconShape` is nullable and uses the existing `TopologyIconShape` enum. An explicit non-`Auto` value takes precedence over catalog/kind glyph inference, including a Generic node without `IconId`. Null preserves inference; `Auto` keeps the existing fallback. The typed envelope captures this policy, including known enum validation, and requires version 2 when a new actor/business surface or non-null glyph policy is present. Version-1-only readers must reject it; deliver separate SVG/PNG to those consumers. `ToTopologyChart()` restores finite native fields into detached mutable owners. It does not recreate a producer icon catalog, recover discarded source identities or promise whole-document byte-identical paint.

UseCase `type:hollow`, `type:awesome`, business actor/ellipse metadata and exact native `icon` references now render instead of reporting an unlowered-contour warning. Existing strict hosts can accept these supported forms. `MermaidFlowchartRenderOptions.IconCatalog` supplies an optional cloned finite native catalog; unresolved references still warn and are rejected by strict policy. There is no provider, guessed alias or external font fetch. The native Core `usecase-advanced-actors` recipe and the ordinary parsed-source program are separate consumers of the same authored graph facts. Inferred legends continue to summarize node kinds/symbols/catalog ids; the node surface is not a new legend taxonomy.


## Sequence role policies and source margins

*Changed in 3.2.*

Sequence layout and role typography are optional immutable model policies. Existing callers that leave `Layout` and `Typography` null or empty keep their rendering and portable defaults. To edit a policy, construct a replacement; mutating a style passed to `SequenceTypography` or returned by its getter does not mutate the model. Rebuild consumers to use the new public members; existing signatures and enum values are retained.

Source settings such as `sequence.actorFontSize`, `messageFontWeight`, `noteMargin` and `diagramMarginX/Y` now affect the native measured content. Previously these settings were retained as unsupported source losses. Shared/family host font fields override only their matching source dimensions; explicit native role edits resolve over an explicit context. Assigning `MermaidSequenceRenderOptions.Padding` expresses a host override, even if assigned 32 equals its default, and supersedes both source margin axes. Omitting it allows source axes to apply.

Nonempty policies add typed Sequence fields and select version 2, including native theme/mode captured through the existing theme schema. Old version 1 readers reject those envelopes rather than silently dropping their layout or typography. Null/empty policies continue to omit the new fields. Native restoration deliberately avoids replaying the older resolved-theme fallback over the captured full theme; prepared role sizes/families are not scaled a second time. Explicit context viewports remain authoritative, and `WrapLabels=false` rejects insufficient fixed space while natural exports expand to complete lines.


### Sequence participant view policy

`SequenceLayoutPolicy` appends optional `mirrorParticipants` and `hideUnusedParticipants` constructor arguments. Rebuild callers against the updated Core package; no alias or compatibility overload is retained for this unpublished policy addition. Existing calls that omit both arguments retain native output. Explicit false also retains ordinary native output and omits an otherwise empty policy from portable JSON.

Mirrored destruction uses the participant footer at the terminal message, with its lifeline ending at the footer top, instead of the ordinary standalone destruction cross. Public lifetime indices remain unchanged. Hidden unused columns remain editable source records and typed portable participants; a visible header/footer count is therefore distinct from `Participants.Count` and portable node count. Group ranges always refer to original source indices. Header and footer semantic regions share the same participant ID with distinct roles; footer SVG groups carry `data-source-id` rather than allocating a second DOM/entity ID.


### Sequence message number presentation

`SequenceLayoutPolicy` appends optional `messageAlignment`, `noteAlignment` and `numberPresentation` constructor arguments. Rebuild binary callers against the updated Core package. Null alignment and null/Inline number presentation keep ordinary native SVG, PNG and default portable bytes. When reconstructing a policy to change one dimension, copy its other retained fields; the source participant-view program demonstrates that pattern.

Parsed Mermaid autonumber output changes from an inline caption such as `1000. Save` to a distinct measured `1000` badge and the `Save` message caption. Decimal values, per-occurrence visibility, message IDs and source order do not change. Consumers that inspect painted text should find the `sequence-number` role within the source message, or use its typed number metadata, rather than split a caption prefix. Native models using the existing numbering metadata remain Inline unless Badge is selected explicitly.

Number badge and number text semantic regions share the message's source ID with distinct roles. The complete message region contains their captured footprint. Native NumberText/NumberFill paints are retained through the existing portable paint owner and select version 2; old readers must reject that version rather than silently lose paint. Explicit Number typography overrides matching automatic badge fields; partial overrides remain partial after save/load instead of copying one digit-size snapshot to every message.

The ordinary adapter palette remains the default for omitted source paints. Explicit sequenceNumberColor and signalColor are lowered through their actual matching roles; full upstream preset synthesis is not claimed. New recipe/source examples use authored colors so native SVG/PNG and reference observations have a concrete paint contract.


Sequence source default migration: omitted Mermaid settings now materialize the retained 12.2 mirror/footer, role fonts, centered message/note alignment, curved self routes, participant minima/separation and logical margins. SVG/PNG from previously unconfigured source intentionally changes; retain explicit source/native policies when a different presentation is required. Native `SequenceArtifact` null/empty policies retain incumbent output. `SequenceLayoutPolicy` appends FooterBottomMargin/FragmentTabMinimumWidth/Height; immutable rebuilds must preserve these and SelfMessageRouting. Optional `Paint.LifelineStroke` reuses ChartStrokeStyle and typed portable v2; source lifelines select a solid one-unit line. Nonnegative bottom adjustments are supported; clipping through negative adjustments is rejected. Full upstream preset/look appearance is separately pending and is not implied by geometry/default lowering.

### Sequence source preset materialization and participant bands

Rebuild callers after updating `SequenceLayoutPolicy`: its constructor adds an optional trailing `SequenceParticipantBands? participantBands` argument. Existing source calls retain their argument meanings; already compiled callers need rebuilding. A null policy or an empty policy keeps ordinary native output. There is no compatibility alias.

Parsed Sequence sources now materialize named preset colors and the selected neo participant bands. Omitted source appearance follows the Sequence-specific redux-color/neo defaults rather than inheriting the global default/classic appearance. CFX Dark host mode selects the paired redux-dark-color preset; an authored preset name stays literal. Explicit host themes replace preset defaults, while explicit source role colors and arrays keep their precedence. New per-participant `Border`, `ActivationFill` and `ActivationBorder`, `Paint.FragmentTitleText`, and nonempty band policies require typed interchange version2. The shared reader rejects a downgraded payload instead of silently dropping these facts.

Source shadow effects remain a composition requirement: active unpainted neo glyph/note/tab/background roles produce a located warning and fail `MermaidWarningPolicy.Reject`. Keep strict consumers strict; compose the native effect before relying on those source workflows. The public source example preserves genuine omitted defaults and does not disable effects to hide this boundary. Native null/default anatomy and paint remain unchanged.


### Captured native alpha shadow overload

`PreparedVisual.CaptureLayer` also accepts immutable `VisualDropShadow`. Existing typed `VisualLayerBlur` calls and method signatures remain valid. A source call that deliberately passes an untyped null literal is now ambiguous between the two effect requests; select `(VisualLayerBlur)null!` or `(VisualDropShadow)null!` when testing null validation. Ordinary callers pass their non-null request directly. No alias/base wrapper is required.

Captured shadows return source-plus-shadow union bounds; the older imperative `ImageComposition.DrawShadow` still retains its fixed composition frame and device-unit behavior. Keep placement based on the original child origin when calling `DrawLayer`. Native captured output is a baked image; the separately expanded finite SVG importer does not make general filter graphs, native output profiles, masks or blending supported.


## SVG luminance masks and explicit native blend selection

*Changed in 3.2.*

Ordinary SVG luminance masks now use the CSS Masking / Filter Effects luminance matrix 0.2126/0.7152/0.0722 on unassociated RGB, followed by mask alpha. Previously colored masks used the legacy 299/587/114 canvas luma rule. An opaque red mask over opaque white therefore changes from alpha 76 to 54; green 149 to 182; blue 29 to 18. The mask definition's inherited `color-interpolation` defaults to sRGB; linearRGB first decodes sRGB channels, so gray 128 yields coverage 55. The referencing object's space and `color-interpolation-filters` do not select mask coverage. This is an ordinary source correctness correction, not an opt-in native mode. Historical SVG1.1 coefficients differ slightly; no source-version detector is introduced.

Selected legacy native canvas/clip, three-argument `DrawLayer`, old blur/shadow and COLR arithmetic keep their existing paths. New `VisualMask` and the mandatory-mode `DrawLayer` overload opt into the documented fixed-grid precision. Explicit Normal can intentionally differ from the old truncating translucent overlap. Existing blur/shadow capture and three-argument DrawLayer binaries retain their signatures. Rebuild consumers to use the new request types and overloads; source calls passing a bare null CaptureLayer argument must select the intended request type explicitly. No obsolete alias or compatibility probe is added. These APIs do not turn a baked image export into editable live-filter SVG.


### Retained Sequence shadows and SVG effect profiles

`VisualDropShadow` appends optional `opacity` and `relativeRegion` constructor
arguments. `VisualSvgOptions` appends optional `effectProfile` and
`effectRasterOptions`. Existing source calls keep their defaults; rebuild binary
consumers because optional arguments are part of the constructor signature.
No alias constructor or compatibility bridge is retained.

Native Sequence effects are nullable surface roles. Null keeps ordinary SVG,
PNG and identity bytes. Non-null roles use interchange v2 and restore to the
same editable Sequence owners; v1 cannot silently discard the new appearance.
Operation tokens belong to the new `PreparedVisual.ToSvg(options, token)` and
`ToPng(options, token)` overloads and never enter portable facts.

Source neo participant glyphs now paint their actual inserted shadow, including
when stylesheet `dropShadow` is `none`. This intentionally changes source pixels
and removes only that completed loss warning. Literal supported shadow functions
also reach the native note/tab/background owners. The known preset bare stylesheet URL has no local target in pinned standalone
Sequence output and therefore paints nothing; its lowering now preserves that
no-paint result without a false loss warning. It is not remapped to the separate
namespaced glyph filter. Explicit unsupported authored URL targets remain located
diagnostics and strict warning policy still rejects those unsupported inputs.


### Retained prepared mask export

Use `prepared.WithMask(mask)` to keep an explicit native SVG mask presentation,
while `CaptureLayer(mask)` and `CapturedVisualLayer.WithMask(mask)` remain static
captured-image workflows. The new operation does not change ordinary unmasked
bytes. Its native output uses the existing fixed-density mask contract and rejects
conflicting grids rather than resampling.

Complete-root ordered masks now carry a typed replay payload, as described below.
Other captured scopes omit Json and reject common interchange clearly. Keep original
source-fact JSON separate when intentionally exporting only the unmasked model.

### Retained mask JSON replay

Complete-root `PreparedVisual.WithMask` chains now export typed captured mask data
through common interchange instead of the first native/export-only tranche's
blanket Json rejection. The wire remains the unpublished version2 schema; ordinary
and empty-mask envelopes retain their prior version and bytes. There is no codec,
provider or production dependency change.

Existing editable family importers intentionally reject a carried mask rather than
silently drop it. Read a detached second envelope and explicitly clear its
`Presentation.CapturedEffects` before `ToSequenceArtifact` (or the corresponding
supported typed importer); change `Messages[0].Text` on a Sequence model, prepare in
the original viewport/context, then replay the unchanged original envelope with
`ApplyCapturedEffects`. This is an explicit output-policy replay, not an editable
scene rehydrator. Embedded/non-root masks remain unsupported for faithful JSON;
large masks remain subject to the existing common envelope limit.

### Explicit layer alpha operators

`ImageComposition.DrawLayer` adds a mandatory `VisualCompositeOperator` overload;
existing three-argument and `VisualBlendMode` calls retain their output. An untyped
`default` as the fourth argument is now ambiguous between the two enums: use
`VisualBlendMode.Normal` or the intended `VisualCompositeOperator.SourceOver`.
There is no alias or compatibility shim. Copy's source extent and Clear's complete
frame semantics are explicit; transparent source outside its placed extent
participates for every operator. The new source primitive subset is opt-in through
the existing `SvgRasterFilterOptions`; default source import behavior is unchanged.


### Ordered captured presentation

The unpublished mask-only `Presentation.CapturedMasks` API and `capturedMasks` wire field are replaced by
`Presentation.CapturedEffects` and `capturedEffects`. Each ordered step has one typed `Mask`, `Outline`,
`Bloom`, `DropShadow` or terminal `Blur` payload. Wrap a mask DTO in a `VisualArtifactInterchangeCapturedEffect`;
access its bytes through `step.Mask.Pixels`. The old wire field rejects explicitly, so regenerate unpublished
captures rather than treating an old policy as empty. Empty ordinary envelopes retain their incumbent bytes.

Use `ApplyCapturedEffects(envelope, freshPreparedSource)` for a complete-root presentation in the source
viewport. Source editing still uses a detached envelope copy with `CapturedEffects.Clear()` and the existing
family importer. Complete-root `WithOutline`, `WithBloom`, `WithDropShadow` and `WithMask` remain ordered;
source facts are retained independently of pixels. Capture outside that viewport with the existing `CaptureLayer`.

An explicit `CapturedVisualLayer.ToArtifact()` records its source Width/Height separately from one terminal
`CaptureFrame` containing actual output Bounds and raster options. Replay it with `ApplyCapturedLayer`.
A changed source footprint rejects and requires a fresh capture. Generic prepared-artifact size checks remain
strict; source geometry is never inferred from or translated to the expanded bitmap. Baked outputs carry no
source-coordinate value or visibility plan. JSON is typed source plus explicit presentation replay, not a scene
rehydration format. New APIs require recompilation; no obsolete mask-list alias is retained.


### Standard isolated blend modes

`VisualBlendMode` keeps Normal=0, Multiply=1, Screen=2 and PlusLighter=3. Standard separable modes append at4–12; Hue, Saturation, Color and Luminosity append at13–16. Update exhaustive application switches or serialized application-owned enum allowlists before selecting a new mode. Existing native and three-argument layer-composition calls keep their arithmetic. The new enum membership does not add retained blend replay or a blend field to the common interchange envelope.

Finite source `feBlend` now lowers the standard names only for the existing explicit user-space flood/SourceGraphic shape in computed sRGB. Null filter options retain unsupported-filter behavior; implicit/linearRGB filter space, `no-composite`, unknown input references and `plus-lighter` remain explicit boundaries. Color-font composition keeps its existing linear-light input/output and float precision even though the normalized channel helpers are shared.

## Mermaid notation that follows Mermaid 12

*Changed in 5.8.*

These sources now draw what Mermaid 12.4.1 draws. Check diagrams that relied on the earlier reading.

- Mindmap `id)Caption(` is a cloud and `id))Caption((` is the burst. Double the parentheses to keep the burst.
- Sequence `->` and `-->` draw a line without an arrowhead. Use `->>` or `-->>` for an arrow.
- Pie slices keep their source order and are never merged into an "Other" slice.
- Kanban accepts plain and `[Title]` declarations, and deeper indentation adds a card instead of failing.
- Requirement cards write `ID`, `Text`, `Risk` and `Verification`, relationship captions carry guillemets, and `contains` marks its owner with the new `TopologyMarkerKind.Containment`. Exports that contain it use interchange version 3, which earlier releases refuse to read.
- C4 cards and boundaries show their type, for example `[Container: Java]`.
- Class methods show ` : ` before the return type.
- Architecture groups fit their services instead of filling the frame, and junctions are points instead of cards marked `J`.
- `GitGraphCommit.ShowLabel` and `MermaidGitGraphCommit.ShowLabel` are new and default to `true`. The parser turns them off for merges without an id and for cherry-picks.

Sources that Mermaid rejects no longer render partly. Architecture edges without a side, unknown C4 or Requirement statements, a second Mindmap root, a Quadrant axis without text and a keyed Radar curve that skips an axis report `CFXM008`, and an unquoted ER entity name with spaces does too. Update exhaustive switches over `TopologyMarkerKind`.

### Captions, fragments, menus and compact schedules

- Sequence fragments (`loop`, `alt`, `par`, `rect` and the rest) reach only the participants, notes and nested fragments they hold, instead of the whole diagram. This also applies to sequences built in code, ZenUML and topology scenarios. A frame also reaches the loops, captions and activation bars drawn for its messages, and the bars that `activate` and `deactivate` start or end inside it. A bar that starts before the fragment and ends after it only passes through, so it widens the frame only when one of its messages meets it. An empty fragment keeps the full width. Their captions are drawn in front of activation bars, and lifelines break around them. In the SVG each caption has its own `sequence-fragment-caption` group, linked to its fragment by `data-source-id`, instead of sitting inside the `sequence-block` or `sequence-branch` group.
- `activate` and `deactivate` lines in Mermaid sequences take effect on the row where they are written. A bar closed before a note or the end of a fragment now ends there, instead of below it, and each `deactivate` line adds four pixels of height.
- `sequence.forceMenus: true` draws participant menus as an open list of links under each participant, and the messages move down to make room. Set `SequenceArtifact.ShowNavigationLinks` for sequences built in code; interchange JSON carries it as `sequence.showNavigationLinks`. The HTML navigation page still shows its own disclosures and leaves the drawn list out.
- `displayMode: compact` no longer warns: tasks of a section share rows. Dependency links go around the names beside the bars. An editable HTML page gives every task its own row and grows to keep the row height. Charts built in code set `ChartGanttOptions.CompactRows`, which is off by default. A vertical marker in the middle of a section no longer splits its band.
- `excludes` and `includes` always mean whole days, as in Mermaid. A date with a time used to count only for tasks that reached that day at exactly that time, and an ISO date with a time that didn't fit `dateFormat` was ignored. Tasks given a duration of a day or more can now end later, and so can the tasks and milestones placed `after` them; with `includes` they can end earlier. Tasks with an explicit end date keep it. With `dateFormat YYYY-MM-DD HH:mm` and `excludes 2028-02-15 09:00`, a task `2028-02-14 12:00, 3d` used to end on 17 February at 12:00 and now ends on 18 February at 12:00.
- Days removed by `excludes` are shaded. Set `themeVariables.excludeBkgColor` to the background colour to hide the shading.
- Kanban, Architecture, Agentflow, Block and Swimlane heading captions draw emphasis and line breaks instead of showing the markup. Use case captions show `<b>` and `<i>` as typed; wrap Markdown in backticks for emphasis. C4 and Ishikawa captions break at `<br/>`. Mermaid composites may have a caption, as in `block:id["Caption"]:2`. Block captions built in code use the new `BlockLayoutItem.LabelContent` and `BlockLayoutEdge.LabelContent`; `Label` keeps drawing one line. In block layouts, a connector's caption is drawn in front of the blocks, just above the line, so close blocks no longer cut it off. Fishbone captions with a line break draw it.
- Architecture edges with a caption (`a:R -[caption]- L:b`) are drawn. They used to be left out with a warning. `MermaidArchitectureEdge.Label` holds the caption.
- Links with captions no longer share a line in charts with `TopologyRankPlacement.Aligned`, which Flowchart, State, ER and the other Mermaid graph families use. Diagrams with many captioned links between two ranks grow by 10 units for each extra line. Links without captions still share the trunk of their fan.
- ER attributes may stand beside the opening or closing brace, one line may hold several, and an attribute may continue on the next line. These sources used to report `CFXM008`. A comment ends at its next quote, also on a later line, as in Mermaid, so an escaped quote inside one is an error. Tables that Mermaid rejects now report `CFXM008` instead of drawing odd rows: a comment without a closing quote, an attribute without a name, and a brace among the attributes. Names in backticks and generic types may contain spaces.
- Git graphs narrower than about 160 pixels move their tags and captions inwards and give up the branch-name column before the commits.
