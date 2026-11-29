# Archivo PDF fonts

Static Archivo Regular and Bold subsets for the chart menu's PDF download. OfficeIMO embeds static TrueType fonts
only, so these are built from the variable `ChartForgeX/Typography/Fonts/Archivo.ttf` rather than shipping it twice.
`HtmlOfficeImoAssets.PdfFontRegular` and `HtmlOfficeImoAssets.PdfFontBold` expose them. No page loads them unless the
host serves them and points the chart at them.

| Source | Value |
| --- | --- |
| Font | `ChartForgeX/Typography/Fonts/Archivo.ttf` (google/fonts `95f4904fc8bcf26d3420fe315560c96417c6dec7`) |
| Source SHA-256 | `97f8755fbdae22e670a598451c9f54efc4230fec0182aa017fcfa3590ca894f5` |
| Tools | fontTools 4.66.1 on Python 3.13, `SOURCE_DATE_EPOCH=1767225600` |
| Script | `Build/Build-PdfFonts.sh` |
| License | SIL Open Font License 1.1 (`OFL-Archivo.txt`) |

| File | Weight | Bytes | SHA-256 |
| --- | ---: | ---: | --- |
| `Archivo-Regular.ttf` | 400 | 69160 | `8948cc14dcc59182f6ea92d91470afe6e6a9fb7d07a5861a05f13f60135fa2ae` |
| `Archivo-Bold.ttf` | 700 | 69096 | `5cd0d6d4667ebe03fdaec2eab87acd4fb09857a3080937d3879f500d75251e8b` |

Both cover Basic Latin, Latin-1 Supplement, Latin Extended-A, Latin Extended-B, Latin Extended Additional, general
punctuation, currency signs and a few arrows and math symbols, without hinting or layout tables. The same files ship
with CanopyX, so a page that uses both engines can serve one copy.

To rebuild, create a Python 3.13 environment with `fonttools==4.66.1` and run
`Build/Build-PdfFonts.sh ChartForgeX/Typography/Fonts/Archivo.ttf <output-dir> <python>`. The output must match the
hashes above; `ChartForgeX.Tests` checks them.
