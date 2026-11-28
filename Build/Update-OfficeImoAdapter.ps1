<#
.SYNOPSIS
    Copies OfficeIMO.JavaScript's ChartForgeX adapter bundles into ChartForgeX.Interactivity.Html.

.DESCRIPTION
    Takes the minified core writers (officeimo.min.js) and the ChartForgeX adapter
    (officeimo-chartforgex-adapter.min.js) from an OfficeIMO checkout, copies them with OfficeIMO's
    license into ChartForgeX.Interactivity.Html/ThirdParty/OfficeIMO, and records the source commit,
    package version and SHA-256 of each file in README.md there. The copied files are never edited.

    With -Check, nothing is written: the script fails when the vendored files, license or record differ
    from what the checkout would produce.

.EXAMPLE
    ./Build/Update-OfficeImoAdapter.ps1 -OfficeImoPath ../OfficeIMO

.EXAMPLE
    ./Build/Update-OfficeImoAdapter.ps1 -OfficeImoPath ../OfficeIMO -Check
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)] [string] $OfficeImoPath,
    [switch] $Check
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$target = Join-Path $root 'ChartForgeX.Interactivity.Html/ThirdParty/OfficeIMO'
$source = (Resolve-Path -LiteralPath $OfficeImoPath).Path
$package = Join-Path $source 'OfficeIMO.JavaScript'
$bundles = @('officeimo.min.js', 'officeimo-chartforgex-adapter.min.js')

if (-not (Test-Path -LiteralPath (Join-Path $package 'package.json'))) { throw "No OfficeIMO.JavaScript package under $source." }
$commit = (& git -C $source rev-parse HEAD).Trim()
if ($LASTEXITCODE -ne 0) { throw "Cannot read the OfficeIMO commit in $source." }
if (& git -C $source status --porcelain -- OfficeIMO.JavaScript/bundles LICENSE) { throw 'The OfficeIMO bundles or license have local changes; use a clean checkout of one commit.' }
$version = (Get-Content -LiteralPath (Join-Path $package 'package.json') -Raw | ConvertFrom-Json).version

$files = [ordered]@{}
foreach ($name in $bundles) {
    $path = Join-Path $package "bundles/$name"
    if (-not (Test-Path -LiteralPath $path)) { throw "OfficeIMO bundle $name is missing; build OfficeIMO.JavaScript first (npm run build)." }
    $files[$name] = [IO.File]::ReadAllBytes($path)
}
$files['LICENSE'] = [IO.File]::ReadAllBytes((Join-Path $source 'LICENSE'))

$rows = foreach ($name in $bundles) {
    $hash = [Convert]::ToHexString([Security.Cryptography.SHA256]::HashData($files[$name])).ToLowerInvariant()
    "| ``$name`` | ``$hash`` |"
}
$readme = @"
# OfficeIMO.JavaScript ChartForgeX adapter

These files are unmodified bundles from OfficeIMO.JavaScript (``@evotecit/officeimo``), published under the MIT license. ``LICENSE`` preserves its license and copyright notice.

| Source | Value |
| --- | --- |
| Repository | [EvotecIT/OfficeIMO](https://github.com/EvotecIT/OfficeIMO) |
| Commit | ``$commit`` |
| Package version | ``$version`` |
| Folder | ``OfficeIMO.JavaScript/bundles`` |

| File | SHA-256 |
| --- | --- |
$($rows -join "`n")

``officeimo.min.js`` holds the document writers and ``officeimo-chartforgex-adapter.min.js`` adds ``OfficeIMO.exportChartForgeX``, which the chart menu uses for its Excel and PDF downloads. The adapter refuses a core from another OfficeIMO build, so both files always come from the same commit. ``HtmlOfficeImoAssets`` exposes them; no page loads them unless the host adds them.

Document-engine changes belong in OfficeIMO. To refresh, check out one OfficeIMO commit (its ``npm run check`` confirms the committed bundles match its sources) and run ``./Build/Update-OfficeImoAdapter.ps1 -OfficeImoPath <checkout>``. ``-Check`` compares only. ``ChartForgeX.Tests`` checks the hashes above. Do not patch the copied bundles.
"@
$files['README.md'] = [Text.UTF8Encoding]::new($false).GetBytes(($readme -replace "`r`n", "`n") + "`n")

$stale = @()
foreach ($name in $files.Keys) {
    $path = Join-Path $target $name
    $current = if (Test-Path -LiteralPath $path) { [IO.File]::ReadAllBytes($path) } else { $null }
    if ($null -eq $current -or -not [Linq.Enumerable]::SequenceEqual([byte[]] $current, [byte[]] $files[$name])) { $stale += $name }
}
$extra = Get-ChildItem -LiteralPath $target -File -ErrorAction SilentlyContinue | Where-Object { -not $files.Contains($_.Name) }

if ($Check) {
    $problems = @($stale | ForEach-Object { "$_ differs from OfficeIMO $commit" }) + @($extra | ForEach-Object { "$($_.Name) is not an OfficeIMO file" })
    if ($problems) { throw ($problems -join '; ') }
    Write-Host "OfficeIMO adapter matches $commit ($version)."
    return
}

New-Item -ItemType Directory -Force -Path $target | Out-Null
$extra | Remove-Item -Force
foreach ($name in $stale) { [IO.File]::WriteAllBytes((Join-Path $target $name), $files[$name]) }
Write-Host "OfficeIMO adapter $(if ($stale) { 'updated' } else { 'already current' }) at $commit ($version)."
