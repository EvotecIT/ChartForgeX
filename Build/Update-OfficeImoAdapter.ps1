<#
.SYNOPSIS
    Copies OfficeIMO.JavaScript's ChartForgeX adapter bundles into ChartForgeX.Interactivity.Html.

.DESCRIPTION
    Takes the minified core writers (officeimo.min.js) and the ChartForgeX adapter
    (officeimo-chartforgex-adapter.min.js) from the commit checked out in OfficeIMO, copies them with OfficeIMO's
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
$package = Join-Path $source 'Sources/OfficeIMO.JavaScript'
$bundles = @('officeimo.min.js', 'officeimo-chartforgex-adapter.min.js')

if (-not (Test-Path -LiteralPath (Join-Path $package 'package.json'))) { throw "No OfficeIMO.JavaScript package under $source." }
$commit = & git -C $source rev-parse --verify HEAD
if ($LASTEXITCODE -ne 0) { throw "Cannot read the OfficeIMO commit in $source." }
$changes = & git -C $source status --porcelain --untracked-files=all -- Sources/OfficeIMO.JavaScript/bundles Sources/OfficeIMO.JavaScript/package.json LICENSE
if ($LASTEXITCODE -ne 0) { throw "Cannot check the OfficeIMO source files in $source." }
if ($changes) { throw 'The OfficeIMO bundles, package.json or license have local changes; use a clean checkout of one commit.' }

function Read-OfficeImoBlob([string] $Path) {
    $start = [Diagnostics.ProcessStartInfo]::new('git')
    $start.WorkingDirectory = $source
    $start.UseShellExecute = $false
    $start.RedirectStandardOutput = $true
    $start.ArgumentList.Add('cat-file')
    $start.ArgumentList.Add('blob')
    $start.ArgumentList.Add("${commit}:$Path")
    $process = [Diagnostics.Process]::Start($start)
    $bytes = [IO.MemoryStream]::new()
    try {
        $process.StandardOutput.BaseStream.CopyTo($bytes)
        $process.WaitForExit()
        if ($process.ExitCode -ne 0) { throw "Cannot read $Path from OfficeIMO commit $commit." }
        return ,$bytes.ToArray()
    } finally {
        $bytes.Dispose()
        $process.Dispose()
    }
}

$version = ([Text.Encoding]::UTF8.GetString((Read-OfficeImoBlob 'Sources/OfficeIMO.JavaScript/package.json')) | ConvertFrom-Json).version
$files = [ordered]@{}
foreach ($name in $bundles) {
    $files[$name] = Read-OfficeImoBlob "Sources/OfficeIMO.JavaScript/bundles/$name"
}
$files['LICENSE'] = Read-OfficeImoBlob 'LICENSE'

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
| Folder | ``Sources/OfficeIMO.JavaScript/bundles`` |

| File | SHA-256 |
| --- | --- |
$($rows -join "`n")

``officeimo.min.js`` holds the document writers and ``officeimo-chartforgex-adapter.min.js`` adds ``OfficeIMO.exportChartForgeX``, which the chart menu uses for its Excel and PDF downloads. Load the supplied core first so the adapter can find the compatible modules it needs. ``HtmlOfficeImoAssets`` exposes both files from the commit above. The host adds them where it offers downloads.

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
