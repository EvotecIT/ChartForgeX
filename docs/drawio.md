# Import draw.io diagrams

Install the optional `ChartForgeX.Drawio` package to render native draw.io files with ChartForgeX.

```sh
dotnet add package ChartForgeX.Drawio
```

Open the file once and choose the page by ID or by position. The page order and names come from the source.

```csharp
using System.IO;
using System.Linq;
using ChartForgeX.Drawio;
using ChartForgeX.VisualArtifacts;

using var input = File.OpenRead("workflow.drawio");
var diagram = DrawioDocument.Load(input);
var page = diagram.Pages.Single(page => page.Name == "Overview");
var rendered = page.Render();

foreach (var diagnostic in rendered.Diagnostics)
    System.Console.WriteLine($"{diagnostic.PageId}/{diagnostic.CellId} {diagnostic.Code} {diagnostic.Message}");

rendered.Artifact.SaveSvg("workflow.svg");
rendered.Artifact.SavePng("workflow.png");
rendered.Artifact.SaveHtml("workflow.html");
```

Call `DrawioDocument.Parse(xml)` when the source is already text. Use `DrawioImportException.Diagnostic` to handle unreadable or invalid documents. Use `page.Render(new DrawioRenderOptions { RequireLossless = true })` or `rendered.ThrowIfLoss()` to reject a preview with omissions or approximations. `DrawioFidelityException` carries the finding and the page's full diagnostic list. Informational diagnostics also describe ordinary projections, such as a hidden layer excluded from the visible diagram.

## Supported input and projection

| Source feature | Static output |
| --- | --- |
| Native `.drawio` and draw.io XML | Plain and compressed pages inside `mxfile`, and standalone `mxGraphModel` XML. A cell ID is local to its page. |
| Common shapes and groups | Rectangles, rounded rectangles, ellipses, diamonds and text, with authored positions, dimensions and nesting. |
| Layers and order | Hidden layers stay hidden. Visible cells carry source layer and order metadata. ChartForgeX paints group surfaces, connectors and shapes in separate passes. Overlap that can change appearance is reported. |
| Connectors | Connected shapes, common straight and orthogonal routes, and explicit waypoints. Unsupported anchors, routing or decorative styles produce diagnostics. |
| Text and styling | Common label, fill and stroke properties, with vector glyphs for supported formatted labels. Font metrics are native to ChartForgeX, so line wrapping can differ from draw.io. A page that mixes wrapped and unwrapped node captions uses page-wide wrapping and reports the affected unwrapped captions. Caption overflow or unsupported styling is reported. |

Library stencils, external assets, editor actions and arbitrary HTML have no native rendering. The first import profile reads XML. Editable SVG and PNG exports with embedded sources, PDF carriers, and draw.io source export are additional formats.

The importer runs offline. It prohibits DTDs and external entity resolution. Default limits are 8 Mi input characters, 8 MiB of inflated content per compressed page, 32 MiB of aggregate inflated content, 64 pages, 20,000 cells, and a depth of 64 for XML and cell parents. Set `DrawioImportOptions` when a caller needs a different budget. Rendering bounds the static output size and scales an oversized page as a unit.

## OfficeIMO placement

Pass `rendered.Artifact` to the optional `OfficeIMO.ChartForgeX` bridge for container fitting, accessibility and SVG or PNG placement. The bridge has a separate conversion report for the target document. `rendered.Topology.ToInterchangeEnvelope()` preserves supported topology semantics for editable projections. [OfficeIMO ChartForgeX bridge](https://github.com/EvotecIT/OfficeIMO/tree/master/OfficeIMO.ChartForgeX)
