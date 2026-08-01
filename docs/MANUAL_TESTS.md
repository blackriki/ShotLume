# Manual Tests

Run these tests on Windows 11 x64 using the latest self-contained package unless a test explicitly targets the framework-dependent package.

## Startup And Tray

1. Start ShotLume.
2. Confirm no main window appears.
3. Confirm a tray icon appears.
4. Right-click the tray icon.
5. Confirm menu items are visible:
   - `开始截图`
   - `设置`
   - `复制测试图片`
   - `打开缓存目录`
   - `退出`
6. Choose `退出`.
7. Confirm the process exits and the tray icon disappears.

## Single Instance

1. Start ShotLume.
2. Start ShotLume again.
3. Confirm a second resident process does not remain.
4. Confirm the existing instance starts one capture session.

## Settings

1. Open `设置`.
2. Change the hotkey from `Ctrl+Alt+A` to `Alt+A`.
3. Save settings.
4. Restart ShotLume.
5. Confirm `%LocalAppData%\ShotLume\settings.json` exists.
6. Confirm `Alt+A` starts capture.
7. Intentionally corrupt `settings.json`.
8. Restart ShotLume.
9. Confirm the app does not crash and falls back to defaults.

## Hotkey Conflict

1. Configure a hotkey known to be used by another app.
2. Save settings.
3. Confirm ShotLume shows a clear failure message instead of silently failing.

## File Explorer Paste Test

1. Start ShotLume.
2. Use `复制测试图片` or finish a real capture.
3. Open a writable directory in File Explorer.
4. Press `Ctrl+V`.
5. Expected result: a PNG file is created in that directory.

## Windows Desktop Paste Test

1. Start ShotLume.
2. Use `复制测试图片` or finish a real capture.
3. Focus the Windows desktop.
4. Press `Ctrl+V`.
5. Expected result: a PNG file is created on the desktop.

## Paint Or Word Image Paste Test

1. Start ShotLume.
2. Use `复制测试图片` or finish a real capture.
3. Open Paint, Word, or another image-aware editor.
4. Press `Ctrl+V`.
5. Expected result: the image is inserted.

## Chat App Paste Test

Run at least one of these:

- QQ
- WeChat
- Another chat app that supports image paste

Steps:

1. Start ShotLume.
2. Use `复制测试图片` or finish a real capture.
3. Focus a chat message input.
4. Press `Ctrl+V`.
5. Expected result: the image appears as an image or image attachment.

This test is manual. Do not report it as automatically verified.

## Free Selection

1. Start capture from tray or hotkey.
2. Drag to create a rectangle.
3. Confirm the size label shows physical pixel size.
4. Move the selection.
5. Resize from each edge and corner.
6. Drag outside the selection and confirm it does not create a second selection.
7. Press `Esc` and confirm the capture cancels.
8. Start capture again and press `Enter`; confirm output is copied.

## Window Snapping

1. Start capture.
2. Move the mouse over several normal top-level windows before dragging.
3. Confirm the hovered window is highlighted.
4. Click the highlighted window.
5. Confirm the selection matches the window bounds.
6. Confirm free selection still works for windows that cannot be detected.

## Multi-Monitor And DPI

Test combinations:

- Single display at 100%, 125%, 150%, and 200%.
- Two displays with the same scaling.
- Two displays with mixed scaling.
- Secondary display to the left of the primary display, producing negative X coordinates.
- Horizontal plus vertical monitor layout.

For each combination:

1. Start capture.
2. Select on each monitor.
3. Select across monitor edges only where the UI permits.
4. Confirm the saved/copied image matches the selected physical pixels.
5. Change monitor topology during capture and confirm ShotLume cancels safely or remains stable.

## Annotation

1. Create a selection.
2. Draw a rectangle.
3. Draw an arrow.
4. Draw with the pen.
5. Add Chinese text with an IME.
6. Add a mosaic block.
7. Use `Ctrl+Z` and `Ctrl+Y`.
8. Use `Delete`.
9. Press `Esc` while editing text and confirm the whole capture session exits immediately.
10. Press `Enter` and confirm the final image contains all remaining annotations.

## Manual Save

1. Create a selection.
2. Add at least one annotation.
3. Click `保存 PNG`.
4. Choose a path.
5. Confirm a PNG file is written.

## Startup

1. Open settings.
2. Enable startup.
3. Confirm `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run` contains `ShotLume`.
4. Confirm the command includes `--startup`.
5. Disable startup.
6. Confirm the registry value is removed.
7. Start ShotLume with `--startup`.
8. Confirm no settings window opens and no capture starts automatically.

## Cache And Logs

1. Use `打开缓存目录`.
2. Confirm the directory is `%LocalAppData%\ShotLume\ClipboardCache\`.
3. Copy or capture multiple images.
4. Confirm files are named like `Screenshot_yyyyMMdd_HHmmss_fff.png`.
5. Confirm recent clipboard-referenced files are not immediately deleted.
6. Confirm logs are under `%LocalAppData%\ShotLume\Logs\`.
7. Confirm logs do not contain screenshot content, file content, user text input, or private clipboard data.

## Privacy And Permissions

1. Confirm no administrator prompt appears.
2. Confirm no network access is required.
3. Confirm there is no telemetry, upload, cloud sync, OCR, long screenshot, screen recording, screenshot history, AI behavior, plugin system, or global `Ctrl+V` interception.

## Selection And Annotation Interaction Regression

Run this section after every change to the capture overlay.

1. Create a region and resize it from all four edges and all four corners.
2. Drag an empty point inside the region and confirm the whole region moves.
3. Select the rectangle tool and confirm its preview updates continuously while dragging.
4. Select the arrow tool and confirm its shaft and head update continuously while dragging.
5. Select the pen tool and draw several separate strokes without reselecting the tool.
6. Select the text tool, enter Chinese text with an IME, and submit it with `Enter`.
7. Apply mosaic and confirm both the overlay preview and final PNG contain real pixelation.
8. Drag every annotation tool outside the region and confirm rendering remains clipped to the region.
9. Return to the select tool, click an annotation, confirm its selection outline appears, and delete it.
10. Press `Ctrl+Z` and confirm the most recent add or delete operation is undone.
11. Press `Ctrl+Y` and confirm the undone operation is restored.
12. Activate select, rectangle, arrow, pen, text, and mosaic in turn; double-click inside the region and confirm capture completes without adding an annotation or text editor.
13. Repeat double-click completion near the Windows double-click timing boundary; confirm it either completes with pasteable image and FileDrop data or stays in capture mode, and never closes without usable clipboard output.
14. While connected through Windows Remote Desktop with clipboard redirection enabled, complete a capture and wait three seconds before pasting; confirm the image and PNG FileDrop remain available if Remote Desktop synchronizes the clipboard immediately after capture.
15. Press `Esc` and right-click while editing text, drawing, using a tool, and selecting an annotation; confirm either input immediately exits the whole capture session and right-click does not open a desktop or application context menu.
16. Click pen, delete, undo, and redo; confirm none of these actions creates a new capture region.
17. Move a region containing annotations and confirm annotation coordinates remain fixed relative to the region.
18. Click every toolbar control and confirm no selection or annotation is created underneath it.

## Capture UI Contextual Property Bar

Run this section at 100%, 125%, 150%, and 200% display scaling.

1. Confirm every capture toolbar command uses a vector icon rather than a single Chinese character.
2. Hover every icon and confirm its Chinese tooltip is readable and not clipped.
3. Switch among select, rectangle, arrow, pen, text, and mosaic; confirm the active tool uses a restrained deep-blue surface and brighter icon without a bottom indicator.
4. Confirm disabled delete, undo, and redo commands remain visible, do not react to hover, and become clearly enabled when their actions are available.
5. Confirm the main toolbar contains only tools, delete/undo/redo, save/cancel/complete, and remains one stable 44 DIP-high row.
6. Select the rectangle, arrow, and pen tools; confirm a 36 DIP contextual property bar appears below with four real line previews and eight color swatches.
7. Select the text tool; confirm the property bar shows font sizes 16, 20, 24, and 32 plus eight color swatches.
8. Select mosaic; confirm the contextual property bar hides because the current mosaic renderer has no adjustable parameters, and no `fixed` pseudo-control is shown.
9. Select the selection tool; confirm the contextual property bar hides without changing the main toolbar width.
10. Change line width, color, and font size; confirm the selected option is immediately obvious, uses the same visual language as the active tool, and has no checkmark or bottom indicator.
11. Confirm line-width previews reflect actual thickness, white retains a border, and every option has a Chinese tooltip and accessible name.
12. Switch away from a drawing tool and back; confirm the current screenshot session restores the selected values.
13. Click every property option and confirm it does not start drawing, create a new selection, clear annotations, or change the active tool.
14. Use delete, undo, redo, and save; confirm the active tool and property bar remain unchanged.
15. Double-click the main toolbar and property bar; confirm neither completes the screenshot. Double-click inside the selection and confirm it still completes.
16. Press Esc and right-click while a property bar is visible; confirm either input immediately cancels the whole capture and right-click opens no context menu.
17. Confirm Save opens the PNG save dialog, Cancel exits capture, and Complete copies the result without changing the active drawing tool first.
18. Confirm the size badge still shows physical pixels in the form `1125 × 750 px` and remains inside the current display.
19. Resize from all four edges and all four corners; confirm the visible handles and their larger invisible hit areas remain usable.
20. Create selections near every display edge; confirm the main toolbar and property bar move below, above, or inside as one aligned group without leaving the display.
21. On mixed-DPI multi-monitor systems, confirm both bars stay together on the display containing the largest part of the selection.
22. Confirm icons, option previews, tooltips, the size badge, and separators remain sharp and uncut at each tested scale.
23. Confirm rectangle/arrow live previews, continuous pen, Chinese text, real mosaic, clipping, delete/undo/redo, double-click completion, and direct Esc/right-click cancellation have not regressed.
24. Open Settings and confirm the accepted P1 settings page has not changed or regressed.
25. Switch among rectangle, arrow, pen, and text; confirm the integrated pointer above the contextual property bar follows the active primary tool.
26. Near the left and right display edges, confirm the pointer remains inside the property bar's rounded-corner safe area and points toward the active tool as closely as space permits.
27. Confirm the contextual surface is slightly lighter than the main toolbar while both retain the same border, corner, hover, and selected-state language.
28. Confirm the mosaic primary icon uses a compact rounded pixel tile with diagonal cutouts, remains recognizable in active and disabled states, and is not mistaken for an application menu or window grid.

## Settings UI P1 Acceptance

Run this section at 100%, 125%, 150%, and 200% display scaling.

1. Open settings and confirm the window is a clean, aligned single page without navigation or stacked cards.
2. Confirm the initial window is about 520 x 520 DIP, can resize down to about 480 x 440 DIP, and keeps the bottom action bar visible while the middle content scrolls.
3. Confirm Ctrl, Alt, Shift, and Win use segmented toggle buttons with a clear blue active state.
4. Click the main-key segment, press a letter, number, or function key, and confirm the readable shortcut text updates.
5. Try an invalid modifier-only key and confirm an inline Chinese warning appears and Save is unavailable.
6. Configure a shortcut used by another application and confirm the conflict stays inline, the window remains open, and the original shortcut still works.
7. Correct the shortcut and confirm the warning clears immediately.
8. Toggle startup with the mouse and keyboard Space; confirm its state, focus ring, and Chinese accessible name are clear.
9. Confirm the output format is static `PNG` information and does not look like a selectable format list.
10. Confirm the cache path is truncated when needed, its tooltip shows the full path, and the Open button opens the existing cache directory.
11. Confirm red, orange, yellow, green, blue, purple, black, and white swatches are visible; white retains a neutral border.
12. Confirm the selected color has a high-contrast outline/check and every swatch has a Chinese tooltip.
13. Confirm line-width choices display real stroke weights, with only the selected item using the restrained deep-blue active treatment and no checkmark.
14. Confirm font sizes 16, 20, 24, and 32 are not clipped and the selected value is obvious.
15. Change several values and click Cancel, press Esc, and use the title-bar Close button in separate runs; confirm none saves the draft.
16. Save valid changes, reopen settings, and confirm every value reloads correctly.
17. Click the tray Settings command repeatedly and confirm only one settings window exists and the existing window activates.
18. Keep settings open and start capture; confirm the settings window is hidden before the frozen desktop is captured.
19. Confirm settings remain aligned and readable at each tested DPI without clipped Chinese text or overlapping controls.
20. After saving settings, confirm the tray, global shortcut, capture overlay, annotations, double-click completion, direct Esc/right-click cancellation, and clipboard output have not regressed.

## P2 Release Package Acceptance

1. Extract `ShotLume-1.0.1-win-x64-self-contained.zip` to a path containing Chinese characters and spaces.
2. Run `ShotLume.exe` and confirm no administrator prompt, installer, console, settings window, or capture overlay appears.
3. Confirm the formal ShotLume tray icon appears, remains clear on both light and dark taskbars after restarting the app, and has tooltip `ShotLume`.
4. Open Settings and confirm its title bar uses the formal ShotLume app icon.
5. Open Task Manager and File Explorer Properties and confirm the process/EXE icon and version information are present.
6. Exit from the tray and confirm the process ends and the tray icon does not leave a persistent ghost.
7. Run the framework-dependent package on a machine with .NET 10 Desktop Runtime x64 and confirm equivalent behavior.
8. Run the self-contained package on a clean Windows 11 x64 machine without relying on a separately installed .NET runtime.
9. Place the extracted program folder in a location where the current user cannot write, then confirm startup, capture, settings, cache, and logs still use `%LocalAppData%\ShotLume`.
10. Confirm neither ZIP contains PDBs, tests, source files, scripts, settings, logs, screenshots, `obj`, `TestResults`, or Git files.

## P2 Startup And Portability

1. Enable startup and verify the Run value quotes the current `ShotLume.exe` path and ends with `--startup`.
2. Restart Windows and confirm ShotLume enters the tray without opening Settings or starting capture.
3. Disable startup and confirm the Run value is removed.
4. Move ShotLume to a different folder, run it, toggle startup off and on, and confirm the Run value updates to the new quoted path.
5. Start the app repeatedly, including once with `--startup`, and confirm only one resident process remains and startup mode does not trigger capture.
6. Exit and confirm no ShotLume or helper process remains.

## P2 Idle And Lifecycle

1. Leave the Debug build idle for 60 seconds and repeat with the Release build.
2. Confirm CPU remains near zero and working set, GDI objects, USER objects, threads, and handles do not grow continuously.
3. Create and cancel at least 30 real capture sessions.
4. Complete at least 20 captures, including PNG save and clipboard output.
5. Open and close Settings at least 20 times.
6. Change and restore the global hotkey repeatedly.
7. Open the cache directory repeatedly from the tray and Settings.
8. After the cycles, confirm capture still starts immediately, no stale overlay or text editor remains, and process resources have not grown continuously.

The automated suite covers core object construction and release loops. Real mouse, shell, taskbar, clipboard-owner, Windows restart, and third-party application behavior remains manual.
