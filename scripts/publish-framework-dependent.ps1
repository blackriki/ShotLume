[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. ([System.IO.Path]::Combine($PSScriptRoot, "release-common.ps1"))

Assert-RepositoryRoot
Invoke-ReleaseValidation
$output = [System.IO.Path]::Combine(
    $script:RepositoryRoot,
    "artifacts",
    "publish",
    "framework-dependent",
    "win-x64")
Invoke-LiteShotPublish -SelfContained $false -OutputDirectory $output
