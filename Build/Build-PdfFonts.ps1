param(
    # The variable Archivo.ttf from ChartForgeX/Typography/Fonts (google/fonts).
    [Parameter(Mandatory)] [string] $Source,
    # A Python with FontTools 4.66.1, for example from `uv venv --python 3.13` and `uv pip install fonttools==4.66.1`.
    [string] $Python = 'python3',
    # Compare the built files with the committed ones instead of replacing them.
    [switch] $Check
)

# Builds the static Archivo Regular and Bold TrueType subsets that PDF exports embed when a host chooses them. The PDF
# writer lays text out by advance widths and embeds its own subset, so hinting and layout tables are left out. A fixed
# build time keeps the files byte for byte reproducible; Fonts/README.md records their hashes.
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$fonts = Join-Path $root 'ChartForgeX.Interactivity.Html/Fonts'
$readme = Get-Content -LiteralPath (Join-Path $fonts 'README.md') -Raw
$expected = [regex]::Match($readme, '(?m)^\| Source SHA-256 \| `([0-9a-f]{64})` \|\r?$').Groups[1].Value
if ((Get-FileHash -LiteralPath $Source -Algorithm SHA256).Hash.ToLowerInvariant() -ne $expected) { throw "$Source is not the recorded Archivo.ttf ($expected)." }
$version = & $Python -c 'import fontTools; print(fontTools.version)'
if ($version -ne '4.66.1') { throw "FontTools 4.66.1 is required; $Python has $version." }

$unicodes = 'U+0020-007E,U+00A0-024F,U+0259,U+02BB-02BC,U+02C6-02C7,U+02D8-02DD,U+1E00-1EFF,U+2000-206F,U+20A0-20CF,U+2100-214F,' +
    'U+2190-2195,U+2212,U+2215,U+2219,U+221E,U+2248,U+2260-2265,U+25CF,U+FEFF,U+FFFD'
$naming = @'
import sys
from fontTools.ttLib import TTFont
path, style = sys.argv[1], sys.argv[2]
font = TTFont(path, recalcTimestamp=False)
names = {1: "Archivo", 2: style, 3: "2.001;OMNI;Archivo-" + style, 4: "Archivo " + style, 6: "Archivo-" + style}
table = font["name"]
for record in list(table.names):
    if record.nameID in (16, 17): table.removeNames(nameID=record.nameID)
for name_id, text in names.items():
    table.setName(text, name_id, 3, 1, 0x409)
bold = style == "Bold"
font["OS/2"].fsSelection = (font["OS/2"].fsSelection & ~0b1100001) | (0b100000 if bold else 0b1000000)
font["head"].macStyle = 1 if bold else 0
font.save(path, reorderTables=True)
'@
$work = Join-Path ([IO.Path]::GetTempPath()) ('chartforgex-pdf-fonts-' + [guid]::NewGuid().ToString('n'))
New-Item -ItemType Directory -Path $work | Out-Null
$previousEpoch = $env:SOURCE_DATE_EPOCH
$env:SOURCE_DATE_EPOCH = '1767225600'
$outputs = [ordered]@{}
try {
    foreach ($face in @(@{ Name = 'Regular'; Weight = 400 }, @{ Name = 'Bold'; Weight = 700 })) {
        $instance = Join-Path $work ($face.Name + '-instance.ttf')
        $output = Join-Path $work ('Archivo-' + $face.Name + '.ttf')
        & $Python -m fontTools.varLib.instancer $Source "wght=$($face.Weight)" --static -q -o $instance
        if ($LASTEXITCODE -ne 0) { throw "Instancing Archivo $($face.Name) failed." }
        & $Python -m fontTools.subset $instance "--unicodes=$unicodes" --no-hinting '--layout-features=' '--drop-tables+=GSUB,GPOS,GDEF,STAT,DSIG' --no-recalc-timestamp "--output-file=$output"
        if ($LASTEXITCODE -ne 0) { throw "Subsetting Archivo $($face.Name) failed." }
        # The source's names describe its old default instance (SemiBold). Name each face for what it is and mark Bold as bold.
        $naming | & $Python - $output $face.Name
        if ($LASTEXITCODE -ne 0) { throw "Naming Archivo $($face.Name) failed." }
        $name = 'Archivo-' + $face.Name + '.ttf'
        $hash = (Get-FileHash -LiteralPath $output -Algorithm SHA256).Hash.ToLowerInvariant()
        $row = [regex]::Match($readme, '(?m)^\| `' + [regex]::Escape($name) + '` \| \d+ \| \d+ \| `([0-9a-f]{64})` \|\r?$')
        if (-not $row.Success) { throw "README.md does not record a SHA-256 for $name." }
        $recorded = $row.Groups[1].Value
        if ($hash -ne $recorded) { throw "$name builds as $hash; README.md records $recorded." }
        if ($Check) {
            $destination = Join-Path $fonts $name
            $shipped = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash.ToLowerInvariant()
            if ($shipped -ne $hash) { throw "$name ships as $shipped; the reproducible build produces $hash." }
        }
        $outputs[$name] = $output
        Write-Host "$name $hash"
    }
    if (-not $Check) {
        foreach ($name in $outputs.Keys) {
            Copy-Item -LiteralPath $outputs[$name] -Destination (Join-Path $fonts $name) -Force
        }
    }
} finally {
    $env:SOURCE_DATE_EPOCH = $previousEpoch
    Remove-Item -LiteralPath $work -Recurse -Force
}
