---
title: Import draw.io diagrams in .NET
description: Read draw.io files and editable SVG or PNG exports, render their pages to SVG, PNG and HTML without a browser, and keep the source editable.
slug: drawio
layout: drawio
---

`ChartForgeX.Drawio` reads the diagrams people already draw in draw.io and renders each page through the same native engine as ChartForgeX topology. Shapes keep their authored positions and sizes, groups and swimlanes keep their children, and connectors follow the routes drawn in the editor. Nothing runs in a browser and nothing is fetched from the network.

```powershell
dotnet add package ChartForgeX.Drawio
```

## Render a page from C#

```csharp
using ChartForgeX.Drawio;

using var input = File.OpenRead("workflow.drawio");
var diagram = DrawioDocument.Load(input);
var page = diagram.Pages.Single(page => page.Name == "Overview");
var rendered = page.Render();

foreach (var finding in rendered.Diagnostics)
    Console.WriteLine($"{finding.PageId}/{finding.CellId} {finding.Code}: {finding.Message}");

rendered.Artifact.SaveSvg("workflow.svg");
rendered.Artifact.SavePng("workflow.png");
rendered.Artifact.SaveHtml("workflow.html");
```

Pages keep their source order, names and IDs, and cell IDs are local to a page. Every diagnostic names the page and, where it can, the cell it is about. Pass `new DrawioRenderOptions { RequireLossless = true }` to reject a page that would be approximated or drawn with omissions; `DrawioFidelityException` then carries the first finding and the full list. The diagram above renders in strict mode.

## Keep diagrams editable

The same `Load` call reads native `.drawio` files and the editable SVG and PNG files draw.io exports. The preview comes from the page you choose, and the complete source travels with it, including other pages, hidden layers and editor metadata.

```csharp
DrawioDocument diagram;
using (var input = File.OpenRead("workflow.drawio.png"))
    diagram = DrawioDocument.Load(input);

var preview = diagram.Pages[0].Render();

diagram.Save("workflow.drawio");
File.WriteAllText("workflow.drawio.svg", preview.ToEditableSvg());
File.WriteAllBytes("workflow.drawio.png", preview.ToEditablePng());
```

Open any of these files in draw.io and keep editing. The ordinary `SaveSvg`, `SavePng` and `SaveHtml` methods write static output without the source.

## Stencils and shape palettes

Inline stencils stored in a cell's style are decoded and drawn: rectangles, rounded rectangles, ellipses, and paths with lines, curves and elliptical arcs, with fill, stroke, opacity, dash and saved paint state. Supplied libraries take priority over 23 built-in `mxgraph.flowchart` stencils, including Database, Delay, Display and Sort. The Document shape also accepts a wave depth. Nested `include-shape` instructions resolve offline with cycle and size checks.

```csharp
var options = new DrawioRenderOptions();
options.StencilLibraries.Add(DrawioStencilLibrary.Parse(
    File.ReadAllText("network-stencils.xml"), "mxgraph.network"));

var preview = diagram.Pages[0].Render(options);
```

`DrawioCustomLibrary.Load` opens an editor-exported custom shape palette (`<mxlibrary>`). Each diagram entry can be rendered as a preview or opened as its own editable document.

## Office documents

Pass `rendered.Artifact` to the `OfficeIMO.ChartForgeX` bridge to place a page in Word documents and vector PDF with fitting and alt text. OfficeIMO also renders `drawio` fences and files in Markdown, places selected pages on PowerPoint slides, and projects pages to Visio as editable shapes, groups and connectors. See the [OfficeIMO ChartForgeX bridge](https://github.com/EvotecIT/OfficeIMO/tree/master/OfficeIMO.ChartForgeX#readme).

## What renders

Supported features render without a warning. Approximated features render close to the editor and are reported. Features that are not drawn are reported, and the source keeps them for editing.

| Feature | Status |
| --- | --- |
| Plain and compressed pages, multiple pages, standalone `mxGraphModel` | Supported |
| Editable SVG, and editable PNG with `tEXt` or `zTXt` metadata | Supported |
| Writing `.drawio`, editable SVG and editable PNG | Supported |
| Rectangles, rounded rectangles, ellipses, rhombuses, text and groups | Supported |
| Triangles, hexagons, parallelograms, documents, clouds, cylinders, predefined processes and lines | Supported |
| Sequence frames, lifelines, activation bars, destruction marks and messages | Supported |
| Swimlanes with top or left headers | Supported |
| Inline stencils: rectangles, rounded rectangles, ellipses, paths with arcs, fill, stroke, save and restore | Supported |
| Named `mxgraph.*` stencils from libraries you supply | Supported |
| Attached or floating ends, straight and orthogonal connectors, waypoints and fixed connection points | Supported |
| Rounded turns and waypoint curves | Supported when the path can be reproduced. A fallback route reports `RouteApproximated`. |
| Classic, open and block arrows, diamonds and filled or hollow ovals | Supported |
| Visible layers with source order metadata, excluding hidden cells | Supported |
| Basic HTML labels: `b`, `strong`, `i`, `em`, `br`, `div`, `p` and `span` | Supported |
| Custom shape palettes | Supported |
| Actor and entity symbols, overlapping layers and automatically inferred routes | Approximated (reported) |
| Fractional connection points the route can't express exactly | Approximated (reported) |
| Perimeter connections to compound or open stencils | Approximated (reported) |
| Multiple connector captions | Positioned text shapes retain individual offsets and styles |
| Other shapes, drawn as rectangles | Not drawn (reported) |
| Edge-to-edge connectors | Branches attach at fixed junctions on the parent route. Cyclic references are reported and omitted. |
| Horizontal and vertical alignment | Text boxes, rectangles, rounded rectangles and independent connector captions |
| Noncentral alignment on other shapes, rotation, gradients and shadows | Reported when unsupported |
| Links, placeholders, background images and math | Not drawn (reported) |
| Stencil text and images | Not drawn (reported) |
| Other HTML in labels, reduced to plain text | Not drawn (reported) |
| PNG metadata in `iTXt` chunks | Not read |

With `RequireLossless` enabled, a reported approximation or omission stops rendering.

The [draw.io guide](https://github.com/EvotecIT/ChartForgeX/blob/main/docs/drawio.md) covers each feature in more detail.

## Offline and bounded

The importer never fetches anything: DTDs are prohibited, an SVG doctype is ignored, and remote images in palettes stay as references. Input is bounded before it is parsed. By default a document can hold 8 Mi characters of XML, 64 pages, 20,000 cells and 64 levels of nesting; an editable PNG can be 64 MiB; one compressed page can inflate to 8 MiB and all pages together to 32 MiB. Set `DrawioImportOptions` for a different budget. Inline stencils and connector waypoints have their own limits, and an oversized page is scaled down as a unit to fit 4,096 pixels per side.
