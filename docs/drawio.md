# Import draw.io diagrams

Use the optional `ChartForgeX.Drawio` package to read, render, and recover native draw.io source.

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

## Editable images and native source

Open a native drawing or an editable image through the same stream API. The page selection controls the preview. The editable SVG and PNG retain the entire input document, including its other pages, hidden layers, and editor metadata.

~~~csharp
using var input = File.OpenRead("workflow.drawio.png");
var diagram = DrawioDocument.Load(input);
var preview = diagram.Pages[0].Render();

diagram.Save("workflow.drawio");
File.WriteAllText("workflow.drawio.svg", preview.ToEditableSvg());
File.WriteAllBytes("workflow-preview.drawio.png", preview.ToEditablePng());
~~~

| Input | Source location |
| --- | --- |
| Native XML | Plain or compressed pages in an `mxfile`, or a standalone `mxGraphModel` |
| Editable SVG | The root SVG content attribute, including older URI-encoded values |
| Editable PNG | The draw.io `mxfile` or `mxGraphModel` metadata in `tEXt` or `zTXt` chunks before or after image data. The reader also accepts raw-DEFLATE chunks from older Desktop exports |

An ordinary SVG or PNG without embedded source produces a draw.io import diagnostic. The loader extracts the diagram metadata without rendering the image or following external references. The ordinary artifact SVG, PNG, and HTML methods produce static output.

The document is a read-only import. `ToXml` and `Save` retain the original native source, including unsupported features. `Save` writes UTF-8 and updates an explicit encoding declaration when needed. This round trip recovers the source diagram independently of rendering or Visio projection. The preview can contain approximations while the embedded draw.io source retains the original authoring data.

## Stencils

Inline draw.io stencils are decoded from native cell styles. Register a local stencil definition or set to resolve named stencils. Supply the registry prefix from the diagram's style when it differs from the name in the stencil file.

~~~csharp
var options = new DrawioRenderOptions();
options.StencilLibraries.Add(DrawioStencilLibrary.Parse(
    File.ReadAllText("network-stencils.xml"), "mxgraph.network"));

var preview = diagram.Pages[0].Render(options);
~~~

Line and Bézier paths, rectangles, rounded rectangles, and ellipses render through the same scene in SVG, PNG, and static HTML. Supported paint state includes fill, stroke, opacity, and dash settings. Arcs, stencil text, external images, and nested shape includes can produce partial output. Missing libraries, unsupported instructions, and incomplete projections produce cell-scoped diagnostics. The library lookup uses the definitions supplied by the caller and runs offline. Provider libraries and editor-only code remain separate from ChartForgeX.

## Supported input and projection

| Source feature | Static output |
| --- | --- |
| Pages | Read in source order. A cell ID is local to its page. |
| Common shapes and groups | Rectangles, rounded rectangles, ellipses, diamonds and text, with authored positions, dimensions and nesting. |
| Layers and order | Hidden layers stay hidden. Visible cells carry source layer and order metadata. ChartForgeX paints group surfaces, connectors and shapes in separate passes. Overlap that can change appearance is reported. |
| Connectors | Connected shapes, common straight and orthogonal routes, and explicit waypoints. Unsupported anchors, routing or decorative styles produce diagnostics. |
| Text and styling | Common label, fill and stroke properties, with vector glyphs for supported formatted labels. Font metrics are native to ChartForgeX, so line wrapping can differ from draw.io. A page that mixes wrapped and unwrapped node captions uses page-wide wrapping and reports the affected unwrapped captions. Caption overflow or unsupported styling is reported. |

External assets, editor actions, and arbitrary HTML remain outside the native rendering profile. Embedded diagram data in PDF files is a separate carrier format.

The importer runs offline. Native and embedded draw.io XML prohibit DTDs. The SVG wrapper ignores its doctype without retrieving it. Default limits include 8 Mi XML characters, 64 MiB per editable image, 8 MiB of inflated content per compressed page, 32 MiB of aggregate inflated content, 64 pages, 20,000 cells, and a depth of 64 for XML and cell parents. Set `DrawioImportOptions` when a caller needs a different budget. Rendering bounds the static output size and scales an oversized page as a unit.

## OfficeIMO placement

Pass `rendered.Artifact` to the optional `OfficeIMO.ChartForgeX` bridge for container fitting, accessibility and SVG or PNG placement. The bridge has a separate conversion report for the target document. Editable Visio projection reports a standard-shape fallback for custom stencil contours. `rendered.Topology.ToInterchangeEnvelope()` preserves supported topology semantics for editable projections. [OfficeIMO ChartForgeX bridge](https://github.com/EvotecIT/OfficeIMO/tree/master/OfficeIMO.ChartForgeX)
