# Roadmap

## Milestone 0: Engineering Skeleton And Multi-Format Clipboard PoC

Status: complete.

- .NET 10 WPF solution, MSTest project, and project documentation.
- Tray-only PoC with generated image, WPF/WIC PNG encoding, and finite clipboard retry.
- One clipboard object containing PNG, Bitmap, and FileDrop.
- Local screenshot cache and age/size cleanup.

## Milestone 1: Tray, Single Instance, Settings, And Global Hotkeys

Status: complete and accepted.

- Single-instance guard and local named-pipe activation.
- Tray commands, JSON settings recovery, and Win32 `RegisterHotKey`.
- Configurable shortcut with `Ctrl+Alt+A` default.
- Settings UI and explicit hotkey-conflict feedback.

## Milestone 2: GDI Screenshot And Free Region Selection

Status: complete and accepted.

- Virtual desktop capture through GDI `BitBlt`.
- Frozen overlay, free selection, move, eight-direction resize, and physical-pixel size badge.
- Enter/double-click completion, direct Esc/right-click cancellation, PNG save, and clipboard output.

## Milestone 3: Window Snapping, Multi-Monitor, And Mixed DPI

Status: implemented; real hardware combinations remain in the manual acceptance list.

- PerMonitorV2 process configuration before WPF startup and Win32 monitor enumeration.
- Per-monitor overlay windows with physical-pixel internal coordinates.
- Negative virtual desktop coordinates and mixed-orientation monitor layouts.
- Top-level Win32 window snapping with ClipLume-window exclusion.

## Milestone 4: Annotation, Undo/Redo, And Composition

Status: complete and accepted.

- Rectangle, arrow, pen, Chinese text, and real mosaic.
- Non-destructive annotation model, live previews, selection clipping, delete, undo, and redo.
- Final one-pass screenshot and annotation composition.
- Accepted P0 main toolbar and contextual property bar.

## Milestone 5: Startup, Cache, Productization, And Release

Status: implementation complete; final user release acceptance remains.

- Current-user Run-key startup with `--startup`.
- Seven-day/200 MB cache policy and size-limited local logs.
- Accepted P1 settings UI.
- Formal multi-size app/tray icons and 1.0.0 assembly metadata.
- Repeatable framework-dependent and self-contained win-x64 publish scripts.
- Clean ZIP packaging under ignored `artifacts/`.
- Automated resource/lifecycle regression and idle resource measurement script.

The framework-dependent 1.0.0 package has been generated locally. The current offline machine does not contain the two win-x64 runtime packs required by `dotnet publish --self-contained`; the self-contained script correctly returns `NETSDK1112` instead of downloading or creating an incomplete package.

## Out Of Scope

No OCR, long screenshot, recording, cloud sync, screenshot history, AI processing, account system, telemetry, or plugin system is planned for V1.
