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
var page = diagram.Pages.Single(page => page.Id == "overview");
var rendered = page.Render();

foreach (var diagnostic in rendered.Diagnostics)
    System.Console.WriteLine($"{diagnostic.PageId}/{diagnostic.CellId} {diagnostic.Code} {diagnostic.Message}");

rendered.Artifact.SaveSvg("workflow.svg");
rendered.Artifact.SavePng("workflow.png");
rendered.Artifact.SaveHtml("workflow.html");
```

Call `DrawioDocument.Parse(xml)` when the source is already text. Use `DrawioImportException.Diagnostic` to handle unreadable or invalid documents. Use `page.Render(new DrawioRenderOptions { RequireLossless = true })` or `rendered.ThrowIfLoss()` to reject a preview with omissions or approximations. Strict mode rejects any warning: a shape, style value, connector route or label feature from the tables below that is approximated or not drawn. A diagram made from the editor's default shapes and connectors passes. `DrawioFidelityException` carries the finding and the page's full diagnostic list. `Render` throws `DrawioImportException` with the `RenderLimitExceeded` code when a page exceeds a rendering limit. Draw.io uses the shared `VisualDiagnosticSeverity` type. Informational diagnostics describe ordinary projections, such as a hidden layer excluded from the visible diagram.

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

The document is a read-only import. `ToXml` and `Save` retain the original native source, including features the preview approximates. `Save` writes UTF-8 and updates an explicit encoding declaration when needed. Editable SVG and PNG use the captured page independently of host artifact edits. The editable writers honor the XML character and carrier byte limits in `DrawioImportOptions`. Page, cell, depth and decompression limits apply when reading the source.

## Stencils

Inline draw.io stencils are decoded from native cell styles. Register a local stencil definition or set to resolve named stencils. Supply the registry prefix from the diagram's style when it differs from the name in the stencil file.

~~~csharp
var options = new DrawioRenderOptions();
options.StencilLibraries.Add(DrawioStencilLibrary.Parse(
    File.ReadAllText("network-stencils.xml"), "mxgraph.network"));

var preview = diagram.Pages[0].Render(options);
~~~

Line, Bézier, and elliptical arc paths, rectangles, rounded rectangles, and ellipses render through the same scene in SVG, PNG, and static HTML. Supported paint state includes fill, stroke, opacity, and dash settings. Named `include-shape` instructions resolve within registered libraries and scale the included geometry into its local bounds. Rendering allows 16 nested definitions including the root and checks the combined instruction and path budgets. Cycles, missing definitions, stencil text and external images can produce partial output. Missing libraries, unsupported instructions, and incomplete projections produce cell-scoped diagnostics. Caller definitions take precedence over the built-in symbols.

### Offline flowchart palette

Use the `mxgraph.flowchart.` prefix followed by a symbol name. The built-in stencils work in cells and nested `include-shape` instructions.

| Family | Stencil names |
| --- | --- |
| Steps and decisions | `process`, `decision`, `predefined_process`, `terminator`, `preparation`, `delay`, `loop_limit` |
| Data and storage | `data`, `database`, `direct_data`, `stored_data`, `internal_storage`, `display` |
| Input and operations | `manual_input`, `manual_operation`, `extract_or_measurement`, `merge_or_storage`, `sort` |
| Connectors | `connector`, `off_page_connector`, `on-page_reference`, `or_2`, `summing_junction` |

For compound symbols such as `database`, automatic connections follow the outer contour. Interior lines stay visible and do not act as attachment boundaries. The separate cell shape `mxgraph.flowchart.document2` has rounded top corners and an adjustable bottom wave. Set `size` from zero to one, for example `shape=mxgraph.flowchart.document2;size=0.25;`.

## Custom shape palettes

Use `DrawioCustomLibrary.Load` for an editor-exported `<mxlibrary>` file. It keeps up to 4,096 entries in editor order and retains the original palette XML. Diagram entries can contain plain or compressed XML and inline stencils. Open a diagram entry with `LoadDiagram()` to choose a page or save its editable source. `RenderPreview()` can rasterize supported embedded SVG and raster images and reports when an image can't be rendered offline. Remote image references remain in the palette source.

~~~csharp
using var input = File.OpenRead("review-palette.xml");
var palette = DrawioCustomLibrary.Load(input);
var entry = palette.Entries.First(item => item.Kind == DrawioCustomLibraryEntryKind.Diagram);
var preview = entry.RenderPreview();
if (preview.Artifact is { } artifact)
    artifact.SaveSvg("review-palette-preview.svg");
entry.LoadDiagram().Save("review-palette-entry.drawio");
~~~

## Supported input and projection

| Source feature | Static output |
| --- | --- |
| Pages | Read in source order. A cell ID is local to its page. |
| Common shapes and groups | Rectangles, rounded rectangles, ellipses, diamonds, unrounded triangles, hexagons, parallelograms, documents, clouds, predefined processes, cylinders, line separators, and text. Swimlane groups retain top or left header bands and child positions. |
| UML sequences | Frames with title tabs, dashed lifelines, activation bars, destruction marks and messages. Actor and entity participants use approximate proportions. |
| Layers and order | Hidden layers stay hidden. Visible cells carry source layer and order metadata. ChartForgeX paints group surfaces, connectors and shapes in separate passes. Overlap that can change appearance is reported. |
| Connectors | Attached and floating ends, straight and orthogonal routes, fractional connection points, explicit waypoints, rounded turns and waypoint curves. If a curve falls back to native routing, the renderer reports `RouteApproximated`. Fixed facing ports support rounded orthogonal turns and collinear curve hints. Automatic attachments follow closed shape outlines, including single-contour stencils. Complex stencil perimeters can fall back to the cell bounds with a diagnostic. A branch uses the nearest point on its parent route to the adjacent waypoint or opposite terminal. Automatic routing can differ from the editor. Cyclic dependencies, missing terminals and branches without a resolved parent path are reported and omitted. |
| Markers and captions | Classic and thin classic notches, open arrows, blocks, diamonds and filled or hollow ovals. Additional captions become independent text shapes with relative distance along the route, normal displacement, local offsets and text style. The main caption remains on the connector. Text boxes, rectangles, rounded rectangles and independent connector captions preserve left, center or right alignment and top, middle or bottom placement across multiline text and interchange. Noncentral alignment on other contours produces a diagnostic. |
| Text and styling | Common label, fill and stroke properties, with vector glyphs for supported formatted labels. Each node caption uses its authored wrapping setting. The render uses ChartForgeX font metrics, so line breaks can differ from draw.io. Caption overflow or unsupported styling is reported. |

In an editable topology, each floating end has its own invisible anchor. Its metadata gives the original edge ID in `drawio.edgeId` and the end in `drawio.freeEndpoint` (`source` or `target`). A branch anchor references its parent connector in `drawio.junctionEdge`. Independent captions use `drawio.captionEdge`. Both capture the imported positions and need repositioning if you subsequently edit the parent route. Lifeline and frame headers carry `drawio.headerOf`. Use the source XML when you need the original cell list.

Some editor shape libraries rely on assets or JavaScript drawing routines, including AWS resource icons. The renderer reports missing shapes and unsupported styles. Custom perimeter anchors, complex route styles, specialized UML shapes, arbitrary HTML, and editor actions have limited or no static projection. Native and image-carrier saves preserve the source XML for those features. Embedded diagram data in PDF files is a separate carrier format.

The importer runs offline. Native and embedded draw.io XML prohibit DTDs. The SVG wrapper ignores its doctype without retrieving it. Set `DrawioImportOptions` when a caller needs a different budget. The defaults are:

| Limit | Default | Applies to |
| --- | --- | --- |
| `MaximumInputCharacters` | 8 Mi characters | Native XML, a whole editable SVG, and the draw.io XML embedded in an SVG or PNG |
| `MaximumCarrierBytes` | 64 MiB | A whole editable SVG or PNG. An editable SVG must also stay within `MaximumInputCharacters`, so in practice it stays under 8 Mi characters |
| `MaximumExpandedPageBytes` | 8 MiB | Inflated content of one compressed page |
| `MaximumExpandedBytes` | 32 MiB | Inflated content across all compressed pages, and the inflated `zTXt` metadata of an editable PNG |
| `MaximumPages` | 64 | Pages in one document |
| `MaximumCells` | 20,000 | Cells across the document, including the root and layer cells |
| `MaximumDepth` | 64 | XML nesting and the cell parent chain |

Each connector can have up to 4,096 waypoints. An inline stencil is limited to 64 Ki encoded characters and 512 KiB once inflated; a larger one is reported and drawn as a rectangle. Rendering bounds the static output at 4,096 pixels per side and scales an oversized page as a unit, which is reported as information.

## OfficeIMO placement

Pass `rendered.Artifact` to the optional `OfficeIMO.ChartForgeX` bridge for container fitting, accessibility and SVG or PNG placement. The bridge has a separate conversion report for the target document. `rendered.Topology.ToInterchangeEnvelope()` preserves supported topology semantics for editable projections. The artifact and its version 2 topology envelope identify the source as `VisualArtifactSourceLanguage.Drawio`.

OfficeIMO places draw.io pages in Word documents and vector PDF, renders `drawio` fences and files in Markdown, places selected pages on PowerPoint slides, and projects them to Visio as editable shapes, groups and connectors. Visio reports when it substitutes standard shapes for custom contours or omits authored swimlane header styling. [OfficeIMO ChartForgeX bridge](https://github.com/EvotecIT/OfficeIMO/tree/master/OfficeIMO.ChartForgeX#readme)

## Reference checks

The [Desktop conformance runner](../tests/drawio-conformance/) checks source recovery with a pinned draw.io Desktop version. Controlled diagrams also compare authored bounds, connector paths, captions, and selected preview regions. A separate set of upstream examples covers cloud and network diagrams, UML, swimlanes, and dense graphs. Findings for those examples identify the shapes and styles that still need approximations.
