# OfficeIMO.JavaScript ChartForgeX adapter

These files are unmodified bundles from OfficeIMO.JavaScript (`@evotecit/officeimo`), published under the MIT license. `LICENSE` preserves its license and copyright notice.

| Source | Value |
| --- | --- |
| Repository | [EvotecIT/OfficeIMO](https://github.com/EvotecIT/OfficeIMO) |
| Commit | `2aeb3078f4095988e0c70a930f0b77cec6b1e9e2` |
| Package version | `0.1.0` |
| Folder | `Sources/OfficeIMO.JavaScript/bundles` |

| File | SHA-256 |
| --- | --- |
| `officeimo.min.js` | `b0d8aa31a6e8eea948b68f81d0d82f9f2e5f735863ab6062dda2bee13d68cc91` |
| `officeimo-chartforgex-adapter.min.js` | `40568128f1de3ccfef599ca2947bc55841d78f7c15f214414c662dd8d1de5464` |

`officeimo.min.js` holds the document writers and `officeimo-chartforgex-adapter.min.js` adds `OfficeIMO.exportChartForgeX`, which the chart menu uses for its Excel and PDF downloads. Load the supplied core first so the adapter can find the compatible modules it needs. `HtmlOfficeImoAssets` exposes both files from the commit above. The host adds them where it offers downloads.

Document-engine changes belong in OfficeIMO. To refresh, check out one OfficeIMO commit (its `npm run check` confirms the committed bundles match its sources) and run `./Build/Update-OfficeImoAdapter.ps1 -OfficeImoPath <checkout>`. `-Check` compares only. `ChartForgeX.Tests` checks the hashes above. Do not patch the copied bundles.
