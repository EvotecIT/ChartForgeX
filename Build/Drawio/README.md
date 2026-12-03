# Draw.io Desktop conformance

This opt-in lane runs with PowerShell 7, the .NET 10 SDK, Python 3.8 or later,
and the official [draw.io Desktop 32.7.4 Windows ZIP](https://github.com/jgraph/drawio-desktop/releases/download/v32.7.4/draw.io-32.7.4-windows.zip).
Prepare the NuGet cache with a normal restore of `Build/Drawio/DrawioDesktopProbe.csproj`
before running offline. The runner verifies the Desktop archive against its
SHA-256 pin, uses a fresh Desktop profile, disables updates, and directs Desktop
HTTP requests to a loopback proxy. It uses the local NuGet cache as its only
package source.

```powershell
./Build/Drawio/Test-DesktopConformance.ps1 `
    -DesktopArchive '<downloads>/draw.io-32.7.4-windows.zip' `
    -OutputRoot '<scratch>/drawio-reference/run-1'
```

The output directory must be new and outside the checkout. Use a separate
task-owned `-BuildRoot` to reuse incremental build outputs across runs. Keep the
results file and the reference and native exports for review. The extracted editor,
temporary profile and build intermediates can be removed after the run.

The three original cases check visible captions, the bounds of filled shapes
and selected raster details, SVG connector paths and arrowheads, and the
selected editable preview. Desktop reopens the native, editable SVG and
editable PNG exports. The recovered document must match Desktop's canonical
XML for the original, including every page, cell and attribute. Equivalent
inputs must match after accounting for the container's compression flag.
`desktop-conformance.json` contains the results, render diagnostics, Desktop
provenance and producer fingerprint.

## Broad corpus and local stencils

Stage the six files from the pinned [upstream corpus manifest](../../tests/drawio-conformance/upstream.json)
in a local scratch directory and pass that directory as `-CorpusRoot`. The lane
checks the input hashes and Desktop's ordered page and cell inventory, then
compares complete document XML for all three export formats. The visual
measurements apply to the original cases, where the expected visible geometry
is controlled.

Use `-CorpusManifest` to append cases described by a JSON object with a
`cases` array. Files can be absolute paths or relative to that manifest. A
case requires a unique `name` and `source`. It can specify a source `sha256`,
ordered `expectedPages`, a one-based `previewPage` and local
`stencilLibraries`. Each library gives its `source` XML path, a `prefix`,
and its `sha256`. Optional `provenance` is carried into `desktop-conformance.json`.
The following case attaches a local Citrix stencil library.

```json
{
  "cases": [
    {
      "name": "network-with-local-stencils",
      "source": "NetworkDiagram.xml",
      "previewPage": 1,
      "stencilLibraries": [
        {
          "source": "citrix.xml",
          "prefix": "mxgraph.citrix",
          "sha256": "<SHA-256 of your pinned XML file>",
          "provenance": "Local qualification copy from draw.io Desktop 32.7.4"
        }
      ]
    }
  ]
}
```
