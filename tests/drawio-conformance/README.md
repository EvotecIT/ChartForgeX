# draw.io reference fixtures

Run the [draw.io Desktop conformance checks](../../Build/Drawio/) to compare the
original fixtures and optional upstream documents at a specific ChartForgeX revision.

The diagrams in `fixtures` are original. They use basic draw.io shapes and contain
no external images, libraries, or templates.

- `office-flow.drawio` is a single-page review workflow with three fixed shapes
  and two anchored arrows. The generated examples gallery uses this source.
- `review-workflow.drawio` has two ordered pages, Overview and Details. It covers
  grouped child offsets, overlapping shapes, a hidden layer, an explicitly bent
  connector, wrapped HTML text, both cell-wrapper spellings, and page-local IDs.
- `review-workflow-compressed.drawio` contains the same pages. Each model was
  encoded with URI-component escaping, raw DEFLATE, and Base64 using the Python
  standard library. Draw.io Desktop read it back, reproduced the plain models,
  and exported byte-identical PNG pairs for both page representations.
- `review-workflow-editable.drawio.svg` and `review-workflow-editable.drawio.png`
  are draw.io Desktop exports of the same original document. The previews show
  Overview and the embedded source contains both pages.
- `workflow-shapes.drawio` contains a cross-functional workflow with top and left
  lane headers, authored child coordinates, and a cross-lane route with fixed
  waypoints. The second page has distinct solid fills for a triangle, hexagon
  and parallelogram so geometry can be measured in both renderers.

## Independent exports

The plain fixtures were authored as XML, opened, and re-exported as uncompressed
XML using the official Windows ZIP of
[draw.io Desktop 32.7.4](https://github.com/jgraph/drawio-desktop/releases/tag/v32.7.4).
For each reference page, export the diagram rather than the paper and select the
light theme, 1× scale, and zero border. The PNG export includes two extra pixels
per axis compared with the SVG view box.

```powershell
drawio -x -f svg --embed-svg-metadata --embed-svg-fonts false --theme light -s 1 -b 0 --size diagram -p 1 -o overview.svg fixtures/review-workflow.drawio
drawio -x -f png --theme light -s 1 -b 0 --size diagram -p 1 -o overview.png fixtures/review-workflow.drawio
```

| Page | SVG view box | PNG size | Geometry observed in the Desktop SVG |
| --- | --- | --- | --- |
| Review steps | `0 0 497 57` | 499 × 59 | Three 125 × 55 rectangles at x = 0, 185, and 370. Connectors share y = 27.5. |
| Overview | `0 0 402 152` | 404 × 154 | Backdrop at (0, 0), stage at (17, 21), overlay centered at (135.5, 82.5), and destination at (255, 76). The connector passes through (218, 54) and (218, 111). |
| Details | `0 0 152 199` | 154 × 201 | The diamond spans x = 0–150 and y = 0–95. The destination starts at (2, 147). The connector runs along x = 75. |

Coordinates are in each cropped reference SVG. The Overview source uses (35, 24)
as the group origin. The overlay paints above the stage, the connector paints
above the backdrop, and the hidden Notes layer contributes no pixels. Allow for
differences in output margins, font metrics, and anti-aliasing when comparing the
native renderer with the Desktop output.

## Editable image fixtures

The SVG stores the native XML in its root `content` attribute. The PNG stores
the URI-encoded XML in a zlib-compressed `zTXt` chunk named `mxGraphModel` before
the first image data chunk. Use the same Desktop version and diagram settings
for both exports.

```powershell
drawio --disable-update -x -f svg --embed-diagram --embed-svg-fonts false --theme light -s 1 -b 0 --size diagram -o review-workflow-editable.drawio.svg fixtures/review-workflow.drawio
drawio --disable-update -x -f png --embed-diagram --theme light -s 1 -b 0 --size diagram -o review-workflow-editable.drawio.png fixtures/review-workflow.drawio
drawio --disable-update -x -f xml -u -o from-svg.xml review-workflow-editable.drawio.svg
drawio --disable-update -x -f xml -u -o from-png.xml review-workflow-editable.drawio.png
```

Desktop recovered both complete page models from each image. The recovered page
XML matches the page XML from Desktop's uncompressed export of the original.
The [Windows ZIP](https://github.com/jgraph/drawio-desktop/releases/download/v32.7.4/draw.io-32.7.4-windows.zip)
used for the reference run has SHA-256
`0d29e3481bfcf933ed6d297e561b32b427bf6c91aaf3ab3fdfc2929e50f0a318`.

## Upstream comparison corpus

[upstream.json](upstream.json) lists six Apache-2.0 examples from the
[jgraph/drawio-diagrams repository](https://github.com/jgraph/drawio-diagrams).
It records revision-pinned sources, SHA-256 checksums, and page inventory. Fetch
the files into a task-owned directory for an optional comparison run, verify the
checksums, and keep the diagrams and rendered exports outside the repository.
The license entry refers to the same revision as the diagrams. [Draw.io example file licensing](https://www.drawio.com/docs/reference/file-format/#7-example-files)

The corpus covers AWS architecture, an enterprise network, UML classes, a
cross-functional workflow, a dense dependency graph, and a two-page sequence
diagram. The inventory counts source cells, including structural cells, and
records the number tagged as vertices or connectors. Use the independent
Desktop exports to examine unsupported or approximated features, including
vendor stencil shapes, and compare the original controlled fixtures when checking
exact geometry.
