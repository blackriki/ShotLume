using System.Windows;
using System.Windows.Media.Imaging;
using ShotLume.App.Diagnostics;
using ShotLume.App.Geometry;
using ShotLume.App.Output;
using ShotLume.App.Overlay;
using ShotLume.App.Settings;

namespace ShotLume.App.Capture;

public sealed class ScreenshotCoordinator
{
    private readonly GdiScreenCaptureService _captureService;
    private readonly MonitorService _monitorService;
    private readonly WindowHitTestService _windowHitTestService;
    private readonly ClipboardService _clipboardService;
    private readonly CacheCleanupService _cacheCleanupService;
    private readonly AppSettingsStore _settingsStore;
    private readonly FileLogger _logger;
    private ScreenshotSession? _activeSession;

    public event EventHandler? CaptureStarting;

    public ScreenshotCoordinator(
        GdiScreenCaptureService captureService,
        MonitorService monitorService,
        WindowHitTestService windowHitTestService,
        ClipboardService clipboardService,
        CacheCleanupService cacheCleanupService,
        AppSettingsStore settingsStore,
        FileLogger logger)
    {
        _captureService = captureService;
        _monitorService = monitorService;
        _windowHitTestService = windowHitTestService;
        _clipboardService = clipboardService;
        _cacheCleanupService = cacheCleanupService;
        _settingsStore = settingsStore;
        _logger = logger;
    }

    public void StartCapture()
    {
        if (_activeSession is not null)
        {
            return;
        }

        CaptureStarting?.Invoke(this, EventArgs.Empty);
        CapturedScreen? capture = null;
        ScreenshotSession? session = null;
        try
        {
            var settings = _settingsStore.Load();
            capture = _captureService.CaptureVirtualScreen();
            var monitors = _monitorService.GetMonitors();
            if (monitors.Count == 0)
            {
                throw new InvalidOperationException("No display monitors were found.");
            }

            session = new ScreenshotSession(capture, monitors, _logger);
            _activeSession = session;
            session.Style.Color = (System.Windows.Media.Color)System.Windows.Media.ColorConverter.ConvertFromString(settings.LastAnnotationColor);
            session.Style.LineWidth = settings.LastLineWidth;
            session.Style.FontSize = settings.LastFontSize;
            session.Completed += (_, _) => Complete(session);
            session.Cancelled += (_, _) => Cancel(session);

            foreach (var monitor in monitors)
            {
                session.Attach(new OverlayWindow(session, monitor, _windowHitTestService));
            }

            session.Show();
            _logger.Info("Capture session started.");
        }
        catch (Exception ex)
        {
            _logger.Error("Capture session failed to start.", ex);
            session?.CloseWindows();
            capture?.Dispose();
            _activeSession = null;
        }
    }

    private void Complete(ScreenshotSession session)
    {
        if (session.Selection is not { IsEmpty: false } selection)
        {
            Cancel(session);
            return;
        }

        try
        {
            var cropped = GdiScreenCaptureService.Crop(session.Capture.Bitmap, session.Capture.Bounds, selection);
            var composed = PngImageFileService.Compose(cropped, session.Annotations);
            var output = new PngImageFileService(ShotLumePaths.ClipboardCacheDirectory);
            var payload = output.SaveToCache(composed);
            _clipboardService.SetClipboard(payload);
            _cacheCleanupService.Clean(payload.FilePath);
            SaveLastAnnotationStyle(session);
            _logger.Info("Capture session completed.");
        }
        catch (Exception ex)
        {
            _logger.Error("Capture completion failed.", ex);
            session.ResumeAfterCompletionFailure();
            return;
        }

        EndSession(session);
    }

    private void Cancel(ScreenshotSession session)
    {
        _logger.Info("Capture session cancelled.");
        EndSession(session);
    }

    private void EndSession(ScreenshotSession session)
    {
        session.CloseWindows();
        session.Capture.Dispose();
        if (ReferenceEquals(_activeSession, session))
        {
            _activeSession = null;
        }
    }

    private void SaveLastAnnotationStyle(ScreenshotSession session)
    {
        var settings = _settingsStore.Load();
        settings.LastAnnotationColor = session.Style.Color.ToString();
        settings.LastLineWidth = session.Style.LineWidth;
        settings.LastFontSize = session.Style.FontSize;
        _settingsStore.Save(settings);
    }
}
