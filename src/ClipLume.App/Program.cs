using System.Windows;
using ClipLume.App.Capture;
using ClipLume.App.Diagnostics;
using ClipLume.App.Input;
using ClipLume.App.Output;
using ClipLume.App.Settings;
using ClipLume.App.Startup;
using ClipLume.App.Tray;

namespace ClipLume.App;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
        var startupMode = StartupArguments.IsStartup(args);

        using var singleInstance = SingleInstanceService.Create("ClipLume");
        if (!singleInstance.IsPrimary)
        {
            if (!startupMode)
            {
                SingleInstanceService.NotifyPrimary("ClipLume", SingleInstanceCommand.StartCapture);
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
                "/ClipLume;component/Styles/ClipLumeTheme.xaml",
                UriKind.Relative)
        });

        var logger = new FileLogger(ClipLumePaths.LogDirectory);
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

        LegacySettingsMigration.TryCopy(
            ClipLumePaths.LegacySettingsFilePath,
            ClipLumePaths.SettingsFilePath,
            logger);
        var settingsStore = new AppSettingsStore(ClipLumePaths.SettingsFilePath, logger);
        var settings = settingsStore.Load();
        var startupService = new StartupRegistrationService(new RegistryStartupStore(), ClipLumePaths.ExecutablePath, logger);
        startupService.Reconcile(settings.StartWithWindows);

        var cacheDirectory = ClipLumePaths.ClipboardCacheDirectory;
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
                "ClipLume",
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
            trayApplication.ShowMessage("ClipLume", "\u622A\u56FE\u5FEB\u6377\u952E\u6CE8\u518C\u5931\u8D25\uFF0C\u53EF\u80FD\u5DF2\u88AB\u5176\u4ED6\u7A0B\u5E8F\u5360\u7528\u3002");
        }

        application.Run();
        logger.Info("ClipLume exiting.");
    }
}
