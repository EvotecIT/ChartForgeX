<#
.SYNOPSIS
Checks that the compact scripts and stylesheets still match their readable sources.
.DESCRIPTION
Compares the sources listed in CompactAssets/bundles.json and the checked-in compact files with the digests in
CompactAssets/manifest.json, and rejects compact files that no bundle lists. It needs neither Node nor npm and changes nothing. Packaging runs it first, so a
package can't ship compact files from an older source.
.PARAMETER Root
The ChartForgeX checkout to check. Defaults to the one this script belongs to.
.EXAMPLE
./Build/Test-CompactAssets.ps1
.OUTPUTS
A verification message; throws and names the files that are out of date.
#>
[CmdletBinding()]
param([string] $Root = (Split-Path -Parent $PSScriptRoot))

$ErrorActionPreference = 'Stop'
$Root = (Resolve-Path -LiteralPath $Root).ProviderPath
$tool = Join-Path $Root 'Build/CompactAssets'

function Read-Asset([string] $Path) { [IO.File]::ReadAllText((Join-Path $Root $Path)).Replace("`r`n", "`n").Replace("`r", "`n") }
function Get-Digest([string] $Text) {
    $sha = [Security.Cryptography.SHA256]::Create()
    try { [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($Text))).Replace('-', '').ToLowerInvariant() } finally { $sha.Dispose() }
}

$bundles = [IO.File]::ReadAllText((Join-Path $tool 'bundles.json')) | ConvertFrom-Json
$manifest = [IO.File]::ReadAllText((Join-Path $tool 'manifest.json')) | ConvertFrom-Json
$stale = @(foreach ($bundle in $bundles) {
    $prefix = if ($bundle.PSObject.Properties['prefix']) { $bundle.prefix } else { '' }
    $suffix = if ($bundle.PSObject.Properties['suffix']) { $bundle.suffix } else { '' }
    $sources = foreach ($source in $bundle.sources) { (Read-Asset $source).TrimEnd("`n") }
    $recorded = $manifest.PSObject.Properties[$bundle.target]
    if (-not $recorded -or $recorded.Value.source -cne (Get-Digest ($prefix + ($sources -join "`n") + "`n" + $suffix)) -or
        $recorded.Value.output -cne (Get-Digest (Read-Asset $bundle.target))) { $bundle.target }
})
# The packages embed whole folders, so a file left behind by a renamed bundle would ship as well.
$stale += @($bundles.target | Split-Path -Parent | Sort-Object -Unique | ForEach-Object {
    $folder = $_.Replace('\', '/')
    Get-ChildItem -LiteralPath (Join-Path $Root $folder) -Force | ForEach-Object { "$folder/$($_.Name)" } | Where-Object { $bundles.target -cnotcontains $_ }
})
if ($stale.Count) { throw "Run `"npm ci && npm run build`" in Build/CompactAssets; out of date: $($stale -join ', ')" }
Write-Host "Compact assets match their sources: $(@($bundles).Count) files."
