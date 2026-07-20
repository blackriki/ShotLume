[CmdletBinding()]
param()

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"
. ([System.IO.Path]::Combine($PSScriptRoot, "release-common.ps1"))

Assert-RepositoryRoot
Invoke-ReleaseValidation

$frameworkDirectory = [System.IO.Path]::Combine(
    $script:RepositoryRoot,
    "artifacts",
    "publish",
    "framework-dependent",
    "win-x64")
$selfContainedDirectory = [System.IO.Path]::Combine(
    $script:RepositoryRoot,
    "artifacts",
    "publish",
    "self-contained",
    "win-x64")
$packageDirectory = [System.IO.Path]::Combine(
    $script:RepositoryRoot,
    "artifacts",
    "packages")

if ([System.IO.Directory]::Exists($packageDirectory)) {
    Remove-Item -LiteralPath $packageDirectory -Recurse -Force
}

[System.IO.Directory]::CreateDirectory($packageDirectory) | Out-Null

Invoke-LiteShotPublish `
    -SelfContained $false `
    -OutputDirectory $frameworkDirectory
New-LiteShotPackage `
    -SourceDirectory $frameworkDirectory `
    -PackagePath ([System.IO.Path]::Combine(
        $packageDirectory,
        "LiteShot-1.0.0-win-x64-framework-dependent.zip"))

Invoke-LiteShotPublish `
    -SelfContained $true `
    -OutputDirectory $selfContainedDirectory
New-LiteShotPackage `
    -SourceDirectory $selfContainedDirectory `
    -PackagePath ([System.IO.Path]::Combine(
        $packageDirectory,
        "LiteShot-1.0.0-win-x64-self-contained.zip"))
