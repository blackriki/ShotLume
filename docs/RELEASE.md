# ShotLume Release Guide

## Environment

- Windows 11 x64
- .NET 10 SDK
- PowerShell 5.1 or newer
- Git for informational version metadata
- No administrator permission
- No upload, push, installer, signing, or network publishing step

Run every command from the repository root. Restore test packages and the
win-x64 runtime packs before release validation:

```powershell
dotnet restore ShotLume.sln -r win-x64
```

## Package Types

Framework-dependent:

- Requires .NET 10 Desktop Runtime x64 on the target computer.
- Smaller ZIP.
- Output: `artifacts/publish/framework-dependent/win-x64/`

Self-contained:

- Carries the required .NET runtime.
- Larger ZIP and preferred for general user testing.
- Output: `artifacts/publish/self-contained/win-x64/`
- Offline publishing requires the .NET 10 win-x64 runtime packs to already exist in the local NuGet cache. The script returns nonzero rather than downloading them or assembling a package from shared runtime files.

Both packages target `net10.0-windows` and `win-x64`. V1 deliberately disables trimming, single-file publishing, and Native AOT.

## Continuous Integration

`.github/workflows/windows-ci.yml` runs on pushes and pull requests targeting
`main` or `master`, and can also be started manually. It restores .NET 10
win-x64 dependencies, builds and tests Debug and Release with warnings treated
as errors, runs the existing release package validation, and uploads both ZIP
files as a 14-day workflow artifact. It does not publish a GitHub Release.

## Validate

```powershell
dotnet clean ShotLume.sln
dotnet restore ShotLume.sln
dotnet build ShotLume.sln -c Debug
dotnet test ShotLume.sln -c Debug
dotnet build ShotLume.sln -c Release
dotnet test ShotLume.sln -c Release
```

All builds must report 0 errors and 0 warnings. All discovered tests must pass without skips.

## Publish

Individual variants:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\publish-framework-dependent.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\publish-self-contained.ps1
```

Publish and package both variants:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\package-release.ps1
```

Each publish entry point performs a Release build and test first, removes its old output directory, publishes an ordinary WPF application folder, and prints its file list and total bytes. The package script validates that publish folders contain no user data, PDBs, tests, source/repository directories, logs, caches, or prior ZIPs.

## Package Outputs

```text
artifacts/packages/ShotLume-1.0.0-win-x64-framework-dependent.zip
artifacts/packages/ShotLume-1.0.0-win-x64-self-contained.zip
```

The ZIP root contains only files needed to run `ShotLume.exe`. `artifacts/` is ignored by Git.

## Resource Measurement

Measure an already built executable at approximately 10 and 60 idle seconds:

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\measure-idle-resources.ps1 `
  -ExePath src\ShotLume.App\bin\Debug\net10.0-windows\win-x64\ShotLume.exe `
  -OutputPath artifacts\metrics\debug-idle.json
```

Repeat for the Release executable. The script records working set, one-second CPU sample, GDI objects, USER objects, threads, and handles, then terminates the measured instance.

Measured on 2026-07-21 with .NET SDK 10.0.302 and runtime 10.0.10:

| Build | Sample | Working set | CPU | GDI | USER | Threads | Handles |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Debug | 10 s | 98,643,968 bytes | 0% | 17 | 19 | 23 | 625 |
| Debug | 60 s | 98,512,896 bytes | 0.056% | 17 | 19 | 17 | 619 |
| Release | 10 s | 99,926,016 bytes | 0% | 17 | 19 | 23 | 628 |
| Release | 60 s | 99,774,464 bytes | 0% | 17 | 19 | 17 | 627 |

The samples show no linear idle growth. These values are a local baseline, not a hard memory limit; Windows, DPI, monitor count, and loaded fonts can change the working set.

## Version Update

For a later release:

1. Update `Version`, `AssemblyVersion`, and `FileVersion` in `src/ShotLume.App/ShotLume.App.csproj`.
2. Update package names in `scripts/package-release.ps1`.
3. Update README and this guide.
4. Clean and rebuild so generated assembly metadata refreshes.
5. Confirm `InformationalVersion` is `<version>+<7-character-commit>`.

Do not invent a Company value. `GenerateAssemblyCompanyAttribute` is disabled.

## Pre-Release Checklist

1. `git status` contains only intended source/document changes.
2. The accepted UI baseline tag `liteshot-ui-v1-accepted` exists under the former product name.
3. Debug and Release build/test pass with 0 errors and 0 warnings.
4. Both publish directories and ZIP packages are regenerated.
5. ZIP contents pass the exclusion policy.
6. EXE metadata and formal icons are present; the embedded manifest is `asInvoker`, and PerMonitorV2 is configured before WPF startup.
7. Startup, tray, capture, settings, clipboard, save, and uninstall manual tests pass.
8. Idle/lifecycle measurements are recorded and reviewed.
9. No user settings, logs, screenshot cache, test results, artifacts, or binaries are staged.

## Git Tag And Rollback

Suggested release tag after user acceptance:

```powershell
git tag shotlume-v1.0.0
```

Do not create or push that release tag until acceptance is complete.

To inspect or rebuild the accepted UI baseline without altering the current branch:

```powershell
git worktree add ..\ShotLume-ui-baseline liteshot-ui-v1-accepted
```

To roll back a distributed test build, stop ShotLume, replace the extracted folder with a previously accepted ZIP, and toggle startup off/on so the Run value points to the active executable. User settings remain under `%LocalAppData%\ShotLume`.

The release scripts create local artifacts only. GitHub publishing remains a
separate, explicit step performed after local validation.
