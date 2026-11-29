#!/usr/bin/env bash
# Builds static Archivo Regular and Bold TrueType subsets for OfficeIMO PDF exports from the variable Archivo.ttf
# in ChartForgeX/Typography/Fonts (google/fonts 95f4904f, sha256 97f8755f...). fontTools 4.66.1 (Python 3.13).
# Usage: Build/Build-PdfFonts.sh ChartForgeX/Typography/Fonts/Archivo.ttf <output-dir> [python]
# The output must match the hashes in ChartForgeX.Interactivity.Html/Fonts/README.md.
# Latin, Latin-1 Supplement, Latin Extended-A/B, Latin Extended Additional, general punctuation, currency and a few symbols.
# No hinting and no layout tables: the PDF writer lays text out by advance widths and embeds its own subset.
set -euo pipefail
# A fixed build time keeps the head table, and so the files, reproducible.
export SOURCE_DATE_EPOCH=1767225600
src="$1"; out="$2"; py="${3:-python3}"
expected=97f8755fbdae22e670a598451c9f54efc4230fec0182aa017fcfa3590ca894f5
actual=$(shasum -a 256 "$src" | cut -d' ' -f1)
[ "$actual" = "$expected" ] || { echo "Archivo.ttf is $actual, expected $expected" >&2; exit 1; }
unicodes="U+0020-007E,U+00A0-024F,U+0259,U+02BB-02BC,U+02C6-02C7,U+02D8-02DD,U+1E00-1EFF,U+2000-206F,U+20A0-20CF,U+2100-214F,U+2190-2195,U+2212,U+2215,U+2219,U+221E,U+2248,U+2260-2265,U+25CF,U+FEFF,U+FFFD"
tmp=$(mktemp -d); trap 'rm -rf "$tmp"' EXIT
for pair in Regular:400 Bold:700; do
  name=${pair%%:*}; weight=${pair##*:}
  "$py" -m fontTools.varLib.instancer "$src" wght=$weight --static -q -o "$tmp/$name.ttf"
  "$py" -m fontTools.subset "$tmp/$name.ttf" --unicodes="$unicodes" --no-hinting --layout-features='' \
    --drop-tables+=GSUB,GPOS,GDEF,STAT,DSIG --no-recalc-timestamp --output-file="$out/Archivo-$name.ttf"
done
shasum -a 256 "$out"/Archivo-*.ttf
