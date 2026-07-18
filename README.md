# LiteShot

LiteShot is a lightweight Windows 11 x64 desktop screenshot tool built with C#, .NET 10, and WPF. It aims for a QQ/WeChat-like capture workflow while keeping all image processing local.

## Environment Requirements

- Windows 11 x64
- .NET 10 SDK
- No administrator permission
- No network access required

Do not retarget this project to older .NET versions. If `dotnet --list-sdks` does not show .NET 10, build and test are environment-blocked.

## Build

```powershell
dotnet build LiteShot.sln -c Debug
dotnet build LiteShot.sln -c Release
```

## Test

```powershell
dotnet test LiteShot.sln -c Debug
dotnet test LiteShot.sln -c Release
```

The test project uses MSTest and is discoverable by `dotnet test`. Its test-only packages are not referenced by the production application.

## Run

```powershell
dotnet run --project src/LiteShot.App/LiteShot.App.csproj -c Debug
```

Startup behavior:

- No main window appears.
- A LiteShot icon appears in the system tray.
- The app registers the configured global screenshot hotkey.

## Features In The First Usable Version

- Tray-only resident app.
- Single-instance process guard.
- Duplicate launch notifies the running instance to start capture.
- Tray menu:
  - 开始截图
  - 设置
  - 复制测试图片
  - 打开缓存目录
  - 退出
- Settings saved to `%LocalAppData%\LiteShot\settings.json`.
- Default hotkey: `Ctrl+Alt+A`.
- User-configurable modifier keys and main key.
- Current-user startup option using:
  `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`
- Startup argument: `--startup`.
- GDI `BitBlt` virtual desktop capture.
- Per-monitor overlay windows for multi-display and mixed-DPI setups.
- Free rectangular selection, moving, edge/corner resizing, and size display.
- Basic top-level window snapping before dragging.
- Annotation tools:
  - rectangle
  - arrow
  - free pen
  - text
  - mosaic
  - delete selected/current annotation command
- Undo/redo for annotation document state.
- Manual PNG save.
- Confirm-to-copy output containing:
  - `PNG`
  - `Bitmap`
  - `FileDrop`
- Cache cleanup under `%LocalAppData%\LiteShot\ClipboardCache\`.
- Local rolling logs under `%LocalAppData%\LiteShot\Logs\`.

## Shortcuts

- `Ctrl+Alt+A`: default screenshot hotkey.
- `Enter`: finish capture.
- `Esc`: cancel capture, or finish text editing first.
- `Right click`: cancel capture.
- `Ctrl+Z`: undo annotation.
- `Ctrl+Y`: redo annotation.
- `Delete`: delete selected/current annotation.

## Privacy

LiteShot does not upload screenshots, inspect clipboard paste targets, intercept global `Ctrl+V`, use telemetry, or perform network requests.

## Known Limits

- The first usable version is intentionally minimal.
- Window snapping uses top-level Win32 window hit testing and may miss unusual custom windows.
- The mosaic tool is a visual block overlay in this first version, not a destructive pixelation filter until final composition improvements.
- Mixed-DPI behavior requires manual verification on real monitor combinations.
- QQ, WeChat, File Explorer, desktop paste, and Office paste behavior must be manually verified.
