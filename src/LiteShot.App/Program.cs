using System.Windows;
using LiteShot.App.Capture;
using LiteShot.App.Diagnostics;
using LiteShot.App.Input;
using LiteShot.App.Output;
using LiteShot.App.Settings;
using LiteShot.App.Startup;
using LiteShot.App.Tray;

namespace LiteShot.App;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);

        using var singleInstance = SingleInstanceService.Create("LiteShot");
        if (!singleInstance.IsPrimary)
        {
            SingleInstanceService.NotifyPrimary("LiteShot", SingleInstanceCommand.StartCapture);
            return;
        }

        var application = new Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };

        var logger = new FileLogger(LiteShotPaths.LogDirectory);
        logger.Info("LiteShot starting.");

        var settingsStore = new AppSettingsStore(LiteShotPaths.SettingsFilePath, logger);
        var settings = settingsStore.Load();
        var startupService = new StartupRegistrationService(new RegistryStartupStore(), LiteShotPaths.ExecutablePath, logger);
        startupService.Reconcile(settings.StartWithWindows);

        var cacheDirectory = LiteShotPaths.ClipboardCacheDirectory;
        var cacheService = new CacheCleanupService(cacheDirectory, CachePolicy.Default);
        cacheService.Clean();

        var clipboardService = new ClipboardService();
        var captureService = new GdiScreenCaptureService(logger);
        var monitorService = new MonitorService();
        var windowHitTestService = new WindowHitTestService();
        var captureCoordinator = new ScreenshotCoordinator(
            captureService,
            monitorService,
            windowHitTestService,
            clipboardService,
            cacheService,
            settingsStore,
            logger);

        using var hotKeyService = new GlobalHotKeyService(logger);
        hotKeyService.HotKeyPressed += (_, _) => captureCoordinator.StartCapture();

        using var trayApplication = new TrayApplication(
            cacheDirectory,
            new ClipboardTestImageService(cacheDirectory),
            clipboardService,
            cacheService,
            captureCoordinator,
            settingsStore,
            startupService,
            hotKeyService,
            logger);

        singleInstance.CommandReceived += (_, command) =>
        {
            if (command == SingleInstanceCommand.StartCapture)
            {
                application.Dispatcher.Invoke(captureCoordinator.StartCapture);
            }
        };
        singleInstance.StartServer(logger);

        if (!hotKeyService.Register(settings.HotKey))
        {
            trayApplication.ShowMessage("LiteShot", "\u622A\u56FE\u5FEB\u6377\u952E\u6CE8\u518C\u5931\u8D25\uFF0C\u53EF\u80FD\u5DF2\u88AB\u5176\u4ED6\u7A0B\u5E8F\u5360\u7528\u3002");
        }

        application.Run();
        logger.Info("LiteShot exiting.");
    }
}
