#Requires -Version 7.6
[CmdletBinding()]
param(
    [ValidateSet('Rendering', 'Decimation', 'Topology', 'Charts', 'Scenes', 'XZoom')]
    [string] $Suite = 'Rendering',

    [ValidateRange(0, 100)]
    [int] $WarmupCount = 1,

    [ValidateRange(1, 1000)]
    [int] $IterationCount = 5,

    [string] $OutputRoot,

    [string] $BaselineAssemblyPath,

    [ValidateSet('Phase2', 'Phase3', 'All')]
    [string] $SceneGroup = 'Phase2',

    [ValidateSet('Public', 'Direct')]
    [string] $BaselineRendering = 'Public',

    [ValidateSet('Current', 'Legacy')]
    [string] $BaselineApiProfile = 'Current',

    [ValidateSet('Smoke', 'Full')]
    [string] $XZoomMatrix = 'Full',

    [string] $ProductAssemblyPath,

    [switch] $Plan,

    [switch] $SkipBuild
)

Set-StrictMode -Version Latest
$ErrorActionPreference = 'Stop'
if ($Suite -ne 'XZoom' -and ($XZoomMatrix -ne 'Full' -or -not [string]::IsNullOrWhiteSpace($ProductAssemblyPath))) { throw '-XZoomMatrix and -ProductAssemblyPath are supported only by XZoom.' }
if (-not [string]::IsNullOrWhiteSpace($ProductAssemblyPath) -and -not $SkipBuild.IsPresent) { throw '-ProductAssemblyPath requires -SkipBuild so the named candidate binary remains the measurement boundary.' }
if ($Suite -ne 'Scenes' -and $SceneGroup -ne 'Phase2') { throw '-SceneGroup is supported only by the Scenes suite.' }
if ($Suite -ne 'Scenes' -and $BaselineRendering -ne 'Public') { throw '-BaselineRendering is supported only by the Scenes suite.' }
if ($Suite -ne 'Scenes' -and $BaselineApiProfile -ne 'Current') { throw '-BaselineApiProfile is supported only by the Scenes suite.' }
if ($BaselineRendering -eq 'Direct' -and $BaselineApiProfile -eq 'Legacy') { throw 'Direct baseline rendering requires the Current API profile and a compatible prepared-scene baseline.' }

$repositoryRoot = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '..')).Path
$projectPath = Join-Path $repositoryRoot 'ChartForgeX\ChartForgeX.csproj'
$assemblyPath = Join-Path $repositoryRoot 'ChartForgeX\bin\Release\net10.0\ChartForgeX.dll'
if (-not [string]::IsNullOrWhiteSpace($ProductAssemblyPath)) { $assemblyPath = (Resolve-Path -LiteralPath $ProductAssemblyPath).Path }
$specPath = Join-Path $PSScriptRoot ($Suite.ToLowerInvariant() + '.benchmark.ps1')
if ([string]::IsNullOrWhiteSpace($OutputRoot)) {
    $OutputRoot = Join-Path $PSScriptRoot ('..\Ignore\Benchmarks\' + $Suite)
}

if (-not $SkipBuild.IsPresent) {
    & dotnet build $projectPath -c Release --nologo
    if ($LASTEXITCODE -ne 0) {
        throw 'The ChartForgeX Release build failed before the rendering benchmark.'
    }
}

if (-not (Test-Path -LiteralPath $assemblyPath -PathType Leaf)) {
    throw "ChartForgeX Release assembly was not found at '$assemblyPath'."
}

$variables = @{ AssemblyPath = $assemblyPath }
if ($Suite -eq 'XZoom') {
    if (-not [string]::IsNullOrWhiteSpace($BaselineAssemblyPath)) { throw 'XZoom is a candidate-only suite; -BaselineAssemblyPath is not supported.' }
    $fixtureOutput = Join-Path ([IO.Path]::GetFullPath($OutputRoot)) 'fixtures'
    & dotnet build (Join-Path $PSScriptRoot 'XZoom/XZoomBenchmarkFixtures.csproj') -c Release --nologo -m:1 -nr:false -o $fixtureOutput "-p:ProductDll=$assemblyPath" "-p:BaseIntermediateOutputPath=$fixtureOutput/obj/" '-p:BuildInParallel=false'
    if ($LASTEXITCODE -ne 0) { throw 'The XZoom candidate fixture build failed.' }
    $variables.FixtureAssemblyPath = Join-Path $fixtureOutput 'XZoomBenchmarkFixtures.dll'
    $variables.TokenPath = Join-Path $repositoryRoot 'ChartForgeX/Themes/Tokens/evotec.chartforgex.tokens.json'
    $variables.FontPath = Join-Path $repositoryRoot 'ChartForgeX.Examples/Fixtures/Fonts/Carlito/Carlito-Regular.ttf'
    $variables.BoldFontPath = Join-Path $repositoryRoot 'ChartForgeX.Examples/Fixtures/Fonts/Carlito/Carlito-Bold.ttf'
    $variables.XZoomMatrix = $XZoomMatrix
} elseif ($Suite -in 'Topology', 'Charts', 'Scenes') {
    if ([string]::IsNullOrWhiteSpace($BaselineAssemblyPath)) { $BaselineAssemblyPath = $assemblyPath }
    $variables.BaselineAssemblyPath = (Resolve-Path -LiteralPath $BaselineAssemblyPath).Path
    $fixtureOutput = Join-Path ([IO.Path]::GetFullPath($OutputRoot)) 'fixtures'
    $fixtureName = if ($Suite -eq 'Topology') { 'TopologyBenchmarkFixtures' } else { 'ChartBenchmarkFixtures' }
    $fixtureFolder = if ($Suite -eq 'Scenes') { 'Charts' } else { $Suite }
    $fixtureBuildOptions = @("-p:BaseIntermediateOutputPath=$fixtureOutput/obj/") + $(if ($Suite -eq 'Scenes') { @('-p:ChartApiProfile=Current') } else { @() })
    & dotnet build (Join-Path $PSScriptRoot "$fixtureFolder/$fixtureName.csproj") -c Release --nologo -o $fixtureOutput "-p:ProductDll=$assemblyPath" @fixtureBuildOptions
    if ($LASTEXITCODE -ne 0) { throw "The $Suite benchmark fixture build failed." }
    $variables.FixtureAssemblyPath = Join-Path $fixtureOutput "$fixtureName.dll"
    if ($Suite -eq 'Charts') {
        # The responsive HTML operation needs the adapter built beside each product binary.
        $adapterProject = Join-Path $repositoryRoot 'ChartForgeX.Interactivity.Html/ChartForgeX.Interactivity.Html.csproj'
        if (-not $SkipBuild.IsPresent) {
            & dotnet build $adapterProject -c Release --nologo -f net10.0
            if ($LASTEXITCODE -ne 0) { throw 'The responsive HTML adapter build failed.' }
        }
        $candidateAdapter = Join-Path $repositoryRoot 'ChartForgeX.Interactivity.Html/bin/Release/net10.0/ChartForgeX.Interactivity.Html.dll'
        $baselineAdapter = Join-Path (Split-Path -Parent $variables.BaselineAssemblyPath) 'ChartForgeX.Interactivity.Html.dll'
        if ((Test-Path -LiteralPath $candidateAdapter) -and (Test-Path -LiteralPath $baselineAdapter)) {
            $variables.ResponsiveAssemblyPath = $candidateAdapter
            $variables.BaselineResponsiveAssemblyPath = $baselineAdapter
        } elseif ($variables.BaselineAssemblyPath -eq $assemblyPath -and (Test-Path -LiteralPath $candidateAdapter)) {
            $variables.ResponsiveAssemblyPath = $candidateAdapter
            $variables.BaselineResponsiveAssemblyPath = $candidateAdapter
        }
    }
    if ($Suite -eq 'Scenes') {
        $variables.SceneGroup = $SceneGroup
        $variables.BaselineRendering = $BaselineRendering
        $variables.BaselineApiProfile = $BaselineApiProfile
        $baselineFixtureOutput = Join-Path ([IO.Path]::GetFullPath($OutputRoot)) 'fixtures-baseline'
        & dotnet build (Join-Path $PSScriptRoot "$fixtureFolder/$fixtureName.csproj") -c Release --nologo -o $baselineFixtureOutput "-p:ProductDll=$($variables.BaselineAssemblyPath)" "-p:ChartApiProfile=$BaselineApiProfile" "-p:BaseIntermediateOutputPath=$baselineFixtureOutput/obj/"
        if ($LASTEXITCODE -ne 0) { throw "The $BaselineRendering baseline fixture build failed for the $BaselineApiProfile API profile." }
        $variables.BaselineFixtureAssemblyPath = Join-Path $baselineFixtureOutput "$fixtureName.dll"
        $variables.TokenPath = Join-Path $repositoryRoot 'ChartForgeX/Themes/Tokens/evotec.chartforgex.tokens.json'
        $variables.FontPath = Join-Path $repositoryRoot 'ChartForgeX.Examples/Fixtures/Fonts/Carlito/Carlito-Regular.ttf'
        $variables.BoldFontPath = Join-Path $repositoryRoot 'ChartForgeX.Examples/Fixtures/Fonts/Carlito/Carlito-Bold.ttf'
    }
} elseif (-not [string]::IsNullOrWhiteSpace($BaselineAssemblyPath)) {
    throw '-BaselineAssemblyPath is supported by the Topology, Charts and Scenes suites.'
}

$benchmarkMinimum = if ($Suite -eq 'XZoom') { '3.0.158' } else { '3.0.72' }
Import-Module PSPublishModule -MinimumVersion $benchmarkMinimum -Force -ErrorAction Stop

$invoke = @{
    Path = $specPath
    OutputRoot = $OutputRoot
    WarmupCount = $WarmupCount
    IterationCount = $IterationCount
    RunMode = 'local'
    Variable = $variables
}
if ($Plan.IsPresent) {
    $invoke.Plan = $true
}

$result = Invoke-BenchmarkSuite @invoke
if ($Plan.IsPresent) {
    $result
    return
}

$failed = @($result.Summary | Where-Object { $_.FailureCount -gt 0 -or $_.Status -eq 'Failed' })
if ($failed.Count -gt 0) {
    $failureSummary = $failed | ForEach-Object {
        $reasons = if ($_.FailureReasons -and $_.FailureReasons.Keys.Count -gt 0) {
            $_.FailureReasons.Keys -join ' | '
        } else {
            'No failure reason was recorded.'
        }
        "$($_.Scenario): $reasons"
    }
    throw "Rendering benchmark run $($result.RunId) failed: $($failureSummary -join '; ')"
}

$result
