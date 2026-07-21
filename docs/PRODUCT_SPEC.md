# ShotLume Product Spec

## Goal

ShotLume is a Windows 11 x64 desktop screenshot tool with an operation experience close to QQ and WeChat screenshot tools.

## Product Requirements

1. The program should stay resident and use as little CPU as practical while idle.
2. After startup, only a system tray icon is shown. No main window is shown.
3. Global screenshot hotkeys are supported. Defaults should consider `Alt+A` and `Ctrl+Alt+A`, and users can customize them.
4. Capture modes include free region selection, window snapping, and full-screen capture.
5. Annotation tools include rectangle, arrow, pen, text, and mosaic.
6. Editing supports undo, redo, save, and copy.
7. Multi-monitor setups and different DPI scaling ratios are supported.
8. Current-user Windows startup is supported without administrator permission.
9. After screenshot confirmation, the same clipboard content provides:
   - PNG image data
   - Bitmap or DIB-compatible image data
   - FileDrop file path
10. Pressing `Ctrl+V` in chat inputs, documents, or image applications should paste the screenshot as an image or image attachment.
11. Pressing `Ctrl+V` in File Explorer folders or on the desktop should create a PNG file.
12. All screenshots are processed locally. Nothing is uploaded. No networking or telemetry is added.

## Technical Constraints

- C#
- .NET 10
- WPF
- Windows 11 x64
- First screenshot backend: Win32 GDI `BitBlt`
- Image encoding preference: WPF/WIC
- Global hotkeys: Win32 `RegisterHotKey`
- Multi-monitor information: Win32 display monitor enumeration APIs
- DPI awareness: PerMonitorV2
- Tray: `System.Windows.Forms.NotifyIcon`
- Startup registry key:
  `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`
- No Electron
- No Avalonia
- No WinUI 3
- No OCR
- No long screenshot
- No screen recording
- No cloud sync
- No screenshot history
- No AI features
- No global `Ctrl+V` listening or interception
- Avoid third-party production dependencies unless clearly justified
- Do not over-design the architecture
- Do not silently downgrade to older .NET versions
- Do not perform administrator operations
- Do not perform network requests

## Current First Usable Version

The current implementation targets Milestones 0 through 5 as a first usable version:

- Tray-only startup.
- Single instance.
- Settings file in `%LocalAppData%\ShotLume\settings.json`.
- Global screenshot hotkey with `RegisterHotKey`.
- GDI virtual desktop capture.
- Per-monitor overlay windows.
- Free selection, movement, resizing, and size display.
- Basic top-level window snapping.
- Rectangle, arrow, pen, text, and mosaic annotations.
- Undo, redo, delete, save, and copy.
- PNG, Bitmap, and FileDrop clipboard output.
- Current-user startup registry support.
- Cache cleanup and local rolling logs.

Development build and automated verification use the installed .NET 10 SDK. V1 release preparation provides both framework-dependent and self-contained Windows x64 packages.
