#requires -Version 7.0
param(
    [Parameter(Mandatory)]
    [string] $DesktopArchive,
    [Parameter(Mandatory)]
    [string] $OutputRoot,
    [string] $CorpusRoot,
    [string[]] $CorpusManifest,
    [string] $BuildRoot
)

$ErrorActionPreference = 'Stop'
if (!$IsWindows) { throw 'This lane uses the pinned Windows Desktop archive.' }
$repository = [IO.Path]::GetFullPath((Join-Path $PSScriptRoot '../..'))
$desktopVersion = '32.7.4'
$archiveUrl = 'https://github.com/jgraph/drawio-desktop/releases/download/v32.7.4/draw.io-32.7.4-windows.zip'
$archiveHash = '0D29E3481BFCF933ED6D297E561B32B427BF6C91AAF3AB3FDFC2929E50F0A318'
$exeHash = '8E22335BAD5BEF60105AB16DFE43469F08E3F6C78000AC3F27310C01C4645DCE'

function Get-ScratchPath([string] $Path, [string] $Parameter) {
    if (![IO.Path]::IsPathFullyQualified($Path)) { throw "$Parameter must be an absolute task-owned path." }
    $resolved = [IO.Path]::GetFullPath($Path)
    $relative = [IO.Path]::GetRelativePath($repository, $resolved)
    if (![IO.Path]::IsPathFullyQualified($relative) -and $relative -notmatch '^\.\.(?:[\\/]|$)') {
        throw "$Parameter must be outside the repository."
    }
    $resolved
}
$output = Get-ScratchPath $OutputRoot 'OutputRoot'
if (Test-Path -LiteralPath $output) { throw "Use a fresh output directory: $output" }
$archive = (Resolve-Path -LiteralPath $DesktopArchive).Path

$sourcePaths = @('ChartForgeX', 'ChartForgeX.Drawio', 'Build/Drawio',
    'Directory.Build.props', 'Directory.Build.targets', 'global.json')
function Get-ProducerFingerprint {
    $head = (& git -C $repository rev-parse HEAD).Trim()
    if ($LASTEXITCODE) { throw 'Could not identify the producer checkout.' }
    $changed = @(& git -C $repository -c core.quotepath=false diff --name-only --no-renames HEAD -- @sourcePaths)
    if ($LASTEXITCODE) { throw 'Could not read the changed producer paths.' }
    $changed += @(& git -C $repository -c core.quotepath=false ls-files --others --exclude-standard -- @sourcePaths)
    if ($LASTEXITCODE) { throw 'Could not read the untracked producer paths.' }
    $files = foreach ($path in ($changed | Sort-Object -Unique -CaseSensitive)) {
        $file = Join-Path $repository $path
        $digest = if (Test-Path -LiteralPath $file -PathType Leaf) {
            (Get-FileHash -LiteralPath $file -Algorithm SHA256).Hash
        } else { 'deleted' }
        "$path $digest"
    }
    [ordered]@{ revision = $head; changedFiles = @($files) }
}

function Copy-Input([string] $Path, [string] $Manifest, [string] $Destination, [int] $Number) {
    $original = [IO.Path]::GetFullPath($Path, (Split-Path -Parent $Manifest))
    $copy = Join-Path $Destination "$Number-$([IO.Path]::GetFileName($original))"
    Copy-Item -LiteralPath $original -Destination $copy
    @{
        number = $Number
        original = $original
        source = $copy
        sha256 = (Get-FileHash -LiteralPath $copy -Algorithm SHA256).Hash
    }
}

function Assert-InputHash($Source, [string] $Expected) {
    if ($Expected -notmatch '^[a-f0-9]{64}$' -or $Source.sha256 -ne $Expected) {
        throw "Expected SHA-256 $Expected for $($Source.original). Actual $($Source.sha256)."
    }
}

function Read-CaseManifest([string] $Path) {
    $file = (Resolve-Path -LiteralPath $Path).Path
    $data = Get-Content -LiteralPath $file -Raw | ConvertFrom-Json -AsHashtable
    if ($data.cases -isnot [array] -or $data.cases.Length -eq 0) {
        throw "Expected a nonempty cases array in $file"
    }
    @{ path = $file; rows = $data.cases }
}

function Export-Desktop([string] $InputFile, [string] $Destination, [string] $Format, [string[]] $Options) {
    if (!(Test-Path -LiteralPath $InputFile -PathType Leaf)) { throw "Missing input: $InputFile" }
    Invoke-Desktop "$Destination" (@('-x', '-f', $Format, '-o', $Destination, '--timeout', '45') + $Options + @($InputFile))
    if (!(Test-Path -LiteralPath $Destination -PathType Leaf)) { throw "Missing Desktop output: $Destination" }
}

function Invoke-Desktop([string] $LogPrefix, [string[]] $Arguments) {
    $start = [Diagnostics.ProcessStartInfo]::new($desktop)
    $start.WorkingDirectory = Split-Path -Parent $desktop
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.Environment['DRAWIO_DISABLE_UPDATE'] = 'true'
    $start.Environment['TEMP'] = $temp
    $start.Environment['TMP'] = $temp
    $offlineArguments = @("--user-data-dir=$profile", '--disable-update', '--disable-acceleration',
        '--disable-background-networking', '--proxy-server=http://127.0.0.1:9', '--proxy-bypass-list=<-loopback>')
    foreach ($argument in ($offlineArguments + $Arguments)) { $start.ArgumentList.Add($argument) }
    $process = [Diagnostics.Process]::Start($start)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        $completed = $process.WaitForExit(65000)
        if (!$completed -and !$process.HasExited) { $process.Kill($true) }
        $process.WaitForExit()
        $stdout.GetAwaiter().GetResult() | Set-Content -LiteralPath "$LogPrefix.stdout.log" -NoNewline
        $stderr.GetAwaiter().GetResult() | Set-Content -LiteralPath "$LogPrefix.stderr.log" -NoNewline
        if (!$completed -or $process.ExitCode -ne 0) { throw "Desktop command failed or timed out. See $LogPrefix.stderr.log" }
    } finally { $process.Dispose() }
}

function Capture([string] $InputFile, [string] $Destination, [string] $Format, [string[]] $Options) {
    try {
        Export-Desktop $InputFile $Destination $Format $Options
    } catch {
        $captureErrors.Add($_.Exception.Message)
    }
}

$null = New-Item -ItemType Directory -Path $output
$editor = Join-Path $output 'editor'
$profile = Join-Path $output 'desktop-profile'
$temp = Join-Path $output 'temp'
$artifacts = if ($BuildRoot) { Get-ScratchPath $BuildRoot 'BuildRoot' } else { Join-Path $output 'build' }
$null = New-Item -ItemType Directory -Path $profile, $temp
$caseSets = @(
    Read-CaseManifest (Join-Path $PSScriptRoot 'cases.json')
    if ($CorpusRoot) {
        $localCorpus = (Resolve-Path -LiteralPath $CorpusRoot).Path
        $pinnedManifest = Join-Path $repository 'tests/drawio-conformance/upstream.json'
        $pin = Get-Content -LiteralPath $pinnedManifest -Raw | ConvertFrom-Json -AsHashtable
        $rows = foreach ($source in $pin.sources) {
            @{
                name = [IO.Path]::GetFileNameWithoutExtension($source.file)
                source = Join-Path $localCorpus $source.file
                sha256 = $source.sha256
                expectedPages = $source.pages
                previewPage = 1
                provenance = @{ url = $source.source; revision = $pin.revision; license = $pin.license }
            }
        }
        @{ path = $pinnedManifest; rows = @($rows) }
    }
    foreach ($manifest in $CorpusManifest) { Read-CaseManifest $manifest }
)

$caseNames = [Collections.Generic.HashSet[string]]::new([StringComparer]::OrdinalIgnoreCase)
$cases = @(foreach ($set in $caseSets) {
    foreach ($case in $set.rows) {
        if ($case.name -notmatch '^[a-z0-9][a-z0-9-]*$' -or !$caseNames.Add($case.name)) {
            throw "Cases must have unique names containing only letters, digits and hyphens: $($case.name)"
        }
        $directory = Join-Path $output $case.name
        $incoming = Join-Path $directory 'incoming'
        $null = New-Item -ItemType Directory -Path $incoming
        $source = Copy-Input $case.source $set.path $incoming 0
        if ($case.Contains('sha256')) { Assert-InputHash $source $case.sha256 }
        $number = 0
        $inputs = @(foreach ($inputFile in $case.inputs) {
            $number++
            Copy-Input $inputFile $set.path $incoming $number
        })
        $libraryDirectory = Join-Path $directory 'libraries'
        $libraryNumber = 0
        $libraries = @(foreach ($library in $case.stencilLibraries) {
            if ($libraryNumber -eq 0) { $null = New-Item -ItemType Directory -Path $libraryDirectory }
            $libraryNumber++
            $copy = Copy-Input $library.source $set.path $libraryDirectory $libraryNumber
            Assert-InputHash $copy $library.sha256
            $copy.prefix = $library.prefix
            $copy.provenance = $library.provenance
            $copy
        })
        $pages = @($case.pages | Where-Object { $null -ne $_ })
        if (@($pages | Where-Object { $_.number -isnot [long] -or $_.number -lt 1 }).Count -ne 0) {
            throw "Controlled page numbers must be positive integers: $($case.name)"
        }
        $record = [ordered]@{
            name = $case.name
            directory = $directory
            source = $source.source
            original = $source.original
            sha256 = $source.sha256
            provenance = $case.provenance
            inputs = $inputs
            stencilLibraries = $libraries
            pages = @($pages)
            expectedPages = @($case.expectedPages | Where-Object { $null -ne $_ })
        }
        if ($case.Contains('previewPage')) { $record.previewPage = $case.previewPage }
        $record
    }
})

$producer = Get-ProducerFingerprint
$plan = [ordered]@{
    desktop = [ordered]@{ version = $desktopVersion; url = $archiveUrl; archiveSha256 = $archiveHash; executableSha256 = $exeHash }
    producer = $producer
    cases = $cases
}
$planFile = Join-Path $output 'plan.json'
$plan | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $planFile

$archiveStream = [IO.File]::Open($archive, 'Open', 'Read', 'Read')
try {
    if ((Get-FileHash -InputStream $archiveStream -Algorithm SHA256).Hash -cne $archiveHash) {
        throw "Expected the official draw.io Desktop $desktopVersion Windows ZIP (SHA-256 $archiveHash)."
    }
    $archiveStream.Position = 0
    $zip = [IO.Compression.ZipArchive]::new($archiveStream, 'Read', $true)
    try { [IO.Compression.ZipFileExtensions]::ExtractToDirectory($zip, $editor) } finally { $zip.Dispose() }
} finally { $archiveStream.Dispose() }
$desktop = Join-Path $editor 'draw.io.exe'
if ((Get-FileHash -LiteralPath $desktop -Algorithm SHA256).Hash -cne $exeHash) { throw 'Desktop executable hash mismatch.' }
Invoke-Desktop (Join-Path $output 'desktop-version') @('--version')
if ((Get-Content -LiteralPath (Join-Path $output 'desktop-version.stdout.log') -Raw).Trim() -ne $desktopVersion) {
    throw 'Desktop reported an unexpected version.'
}

$localSource = & dotnet nuget locals global-packages --list --force-english-output
if ($LASTEXITCODE -or $localSource -notmatch '^global-packages: (.+)$') { throw 'Could not identify the local NuGet cache.' }
$packageCache = $Matches[1].Trim()
$project = Join-Path $PSScriptRoot 'DrawioDesktopProbe.csproj'
$buildArgs = @('build', $project, '-c', 'Release', '--artifacts-path', $artifacts, "-p:RestoreSources=$packageCache",
    '-p:NuGetAudit=false', '-p:UseSharedCompilation=false', '-nr:false', '-m:1', '--nologo')
& dotnet @buildArgs
if ($LASTEXITCODE) { throw 'Could not build the ChartForgeX probe using cached packages.' }
$assembly = @(
    Get-ChildItem -LiteralPath (Join-Path $artifacts 'bin/DrawioDesktopProbe') -Filter 'DrawioDesktopProbe.dll' -File -Recurse
)
if ($assembly.Count -ne 1) { throw 'Expected one compiled ChartForgeX probe.' }
& dotnet $assembly[0].FullName $planFile
if ($LASTEXITCODE) { throw 'The ChartForgeX probe failed to run.' }

$visualOptions = @('--theme', 'light', '-s', '1', '-b', '0', '--size', 'diagram')
foreach ($case in $cases) {
    $dir = $case.directory
    $captureErrors = [Collections.Generic.List[string]]::new()
    Capture $case.source (Join-Path $dir 'reference.xml') 'xml' @('-u')
    Capture (Join-Path $dir 'native.drawio') (Join-Path $dir 'reopened-native.xml') 'xml' @('-u')
    Capture (Join-Path $dir 'editable.drawio.svg') (Join-Path $dir 'reopened-svg.xml') 'xml' @('-u')
    Capture (Join-Path $dir 'editable.drawio.png') (Join-Path $dir 'reopened-png.xml') 'xml' @('-u')
    foreach ($alternative in $case.inputs) {
        $number = $alternative.number
        Capture $alternative.source (Join-Path $dir "input-$number-reference.xml") 'xml' @('-u')
        Capture (Join-Path $dir "input-$number-saved.drawio") (Join-Path $dir "input-$number-reopened.xml") 'xml' @('-u')
    }
    foreach ($page in $case.pages) {
        $number = $page.number
        $options = $visualOptions + @('-p', "$number")
        Capture $case.source (Join-Path $dir "desktop-$number.svg") 'svg' ($options + @('--embed-svg-fonts', 'false'))
        Capture $case.source (Join-Path $dir "desktop-$number.png") 'png' $options
    }
    ConvertTo-Json -InputObject ($captureErrors.ToArray()) | Set-Content -LiteralPath (Join-Path $dir 'desktop-errors.json')
}
$plan.producerAfter = Get-ProducerFingerprint
$plan | ConvertTo-Json -Depth 20 | Set-Content -LiteralPath $planFile
& python -B (Join-Path $PSScriptRoot 'verify.py') $planFile
if ($LASTEXITCODE) { throw "Desktop conformance failed. See $(Join-Path $output 'desktop-conformance.json')." }
