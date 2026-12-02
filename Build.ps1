param(
    [ValidateSet('Debug','Release')]
    [string] $Configuration = 'Release',

    # Leaves the Mermaid/runtime conformance, unit and raster-stress runs to a parallel test lane.
    [switch] $SkipTests,

    [switch] $SkipExamples,

    [switch] $SkipAot,

    [switch] $SkipPack,

    [switch] $QualifyPackages,

    [switch] $UpdateVisualBaseline,

    [string] $ExamplesOutput,

    [string] $PackageOutput,

    [ValidateRange(1, 86400)]
    [int] $DotNetCommandTimeoutSeconds = 900,

    [string] $TestDiagnosticsDirectory,

    [ValidateRange(1, 3600)]
    [int] $PackageConsumerTimeoutSeconds = 180
)

function Assert-VisualComparisonHealth {
    param(
        [Parameter(Mandatory = $true)] $Comparison,
        [Parameter(Mandatory = $true)] [string] $ComparisonManifest
    )

    $minimumChartPairs = 175
    if ($Comparison.chartPairs -lt $minimumChartPairs) {
        throw "SVG/PNG comparison generated only $($Comparison.chartPairs) chart pair(s); expected at least $minimumChartPairs. See $ComparisonManifest."
    }

    if ($Comparison.dimensionMatches -ne $Comparison.chartPairs) {
        throw "SVG/PNG comparison has $($Comparison.dimensionMatches) dimension-matched chart pair(s) out of $($Comparison.chartPairs). See $ComparisonManifest."
    }

    if ($Comparison.healthySvgs -ne $Comparison.chartPairs -or $Comparison.healthyPngs -ne $Comparison.chartPairs -or $Comparison.healthyHtmls -ne $Comparison.chartPairs) {
        $unhealthy = @($Comparison.charts | Where-Object { -not $_.svg.healthy -or -not $_.png.healthy -or -not $_.html.healthy } | ForEach-Object { $_.name }) -join ', '
        throw "SVG/PNG/HTML comparison health is incomplete: $($Comparison.healthySvgs) SVG(s), $($Comparison.healthyPngs) PNG(s), $($Comparison.healthyHtmls) HTML(s), $($Comparison.chartPairs) chart pair(s). Affected charts: $unhealthy. See $ComparisonManifest."
    }

    if ($Comparison.warnings -ne 0) {
        throw "SVG/PNG comparison reported $($Comparison.warnings) visual warning(s). See $ComparisonManifest."
    }
}

function New-VisualBaseline {
    param(
        [Parameter(Mandatory = $true)] $Comparison
    )

    $updatedCharts = foreach ($chart in $Comparison.charts) {
        [ordered]@{
            name = $chart.name
            layout = $chart.layout
            width = [int]$chart.svg.width
            height = [int]$chart.svg.height
            logicalWidth = if ($chart.svg.PSObject.Properties.Name -contains 'logicalWidth') { [double]$chart.svg.logicalWidth } else { [double]$chart.svg.width }
            logicalHeight = if ($chart.svg.PSObject.Properties.Name -contains 'logicalHeight') { [double]$chart.svg.logicalHeight } else { [double]$chart.svg.height }
            svg = [ordered]@{
                minVisualNodes = [int][Math]::Max(2, [int][Math]::Floor([double]$chart.svg.visualNodes * 0.5))
                maxClippedTextNodes = [int]$chart.svg.clippedTextNodes
                maxNearEdgeTextNodes = [int]$chart.svg.nearEdgeTextNodes
            }
            png = [ordered]@{
                outputScale = [int]$chart.png.scale
                minVisiblePixels = [long][Math]::Max(64, [long][Math]::Floor([double]$chart.png.visiblePixels * 0.5))
                minTransparentPixels = [long][Math]::Floor([double]$chart.png.transparentPixels * 0.5)
                minDistinctColors = [int][Math]::Max(8, [int][Math]::Floor([double]$chart.png.distinctColors * 0.5))
                maxEdgeInkPixels = [long]$chart.png.edgeInkPixels
            }
        }
    }

    [ordered]@{
        version = 1
        charts = @($updatedCharts)
    }
}

function Update-VisualBaseline {
    param(
        [Parameter(Mandatory = $true)] $Comparison,
        [Parameter(Mandatory = $true)] [string] $VisualBaselinePath
    )

    $json = New-VisualBaseline -Comparison $Comparison | ConvertTo-Json -Depth 8
    [System.IO.File]::WriteAllText($VisualBaselinePath, $json.Replace("`r`n", "`n").Replace("`r", "`n") + "`n", [System.Text.UTF8Encoding]::new($false))
    Write-Host "Updated SVG/PNG visual baseline: $VisualBaselinePath"
}

function Assert-VisualBaseline {
    param(
        [Parameter(Mandatory = $true)] $Comparison,
        [Parameter(Mandatory = $true)] [string] $VisualBaselinePath,
        [Parameter(Mandatory = $true)] [string] $ComparisonManifest
    )

    if (-not (Test-Path $VisualBaselinePath)) {
        throw "SVG/PNG visual baseline was not found: $VisualBaselinePath"
    }

    $visualBaseline = Get-Content -Path $VisualBaselinePath -Raw | ConvertFrom-Json
    $generatedCharts = @{}
    foreach ($chart in $Comparison.charts) {
        $generatedCharts[$chart.name] = $chart
    }

    $baselineCharts = @{}
    foreach ($expected in $visualBaseline.charts) {
        $baselineCharts[$expected.name] = $expected
        if (-not $generatedCharts.ContainsKey($expected.name)) {
            throw "SVG/PNG baseline chart is missing from generated comparison: $($expected.name). See $ComparisonManifest."
        }

        $actual = $generatedCharts[$expected.name]
        $expectedScale = if ($expected.png.PSObject.Properties.Name -contains 'outputScale') { [int]$expected.png.outputScale } else { 1 }
        $logicalWidth = if ($actual.svg.PSObject.Properties.Name -contains 'logicalWidth') { [double]$actual.svg.logicalWidth } else { [double]$actual.svg.width }
        $logicalHeight = if ($actual.svg.PSObject.Properties.Name -contains 'logicalHeight') { [double]$actual.svg.logicalHeight } else { [double]$actual.svg.height }
        # Old baselines constrain rounded SVG dimensions; allocation still uses the actual
        # logical viewport. New baselines additionally retain its exact fractional dimensions.
        $naturalHeight = $expected.layout.heightMode -eq 'natural' -and $actual.layout.heightMode -eq 'natural' -and
            -not [string]::IsNullOrEmpty($expected.layout.frameFontFingerprint) -and -not [string]::IsNullOrEmpty($actual.layout.frameFontFingerprint) -and
            $expected.layout.frameFontRequest -ceq $actual.layout.frameFontRequest -and $expected.layout.frameFontFingerprint -cne $actual.layout.frameFontFingerprint
        $naturalWidth = $naturalHeight -and $actual.layout.widthMode -eq 'natural'
        $logicalDimensionsChanged = (-not $naturalWidth -and ($expected.PSObject.Properties.Name -contains 'logicalWidth') -and $logicalWidth -ne [double]$expected.logicalWidth) -or
            (-not $naturalHeight -and ($expected.PSObject.Properties.Name -contains 'logicalHeight') -and $logicalHeight -ne [double]$expected.logicalHeight)
        if ((-not $naturalWidth -and $actual.svg.width -ne $expected.width) -or (-not $naturalHeight -and $actual.svg.height -ne $expected.height) -or $logicalDimensionsChanged -or
            $actual.png.scale -ne $expectedScale -or $actual.png.width -ne [Math]::Ceiling($logicalWidth * $expectedScale) -or $actual.png.height -ne [Math]::Ceiling($logicalHeight * $expectedScale)) {
            throw "SVG/PNG baseline dimensions changed for $($expected.name). Expected $($expected.width)x$($expected.height) at PNG scale $expectedScale; actual SVG $($actual.svg.width)x$($actual.svg.height), logical ${logicalWidth}x${logicalHeight}, PNG $($actual.png.width)x$($actual.png.height) at scale $($actual.png.scale); natural-height exception applied: $naturalHeight. See $ComparisonManifest."
        }

        if ($actual.svg.visualNodes -lt $expected.svg.minVisualNodes) {
            throw "SVG visual-node baseline dropped for $($expected.name): $($actual.svg.visualNodes) < $($expected.svg.minVisualNodes). See $ComparisonManifest."
        }

        $maxClippedTextNodes = if ($expected.svg.PSObject.Properties.Name -contains 'maxClippedTextNodes') { [int]$expected.svg.maxClippedTextNodes } else { 0 }
        $maxNearEdgeTextNodes = if ($expected.svg.PSObject.Properties.Name -contains 'maxNearEdgeTextNodes') { [int]$expected.svg.maxNearEdgeTextNodes } else { [int]::MaxValue }
        if ($actual.svg.clippedTextNodes -gt $maxClippedTextNodes -or $actual.svg.nearEdgeTextNodes -gt $maxNearEdgeTextNodes) {
            throw "SVG text-edge baseline regressed for $($expected.name): clipped $($actual.svg.clippedTextNodes), near-edge $($actual.svg.nearEdgeTextNodes). See $ComparisonManifest."
        }

        $minTransparentPixels = if ($expected.png.PSObject.Properties.Name -contains 'minTransparentPixels') { [long]$expected.png.minTransparentPixels } else { 0 }
        if ($actual.png.visiblePixels -lt $expected.png.minVisiblePixels -or $actual.png.transparentPixels -lt $minTransparentPixels -or $actual.png.distinctColors -lt $expected.png.minDistinctColors) {
            throw "PNG visibility baseline dropped for $($expected.name): $($actual.png.visiblePixels) visible pixel(s), $($actual.png.transparentPixels) transparent pixel(s), $($actual.png.distinctColors) color(s). See $ComparisonManifest."
        }

        $maxEdgeInkPixels = if ($expected.png.PSObject.Properties.Name -contains 'maxEdgeInkPixels') { [long]$expected.png.maxEdgeInkPixels } else { 0 }
        if ($actual.png.edgeInkPixels -gt $maxEdgeInkPixels) {
            throw "PNG edge-pressure baseline regressed for $($expected.name): $($actual.png.edgeInkPixels) edge-ink pixel(s). See $ComparisonManifest."
        }
    }

    foreach ($actual in $Comparison.charts) {
        if (-not $baselineCharts.ContainsKey($actual.name)) {
            throw "SVG/PNG generated chart is missing from visual baseline: $($actual.name). Update $VisualBaselinePath."
        }
    }
}

function Assert-TopologyVisualCoverage {
    param(
        [Parameter(Mandatory = $true)] [string] $TopologyOutput,
        [Parameter(Mandatory = $true)] $Comparison
    )

    $manifestPath = Join-Path $TopologyOutput 'visual-capability-manifest.json'
    if (-not (Test-Path $manifestPath)) {
        throw "Topology visual coverage manifest was not generated: $manifestPath"
    }

    $manifest = Get-Content -Path $manifestPath -Raw | ConvertFrom-Json
    if ([string]::IsNullOrWhiteSpace([string]$manifest.baselinePolicy) -or [string]$manifest.baselinePolicy -notlike '*visual-baseline.json*') {
        throw "Topology visual coverage manifest must document the shared visual-baseline.json gate. See $manifestPath."
    }

    if ([string]$manifest.baselineScope -ne 'shared-visual-baseline-and-capability-manifest') {
        throw "Topology visual coverage manifest must use the shared numeric baseline and capability-manifest scope. See $manifestPath."
    }

    $artifacts = @($manifest.artifacts)
    if ($artifacts.Count -lt 12) {
        throw "Topology visual coverage generated only $($artifacts.Count) artifact(s); expected at least 12. See $manifestPath."
    }

    $artifactNames = @{}
    foreach ($artifact in $artifacts) {
        $artifactNames[$artifact.name] = $artifact
        foreach ($extension in @('svg', 'html', 'png')) {
            $fileName = [string]$artifact.$extension
            if ([string]::IsNullOrWhiteSpace($fileName)) {
                throw "Topology visual artifact $($artifact.name) is missing a $extension file entry. See $manifestPath."
            }

            $filePath = Join-Path $TopologyOutput $fileName
            if (-not (Test-Path $filePath)) {
                throw "Topology visual artifact file was not generated: $filePath"
            }

            if ($extension -eq 'png' -and (Get-Item $filePath).Length -le 64) {
                throw "Topology visual PNG artifact is unexpectedly small: $filePath"
            }
        }
    }

    $comparisonNames = @{}
    foreach ($chart in $Comparison.charts) {
        $comparisonNames[[string]$chart.name] = $chart
    }

    foreach ($svgFile in Get-ChildItem -Path $TopologyOutput -Filter '*.svg' -File) {
        $name = $svgFile.BaseName
        if (-not (Test-Path (Join-Path $TopologyOutput ($name + '.png')))) {
            continue
        }

        if (-not $comparisonNames.ContainsKey($name)) {
            throw "Topology SVG/PNG pair is missing from the shared visual comparison and numeric baseline: $name. See $manifestPath."
        }
    }

    foreach ($requiredName in @(
        'visual-topology-explorer',
        'visual-replication-mesh-explorer',
        'visual-subnets-site-links-map',
        'visual-nested-user-hierarchy',
        'visual-nested-user-hierarchy-bottom-top',
        'visual-nested-user-hierarchy-left-right',
        'visual-nested-user-hierarchy-right-left',
        'visual-geographic-topology-map',
        'visual-geographic-region-map',
        'visual-site-distribution-map',
        'visual-wan-latency-map'
    )) {
        if (-not $artifactNames.ContainsKey($requiredName)) {
            throw "Topology visual coverage manifest is missing required artifact: $requiredName. See $manifestPath."
        }
    }

    $nestedHierarchySvg = Join-Path $TopologyOutput 'visual-nested-user-hierarchy.svg'
    $nestedHierarchySource = Get-Content -Path $nestedHierarchySvg -Raw
    foreach ($requiredFragment in @(
        'data-layout-mode="Layered"',
        'data-layout-direction="TopToBottom"',
        'data-cfx-meta-hierarchy-route="shared-bus"',
        'data-cfx-meta-hierarchy-route-tier',
        'data-fit-content-to-viewport="true"'
    )) {
        if (-not $nestedHierarchySource.Contains($requiredFragment)) {
            throw "Topology nested hierarchy visual artifact is missing required SVG fragment '$requiredFragment'. See $nestedHierarchySvg."
        }
    }

    $nestedHierarchyLeftRightSvg = Join-Path $TopologyOutput 'visual-nested-user-hierarchy-left-right.svg'
    $nestedHierarchyLeftRightSource = Get-Content -Path $nestedHierarchyLeftRightSvg -Raw
    foreach ($requiredFragment in @(
        'data-layout-mode="Layered"',
        'data-layout-direction="LeftToRight"',
        'data-cfx-meta-hierarchy-route="shared-bus"',
        'data-cfx-meta-hierarchy-route-tier',
        'data-fit-content-to-viewport="true"'
    )) {
        if (-not $nestedHierarchyLeftRightSource.Contains($requiredFragment)) {
            throw "Topology nested left-to-right hierarchy visual artifact is missing required SVG fragment '$requiredFragment'. See $nestedHierarchyLeftRightSvg."
        }
    }

    $nestedHierarchyBottomTopSvg = Join-Path $TopologyOutput 'visual-nested-user-hierarchy-bottom-top.svg'
    $nestedHierarchyBottomTopSource = Get-Content -Path $nestedHierarchyBottomTopSvg -Raw
    foreach ($requiredFragment in @(
        'data-layout-mode="Layered"',
        'data-layout-direction="BottomToTop"',
        'data-cfx-meta-hierarchy-route="shared-bus"',
        'data-cfx-meta-hierarchy-route-tier',
        'data-cfx-meta-hierarchy-route-busy',
        'data-fit-content-to-viewport="true"'
    )) {
        if (-not $nestedHierarchyBottomTopSource.Contains($requiredFragment)) {
            throw "Topology nested bottom-to-top hierarchy visual artifact is missing required SVG fragment '$requiredFragment'. See $nestedHierarchyBottomTopSvg."
        }
    }

    $nestedHierarchyRightLeftSvg = Join-Path $TopologyOutput 'visual-nested-user-hierarchy-right-left.svg'
    $nestedHierarchyRightLeftSource = Get-Content -Path $nestedHierarchyRightLeftSvg -Raw
    foreach ($requiredFragment in @(
        'data-layout-mode="Layered"',
        'data-layout-direction="RightToLeft"',
        'data-cfx-meta-hierarchy-route="shared-bus"',
        'data-cfx-meta-hierarchy-route-tier',
        'data-cfx-meta-hierarchy-route-busx',
        'data-fit-content-to-viewport="true"'
    )) {
        if (-not $nestedHierarchyRightLeftSource.Contains($requiredFragment)) {
            throw "Topology nested right-to-left hierarchy visual artifact is missing required SVG fragment '$requiredFragment'. See $nestedHierarchyRightLeftSvg."
        }
    }

    $geographicSvg = Join-Path $TopologyOutput 'visual-geographic-topology-map.svg'
    $geographicSource = Get-Content -Path $geographicSvg -Raw
    foreach ($requiredFragment in @(
        'data-layout-mode="Geographic"',
        'data-cfx-role="topology-geographic-frame"',
        'data-route-curve="geographic"',
        'data-route-control-x',
        'data-node-longitude',
        'data-node-geo-visible',
        'data-cfx-visual-role="topology-geographic-callout"',
        'data-callout-node-count'
    )) {
        if (-not $geographicSource.Contains($requiredFragment)) {
            throw "Topology geographic visual artifact is missing required SVG fragment '$requiredFragment'. See $geographicSvg."
        }
    }
}

function Assert-PremiumSurfaceCoverage {
    param(
        [Parameter(Mandatory = $true)] [string] $Output,
        [Parameter(Mandatory = $true)] $Comparison
    )

    $manifestPath = Join-Path $Output 'premium-surface-manifest.json'
    if (-not (Test-Path $manifestPath)) {
        throw "Premium host-surface manifest was not generated: $manifestPath"
    }

    $manifest = Get-Content -Path $manifestPath -Raw | ConvertFrom-Json
    $surfaces = @($manifest.surfaces)
    $requiredUseCases = @('desktop-wallpaper', 'social-preview', 'compact-email', 'report-strip', 'transparent-overlay')
    $comparisonNames = @{}
    foreach ($chart in $Comparison.charts) {
        $comparisonNames[[string]$chart.name] = $chart
    }

    $seenUseCases = @{}
    $seenNames = @{}
    foreach ($surface in $surfaces) {
        $useCase = [string]$surface.useCase
        $name = [string]$surface.name
        if ([string]::IsNullOrWhiteSpace($useCase) -or [string]::IsNullOrWhiteSpace($name) -or $seenUseCases.ContainsKey($useCase) -or $seenNames.ContainsKey($name)) {
            throw "Premium host-surface manifest contains a missing or duplicate use case/name. See $manifestPath."
        }

        $seenUseCases[$useCase] = $surface
        $seenNames[$name] = $surface
        if (-not $comparisonNames.ContainsKey($name)) {
            throw "Premium host surface is missing from the shared visual comparison and numeric baseline: $name. See $manifestPath."
        }

        $actual = $comparisonNames[$name]
        if ($actual.svg.width -ne [int]$surface.width -or $actual.svg.height -ne [int]$surface.height) {
            throw "Premium host-surface dimensions changed for $name. Expected $($surface.width)x$($surface.height). See $manifestPath."
        }

        if ($actual.png.scale -lt [int]$surface.minimumPngScale) {
            throw "Premium host-surface PNG density dropped for $name. Expected at least $($surface.minimumPngScale)x. See $manifestPath."
        }

        if ([bool]$surface.requiresTransparency -and $actual.png.transparentPixels -le 0) {
            throw "Premium transparent host surface became opaque: $name. See $manifestPath."
        }

        foreach ($extension in @('svg', 'html', 'png')) {
            $filePath = Join-Path $Output ($name + '.' + $extension)
            if (-not (Test-Path $filePath)) {
                throw "Premium host-surface artifact was not generated: $filePath"
            }
        }
    }

    foreach ($useCase in $requiredUseCases) {
        if (-not $seenUseCases.ContainsKey($useCase)) {
            throw "Premium host-surface manifest is missing required use case: $useCase. See $manifestPath."
        }
    }

    if ([int]$seenUseCases['desktop-wallpaper'].width -ne 1920 -or [int]$seenUseCases['desktop-wallpaper'].height -ne 1080) {
        throw "Desktop-wallpaper contract must remain 1920x1080. See $manifestPath."
    }

    if ([int]$seenUseCases['compact-email'].width -gt 640) {
        throw "Compact-email contract must remain no wider than 640 pixels. See $manifestPath."
    }
}

function Join-ProcessArguments {
    param(
        [Parameter(Mandatory = $true)] [string[]] $Arguments
    )

    $escaped = foreach ($argument in $Arguments) {
        if ($argument -match '^[A-Za-z0-9_./:\\=-]+$') {
            $argument
        } else {
            '"' + ($argument -replace '(\\*)"', '$1$1\"' -replace '(\\+)$', '$1$1') + '"'
        }
    }

    $escaped -join ' '
}

function Invoke-DotNetCommand {
    param(
        [Parameter(Mandatory = $true)] [string[]] $Arguments,
        [Parameter(Mandatory = $true)] [string] $Description,
        [Parameter(Mandatory = $true)] [int] $TimeoutSeconds,
        [switch] $Quiet,
        [switch] $PassThruOutput
    )

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = 'dotnet'
    $startInfo.WorkingDirectory = (Get-Location).ProviderPath
    $startInfo.UseShellExecute = $false
    $captureOutput = $Quiet -or $PassThruOutput
    $startInfo.RedirectStandardOutput = [bool]$captureOutput
    $startInfo.RedirectStandardError = [bool]$captureOutput
    if ($null -ne $startInfo.ArgumentList) {
        foreach ($argument in $Arguments) {
            [void] $startInfo.ArgumentList.Add($argument)
        }
    } else {
        $startInfo.Arguments = Join-ProcessArguments -Arguments $Arguments
    }

    $process = [System.Diagnostics.Process]::Start($startInfo)
    $standardOutput = $null
    $standardError = $null
    if ($captureOutput) {
        $standardOutput = $process.StandardOutput.ReadToEndAsync()
        $standardError = $process.StandardError.ReadToEndAsync()
    }

    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        try {
            $process.Kill($true)
        } catch {
            $process.Kill()
        }

        throw "$Description timed out after $TimeoutSeconds second(s): dotnet $($Arguments -join ' ')"
    }

    if ($process.ExitCode -ne 0) {
        if ($captureOutput) {
            $output = $standardOutput.GetAwaiter().GetResult()
            $errorOutput = $standardError.GetAwaiter().GetResult()
            $tail = (($output, $errorOutput) -join [Environment]::NewLine).Trim()
            if ($tail.Length -gt 0) {
                throw "$Description failed with exit code $($process.ExitCode): $tail"
            }
        }

        throw "$Description failed with exit code $($process.ExitCode)."
    }

    if ($PassThruOutput) {
        return $standardOutput.GetAwaiter().GetResult().Trim()
    }
}

function Invoke-NodeCommand {
    param(
        [Parameter(Mandatory = $true)] [string] $FileName,
        [Parameter(Mandatory = $true)] [string[]] $Arguments,
        [Parameter(Mandatory = $true)] [string] $WorkingDirectory,
        [Parameter(Mandatory = $true)] [string] $Description,
        [Parameter(Mandatory = $true)] [int] $TimeoutSeconds,
        [switch] $Quiet
    )

    $command = Get-Command $FileName -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $command) {
        throw "$Description requires '$FileName' to be available on PATH."
    }

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $command.Source
    $startInfo.WorkingDirectory = $WorkingDirectory
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = [bool]$Quiet
    $startInfo.RedirectStandardError = [bool]$Quiet
    if ($null -ne $startInfo.ArgumentList) {
        foreach ($argument in $Arguments) {
            [void] $startInfo.ArgumentList.Add($argument)
        }
    } else {
        $startInfo.Arguments = Join-ProcessArguments -Arguments $Arguments
    }

    $process = [System.Diagnostics.Process]::Start($startInfo)
    $standardOutput = $null
    $standardError = $null
    if ($Quiet) {
        $standardOutput = $process.StandardOutput.ReadToEndAsync()
        $standardError = $process.StandardError.ReadToEndAsync()
    }

    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        try {
            $process.Kill($true)
        } catch {
            $process.Kill()
        }

        throw "$Description timed out after $TimeoutSeconds second(s): $FileName $($Arguments -join ' ')"
    }

    if ($process.ExitCode -ne 0) {
        if ($Quiet) {
            $output = $standardOutput.GetAwaiter().GetResult()
            $errorOutput = $standardError.GetAwaiter().GetResult()
            $tail = (($output, $errorOutput) -join [Environment]::NewLine).Trim()
            if ($tail.Length -gt 0) {
                throw "$Description failed with exit code $($process.ExitCode): $tail"
            }
        }

        throw "$Description failed with exit code $($process.ExitCode)."
    }
}

function Invoke-MermaidConformance {
    param(
        [Parameter(Mandatory = $true)] [string] $Root,
        [Parameter(Mandatory = $true)] [int] $TimeoutSeconds
    )

    $conformanceRoot = Join-Path $Root 'tests/mermaid-conformance'
    if (-not (Test-Path (Join-Path $conformanceRoot 'package.json'))) {
        throw "Mermaid conformance package was not found: $conformanceRoot"
    }

    Invoke-NodeCommand -FileName 'npm' -Arguments @('ci', '--engine-strict', '--ignore-scripts', '--no-audit', '--no-fund') -WorkingDirectory $conformanceRoot -Description 'Mermaid.js conformance restore' -TimeoutSeconds $TimeoutSeconds -Quiet
    Invoke-NodeCommand -FileName 'node' -Arguments @('validate-mermaid.mjs') -WorkingDirectory $conformanceRoot -Description 'Mermaid.js conformance validation' -TimeoutSeconds $TimeoutSeconds
}

function Get-NativeAotRuntimeIdentifier {
    if ($env:CHARTFORGEX_NATIVE_AOT_RID) {
        return $env:CHARTFORGEX_NATIVE_AOT_RID
    }

    $architecture = [System.Runtime.InteropServices.RuntimeInformation]::ProcessArchitecture
    $architectureRid = switch ($architecture) {
        ([System.Runtime.InteropServices.Architecture]::X64) { 'x64' }
        ([System.Runtime.InteropServices.Architecture]::Arm64) { 'arm64' }
        default {
            throw "Native AOT smoke validation does not support $architecture process architecture."
        }
    }

    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) {
        return "win-$architectureRid"
    }

    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Linux)) {
        $linuxFlavor = 'linux'
        $lddCommand = Get-Command ldd -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
        $lddOutput = ''
        if ($lddCommand) {
            $restoreNativeErrorActionPreference = $false
            $previousNativeErrorActionPreference = $null
            if (Test-Path -LiteralPath Variable:\PSNativeCommandUseErrorActionPreference) {
                $restoreNativeErrorActionPreference = $true
                $previousNativeErrorActionPreference = $PSNativeCommandUseErrorActionPreference
                $PSNativeCommandUseErrorActionPreference = $false
            }

            try {
                $lddOutput = & $lddCommand.Source --version 2>&1 | Out-String
            } finally {
                if ($restoreNativeErrorActionPreference) {
                    $PSNativeCommandUseErrorActionPreference = $previousNativeErrorActionPreference
                }
            }
        }

        $lddReportsMusl = $lddOutput -match 'musl'
        $lddReportsGlibc = $lddOutput -match 'GNU libc|glibc|Free Software Foundation'
        if ($lddReportsMusl -and -not $lddReportsGlibc) {
            $linuxFlavor = 'linux-musl'
        }

        return "$linuxFlavor-$architectureRid"
    }

    if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::OSX)) {
        return "osx-$architectureRid"
    }

    throw "Native AOT smoke validation does not know the runtime identifier for $([System.Runtime.InteropServices.RuntimeInformation]::OSDescription) / $architecture."
}

function Invoke-NativeSmokeExecutable {
    param(
        [Parameter(Mandatory = $true)] [string] $ExecutablePath,
        [Parameter(Mandatory = $true)] [int] $TimeoutSeconds
    )

    if (-not (Test-Path $ExecutablePath)) {
        throw "Native AOT smoke executable was not found: $ExecutablePath"
    }

    $startInfo = [System.Diagnostics.ProcessStartInfo]::new()
    $startInfo.FileName = $ExecutablePath
    $startInfo.WorkingDirectory = Split-Path -Parent $ExecutablePath
    $startInfo.UseShellExecute = $false
    $startInfo.RedirectStandardOutput = $true
    $startInfo.RedirectStandardError = $true
    $process = [System.Diagnostics.Process]::Start($startInfo)
    $standardOutput = $process.StandardOutput.ReadToEndAsync()
    $standardError = $process.StandardError.ReadToEndAsync()

    if (-not $process.WaitForExit($TimeoutSeconds * 1000)) {
        try {
            $process.Kill($true)
        } catch {
            $process.Kill()
        }

        throw "Native AOT smoke executable timed out after $TimeoutSeconds second(s): $ExecutablePath"
    }

    if ($process.ExitCode -ne 0) {
        $output = (($standardOutput.GetAwaiter().GetResult(), $standardError.GetAwaiter().GetResult()) -join [Environment]::NewLine).Trim()
        if ($output.Length -gt 0) {
            throw "Native AOT smoke executable failed with exit code $($process.ExitCode): $output"
        }

        throw "Native AOT smoke executable failed with exit code $($process.ExitCode)."
    }
}

$ErrorActionPreference = 'Stop'
if ($PSVersionTable.PSVersion.Major -ge 7) {
    $PSNativeCommandUseErrorActionPreference = $true
}
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
. (Join-Path $root 'Build/Invoke-RequiredTestContract.ps1')
Push-Location $root
try {
    & (Join-Path $root 'Build/Test-DesignTokenDrift.ps1')
    if ([string]::IsNullOrWhiteSpace($TestDiagnosticsDirectory)) {
        $TestDiagnosticsDirectory = $null
    } else {
        $TestDiagnosticsDirectory = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($TestDiagnosticsDirectory)
    }
    $solution = Join-Path $root 'ChartForgeX.sln'
    $tests = Join-Path $root 'ChartForgeX.Tests/ChartForgeX.Tests.csproj'
    $examples = Join-Path $root 'ChartForgeX.Examples/ChartForgeX.Examples.csproj'
    $aotSmoke = Join-Path $root 'ChartForgeX.AotSmoke/ChartForgeX.AotSmoke.csproj'
    $library = Join-Path $root 'ChartForgeX/ChartForgeX.csproj'
    $visualsLibrary = Join-Path $root 'ChartForgeX.Visuals/ChartForgeX.Visuals.csproj'
    $storiesLibrary = Join-Path $root 'ChartForgeX.Stories/ChartForgeX.Stories.csproj'
    $interactivityLibrary = Join-Path $root 'ChartForgeX.Interactivity/ChartForgeX.Interactivity.csproj'
    $htmlInteractivityLibrary = Join-Path $root 'ChartForgeX.Interactivity.Html/ChartForgeX.Interactivity.Html.csproj'
    $markupLibrary = Join-Path $root 'ChartForgeX.Markup/ChartForgeX.Markup.csproj'
    $mermaidLibrary = Join-Path $root 'ChartForgeX.Mermaid/ChartForgeX.Mermaid.csproj'
    $drawioLibrary = Join-Path $root 'ChartForgeX.Drawio/ChartForgeX.Drawio.csproj'
    $markupMermaidLibrary = Join-Path $root 'ChartForgeX.Markup.Mermaid/ChartForgeX.Markup.Mermaid.csproj'
    if ($SkipExamples -and $UpdateVisualBaseline) {
        throw 'Visual baseline updates require examples to run. Remove -SkipExamples.'
    }
    if ($SkipPack -and $QualifyPackages) {
        throw 'Package qualification requires packing. Remove -SkipPack.'
    }

    # Source structure is a repository quality gate, not a product unit-test contract.
    foreach ($fragment in Get-ChildItem -LiteralPath (Join-Path $root 'ChartForgeX.Interactivity.Html/Assets') -Filter 'graph-explorer*.js' -File) {
        if ([System.IO.File]::ReadAllLines($fragment.FullName).Length -gt 350) {
            throw "Graph runtime source exceeds the 350-line budget: $($fragment.Name)"
        }
    }

    if (-not $SkipTests) {
        # The runtime DOM suites share the locked conformance package's dependencies.
        Invoke-MermaidConformance -Root $root -TimeoutSeconds $PackageConsumerTimeoutSeconds
        Invoke-NodeCommand -FileName 'node' -Arguments @('Build/Test-GraphRuntime.js') -WorkingDirectory $root -Description 'Bundled graph runtime tests' -TimeoutSeconds $PackageConsumerTimeoutSeconds
    }
    Invoke-DotNetCommand -Arguments @('restore', '.\ChartForgeX.sln') -Description 'Solution restore' -TimeoutSeconds $DotNetCommandTimeoutSeconds
    Invoke-DotNetCommand -Arguments @('build', $solution, '-c', $Configuration, '--no-restore') -Description 'Solution build' -TimeoutSeconds $DotNetCommandTimeoutSeconds
    $contractSettings = if ($TestDiagnosticsDirectory) { Join-Path $root 'Build/native-diagnostics.runsettings' } else { $null }
    if (-not $SkipTests) {
        # Explicit expensive rendering contracts retain their own normal command budgets.
        $testArguments = @('test', $tests, '-c', $Configuration, '--no-build', '--no-restore', '--filter', 'Category!=Gallery&Category!=RasterStress&Category!=Performance')
        if (-not [string]::IsNullOrWhiteSpace($TestDiagnosticsDirectory)) {
            New-Item -ItemType Directory -Path $TestDiagnosticsDirectory -Force | Out-Null
            $testArguments += @('--settings', (Join-Path $root 'Build/native-diagnostics.runsettings'),
                '--logger', 'console;verbosity=detailed', '--logger', 'trx;LogFileName=native.trx',
                '--results-directory', $TestDiagnosticsDirectory,
                '--diag', (Join-Path $TestDiagnosticsDirectory 'native.vstest.log'))
        }
        Invoke-DotNetCommand -Arguments $testArguments -Description 'Test run' -TimeoutSeconds $DotNetCommandTimeoutSeconds

        Write-Host 'Running required raster-stress contracts.'
        $rasterContractRoot = if ($TestDiagnosticsDirectory) { Join-Path $TestDiagnosticsDirectory 'raster-stress' } else { Join-Path $root "ChartForgeX.Tests/bin/$Configuration/net10.0/raster-stress-contracts" }
        Invoke-RequiredTestContract -Name 'raster-stress' -Project $tests -Configuration $Configuration `
            -Filter 'Category=RasterStress' -RequiredTestName 'ChartForgeX.Tests.SvgRasterStrokePaintTests.TiledSvgStrokeRetainsItsTransformedGradientFrame' `
            -RequiredCaseCount 2 -ReportRoot $rasterContractRoot -TimeoutSeconds $DotNetCommandTimeoutSeconds -DiagnosticsSettingsPath $contractSettings
    }

    if (-not $SkipAot) {
        $nativeAotRid = Get-NativeAotRuntimeIdentifier
        Invoke-DotNetCommand -Arguments @('publish', $aotSmoke, '-c', $Configuration, '-r', $nativeAotRid, '--self-contained', 'true') -Description 'Native AOT smoke publish' -TimeoutSeconds $DotNetCommandTimeoutSeconds
        $nativeAotExecutableName = if ([System.Runtime.InteropServices.RuntimeInformation]::IsOSPlatform([System.Runtime.InteropServices.OSPlatform]::Windows)) { 'ChartForgeX.AotSmoke.exe' } else { 'ChartForgeX.AotSmoke' }
        $nativeAotPublishDirectory = Invoke-DotNetCommand -Arguments @('msbuild', $aotSmoke, '-nologo', '-getProperty:PublishDir', "-p:Configuration=$Configuration", "-p:RuntimeIdentifier=$nativeAotRid", '-p:SelfContained=true') -Description 'Native AOT publish-directory evaluation' -TimeoutSeconds $DotNetCommandTimeoutSeconds -Quiet -PassThruOutput
        if (-not [IO.Path]::IsPathRooted($nativeAotPublishDirectory)) {
            $nativeAotPublishDirectory = Join-Path (Split-Path -Parent $aotSmoke) $nativeAotPublishDirectory
        }
        $nativeAotExecutable = Join-Path $nativeAotPublishDirectory $nativeAotExecutableName
        Invoke-NativeSmokeExecutable -ExecutablePath $nativeAotExecutable -TimeoutSeconds $PackageConsumerTimeoutSeconds
    }

    if (-not $SkipExamples) {
        $exampleOutput = if ($ExamplesOutput) { [System.IO.Path]::GetFullPath($ExamplesOutput) } else { Join-Path $root "ChartForgeX.Examples/bin/$Configuration/net10.0/output" }
        Invoke-DotNetCommand -Arguments @('run', '--project', $examples, '-c', $Configuration, '--no-build', '--', '--output', $exampleOutput) -Description 'Example generation' -TimeoutSeconds $DotNetCommandTimeoutSeconds
        $comparisonManifest = Join-Path $exampleOutput 'svg-png-comparison.json'
        if (-not (Test-Path $comparisonManifest)) {
            throw "SVG/PNG comparison manifest was not generated: $comparisonManifest"
        }

        $comparison = Get-Content -Path $comparisonManifest -Raw | ConvertFrom-Json
        Assert-VisualComparisonHealth -Comparison $comparison -ComparisonManifest $comparisonManifest
        $visualBaselinePath = Join-Path $root "ChartForgeX.Examples/visual-baseline.json"
        if ($UpdateVisualBaseline) {
            Update-VisualBaseline -Comparison $comparison -VisualBaselinePath $visualBaselinePath
        }

        Assert-VisualBaseline -Comparison $comparison -VisualBaselinePath $visualBaselinePath -ComparisonManifest $comparisonManifest
        $topologyOutput = Join-Path $exampleOutput 'topology-demo'
        Assert-TopologyVisualCoverage -TopologyOutput $topologyOutput -Comparison $comparison
        Assert-PremiumSurfaceCoverage -Output $exampleOutput -Comparison $comparison

        Write-Host 'Running generated-gallery contracts.'
        $galleryContractRoot = if ($TestDiagnosticsDirectory) { Join-Path $TestDiagnosticsDirectory 'gallery' } else { $exampleOutput.TrimEnd([char[]]@('/', '\')) + '-contracts' }
        $fontContract = 'ChartForgeX.Tests.MermaidGalleryTypographyTests.PublishedSamplesRetainDefaultGeometryAndAuthoredFontsWhenHostFallbackFacesChange'
        Invoke-RequiredTestContract -Name 'gallery' -Project $tests -Configuration $Configuration `
            -Filter 'Category=Gallery' -RequiredTestName $fontContract -RequiredCaseCount 1 `
            -ReportRoot $galleryContractRoot -TimeoutSeconds $DotNetCommandTimeoutSeconds -DiagnosticsSettingsPath $contractSettings
    }

    if (-not $SkipPack) {
        $packageRoot = if ($PackageOutput) { [System.IO.Path]::GetFullPath($PackageOutput) } else { Join-Path $root "artifacts/packages/$Configuration" }
        New-Item -ItemType Directory -Path $packageRoot -Force | Out-Null

        $packageProjects = @(
            [ordered]@{ Id = 'ChartForgeX'; Project = $library; Assembly = 'ChartForgeX'; Nuspec = 'ChartForgeX.nuspec'; DependencyIds = @(); RequiresDependencyFreeNuspec = $true },
            [ordered]@{ Id = 'ChartForgeX.Visuals'; Project = $visualsLibrary; Assembly = 'ChartForgeX.Visuals'; Nuspec = 'ChartForgeX.Visuals.nuspec'; DependencyIds = @('ChartForgeX'); RequiresDependencyFreeNuspec = $false },
            [ordered]@{ Id = 'ChartForgeX.Stories'; Project = $storiesLibrary; Assembly = 'ChartForgeX.Stories'; Nuspec = 'ChartForgeX.Stories.nuspec'; DependencyIds = @('ChartForgeX'); RequiresDependencyFreeNuspec = $false },
            [ordered]@{ Id = 'ChartForgeX.Interactivity'; Project = $interactivityLibrary; Assembly = 'ChartForgeX.Interactivity'; Nuspec = 'ChartForgeX.Interactivity.nuspec'; DependencyIds = @(); RequiresDependencyFreeNuspec = $true },
            [ordered]@{ Id = 'ChartForgeX.Interactivity.Html'; Project = $htmlInteractivityLibrary; Assembly = 'ChartForgeX.Interactivity.Html'; Nuspec = 'ChartForgeX.Interactivity.Html.nuspec'; DependencyIds = @('ChartForgeX', 'ChartForgeX.Interactivity'); RequiresDependencyFreeNuspec = $false },
            [ordered]@{ Id = 'ChartForgeX.Markup'; Project = $markupLibrary; Assembly = 'ChartForgeX.Markup'; Nuspec = 'ChartForgeX.Markup.nuspec'; DependencyIds = @('ChartForgeX', 'ChartForgeX.Visuals'); RequiresDependencyFreeNuspec = $false },
            [ordered]@{ Id = 'ChartForgeX.Mermaid'; Project = $mermaidLibrary; Assembly = 'ChartForgeX.Mermaid'; Nuspec = 'ChartForgeX.Mermaid.nuspec'; DependencyIds = @('ChartForgeX'); RequiresDependencyFreeNuspec = $false },
            [ordered]@{ Id = 'ChartForgeX.Drawio'; Project = $drawioLibrary; Assembly = 'ChartForgeX.Drawio'; Nuspec = 'ChartForgeX.Drawio.nuspec'; DependencyIds = @('ChartForgeX'); RequiresDependencyFreeNuspec = $false; Frameworks = @('net472', 'netstandard2.0', 'net8.0', 'net10.0') },
            [ordered]@{ Id = 'ChartForgeX.Markup.Mermaid'; Project = $markupMermaidLibrary; Assembly = 'ChartForgeX.Markup.Mermaid'; Nuspec = 'ChartForgeX.Markup.Mermaid.nuspec'; DependencyIds = @('ChartForgeX.Markup', 'ChartForgeX.Mermaid'); RequiresDependencyFreeNuspec = $false }
        )

        foreach ($packageProject in $packageProjects) {
            $packageVersion = Invoke-DotNetCommand -Arguments @('msbuild', $packageProject.Project, '-nologo', '-getProperty:PackageVersion', "-p:Configuration=$Configuration") -Description "$($packageProject.Id) package-version evaluation" -TimeoutSeconds $DotNetCommandTimeoutSeconds -Quiet -PassThruOutput
            if ([string]::IsNullOrWhiteSpace($packageVersion)) {
                throw "Package version is missing for $($packageProject.Project)."
            }
            $packageProject.Version = $packageVersion.Trim()
            Invoke-DotNetCommand -Arguments @('pack', $packageProject.Project, '-c', $Configuration, '--no-build', '--output', $packageRoot) -Description "$($packageProject.Id) package creation" -TimeoutSeconds $DotNetCommandTimeoutSeconds
        }

        # The CLI uses a .NET tool payload instead of the library and symbol contract below.
        $markupCliProject = Join-Path $root 'ChartForgeX.Markup.Cli/ChartForgeX.Markup.Cli.csproj'
        $markupCliVersion = Invoke-DotNetCommand -Arguments @('msbuild', $markupCliProject, '-nologo', '-getProperty:PackageVersion', "-p:Configuration=$Configuration") -Description 'ChartForgeX.Markup.Cli package-version evaluation' -TimeoutSeconds $DotNetCommandTimeoutSeconds -Quiet -PassThruOutput
        if ([string]::IsNullOrWhiteSpace($markupCliVersion)) {
            throw "Package version is missing for $markupCliProject."
        }
        $markupCliVersion = $markupCliVersion.Trim()
        Invoke-DotNetCommand -Arguments @('pack', $markupCliProject, '-c', $Configuration, '--no-build', '--output', $packageRoot) -Description 'ChartForgeX.Markup.Cli package creation' -TimeoutSeconds $DotNetCommandTimeoutSeconds
        Get-Item -LiteralPath (Join-Path $packageRoot "ChartForgeX.Markup.Cli.$markupCliVersion.nupkg") -ErrorAction Stop | Out-Null

        $packages = @($packageProjects | ForEach-Object { Get-Item -LiteralPath (Join-Path $packageRoot "$($_.Id).$($_.Version).nupkg") -ErrorAction Stop })
        if ($packages.Count -ne $packageProjects.Count) {
            throw "Expected $($packageProjects.Count) packages, found $($packages.Count)."
        }
        $symbolsPackages = @($packageProjects | ForEach-Object { Get-Item -LiteralPath (Join-Path $packageRoot "$($_.Id).$($_.Version).snupkg") -ErrorAction Stop })
        if ($symbolsPackages.Count -ne $packageProjects.Count) {
            throw "Expected $($packageProjects.Count) symbol packages, found $($symbolsPackages.Count)."
        }

        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $htmlPackageVersion = $null
        $mermaidPackageVersion = $null
        $markupMermaidPackageVersion = $null
        foreach ($packageProject in $packageProjects) {
            $packageVersion = $packageProject.Version
            $package = Get-Item (Join-Path $packageRoot "$($packageProject.Id).$packageVersion.nupkg")
            $symbolsPackage = Get-Item (Join-Path $packageRoot "$($packageProject.Id).$packageVersion.snupkg")
            if (-not $package) {
                throw "Package was not created for $($packageProject.Id)."
            }
            if (-not $symbolsPackage) {
                throw "Symbol package was not created for $($packageProject.Id)."
            }

            $archive = [System.IO.Compression.ZipFile]::OpenRead($package.FullName)
            try {
                $nuspecEntry = $archive.Entries | Where-Object { $_.FullName -eq $packageProject.Nuspec } | Select-Object -First 1
                if (-not $nuspecEntry) {
                    throw "Package is missing $($packageProject.Nuspec)."
                }
                foreach ($requiredEntry in @('README.md')) {
                    if (-not ($archive.Entries | Where-Object { $_.FullName -eq $requiredEntry } | Select-Object -First 1)) {
                        throw "$($packageProject.Id) package is missing $requiredEntry."
                    }
                }
                $frameworks = if ($packageProject.Contains('Frameworks')) { $packageProject.Frameworks } else { @('net472', 'netstandard2.0', 'net10.0') }
                foreach ($framework in $frameworks) {
                    foreach ($extension in @('dll', 'xml')) {
                        $requiredEntry = "lib/$framework/$($packageProject.Assembly).$extension"
                        if (-not ($archive.Entries | Where-Object { $_.FullName -eq $requiredEntry } | Select-Object -First 1)) {
                            throw "$($packageProject.Id) package is missing $requiredEntry."
                        }
                    }
                }

                $reader = [System.IO.StreamReader]::new($nuspecEntry.Open())
                try {
                    $nuspec = $reader.ReadToEnd()
                } finally {
                    $reader.Dispose()
                }

                if ($packageProject.RequiresDependencyFreeNuspec -and $nuspec -match '<dependency\s') {
                    throw "$($packageProject.Id) package must not contain runtime NuGet dependencies."
                }
                foreach ($dependencyId in $packageProject.DependencyIds) {
                    if ($nuspec -notmatch ('<dependency\s+id="' + [Regex]::Escape($dependencyId) + '"')) {
                        throw "$($packageProject.Id) package is missing dependency on $dependencyId."
                    }
                }
                [xml] $dependencyDocument = $nuspec
                foreach ($group in $dependencyDocument.SelectNodes("//*[local-name()='dependencies']/*[local-name()='group']")) {
                    $actualIds = @($group.SelectNodes("*[local-name()='dependency']") | ForEach-Object { $_.GetAttribute('id') } | Sort-Object)
                    $expectedIds = @($packageProject.DependencyIds | Sort-Object)
                    if (($actualIds -join ',') -ne ($expectedIds -join ',')) {
                        throw "$($packageProject.Id) has unexpected dependencies for $($group.GetAttribute('targetFramework')): $($actualIds -join ', ')."
                    }
                }
            } finally {
                $archive.Dispose()
            }

            if ($packageProject.Id -eq 'ChartForgeX.Interactivity.Html') {
                $htmlPackageVersion = $packageVersion
            }
            if ($packageProject.Id -eq 'ChartForgeX.Mermaid') {
                $mermaidPackageVersion = $packageVersion
            }
            if ($packageProject.Id -eq 'ChartForgeX.Markup.Mermaid') {
                $markupMermaidPackageVersion = $packageVersion
            }
        }

        if ($QualifyPackages) {
            & (Join-Path $root 'Build/Test-PackageQualification.ps1') -PackageRoot $packageRoot
        } else {
            $consumerRoot = Join-Path ([System.IO.Path]::GetTempPath()) "ChartForgeX-package-consumer-$([Guid]::NewGuid().ToString('N'))"
            $consumerPackageCache = Join-Path $consumerRoot '.nuget-packages'
            $consumerSucceeded = $false
            try {
                New-Item -ItemType Directory -Path $consumerRoot | Out-Null
                $consumerFeed = Join-Path $consumerRoot 'packages'
                New-Item -ItemType Directory -Path $consumerFeed | Out-Null
                $packages | Copy-Item -Destination $consumerFeed
                Push-Location $consumerRoot
                try {
                    @'
    <Project Sdk="Microsoft.NET.Sdk">
      <PropertyGroup>
        <OutputType>Exe</OutputType>
        <TargetFramework>net10.0</TargetFramework>
        <ImplicitUsings>enable</ImplicitUsings>
        <Nullable>enable</Nullable>
        <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
      </PropertyGroup>
      <ItemGroup>
        <None Update="Fonts/*" CopyToOutputDirectory="PreserveNewest" />
      </ItemGroup>
    </Project>
'@ | Set-Content -Path (Join-Path $consumerRoot 'PackageConsumer.csproj') -Encoding UTF8
                    @"
    <configuration>
      <config>
        <add key="globalPackagesFolder" value="$consumerPackageCache" />
      </config>
      <packageSources>
        <clear />
        <add key="local-chartforgex" value="$consumerFeed" />
        <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
      </packageSources>
      <fallbackPackageFolders><clear /></fallbackPackageFolders>
      <packageSourceMapping>
        <clear />
        <packageSource key="local-chartforgex">
          <package pattern="ChartForgeX" />
          <package pattern="ChartForgeX.*" />
        </packageSource>
        <packageSource key="nuget.org">
          <package pattern="Microsoft.*" />
          <package pattern="NETStandard.Library*" />
          <package pattern="runtime.*" />
          <package pattern="System.*" />
        </packageSource>
      </packageSourceMapping>
    </configuration>
"@ | Set-Content -Path (Join-Path $consumerRoot 'NuGet.config') -Encoding UTF8
                    Invoke-DotNetCommand -Arguments @('add', 'package', 'ChartForgeX.Interactivity.Html', '--version', $htmlPackageVersion, '--package-directory', $consumerPackageCache) -Description 'Package consumer dependency restore' -TimeoutSeconds $DotNetCommandTimeoutSeconds -Quiet
                    Invoke-DotNetCommand -Arguments @('add', 'package', 'ChartForgeX.Mermaid', '--version', $mermaidPackageVersion, '--package-directory', $consumerPackageCache) -Description 'Mermaid package consumer dependency restore' -TimeoutSeconds $DotNetCommandTimeoutSeconds -Quiet
                    Invoke-DotNetCommand -Arguments @('add', 'package', 'ChartForgeX.Markup.Mermaid', '--version', $markupMermaidPackageVersion, '--package-directory', $consumerPackageCache) -Description 'Mermaid markup package consumer dependency restore' -TimeoutSeconds $DotNetCommandTimeoutSeconds -Quiet
                    Get-ChildItem -LiteralPath (Join-Path $root 'Build/PackageConsumers/Adapters') -Filter '*.cs' -File | Copy-Item -Destination $consumerRoot
                    Copy-Item -LiteralPath (Join-Path $root 'Build/PackageConsumers/PackageAssertions.cs') -Destination $consumerRoot
                    $consumerFonts = Join-Path $consumerRoot 'Fonts'
                    New-Item -ItemType Directory -Path $consumerFonts | Out-Null
                    foreach ($fontName in @('Carlito-Regular.ttf', 'Carlito-Bold.ttf', 'OFL.txt')) {
                        Copy-Item -LiteralPath (Join-Path $root "ChartForgeX.Examples/Fixtures/Fonts/Carlito/$fontName") -Destination $consumerFonts
                    }
                    # The quick consumer runs the same adapter contracts; retain their declared source fixtures.
                    $adapterSourceRoot = Join-Path $root 'Build/PackageConsumers/Adapters'
                    [xml] $adapterProject = Get-Content -LiteralPath (Join-Path $adapterSourceRoot 'AdaptersPackageProbe.csproj') -Raw
                    $consumerProjectPath = Join-Path $consumerRoot 'PackageConsumer.csproj'
                    [xml] $consumerProject = Get-Content -LiteralPath $consumerProjectPath -Raw
                    $resourceItems = $consumerProject.CreateElement('ItemGroup')
                    foreach ($resourceItem in $adapterProject.SelectNodes('//EmbeddedResource')) {
                        Copy-Item -LiteralPath (Join-Path $adapterSourceRoot $resourceItem.GetAttribute('Include')) -Destination $consumerRoot
                        [void] $resourceItems.AppendChild($consumerProject.ImportNode($resourceItem, $true))
                    }
                    [void] $consumerProject.Project.AppendChild($resourceItems)
                    $consumerProject.Save($consumerProjectPath)
                    Invoke-DotNetCommand -Arguments @('run', '-c', 'Release', '--no-restore') -Description 'Package consumer validation' -TimeoutSeconds $PackageConsumerTimeoutSeconds -Quiet
                    $consumerSucceeded = $true
                } finally {
                    Pop-Location
                }
            } finally {
                try {
                    if (Test-Path -LiteralPath $consumerRoot) {
                        $cleanupRoot = [IO.Path]::GetFullPath($consumerRoot)
                        $tempPrefix = [IO.Path]::GetFullPath([IO.Path]::GetTempPath()).TrimEnd([IO.Path]::DirectorySeparatorChar) + [IO.Path]::DirectorySeparatorChar
                        if (-not $cleanupRoot.StartsWith($tempPrefix, [StringComparison]::OrdinalIgnoreCase)) { throw 'Package consumer cleanup target is outside the selected temporary root.' }
                        $linked = (@(Get-Item -LiteralPath $cleanupRoot) + @(Get-ChildItem -LiteralPath $cleanupRoot -Recurse -Force)) | Where-Object { $_.Attributes -band [IO.FileAttributes]::ReparsePoint }
                        if ($linked) { throw 'Package consumer cleanup target contains a linked path.' }
                        # Unix marks NuGet's dot-prefixed metadata as hidden. This is only the fresh, guarded cache above.
                        Remove-Item -LiteralPath $cleanupRoot -Recurse -Force:([IO.Path]::DirectorySeparatorChar -ne '\') -ErrorAction Stop
                    }
                } catch {
                    if ($consumerSucceeded) { throw }
                    Write-Warning "Package consumer cleanup failed at $consumerRoot; preserving the original validation error: $($_.Exception.Message)"
                }
            }
        }
    }
} finally {
    Pop-Location
}
