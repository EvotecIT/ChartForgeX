# Archivo PDF fonts

Static Archivo Regular and Bold subsets for the chart menu's PDF download. OfficeIMO embeds static TrueType fonts
only, so these are built from the variable `ChartForgeX/Typography/Fonts/Archivo.ttf` rather than shipping it twice.
They are the default PDF family. `HtmlInteractiveAssetFiles.WriteTo` publishes both and their OFL notice beside the OfficeIMO adapter,
and the chart fetches them on the first PDF download. Hosts can replace the family with `PdfFontUrl` and an optional
`PdfBoldFontUrl`. The [interactivity guide](../../docs/interactivity.md#fonts-for-pdf-text) describes overrides and
the hosted page policy.

| Source | Value |
| --- | --- |
| Font | `ChartForgeX/Typography/Fonts/Archivo.ttf` (google/fonts `95f4904fc8bcf26d3420fe315560c96417c6dec7`) |
| Source SHA-256 | `97f8755fbdae22e670a598451c9f54efc4230fec0182aa017fcfa3590ca894f5` |
| Tools | fontTools 4.66.1 on Python 3.13, `SOURCE_DATE_EPOCH=1767225600` |
| Script | `Build/Build-PdfFonts.ps1` |
| License | SIL Open Font License 1.1 (`OFL-Archivo.txt`) |

| File | Weight | Bytes | SHA-256 |
| --- | ---: | ---: | --- |
| `Archivo-Regular.ttf` | 400 | 69168 | `5c14f145c5b0428379fc83f8a0d3c7b4b465c95979c761db92b2867d48469372` |
| `Archivo-Bold.ttf` | 700 | 69080 | `4a7ad28ee1de93f850524b2deded15fc1449d09a86d69858198dc835566ff367` |

Both cover Basic Latin, Latin-1 Supplement, Latin Extended-A, Latin Extended-B, Latin Extended Additional, general
punctuation, currency signs and a few arrows and math symbols, without hinting or layout tables. The same files ship
with CanopyX, so a page that uses both engines can serve one copy.

The build assigns the Regular and Bold name records and style flags from
[CanopyX #227](https://github.com/EvotecIT/CanopyX/pull/227).

Create a Python 3.13 environment with `fonttools==4.66.1`, then run this from the repository root.

```powershell
pwsh -File Build/Build-PdfFonts.ps1 -Source ChartForgeX/Typography/Fonts/Archivo.ttf -Python <path-to-venv-python> -Check
```

`-Check` builds both faces and verifies their hashes against this table and the checked-in files. Omit it to
replace both checked-in files after the build matches the recorded hashes. `ChartForgeX.Tests` verifies the
embedded assets against the same record.
