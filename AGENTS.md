# AGENTS.md

This file records working rules for agents contributing to ShotLume.

## Commands

Build:

```powershell
dotnet build ShotLume.sln -c Debug
```

Test:

```powershell
dotnet test ShotLume.sln -c Debug
```

Run:

```powershell
dotnet run --project src/ShotLume.App/ShotLume.App.csproj -c Debug
```

## Windows PowerShell And Encoding

- Prefer PowerShell 7 for Windows scripts and commands:
  `C:\Program Files\PowerShell\7\pwsh.exe`
- Store text files as UTF-8 without BOM.
- When writing JSON, Markdown, source code, or logs, do not rely on the
  default encoding of Windows PowerShell 5.1.
- Invoke `powershell.exe` explicitly only when a legacy Windows module
  genuinely requires it.
- Before running a long script, output `$PSVersionTable.PSVersion` and
  `$PSHOME` to confirm the active PowerShell environment.

## Code Style

- Use C# with nullable reference types enabled.
- Prefer simple, direct classes over speculative architecture.
- Keep WPF UI code on the UI thread.
- Dispose streams, bitmaps, GDI handles, tray icons, and file handles deterministically.
- Keep code ASCII unless a file is user-facing documentation or UI text that requires Chinese.
- Do not add broad abstractions before a milestone needs them.

## Technical Constraints

- Target Windows 11 x64.
- Use C#, .NET 10, and WPF.
- Use `System.Windows.Forms.NotifyIcon` for the tray.
- Use Win32 `RegisterHotKey` for global hotkeys in later milestones.
- Use Win32 monitor enumeration and PerMonitorV2 DPI awareness in later milestones.
- Use Win32 GDI `BitBlt` for the first screenshot backend.
- Use WPF/WIC for PNG encoding when practical.
- Use current-user startup registry only:
  `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`
- Do not require administrator permission.
- Do not silently downgrade to older .NET versions.

## Privacy And Dependency Rules

- Do not add network requests.
- Do not add telemetry.
- Do not upload images or metadata.
- Do not add OCR, long screenshot, screen recording, cloud sync, screenshot history, or AI features unless the roadmap is explicitly changed.
- Do not listen for or intercept global `Ctrl+V`.
- Avoid third-party production dependencies. If one is truly needed, explain why first.

## Completion Checklist

Every task must finish with:

1. Build command run, or a clear blocker recorded.
2. Test command run, or a clear blocker recorded.
3. `git diff` or equivalent file review.
4. Confirmation that no build output, cache files, user settings, or generated binaries were included.
5. Confirmation that the implementation did not advance unrelated future milestones.

## Milestone Discipline

Do not implement future milestones before they are requested. The current user request explicitly authorizes implementing Milestones 1 through 5 as a first usable version, but still forbids OCR, long screenshot, recording, cloud sync, screenshot history, AI processing, networking, telemetry, or plugin systems.
