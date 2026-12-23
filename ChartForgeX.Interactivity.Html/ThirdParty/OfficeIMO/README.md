# OfficeIMO.JavaScript ChartForgeX adapter

These files are unmodified bundles from OfficeIMO.JavaScript (`@evotecit/officeimo`), published under the MIT license. `LICENSE` preserves its license and copyright notice.

| Source | Value |
| --- | --- |
| Repository | [EvotecIT/OfficeIMO](https://github.com/EvotecIT/OfficeIMO) |
| Commit | `c5745eadb20ef65a04328334f9330c74ba52eca7` |
| Package version | `0.1.0` |
| Folder | `Sources/OfficeIMO.JavaScript/bundles` |

| File | SHA-256 |
| --- | --- |
| `officeimo.min.js` | `53dd880ae1e01a48f59485f26541c7efaf5bf82b4b4aedcac51d6d68bc18bb12` |
| `officeimo-chartforgex-adapter.min.js` | `4ecbcaa982c0e7f56e697a257adb5a4e2e1998a609cfcc48829357d7ff4392d9` |

`officeimo.min.js` holds the document writers and `officeimo-chartforgex-adapter.min.js` adds `OfficeIMO.exportChartForgeX`, which the chart menu uses for its Excel and PDF downloads. Load the supplied core first so the adapter can find the compatible modules it needs. `HtmlOfficeImoAssets` exposes both files from the commit above. The host adds them where it offers downloads.

Document-engine changes belong in OfficeIMO. To refresh, check out one OfficeIMO commit (its `npm run check` confirms the committed bundles match its sources) and run `./Build/Update-OfficeImoAdapter.ps1 -OfficeImoPath <checkout>`. `-Check` compares only. `ChartForgeX.Tests` checks the hashes above. Do not patch the copied bundles.
