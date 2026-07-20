# Architecture

LiteShot is a WPF tray application targeting Windows 11 x64 and .NET 10. The app is intentionally split by responsibility without introducing extra projects or third-party production dependencies.

## Project Layout

- `src/LiteShot.App`
  - `Program.cs`: application composition root.
  - `Tray`: system tray icon and menu.
  - `Settings`: JSON settings and settings window.
  - `Input`: global hotkey settings and `RegisterHotKey` integration.
  - `Startup`: current-user Run key startup registration.
  - `Diagnostics`: local rolling file logger.
  - `Capture`: GDI screen capture, monitor enumeration, window hit testing, and screenshot coordinator.
  - `Overlay`: per-monitor capture overlay, selection state, toolbar, and annotation display.
  - `Annotation`: non-destructive annotation model, renderer, and undo/redo.
  - `Geometry`: physical-pixel rectangles and DPI mapping.
  - `Output`: PNG encoding, clipboard output, cache files, and cleanup.
- `tests/LiteShot.Tests`
  - Small executable test harness without NuGet test dependencies.

## Startup Flow

1. `Program.Main` creates a single-instance guard.
2. Duplicate launches notify the primary instance through a local named pipe and exit.
3. The primary instance loads settings, reconciles startup registry state, performs one cache cleanup, creates tray UI, and registers the configured hotkey.
4. The WPF application runs with `ShutdownMode.OnExplicitShutdown`, so no main window appears.

## Screenshot Flow

1. Tray command, hotkey, or duplicate launch triggers `ScreenshotCoordinator.StartCapture`.
2. If a session is already active, the request is ignored.
3. `GdiScreenCaptureService` captures the virtual desktop with Win32 GDI `BitBlt`.
4. `MonitorService` enumerates displays and DPI scale.
5. One `OverlayWindow` is created for each monitor.
6. Selection state is stored in physical pixels.
7. Each overlay maps physical pixels to local WPF DIPs for display and interaction.
8. The toolbar reads the active tool and style from the same `ScreenshotSession`; the contextual property bar writes directly to that style without a second state model or popup window.
9. The main toolbar and contextual property bar are positioned from one combined bounding rectangle on the monitor containing the largest selection area.
10. Confirmation crops the captured virtual desktop, composes annotations, saves PNG cache, and writes clipboard formats.
11. Cancel or completion closes all overlays and releases session references.

## Clipboard Output

`ClipboardService` writes one `DataObject` containing:

- `PNG`: encoded PNG bytes.
- `DataFormats.Bitmap`: WPF bitmap data.
- `DataFormats.FileDrop`: path to the generated PNG cache file.

The app uses `Clipboard.SetDataObject(dataObject, copy: true)` and finite retry handling for temporary clipboard contention.

## Cache And Logs

Cache files are stored in:

```text
%LocalAppData%\LiteShot\ClipboardCache\
```

Logs are stored in:

```text
%LocalAppData%\LiteShot\Logs\
```

Cleanup runs at startup and after output. There is no high-frequency background polling.

## Coordinates And DPI

The internal selection and capture coordinate system is physical pixels. WPF windows use per-monitor DIP conversion through `DpiMapper`. This keeps crop math independent of WPF scaling.

## Annotation Model

Annotations remain non-destructive until final confirmation:

- Rectangle
- Arrow
- Pen
- Text
- Mosaic

Undo/redo stores document snapshots. Final rendering happens in `PngImageFileService.Compose`.

## Privacy Boundary

The application does not add networking, telemetry, screenshot upload, global paste interception, OCR, AI processing, long screenshots, screen recording, or screenshot history.
