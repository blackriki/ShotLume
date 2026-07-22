# ShotLume

ShotLume is a lightweight Windows 11 x64 screenshot tool built with C#, .NET 10, and WPF. It stays in the system tray, captures with a global hotkey, and keeps all screenshots on the local computer.

## Features

- Tray-only startup and single-instance operation.
- Configurable global hotkey; default: `Ctrl+Alt+A`.
- GDI `BitBlt` capture of the Windows virtual desktop.
- Free selection, movement, eight-direction resizing, and top-level window snapping.
- Per-monitor overlays with physical-pixel coordinates and PerMonitorV2 DPI awareness.
- Rectangle, arrow, pen, Chinese text, and real mosaic annotations.
- Delete, undo, redo, PNG save, and clipboard copy.
- One clipboard `DataObject` with PNG, Bitmap, and FileDrop formats.
- Current-user startup through the Windows Run key.
- Seven-day/200 MB cache cleanup and size-limited local logs.

ShotLume has no networking, telemetry, upload, account, cloud, OCR, long screenshot, recording, screenshot history, AI processing, or global `Ctrl+V` interception.

## Requirements

Development:

- Windows 11 x64
- .NET 10 SDK
- No administrator permission

Framework-dependent package:

- Windows 11 x64
- .NET 10 Desktop Runtime x64

Self-contained package:

- Windows 11 x64
- No separately installed .NET runtime

## Build And Test

```powershell
dotnet restore ShotLume.sln
dotnet build ShotLume.sln -c Debug
dotnet test ShotLume.sln -c Debug
dotnet build ShotLume.sln -c Release
dotnet test ShotLume.sln -c Release
```

The test project uses MSTest. Test-only NuGet packages are not referenced by the production app.

## Run

From source:

```powershell
dotnet run --project src/ShotLume.App/ShotLume.App.csproj -c Debug
```

From a published package, extract the whole ZIP and run `ShotLume.exe`. Startup shows only the tray icon; it does not open a main window or start capture automatically.

## Shortcuts

- `Ctrl+Alt+A`: default global screenshot hotkey.
- `Enter` or double-click inside the selection: finish and copy.
- `Esc` or right-click: cancel the entire capture immediately.
- `Ctrl+Z`: undo.
- `Ctrl+Y`: redo.
- `Delete`: delete the selected annotation.

## Local Data

- Settings: `%LocalAppData%\ShotLume\settings.json`
- Screenshot cache: `%LocalAppData%\ShotLume\ClipboardCache\`
- Logs: `%LocalAppData%\ShotLume\Logs\`

ShotLume does not write user settings, logs, or screenshot cache into the program directory. The cache files are intentionally retained so FileDrop clipboard data remains useful after the app exits.

When upgrading from ClipLume or the earlier LiteShot name, ShotLume copies the newest available settings file on first launch and replaces both former current-user startup entries. Old screenshot caches are left in place so clipboard FileDrop paths remain valid.

## Version

In File Explorer, open `ShotLume.exe` Properties and check the Details tab. Release metadata uses:

- Product: `ShotLume`
- Version: `1.0.0`
- File version: `1.0.0.0`
- Informational version: `1.0.0+<short-commit>`

The startup log records the product version and short commit hash.

## Publish

Run from the repository root:

```powershell
dotnet restore ShotLume.sln -r win-x64
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\publish-framework-dependent.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\publish-self-contained.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File scripts\package-release.ps1
```

Outputs:

- `artifacts/publish/framework-dependent/win-x64/`
- `artifacts/publish/self-contained/win-x64/`
- `artifacts/packages/ShotLume-1.0.0-win-x64-framework-dependent.zip`
- `artifacts/packages/ShotLume-1.0.0-win-x64-self-contained.zip`

See [docs/RELEASE.md](docs/RELEASE.md) for the full release and rollback procedure.
GitHub Actions runs the same Debug/Release validation and uploads both ZIP files
as a workflow artifact.

## Uninstall

1. Exit ShotLume from the tray.
2. Disable `开机自动启动` in Settings before deleting the app.
3. Delete the extracted program directory.
4. Optionally delete `%LocalAppData%\ShotLume` to remove settings, cache, and logs.

ShotLume does not require an administrator-level uninstaller.

## License

ShotLume is released under the [MIT License](LICENSE).

## Known Limits

- Window snapping may miss unusual custom or protected windows; free selection remains available.
- Mixed-DPI, monitor-topology changes, taskbar theme changes, real Windows restart, and read-only deployment folders require final manual verification.
- File Explorer, desktop, Paint/Word, QQ, and WeChat paste behavior requires manual verification in those applications.
- The tray glyph selects a light or dark resource at startup; changing the Windows taskbar theme while ShotLume is running requires an app restart to refresh it.
