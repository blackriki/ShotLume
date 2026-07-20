Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$script:RepositoryRoot = [System.IO.Path]::GetFullPath(
    [System.IO.Path]::Combine($PSScriptRoot, ".."))
$script:SolutionPath = [System.IO.Path]::Combine(
    $script:RepositoryRoot,
    "LiteShot.sln")
$script:ProjectPath = [System.IO.Path]::Combine(
    $script:RepositoryRoot,
    "src",
    "LiteShot.App",
    "LiteShot.App.csproj")

function Assert-RepositoryRoot {
    $current = [System.IO.Path]::GetFullPath((Get-Location).Path)
    if (-not [System.IO.File]::Exists($script:SolutionPath) -or
        -not [System.StringComparer]::OrdinalIgnoreCase.Equals(
            $current.TrimEnd("\"),
            $script:RepositoryRoot.TrimEnd("\"))) {
        throw "Run this script from the LiteShot repository root."
    }
}

function Invoke-DotNet {
    param(
        [Parameter(Mandatory)]
        [string[]]$Arguments
    )

    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) {
        throw "dotnet $($Arguments -join ' ') failed with exit code $LASTEXITCODE."
    }
}

function Invoke-ReleaseValidation {
    Invoke-DotNet -Arguments @(
        "build",
        $script:SolutionPath,
        "-c",
        "Release",
        "--no-restore",
        "--disable-build-servers",
        "-m:1",
        "-nodeReuse:false",
        "-p:UseSharedCompilation=false")
    Invoke-DotNet -Arguments @(
        "test",
        $script:SolutionPath,
        "-c",
        "Release",
        "--no-build",
        "--no-restore",
        "--disable-build-servers",
        "-m:1")
}

function Invoke-LiteShotPublish {
    param(
        [Parameter(Mandatory)]
        [bool]$SelfContained,
        [Parameter(Mandatory)]
        [string]$OutputDirectory
    )

    if ([System.IO.Directory]::Exists($OutputDirectory)) {
        Remove-Item -LiteralPath $OutputDirectory -Recurse -Force
    }

    [System.IO.Directory]::CreateDirectory($OutputDirectory) | Out-Null
    $selfContainedValue = $SelfContained.ToString().ToLowerInvariant()
    Invoke-DotNet -Arguments @(
        "publish",
        $script:ProjectPath,
        "-c",
        "Release",
        "-r",
        "win-x64",
        "--self-contained",
        $selfContainedValue,
        "--no-restore",
        "--disable-build-servers",
        "-m:1",
        "-nodeReuse:false",
        "-p:UseSharedCompilation=false",
        "-p:PublishTrimmed=false",
        "-p:PublishSingleFile=false",
        "-p:DebugType=None",
        "-p:DebugSymbols=false",
        "-o",
        $OutputDirectory)
    Write-PublishSummary -Directory $OutputDirectory
}

function Write-PublishSummary {
    param(
        [Parameter(Mandatory)]
        [string]$Directory
    )

    $files = Get-ChildItem -LiteralPath $Directory -File -Recurse |
        Sort-Object FullName
    $totalBytes = ($files | Measure-Object -Property Length -Sum).Sum
    if ($null -eq $totalBytes) {
        $totalBytes = 0
    }

    Write-Host ""
    Write-Host "Published files:"
    $directoryPrefix = [System.IO.Path]::GetFullPath($Directory)
    $directoryPrefix = $directoryPrefix.TrimEnd(
        [System.IO.Path]::DirectorySeparatorChar) +
        [System.IO.Path]::DirectorySeparatorChar
    foreach ($file in $files) {
        $relative = $file.FullName.Substring($directoryPrefix.Length)
        Write-Host ("  {0} ({1:N0} bytes)" -f $relative, $file.Length)
    }

    Write-Host ("Total: {0} files, {1:N0} bytes" -f $files.Count, $totalBytes)
}

function Assert-CleanPackageContent {
    param(
        [Parameter(Mandatory)]
        [string]$Directory
    )

    $forbiddenFileNames = @(
        "settings.json")
    $forbiddenExtensions = @(
        ".pdb",
        ".log",
        ".zip")
    $forbiddenDirectoryNames = @(
        ".git",
        "bin",
        "obj",
        "TestResults",
        "ClipboardCache",
        "Logs",
        "tests",
        "scripts")

    foreach ($entry in Get-ChildItem -LiteralPath $Directory -Recurse -Force) {
        if ($entry.PSIsContainer -and
            $forbiddenDirectoryNames -contains $entry.Name) {
            throw "Package contains forbidden directory: $($entry.FullName)"
        }

        if (-not $entry.PSIsContainer -and
            ($forbiddenFileNames -contains $entry.Name -or
             $forbiddenExtensions -contains $entry.Extension)) {
            throw "Package contains forbidden file: $($entry.FullName)"
        }
    }
}

function New-LiteShotPackage {
    param(
        [Parameter(Mandatory)]
        [string]$SourceDirectory,
        [Parameter(Mandatory)]
        [string]$PackagePath
    )

    Assert-CleanPackageContent -Directory $SourceDirectory
    if ([System.IO.File]::Exists($PackagePath)) {
        Remove-Item -LiteralPath $PackagePath -Force
    }

    Compress-Archive `
        -Path ([System.IO.Path]::Combine($SourceDirectory, "*")) `
        -DestinationPath $PackagePath `
        -CompressionLevel Optimal
    $file = Get-Item -LiteralPath $PackagePath
    $hash = Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256
    Write-Host (
        "Package: {0} ({1:N0} bytes, SHA256 {2})" -f
        $file.FullName,
        $file.Length,
        $hash.Hash)
}
