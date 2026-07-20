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
    public static void Main(string[] args)
    {
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
        var startupMode = StartupArguments.IsStartup(args);

        using var singleInstance = SingleInstanceService.Create("LiteShot");
        if (!singleInstance.IsPrimary)
        {
            if (!startupMode)
            {
                SingleInstanceService.NotifyPrimary("LiteShot", SingleInstanceCommand.StartCapture);
            }

            return;
        }

        var application = new Application
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown
        };
        application.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri(
                "/LiteShot;component/Styles/LiteShotTheme.xaml",
                UriKind.Relative)
        });

        var logger = new FileLogger(LiteShotPaths.LogDirectory);
        logger.Info(BuildInfo.CreateStartupLogMessage(startupMode));
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
        {
            logger.Error("Unhandled process exception.", eventArgs.ExceptionObject as Exception);
        };
        TaskScheduler.UnobservedTaskException += (_, eventArgs) =>
        {
            logger.Error("Unobserved task exception.", eventArgs.Exception);
            eventArgs.SetObserved();
        };
        application.Exit += (_, _) => logger.Info("WPF application exit requested.");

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
        application.DispatcherUnhandledException += (_, eventArgs) =>
        {
            logger.Error("Unhandled UI exception.", eventArgs.Exception);
            trayApplication.ShowMessage(
                "LiteShot",
                "\u7A0B\u5E8F\u9047\u5230\u9519\u8BEF\uFF0C\u5DF2\u8BB0\u5F55\u65E5\u5FD7\u5E76\u7EE7\u7EED\u8FD0\u884C\u3002");
            eventArgs.Handled = true;
        };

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
