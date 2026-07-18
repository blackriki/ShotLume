# Roadmap

## Milestone 0: Engineering Skeleton And Multi-Format Clipboard PoC

Status: implemented in code. Final runtime verification is blocked on this machine until .NET 10 SDK is installed.

- Create solution, WPF app project, tests directory, and documentation.
- Start as a tray-only application with no main window.
- Add tray menu actions for copying a generated test image, opening cache directory, and exiting.
- Generate a test image in memory.
- Encode PNG with WPF/WIC.
- Save PNG cache files under `%LocalAppData%\LiteShot\ClipboardCache\`.
- Write one clipboard data object containing PNG, Bitmap, and FileDrop.
- Add finite clipboard retry handling.
- Add cache cleanup for age and total size limits.

## Milestone 1: Tray, Single Instance, Settings, And Global Hotkeys

Status: implemented in code. Build/test are environment-blocked by missing .NET 10 SDK.

- Single-instance guard.
- Duplicate launch notifies the primary instance to start capture.
- Tray menu includes start capture, settings, test image copy, cache directory, and exit.
- Settings storage in `%LocalAppData%\LiteShot\settings.json`.
- Corrupt settings fall back to defaults.
- Global hotkey registration through Win32 `RegisterHotKey`.
- Default hotkey is `Ctrl+Alt+A`; `Alt+A` and custom modifier/main key combinations are supported by settings.
- Hotkey conflict displays a tray warning.

## Milestone 2: GDI Screenshot And Free Region Selection

Status: first usable implementation in code. Build/test are environment-blocked by missing .NET 10 SDK.

- Virtual desktop capture through Win32 GDI `BitBlt`.
- Frozen screenshot overlay.
- Free rectangular selection.
- Move and resize selection.
- Physical pixel size display.
- Re-selection by dragging outside the current selection.
- Enter or toolbar finish command confirms.
- Esc or right-click cancels.
- Confirmation reuses PNG, Bitmap, and FileDrop clipboard output.
- Manual PNG save.

## Milestone 3: Window Snapping, Multi-Monitor, And Mixed DPI

Status: first usable implementation in code. Real mixed-DPI behavior still requires manual validation.

- PerMonitorV2 manifest is present.
- Monitor enumeration uses Win32 `EnumDisplayMonitors`.
- DPI mapping helpers keep physical pixel coordinates as the internal coordinate system.
- Overlay windows are created per monitor instead of one giant cross-DPI WPF window.
- Negative monitor coordinates are represented by physical rectangles.
- Window snapping uses Win32 hit testing and excludes LiteShot's own process.

## Milestone 4: Annotation, Undo/Redo, And Final Image Composition

Status: first usable implementation in code.

- Rectangle, arrow, free pen, text, and mosaic annotation models.
- Compact overlay toolbar near the selection.
- Undo and redo stack.
- Delete command.
- Color, line width, and font size persisted through settings.
- Annotation models remain non-destructive until confirmation.
- Final image composition combines the cropped screenshot and annotation document.
- Text editing uses WPF `TextBox`, so Chinese IME input is supported by the platform.

## Milestone 5: Startup, Cache Management, Install, And Release

Status: first usable implementation in code. Release build/test are environment-blocked by missing .NET 10 SDK.

- Current-user startup registration through the Run key.
- Startup command uses `--startup`.
- Startup mode remains tray-only.
- Startup setting reconciles with registry state.
- Cache cleanup retains 7 days by default and caps total size at 200 MB.
- Local rolling error/lifecycle logging.
- Debug and Release solution configurations are present.
- No packaging or network publishing is performed.
