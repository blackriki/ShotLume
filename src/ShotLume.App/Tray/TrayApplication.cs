using System.Diagnostics;
using System.Drawing;
using System.Windows;
using System.Windows.Threading;
using ShotLume.App.Capture;
using ShotLume.App.Diagnostics;
using ShotLume.App.Input;
using ShotLume.App.Output;
using ShotLume.App.Settings;
using ShotLume.App.Startup;
using WinForms = System.Windows.Forms;

namespace ShotLume.App.Tray;

public sealed class TrayApplication : IDisposable
{
    private readonly string _cacheDirectory;
    private readonly ClipboardTestImageService _clipboardTestImageService;
    private readonly ClipboardService _clipboardService;
    private readonly CacheCleanupService _cacheCleanupService;
    private readonly ScreenshotCoordinator _captureCoordinator;
    private readonly AppSettingsStore _settingsStore;
    private readonly StartupRegistrationService _startupService;
    private readonly GlobalHotKeyService _hotKeyService;
    private readonly FileLogger _logger;
    private readonly Icon _trayIcon;
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly SettingsSaveCoordinator _settingsSaveCoordinator;
    private SettingsWindow? _settingsWindow;

    public TrayApplication(
        string cacheDirectory,
        ClipboardTestImageService clipboardTestImageService,
        ClipboardService clipboardService,
        CacheCleanupService cacheCleanupService,
        ScreenshotCoordinator captureCoordinator,
        AppSettingsStore settingsStore,
        StartupRegistrationService startupService,
        GlobalHotKeyService hotKeyService,
        FileLogger logger)
    {
        _cacheDirectory = cacheDirectory;
        _clipboardTestImageService = clipboardTestImageService;
        _clipboardService = clipboardService;
        _cacheCleanupService = cacheCleanupService;
        _captureCoordinator = captureCoordinator;
        _settingsStore = settingsStore;
        _startupService = startupService;
        _hotKeyService = hotKeyService;
        _logger = logger;
        _settingsSaveCoordinator = new SettingsSaveCoordinator(
            _settingsStore.Load,
            _hotKeyService.BeginUpdate,
            _startupService.TrySetEnabled,
            _settingsStore.TrySave);
        var trayIcon = AppIconResources.CreateTrayIcon();
        WinForms.NotifyIcon? notifyIcon = null;
        try
        {
            notifyIcon = CreateNotifyIcon(trayIcon);
            notifyIcon.Visible = true;
            _trayIcon = trayIcon;
            _notifyIcon = notifyIcon;
            _captureCoordinator.CaptureStarting += OnCaptureStarting;
        }
        catch
        {
            notifyIcon?.ContextMenuStrip?.Dispose();
            notifyIcon?.Dispose();
            trayIcon.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        _captureCoordinator.CaptureStarting -= OnCaptureStarting;
        _settingsWindow?.Close();
        _settingsWindow = null;
        _notifyIcon.Visible = false;
        _notifyIcon.ContextMenuStrip?.Dispose();
        _notifyIcon.Icon = null;
        _notifyIcon.Dispose();
        _trayIcon.Dispose();
    }

    public void ShowMessage(string title, string message)
    {
        _notifyIcon.ShowBalloonTip(1600, title, message, WinForms.ToolTipIcon.Info);
    }

    private WinForms.NotifyIcon CreateNotifyIcon(Icon icon)
    {
        var menu = new WinForms.ContextMenuStrip();
        try
        {
            menu.Items.Add("\u5F00\u59CB\u622A\u56FE", null, (_, _) => _captureCoordinator.StartCapture());
            menu.Items.Add("\u8BBE\u7F6E", null, (_, _) => OpenSettings());
            menu.Items.Add("\u590D\u5236\u6D4B\u8BD5\u56FE\u7247", null, (_, _) => CopyTestImage());
            menu.Items.Add("\u6253\u5F00\u7F13\u5B58\u76EE\u5F55", null, (_, _) => OpenCacheDirectoryFromTray());
            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("\u9000\u51FA", null, (_, _) => Application.Current.Shutdown());

            return new WinForms.NotifyIcon
            {
                Text = "ShotLume",
                Icon = icon,
                ContextMenuStrip = menu
            };
        }
        catch
        {
            menu.Dispose();
            throw;
        }
    }

    private void CopyTestImage()
    {
        try
        {
            var filePath = _clipboardTestImageService.CopyTestImageToClipboard(_clipboardService);
            _cacheCleanupService.Clean(filePath);
            ShowMessage("ShotLume", "\u6D4B\u8BD5\u56FE\u7247\u5DF2\u590D\u5236\u5230\u526A\u8D34\u677F\u3002");
        }
        catch (Exception ex)
        {
            _logger.Error("Copy test image failed.", ex);
            _notifyIcon.ShowBalloonTip(3000, "ShotLume", "\u590D\u5236\u5931\u8D25\uFF1A" + ex.Message, WinForms.ToolTipIcon.Error);
        }
    }

    private void OpenCacheDirectoryFromTray()
    {
        var error = TryOpenCacheDirectory();
        if (error is not null)
        {
            _notifyIcon.ShowBalloonTip(
                3000,
                "ShotLume",
                error,
                WinForms.ToolTipIcon.Error);
        }
    }

    private string? TryOpenCacheDirectory()
    {
        try
        {
            Directory.CreateDirectory(_cacheDirectory);
            using var process = Process.Start(new ProcessStartInfo
            {
                FileName = _cacheDirectory,
                UseShellExecute = true
            });
            return null;
        }
        catch (Exception ex)
        {
            _logger.Error("Open cache directory failed.", ex);
            return "\u65E0\u6CD5\u6253\u5F00\u7F13\u5B58\u76EE\u5F55\uFF1A" + ex.Message;
        }
    }

    private void OpenSettings()
    {
        if (_settingsWindow is not null)
        {
            if (!_settingsWindow.IsVisible)
            {
                _settingsWindow.Show();
            }

            if (_settingsWindow.WindowState == WindowState.Minimized)
            {
                _settingsWindow.WindowState = WindowState.Normal;
            }

            _settingsWindow.Activate();
            _settingsWindow.Topmost = true;
            _settingsWindow.Topmost = false;
            _settingsWindow.Focus();
            return;
        }

        var window = new SettingsWindow(
            _settingsStore.Load(),
            _settingsSaveCoordinator,
            TryOpenCacheDirectory);
        _settingsWindow = window;
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_settingsWindow, window))
            {
                _settingsWindow = null;
            }
        };
        window.Show();
        window.Activate();
    }

    private void OnCaptureStarting(object? sender, EventArgs e)
    {
        if (_settingsWindow is not { IsVisible: true } window)
        {
            return;
        }

        window.Hide();
        window.Dispatcher.Invoke(static () => { }, DispatcherPriority.ContextIdle);
    }
}
