# ChartForgeX — Charts and diagrams for .NET

[![NuGet](https://img.shields.io/nuget/v/ChartForgeX)](https://www.nuget.org/packages/ChartForgeX)
[![Downloads](https://img.shields.io/nuget/dt/ChartForgeX)](https://www.nuget.org/packages/ChartForgeX)
[![Quality](https://github.com/EvotecIT/ChartForgeX/actions/workflows/quality.yml/badge.svg)](https://github.com/EvotecIT/ChartForgeX/actions/workflows/quality.yml)
[![License](https://img.shields.io/github/license/EvotecIT/ChartForgeX.svg)](LICENSE)

ChartForgeX turns .NET data into charts, diagrams, and report visuals. Create a chart in C#, then save it as SVG, a PNG image, or a self-contained HTML page. The core has no runtime package dependencies, and static output needs no JavaScript chart engine or browser installation.

Use it for generated reports, dashboards, documentation, email, static websites, desktop applications, and document exports. Optional packages add Mermaid and draw.io input, interactive HTML, tables and metric cards, image composition, and animated visual stories.

Native .NET hosts can prepare finite X zoom levels once and pan through detached Line/StepLine scenes with fixed axes and native text sizes. See the [prepared viewport and zoom APIs](docs/v2/api-conventions.md#cartesian-viewports).

The [chartforgex.com](https://chartforgex.com) website has the full gallery, Mermaid support, a live playground, PowerShell examples and the .NET API reference.

## What you can build

| Your task | ChartForgeX provides |
| --- | --- |
| Show trends and comparisons | Lines, areas, bars, scatter and bubble plots, stacked series, mixed charts, reference lines, and annotations |
| Explain distributions and financial data | Histograms, box plots, range and error bars, candlesticks, OHLC, waterfall, and Pareto charts |
| Show proportions and progress | Pie, donut, radar, polar, gauges, bullets, funnels, pictorial charts, and progress bars |
| Explore relationships and hierarchy | Sankey, chord, tree, treemap, sunburst, and product-neutral topology diagrams |
| Show geographic or time-based data | Maps and routes, heatmaps, calendars, timelines, Gantt charts, and state lanes |
| Assemble a report or image | Chart grids; optional metric cards, tables, lists, layered canvases, backgrounds, and watermarks |
| Turn diagram source into a visual | A source-preserving Mermaid parser, typed diagram models, native rendering, and an optional Markdown-fence bridge |
| Add exploration or tell a story | Optional HTML tooltips, selection, legend controls and linked charts; optional scene playback, terminal stories, GIF and APNG |

Charts use a shared Graphite appearance with light and dark themes, measured labels, and a common frame. You can use the defaults, apply a report theme, or supply your own colors and typography.

## Install

```powershell
dotnet add package ChartForgeX
```

This README describes ChartForgeX 5.8. It drops `Add` from child methods, adds titled factories such as `Chart.Line("CPU", c => ...)` and saves every format through one `Save`. 5.8 has breaking changes, so move every ChartForgeX package together and rebuild what uses them. Projects coming from 5.7 can follow [upgrading from 5.7 to 5.8](docs/v2/migration.md#upgrading-from-57-to-58); from 4.x, read the [5.0 upgrade guide](docs/v5/migration.md) first.

Supported targets are .NET Framework 4.7.2, .NET Standard 2.0, and .NET 10. The .NET 10 target enables trimming and Native AOT analysis; the repository includes an executable AOT smoke check.

## Animate existing pixels

`ChartForgeX.Raster.RasterAnimationEncoder` writes GIF or APNG directly from complete
RGBA canvases, without the Stories package:

```csharp
using ChartForgeX.Raster;

var frame = new RasterAnimationFrame(image, TimeSpan.FromSeconds(1.2));
var bytes = RasterAnimationEncoder.Encode(new[] { frame }, RasterAnimationFormat.Gif,
    new RasterAnimationOptions { PlayCount = 1 });
```

`image` is an `RgbaImage`. Use a repeatable `RasterAnimationSource` for longer
animations and `WriteTo` for a caller-owned output stream. Frame durations include
the final hold. Both containers crop changes. GIF coalesces identical canvases
when the combined delay fits, retains explicit zero-delay boundaries and uses
full frames for transparent disposal. Mixed transparent GIF
animations reserve one palette slot, leaving 255 exact opaque colours per frame.

Starting with 3.1, these encoder types live in `ChartForgeX.dll` with the same
namespace and names. Rebuild existing consumers against 3.1.0 because the owning
assembly changes. Source calls remain valid through Stories' dependency on core;
pixel-only consumers can reference core directly and remove Stories. Upgrade the
core and Stories packages together when using authored scenes.

## Your first chart

```csharp
using ChartForgeX;
using ChartForgeX.Core;

var chart = Chart.Line("Weekly orders", c => c
    .Subtitle("Completed orders across the working week")
    .Size(800, 440)
    .XAxis(x => x.Title("Day"))
    .YAxis(y => y.Title("Orders"))
    .XLabels("Mon", "Tue", "Wed", "Thu", "Fri")
    .Series("Completed", ChartPoints.FromValues(28, 34, 41, 48, 32))
    .Series("Target", ChartPoints.FromValues(30, 35, 40, 45, 50)));

chart.Save("orders.svg");
chart.Save("orders.png");
chart.Save("orders.html");
```

`ChartPoints.FromValues` places observations at X = 1 through N, matching `XLabels`. For numeric or time coordinates, use typed observations or map your own records with selectors.

For count charts, use `YAxis(y => y.IntegerTicks())`, or `XAxis(x => x.IntegerTicks())` for horizontal bars to keep generated linear tick positions whole. See [whole-number axis ticks](docs/integer-axis-ticks.md) for bounds, secondary axes and typed examples.

To control the ticks themselves, set a fixed step (TickStep(25), or a calendar interval on time axes), explicit values (TickValues(0, 50, 80)), spacing bounds in drawing units (TickSpacing(null, 45)) or minor grid lines (MinorTickCount(4)) on the axis. Style one axis's grid with Grid, including alternating bands. Cut a range out of an axis with Break(120, 1100), or put a chart on its side with Transpose(). See [axis ticks, grids and breaks](docs/axes.md).

Legends take entries that do not come from a series (Legend(l => l.Item(ChartLegendItem.Line("Target", color, ChartLegendItem.ReferenceDash)))), a key shape and size for every entry (Legend(l => l.KeyShape(...).KeySize(...))) and a formatter that rewrites entry text from the series and its values (Legend(l => l.LabelBy(...))). See [legend entries and keys](docs/legends.md).

## Visual Tour

Charts and diagrams share the same theme, typography and chart area. These 400 × 280 previews are generated from the current examples. Open an example to switch between light and dark, compare SVG with native PNG, or copy its C# source.

<table>
  <tr>
    <td width="50%">
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-bar-issuers-light.html"><img src="Website/static/examples/generated/family-bar-issuers-light.thumbnail.png" alt="Certificates issued per month" width="100%" /></a>
      <br />
      <strong>Certificates issued per month</strong><br />Bar
      <br />
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-bar-issuers-light.html">Light HTML</a> / <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-bar-issuers-dark.html">Dark HTML</a> /
      <a href="Website/static/examples/generated/family-bar-issuers-light.svg">SVG</a> / <a href="Website/static/examples/generated/family-bar-issuers-light.png">PNG</a> / <a href="Website/static/examples/generated/family-bar-issuers-light.csharp.txt">C#</a>
    </td>
    <td width="50%">
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-line-wide-light.html"><img src="Website/static/examples/generated/family-line-wide-light.thumbnail.png" alt="Weekly request volume" width="100%" /></a>
      <br />
      <strong>Weekly request volume</strong><br />Line
      <br />
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-line-wide-light.html">Light HTML</a> / <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-line-wide-dark.html">Dark HTML</a> /
      <a href="Website/static/examples/generated/family-line-wide-light.svg">SVG</a> / <a href="Website/static/examples/generated/family-line-wide-light.png">PNG</a> / <a href="Website/static/examples/generated/family-line-wide-light.csharp.txt">C#</a>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-donut-wide-light.html"><img src="Website/static/examples/generated/family-donut-wide-light.thumbnail.png" alt="Services contributing to revenue" width="100%" /></a>
      <br />
      <strong>Services contributing to revenue</strong><br />Donut
      <br />
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-donut-wide-light.html">Light HTML</a> / <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-donut-wide-dark.html">Dark HTML</a> /
      <a href="Website/static/examples/generated/family-donut-wide-light.svg">SVG</a> / <a href="Website/static/examples/generated/family-donut-wide-light.png">PNG</a> / <a href="Website/static/examples/generated/family-donut-wide-light.csharp.txt">C#</a>
    </td>
    <td width="50%">
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-heatmap-wide-light.html"><img src="Website/static/examples/generated/family-heatmap-wide-light.thumbnail.png" alt="Coverage across service areas" width="100%" /></a>
      <br />
      <strong>Coverage across service areas</strong><br />Heatmap
      <br />
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-heatmap-wide-light.html">Light HTML</a> / <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ffamily-heatmap-wide-dark.html">Dark HTML</a> /
      <a href="Website/static/examples/generated/family-heatmap-wide-light.svg">SVG</a> / <a href="Website/static/examples/generated/family-heatmap-wide-light.png">PNG</a> / <a href="Website/static/examples/generated/family-heatmap-wide-light.csharp.txt">C#</a>
    </td>
  </tr>
  <tr>
    <td width="50%">
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ftopology-expanded-light.html"><img src="Website/static/examples/generated/topology-expanded-light.thumbnail.png" alt="Service request topology" width="100%" /></a>
      <br />
      <strong>Service request topology</strong><br />Topology
      <br />
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ftopology-expanded-light.html">Light HTML</a> / <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Ftopology-expanded-dark.html">Dark HTML</a> /
      <a href="Website/static/examples/generated/topology-expanded-light.svg">SVG</a> / <a href="Website/static/examples/generated/topology-expanded-light.png">PNG</a> / <a href="Website/static/examples/generated/topology-expanded-light.csharp.txt">C#</a>
    </td>
    <td width="50%">
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Fsequence-expanded-light.html"><img src="Website/static/examples/generated/sequence-expanded-light.thumbnail.png" alt="Request processing sequence" width="100%" /></a>
      <br />
      <strong>Request processing sequence</strong><br />Sequence
      <br />
      <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Fsequence-expanded-light.html">Light HTML</a> / <a href="https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Fsequence-expanded-dark.html">Dark HTML</a> /
      <a href="Website/static/examples/generated/sequence-expanded-light.svg">SVG</a> / <a href="Website/static/examples/generated/sequence-expanded-light.png">PNG</a> / <a href="Website/static/examples/generated/sequence-expanded-light.csharp.txt">C#</a>
    </td>
  </tr>
</table>

Explore all chart families in the [gallery](https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Fcatalog.html). Each example includes light and dark themes, SVG and PNG previews, and a standalone C# recipe. Add the `ChartForgeX` package to a console project, paste the recipe into `Program.cs`, and run it to write SVG, PNG and HTML. Configured variants have their own focused recipes; an optional gallery-font download reproduces the gallery’s typography.

## Examples

The [generated gallery](https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Fcatalog.html) includes chart families, diagrams, compact layouts, and light/dark variants. Each example links its HTML, SVG, native PNG, and C# source when available.

For a local copy, generate the examples from the repository:

```powershell
dotnet run --project ChartForgeX.Examples -c Release -- --output ./artifacts/gallery
```

Open `catalog.html` for the family catalog and `index.html` for the wider examples. The gallery also includes visual comparison and quality pages for contributors.

## Work with your own data

Map application records directly into a chart. `ChartDataset<T>` adds filtering, grouping, ordering, aggregation, and faceting when you need reusable data preparation.

```csharp
using ChartForgeX;
using ChartForgeX.Core;

var readings = new[] {
    new { Minute = 0d, Cpu = 35d },
    new { Minute = 5d, Cpu = 42d },
    new { Minute = 10d, Cpu = 61d }
};

var chart = Chart.Create("CPU usage", c => c
    .XAxis(x => x.Title("Minutes"))
    .YAxis(y => y.Title("CPU (%)").Bounds(0, 100))
    .Line("CPU", readings, row => row.Minute, row => row.Cpu));

chart.Save("cpu.png");
```

For raw browser data, the optional [browser data renderer](docs/browser-data-renderer.md) draws selections and pivots on demand with stable mark IDs and native surface rules.

The [API guide](docs/v2/api-conventions.md) covers category and time axes, missing observations, series options, color scales, statistical helpers, and small multiples. Stable hierarchy, flow, and interaction IDs keep selection tied to the data when labels or presentation change.

Use [chart paint and formatters](docs/chart-styling.md) for typed per-observation styling, series gradients and embedded image fills, dashed lines, and per-series label and tooltip text. SVG and native PNG share the captured paint.

## Configure and update a series

Keep a series handle when you need to configure it or change its observations. Its ID stays the same when its display name or chart position changes.

```csharp
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Themes;

var orders = ChartSeries.CreateLine(new ChartSeriesId("completed-orders"), "Completed",
    ChartPoints.FromValues(28, 34, 41, 48, 32));
orders.Markers(markers => markers.Radius(4));

var chart = Chart.Create("Weekly orders", c => c
    .Theme(VisualTheme.Graphite()).ThemeMode(ThemeMode.Dark)
    .Series(orders));

orders.Name("Completed orders");
chart.Save("orders-dark.png");
```

Charts, diagrams, grids, canvases, and stories use the same paired `VisualTheme` with an explicit light/dark mode. Customize it with `VisualTheme.Graphite().Configure(builder => ...)`; the returned theme is an independent snapshot.

Specialized series retain typed observations such as `Bubbles` and `FinancialValues`. Use their `Update*` methods to change one complete observation while keeping its ID and styling, or `Replace*` to install a new sequence. Option callbacks apply their changes after success and leave the model unchanged if they throw. See [API ownership and updates](docs/v2/api-conventions.md#stable-series-handles-and-observations) for the complete contracts.

## One layout, several outputs

Use `Save` for everyday exports. When you need several outputs with the same layout, prepare the visual once:

```csharp
using ChartForgeX;
using ChartForgeX.Core;
using ChartForgeX.Rendering;
using ChartForgeX.Themes;

var chart = new Chart()
    .XLabels("North", "South", "East", "West")
    .Bar("Orders", ChartPoints.FromValues(28, 34, 41, 48));

var context = new VisualRenderContext(
    new VisualLayoutOptions(new VisualSize(800, 440)),
    themeMode: ThemeMode.Dark,
    frame: new VisualFrame("Orders by region"));

var prepared = chart.Prepare(context);
string svg = prepared.ToSvg();
byte[] png = prepared.ToPng();
```

The prepared scene captures geometry, text, colors, and semantic regions. SVG and native PNG consume that scene, and the original model stays available for later edits. A shared scene keeps layout decisions together; fonts and rasterization still affect the final appearance. Register the same font files through `FontRegistry` when you need repeatable typography across hosts.

| Output | Return content | Save a file |
| --- | --- | --- |
| SVG | `chart.ToSvg()` | `chart.Save("chart.svg")` |
| Static HTML | `chart.ToHtmlFragment()` or `chart.ToHtml()` | `chart.Save("chart.html")` |
| PNG | `chart.ToPng()` | `chart.Save("chart.png")` |
| Other still images | `chart.Render(OutputFormat.Jpeg)` | `chart.Save("chart.jpg")`, `.bmp`, `.ppm`, or `.tiff` |
| Reusable semantic handoff | `chart.ToVisualArtifact()` | Export or pass the artifact to a host adapter |

`Save` picks the format from the extension; `Save(path, format)` and `Save(stream, format)` name it. Text files are UTF-8 without a byte order mark, and a missing folder is created. `Render(format)` returns the bytes and media type, and works from PowerShell too: `$chart.Render('Png').Save('chart.png')`. See the [artifact guide](docs/visual-artifacts.md) for Office/document integration and the [rendering architecture](docs/v2/architecture.md) for scene and export contracts.

## Reports, dashboards, and composed images

Use `ChartGrid` to arrange charts without turning page layout into chart data:

```csharp
using ChartForgeX;
using ChartForgeX.Core;

var trend = Chart.Line("Orders over time", c => c
    .Series("Orders", ChartPoints.FromValues(28, 34, 41, 48, 32)));
var regions = Chart.Bar("Orders by region", c => c
    .XLabels("North", "South", "East")
    .Series("Orders", ChartPoints.FromValues(52, 38, 46)));

var report = Chart.Grid("Order summary", g => g
    .Columns(2)
    .PanelSize(520, 320)
    .Add(trend)
    .Add(regions));

report.Save("summary.html");
report.Save("summary.png");
```

Add `ChartForgeX.Visuals` for factual tables, lists, metric cards, mixed visual grids, and fixed-size canvases such as wallpapers or social images. Add `ChartForgeX.Stories` for ordered scenes, code and terminal presentations, transcripts, and story animation exports. GIF/APNG encoding of existing pixels is in core. These packages use core visuals and remain independent of each other.

See [visual blocks](docs/visual-blocks.md), [visual canvases](docs/visual-canvas.md), and [stories](docs/stories.md) for their APIs and examples.

## Diagrams and Mermaid

Build product-neutral relationship diagrams with `TopologyChart`, or use the typed flow and sequence artifact models for process and interaction diagrams. Topology supports regions, ports, routed edges, semantic health rings, badges, icons, and several layout modes. `Hierarchy` builds trees with per-relationship labels and health. SVG and PNG share the native scene; the HTML adapter adds keyboard navigation and linked-view events. See the [topology examples and contracts](docs/topology.md#model). Applications supply their own data and keep collection, filters, inspectors, and dashboard layout in their host.

For Mermaid input, install the optional language package:

```powershell
dotnet add package ChartForgeX.Mermaid
```

```csharp
using System;
using System.IO;
using ChartForgeX.Mermaid;
using ChartForgeX.VisualArtifacts;

var result = MermaidRenderer.Render(@"flowchart LR
    request[Request] --> review{Approved?}
    review -->|Yes| complete[Complete]
    review -->|No| revise[Revise]");

foreach (var diagnostic in result.Diagnostics)
    Console.WriteLine(diagnostic.Code + ": " + diagnostic.Message);

if (result.Artifact != null) {
    File.WriteAllText("process.svg", result.Artifact.ToSvg());
    File.WriteAllBytes("process.png", result.Artifact.ToPng());
}
```

Flowchart notation follows the source shapes, with centered captions and deliberate line breaks:

![Mermaid flowchart shapes with centered captions and a two-line manual review label](Website/static/examples/generated/mermaid-flowchart-shape-captions.png)

[Open HTML](https://preview.evotec.xyz/?url=https%3A%2F%2Fgithub.com%2FEvotecIT%2FChartForgeX%2Fblob%2Fmain%2FWebsite%2Fstatic%2Fexamples%2Fgenerated%2Fmermaid-flowchart-shape-captions.html) / [SVG](Website/static/examples/generated/mermaid-flowchart-shape-captions.svg) / [PNG](Website/static/examples/generated/mermaid-flowchart-shape-captions.png) / [Example source](ChartForgeX.Examples/MermaidExamples.cs)

Mermaid source is parsed into inspectable typed documents before conversion. Native render paths include flowchart, sequence, class, state, ER, architecture, mindmap, Gantt and chart-oriented diagrams, plus typed Agentflow, Railroad and ZenUML subsets. Journey and Timeline use dedicated semantic diagrams; they do not invent chart values or calendar durations. Syntax and notation coverage varies by family; retained source or successful rendering does not mean every statement has a visible effect. Check diagnostics and the [support matrix](docs/mermaid-support-matrix.md) when translation fidelity matters.

ChartForgeX uses its own deterministic layout and appearance. The [Mermaid guide](docs/mermaid.md) explains source preservation, configuration, supported syntax, and the optional Markdown-fence bridge.

## Optional interactive HTML

Static HTML works without scripts. Install `ChartForgeX.Interactivity.Html` when the page needs chart exploration:

```powershell
dotnet add package ChartForgeX.Interactivity.Html
```

```csharp
using ChartForgeX.Core;
using ChartForgeX.Interactivity;
using ChartForgeX.Interactivity.Html;

var chart = new Chart()
    .Title("Weekly orders")
    .XLabels("Mon", "Tue", "Wed", "Thu", "Fri")
    .Line("Orders", ChartPoints.FromValues(28, 34, 41, 48, 32));

chart.SaveInteractiveHtml("explore.html", options => {
    options.Interaction.Enable(
        ChartInteractionFeatures.Tooltips |
        ChartInteractionFeatures.Selection |
        ChartInteractionFeatures.KeyboardNavigation |
        ChartInteractionFeatures.Export);
});
```

The adapter also offers legend controls, crosshairs, brushing, synchronized charts, and zoom/pan. Readers can also [listen to a chart](docs/interactivity.md#listening-to-a-chart) when you enable it. Connected applications can request native X and primary-Y/XY windows for supported numeric/time Cartesian and financial families: C# prepares fresh ticks and geometry, retains full-data domains, and returns the matching HTML section and detached scene. Optional overview/range controls and explicit included-time sessions use those native source domains. Source-coordinate notes, lines and channels render through the same native scene. Standalone zoom transforms the rendered SVG. See [interactivity](docs/interactivity.md#connected-native-x-windows) for the connected callback and feature policies, and [graph explorer](docs/graph-explorer.md) for large topology navigation.

For static ASP.NET Core and Blazor SSR pages, use [linked marks, shared-scale strips and fluid-width SVG](docs/embedding.md). The page can supply colours and fonts, keep row labels in HTML, and include an accessible data table without script.

For a page that refreshes data, prepare a new chart section in C# and pass it to the adapter's `ChartForgeXCharts` controller. Its `mount`, `update`, `resize` and `dispose` methods manage the browser view and its resources. Updates retain surviving explicit series and observation IDs; see the [chart lifecycle example](docs/interactivity.md#updating-embedded-charts).

## Choose the packages you need

| Package | Purpose |
| --- | --- |
| `ChartForgeX` | Typed charts and diagrams, shared prepared scenes, typography, SVG/HTML, native still images, and GIF/APNG encoding |
| `ChartForgeX.Visuals` | Tables, lists, metric cards, canvases, image composition, and watermarks |
| `ChartForgeX.Stories` | Visual and terminal stories, playback, motion, transcripts, and story animation export |
| `ChartForgeX.Mermaid` | Mermaid parsing, source spans, diagnostics, semantic documents, and native conversion |
| `ChartForgeX.Drawio` | Native draw.io XML and editable image import, stencil rendering, source recovery, and SVG, PNG and HTML output |
| `ChartForgeX.Markup` | Markdown-friendly ChartForgeX visual fences |
| `ChartForgeX.Markup.Mermaid` | Optional Mermaid-fence bridge for the markup package |
| `ChartForgeX.Interactivity` | Host-neutral interaction contracts |
| `ChartForgeX.Interactivity.Html` | Self-contained browser adapters for charts, stories, and topology exploration |

Keep the ChartForgeX packages on the same coordinated version. The [migration notes](docs/v2/migration.md) cover [5.7 to 5.8](docs/v2/migration.md#upgrading-from-57-to-58) and earlier upgrades, and the [5.0 upgrade guide](docs/v5/migration.md) covers 4.x. Releases and downloadable artifacts are listed in [GitHub Releases](https://github.com/EvotecIT/ChartForgeX/releases).

## Development and quality checks

Contributions are welcome. [Contributing](CONTRIBUTING.md) explains how to build and test the solution, run the rendering and browser checks, and refresh the gallery when a change affects visible output.

## Reference and support

- [chartforgex.com](https://chartforgex.com): [gallery](https://chartforgex.com/gallery/), [documentation](https://chartforgex.com/docs/), [playground](https://chartforgex.com/playground/) and [API reference](https://chartforgex.com/api/)
- [Common charts and diagrams](docs/recipes.md): dates on an axis, stacked bars, trend lines, Gantt, gauges and `Diagram.*`
- [API conventions and chart options](docs/v2/api-conventions.md)
- [Chart combinations, orientation and axes](docs/v2/chart-combinations.md)
- [Region maps](docs/region-maps.md): built-in world, continent, United States and country maps with markers and routes
- [Topology](docs/topology.md), [icon packs](docs/topology-icon-packs.md), and [architecture diagrams with use case playback](docs/architecture-diagrams.md)
- [Design language](docs/design-language.md): shared `--hfx-*` roles, the categorical order, states and output profiles
- [Typography and measured label placement](docs/label-placement.md)
- [Mermaid language support](docs/mermaid.md) and [support matrix](docs/mermaid-support-matrix.md)
- [Import draw.io diagrams](docs/drawio.md)
- [Visual artifacts](docs/visual-artifacts.md), [visual blocks](docs/visual-blocks.md), [canvases](docs/visual-canvas.md), and [stories](docs/stories.md)
- [Interaction adapters](docs/interactivity.md), [graph explorer](docs/graph-explorer.md) and [migrating from vis-network](docs/vis-network-migration.md)
- [Architecture](docs/v2/architecture.md), the [5.0 upgrade guide](docs/v5/migration.md), the [fluent API map](docs/v2/fluent-api-map.md) and the [consumer migration notes](docs/v2/migration.md)
- [Unified authoring convention](docs/design/unified-authoring.md) for ChartForgeX, ConsoleMonster, CanopyX and CodeGlyphX

ChartForgeX is maintained by [EvotecIT](https://github.com/EvotecIT). Ask questions in [Discord](https://evo.yt/discord) or report reproducible problems in [GitHub Issues](https://github.com/EvotecIT/ChartForgeX/issues). If the library helps your work, you can support its development through [GitHub Sponsors](https://github.com/sponsors/PrzemyslawKlys).
