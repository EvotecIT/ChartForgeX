param(
    [string] $ConfigPath = "$PSScriptRoot\project.build.json",
    [Nullable[bool]] $UpdateVersions,
    [Nullable[bool]] $Build,
    [Nullable[bool]] $PublishNuget =$false,
    [Nullable[bool]] $PublishGitHub = $false,
    [Nullable[bool]] $Plan,
    [string] $PlanPath
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# A plan only lists what a release would do.
if (-not $Plan) {
    # The configuration chooses the checkout to pack, which may not be the one this script belongs to.
    $configFile = Get-Item -LiteralPath $ConfigPath
    $settings = [IO.File]::ReadAllText($configFile.FullName) | ConvertFrom-Json
    $rootPath = if ($settings.PSObject.Properties['RootPath'] -and $settings.RootPath) { $settings.RootPath } else { '.' }
    & "$PSScriptRoot\Test-CompactAssets.ps1" -Root ([IO.Path]::GetFullPath([IO.Path]::Combine($configFile.DirectoryName, $rootPath)))
}

Import-Module PSPublishModule -MinimumVersion 3.0.168 -Force -ErrorAction Stop

$invokeParams = @{
    ConfigPath = $ConfigPath
}
if ($null -ne $UpdateVersions) { $invokeParams.UpdateVersions = $UpdateVersions }
if ($null -ne $Build) { $invokeParams.Build = $Build }
if ($null -ne $PublishNuget) { $invokeParams.PublishNuget = $PublishNuget }
if ($null -ne $PublishGitHub) { $invokeParams.PublishGitHub = $PublishGitHub }
if ($null -ne $Plan) { $invokeParams.Plan = $Plan }
if ($PlanPath) { $invokeParams.PlanPath = $PlanPath }

$result = Invoke-ProjectBuild @invokeParams
$result

if ($null -ne $result -and
    $result.PSObject.Properties.Name -contains 'Success' -and
    -not $result.Success) {
    $message = if ([string]::IsNullOrWhiteSpace([string] $result.ErrorMessage)) {
        'Project build failed without an error message.'
    } else {
        [string] $result.ErrorMessage
    }
    throw $message
}
