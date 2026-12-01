#Requires -Version 7.6
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string] $ModulePath,
    [Parameter(Mandatory)][string] $RunnerIdentity,
    [ValidateSet('Verify', 'AcceptReference', 'CalibrationProof', 'FunctionalProof')][string] $Mode = 'Verify',
    [string] $OutputRoot = (Join-Path $PSScriptRoot '../Ignore/Benchmarks/History'),
    [string] $HistoryPath,
    [switch] $SkipBuild
)
$ErrorActionPreference = 'Stop'
Import-Module $ModulePath -Force
$root = Split-Path $PSScriptRoot
if ($Mode -eq 'FunctionalProof' -and $HistoryPath) { throw 'Functional proof uses its own synthetic history, not an accepted reference path.' }
$product = Join-Path $root 'ChartForgeX/bin/Release/net10.0/ChartForgeX.dll'
$visuals = Join-Path $root 'ChartForgeX.Visuals/bin/Release/net10.0/ChartForgeX.Visuals.dll'
$fixture = Join-Path $PSScriptRoot 'Rendering/bin/Release/net10.0/RenderingHistoryFixtures.dll'
$font = Join-Path $root 'ChartForgeX.Tests/Fixtures/OpenType/stem-true-type.ttf'
if (!$SkipBuild) {
    Push-Location $root
    try {
        & dotnet build (Join-Path $root 'ChartForgeX.Visuals/ChartForgeX.Visuals.csproj') -c Release -f net10.0 --nologo
        if ($LASTEXITCODE) { throw 'Product build failed.' }
        & dotnet build (Join-Path $PSScriptRoot 'Rendering/RenderingHistoryFixtures.csproj') -c Release --nologo "-p:ProductDll=$product" "-p:VisualsDll=$visuals"
        if ($LASTEXITCODE) { throw 'Benchmark fixture build failed.' }
    } finally { Pop-Location }
}
if (!$HistoryPath) { $HistoryPath = Join-Path $OutputRoot 'history.json' }
if ($Mode -eq 'CalibrationProof' -and (Test-Path $HistoryPath)) { throw 'Calibration proof requires a separate new history file.' }
$commit = (& git -C $root rev-parse HEAD).Trim()
if ($LASTEXITCODE) { throw 'Source revision could not be read.' }
if ($Mode -eq 'FunctionalProof') {
    Add-Type -Path $product
    Add-Type -Path $visuals
    Add-Type -Path $fixture
    [RenderingHistoryFixture]::Initialize($font)
    $renders = foreach ($case in 'Auto', 'Full', 'Svg') {
        $image = [RenderingHistoryFixture]::Render($case, 0)
        [RenderingHistoryFixture]::Validate($image)
        @{ Case=$case; Width=$image.Width; Height=$image.Height; PixelBytes=$image.Pixels.Length; Validated=$true }
    }
    $proof = & (Join-Path $PSScriptRoot 'Rendering/Test-RenderingHistoryContract.ps1') -OutputRoot (Join-Path $OutputRoot 'synthetic-contract') -RunnerIdentity $RunnerIdentity
    @{
        Mode=$Mode; RenderingEvidence='ActualRenderingWithoutTiming'; Renders=@($renders); HistoryEvidence=$proof
        SourceCommit=$commit; AssemblySha256=(Get-FileHash $product).Hash; VisualsSha256=(Get-FileHash $visuals).Hash
        FixtureSha256=(Get-FileHash $fixture).Hash; FontSha256=(Get-FileHash $font).Hash
    } | ConvertTo-Json -Depth 15 | Set-Content (Join-Path $OutputRoot 'history-proof.json')
    return $proof
}
$inputs = @{ ProductAssembly=$product; VisualsAssembly=$visuals; FixtureAssembly=$fixture; FontPath=$font; SourceCommit=$commit; ProofDelayMilliseconds=0 }
$benchmark = @{ Path=(Join-Path $PSScriptRoot 'rendering-history.benchmark.ps1'); OutputRoot=$OutputRoot; Variable=$inputs }
if ([Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([Runtime.InteropServices.OSPlatform]::Windows)) {
    $benchmark.ProcessPriority = 'Normal'
}
$gate = @{ HistoryPath=$HistoryPath; WorkloadId='chartforgex-portable-labels-v1'; RunnerIdentity=$RunnerIdentity; MinimumRuns=5; MinimumSamples=9; RelativeTolerance=0.10; AbsoluteToleranceMs=3 }
$events = [Collections.Generic.List[object]]::new()
foreach ($iteration in 1..$(if ($Mode -eq 'CalibrationProof') { 5 } else { 1 })) {
    $run = Invoke-BenchmarkSuite @benchmark
    $report = $run.Artifacts['run-report.json']
    $accept = $Mode -ne 'Verify'
    $state = Test-BenchmarkHistory @gate -ResultPath $report -Update:$accept
    $events.Add(@{ RunId=$run.RunId; Phase=$(if ($accept) {'Accepted'} else {'Verified'}); State=$state; Report=$report })
}
if ($Mode -eq 'CalibrationProof') {
    $before = (Get-FileHash $HistoryPath).Hash
    $run = Invoke-BenchmarkSuite @benchmark
    $state = Test-BenchmarkHistory @gate -ResultPath $run.Artifacts['run-report.json']
    $events.Add(@{ RunId=$run.RunId; Phase='Healthy'; State=$state; Report=$run.Artifacts['run-report.json'] })
    $inputs.ProofDelayMilliseconds = 50
    $run = Invoke-BenchmarkSuite @benchmark
    try {
        Test-BenchmarkHistory @gate -ResultPath $run.Artifacts['run-report.json']
        throw 'The deliberate slowdown was not rejected.'
    } catch { if ($_.FullyQualifiedErrorId -notmatch '^BenchmarkHistoryFailed') { throw } }
    if ((Get-FileHash $HistoryPath).Hash -ne $before) { throw 'Read-only verification changed accepted history.' }
    $events.Add(@{ RunId=$run.RunId; Phase='DeliberateSlowdownRejected'; Report=$run.Artifacts['run-report.json']; HistoryUnchanged=$true })
}
$events | ConvertTo-Json -Depth 15 | Set-Content (Join-Path $OutputRoot 'history-proof.json')
$events
