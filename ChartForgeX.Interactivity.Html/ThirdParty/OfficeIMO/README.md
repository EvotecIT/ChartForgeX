# OfficeIMO.JavaScript ChartForgeX adapter

These files are unmodified bundles from OfficeIMO.JavaScript (`@evotecit/officeimo`), published under the MIT license. `LICENSE` preserves its license and copyright notice.

| Source | Value |
| --- | --- |
| Repository | [EvotecIT/OfficeIMO](https://github.com/EvotecIT/OfficeIMO) |
| Commit | `7b175aa120fff3d16c71016ea8c55ea646454f0c` |
| Package version | `0.1.0` |
| Folder | `OfficeIMO.JavaScript/bundles` |

| File | SHA-256 |
| --- | --- |
| `officeimo.min.js` | `0d5c02c279b45df96aae8b3d644a08c4106fb29939582d3c8432b1a191b78d1d` |
| `officeimo-chartforgex-adapter.min.js` | `110ab79e97296e602bc1724ff1d48125ff30bf79c0dbbff2847a6bcada71f170` |

`officeimo.min.js` holds the document writers and `officeimo-chartforgex-adapter.min.js` adds `OfficeIMO.exportChartForgeX`, which the chart menu uses for its Excel and PDF downloads. Load the supplied core first so the adapter can find the compatible modules it needs. `HtmlOfficeImoAssets` exposes both files from the commit above. The host adds them where it offers downloads.

Document-engine changes belong in OfficeIMO. To refresh, check out one OfficeIMO commit (its `npm run check` confirms the committed bundles match its sources) and run `./Build/Update-OfficeImoAdapter.ps1 -OfficeImoPath <checkout>`. `-Check` compares only. `ChartForgeX.Tests` checks the hashes above. Do not patch the copied bundles.
