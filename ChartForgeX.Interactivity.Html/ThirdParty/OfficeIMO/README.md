# OfficeIMO.JavaScript ChartForgeX adapter

These files are unmodified bundles from OfficeIMO.JavaScript (`@evotecit/officeimo`), published under the MIT license. `LICENSE` preserves its license and copyright notice.

| Source | Value |
| --- | --- |
| Repository | [EvotecIT/OfficeIMO](https://github.com/EvotecIT/OfficeIMO) |
| Commit | `f8d34246eeeac16d084a2e11ca4bfd0249c28c78` |
| Package version | `0.1.0` |
| Folder | `OfficeIMO.JavaScript/bundles` |

| File | SHA-256 |
| --- | --- |
| `officeimo.min.js` | `08ed5d1a89970e694e96db6c1bbe296f5eb923c4da3d14f7c5b1416f62490dfe` |
| `officeimo-chartforgex-adapter.min.js` | `d25636948cbd129ca6b2b5fcf9828a66cac6b71871c45439af4363315c0842cc` |

`officeimo.min.js` holds the document writers and `officeimo-chartforgex-adapter.min.js` adds `OfficeIMO.exportChartForgeX`, which the chart menu uses for its Excel and PDF downloads. Load the supplied core first so the adapter can find the compatible modules it needs. `HtmlOfficeImoAssets` exposes both files from the commit above. The host adds them where it offers downloads.

Document-engine changes belong in OfficeIMO. To refresh, check out one OfficeIMO commit (its `npm run check` confirms the committed bundles match its sources) and run `./Build/Update-OfficeImoAdapter.ps1 -OfficeImoPath <checkout>`. `-Check` compares only. `ChartForgeX.Tests` checks the hashes above. Do not patch the copied bundles.
