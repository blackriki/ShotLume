using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Xml.Linq;
using ClipLume.App;
using ClipLume.App.Capture;
using ClipLume.App.Diagnostics;
using ClipLume.App.Geometry;
using ClipLume.App.Output;
using ClipLume.App.Overlay;
using ClipLume.App.Settings;
using ClipLume.App.Startup;
using ClipLume.App.Tray;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ClipLume.Tests;

[TestClass]
public sealed class ReleaseMetadataTests
{
    private static readonly int[] RequiredIconSizes =
        [16, 20, 24, 32, 48, 64, 128, 256];

    [TestMethod]
    public void AssemblyMetadataMatchesVersionOneRelease()
    {
        var assembly = typeof(BuildInfo).Assembly;
        var product = assembly.GetCustomAttribute<AssemblyProductAttribute>();
        var description = assembly.GetCustomAttribute<AssemblyDescriptionAttribute>();

        Assert.AreEqual("ClipLume", assembly.GetName().Name);
        Assert.AreEqual("ClipLume", product?.Product);
        Assert.AreEqual(
            "\u8F7B\u91CF\u7EA7 Windows \u622A\u56FE\u4E0E\u6807\u6CE8\u5DE5\u5177",
            description?.Description);
        Assert.AreEqual("1.0.0", BuildInfo.ProductVersion);
        Assert.IsTrue(Regex.IsMatch(
            BuildInfo.InformationalVersion,
            @"^1\.0\.0\+[0-9a-f]{7}$",
            RegexOptions.CultureInvariant));
        Assert.IsTrue(Regex.IsMatch(
            BuildInfo.CommitHash,
            "^[0-9a-f]{7}$",
            RegexOptions.CultureInvariant));
    }

    [TestMethod]
    public void StartupLogContainsVersionCommitAndMode()
    {
        using var directory = TestDirectory.Create();
        var logger = new FileLogger(directory.Path);
        logger.Info(BuildInfo.CreateStartupLogMessage(startupMode: true));

        var log = File.ReadAllText(Path.Combine(directory.Path, "ClipLume.log"));
        StringAssert.Contains(log, "Version=1.0.0");
        StringAssert.Contains(log, $"Commit={BuildInfo.CommitHash}");
        StringAssert.Contains(log, "Startup=True");
    }

    [TestMethod]
    public void EmbeddedIconsContainEveryRequiredPixelSize()
    {
        StaTest.Run(() =>
        {
            foreach (var resourcePath in new[]
                     {
                         AppIconResources.AppIconPath,
                         AppIconResources.LightTrayIconPath,
                         AppIconResources.DarkTrayIconPath
                     })
            {
                using var stream = AppIconResources.OpenResource(resourcePath);
                CollectionAssert.AreEqual(
                    RequiredIconSizes,
                    ReadIconSizes(stream),
                    resourcePath);
            }
        });
    }

    [TestMethod]
    public void TrayIconsCanBeCreatedAndDisposed()
    {
        StaTest.Run(() =>
        {
            using var light = AppIconResources.LoadTrayIcon(useLightGlyph: true);
            using var dark = AppIconResources.LoadTrayIcon(useLightGlyph: false);

            Assert.IsTrue(light.Width >= 16);
            Assert.AreEqual(light.Width, light.Height);
            Assert.IsTrue(dark.Width >= 16);
            Assert.AreEqual(dark.Width, dark.Height);
        });
    }

    [TestMethod]
    public void EditableVectorIconSourcesAreKeptWithTheProject()
    {
        var assetDirectory = Path.Combine(
            RepositoryRoot(),
            "src",
            "ClipLume.App",
            "Assets");

        foreach (var fileName in new[]
                 {
                     "AppIcon.svg",
                     "TrayIconLight.svg",
                     "TrayIconDark.svg"
                 })
        {
            var source = File.ReadAllText(Path.Combine(assetDirectory, fileName));
            StringAssert.Contains(source, "<svg");
            StringAssert.Contains(source, "<circle");
        }
    }

    [TestMethod]
    public void ReleaseConfigurationTargetsWindowsX64WithoutAggressiveModes()
    {
        var root = RepositoryRoot();
        var common = XDocument.Load(Path.Combine(root, "Directory.Build.props"));
        var project = XDocument.Load(Path.Combine(
            root,
            "src",
            "ClipLume.App",
            "ClipLume.App.csproj"));

        Assert.AreEqual("net10.0-windows", Value(common, "TargetFramework"));
        Assert.AreEqual("x64", Value(common, "PlatformTarget"));
        Assert.AreEqual("win-x64", Value(common, "RuntimeIdentifier"));
        Assert.AreEqual("false", Value(common, "NuGetAudit"));
        Assert.AreEqual("PerMonitorV2", Value(project, "ApplicationHighDpiMode"));
        Assert.AreEqual("false", Value(project, "PublishTrimmed"));
        Assert.AreEqual("false", Value(project, "PublishSingleFile"));
        Assert.IsFalse(project.Descendants("PublishAot").Any());

        var manifest = File.ReadAllText(Path.Combine(
            root,
            "src",
            "ClipLume.App",
            "app.manifest"));
        StringAssert.Contains(
            manifest,
            "requestedExecutionLevel level=\"asInvoker\"");
        var program = File.ReadAllText(Path.Combine(
            root,
            "src",
            "ClipLume.App",
            "Program.cs"));
        StringAssert.Contains(
            program,
            "SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2)");
    }

    [TestMethod]
    public void UserDataPathsStayUnderLocalAppData()
    {
        var localAppData = Path.GetFullPath(Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData));
        var programDirectory = Path.GetFullPath(AppContext.BaseDirectory);
        var paths = new[]
        {
            ClipLumePaths.SettingsFilePath,
            ClipLumePaths.LogDirectory,
            ClipLumePaths.ClipboardCacheDirectory
        };

        foreach (var path in paths)
        {
            Assert.IsTrue(IsWithin(path, localAppData), path);
            Assert.IsFalse(IsWithin(path, programDirectory), path);
        }
    }

    [TestMethod]
    public void LegacySettingsAreCopiedWithoutOverwritingCurrentSettings()
    {
        using var directory = TestDirectory.Create();
        var legacyPath = Path.Combine(directory.Path, "legacy", "settings.json");
        var currentPath = Path.Combine(directory.Path, "current", "settings.json");
        Directory.CreateDirectory(Path.GetDirectoryName(legacyPath)!);
        File.WriteAllText(legacyPath, "legacy-settings");
        var logger = new FileLogger(Path.Combine(directory.Path, "logs"));

        Assert.IsTrue(LegacySettingsMigration.TryCopy(legacyPath, currentPath, logger));
        Assert.AreEqual("legacy-settings", File.ReadAllText(currentPath));

        File.WriteAllText(legacyPath, "changed-legacy-settings");
        Assert.IsFalse(LegacySettingsMigration.TryCopy(legacyPath, currentPath, logger));
        Assert.AreEqual("legacy-settings", File.ReadAllText(currentPath));
    }

    [TestMethod]
    public void StartupModeRequiresTheExplicitArgument()
    {
        Assert.IsTrue(StartupArguments.IsStartup(["--startup"]));
        Assert.IsTrue(StartupArguments.IsStartup(["--STARTUP"]));
        Assert.IsFalse(StartupArguments.IsStartup([]));
        Assert.IsFalse(StartupArguments.IsStartup(["startup"]));
        Assert.IsFalse(StartupArguments.IsStartup(["--start"]));
    }

    [TestMethod]
    public void StartupRegistrationQuotesPathsAndRefreshesMovedExecutable()
    {
        using var directory = TestDirectory.Create();
        var store = new ReleaseInMemoryStartupStore();
        var logger = new FileLogger(directory.Path);
        var original = new StartupRegistrationService(
            store,
            @"C:\Program Files\Lite Shot\ClipLume.exe",
            logger);
        Assert.IsTrue(original.Reconcile(shouldBeEnabled: true));
        Assert.AreEqual(
            "\"C:\\Program Files\\Lite Shot\\ClipLume.exe\" --startup",
            store.Read(StartupRegistrationService.ValueName));

        var moved = new StartupRegistrationService(
            store,
            @"D:\Portable Apps\ClipLume\ClipLume.exe",
            logger);
        Assert.IsTrue(moved.Reconcile(shouldBeEnabled: true));
        Assert.AreEqual(
            "\"D:\\Portable Apps\\ClipLume\\ClipLume.exe\" --startup",
            store.Read(StartupRegistrationService.ValueName));
    }

    [TestMethod]
    public void SingleInstanceMutexCanBeReacquiredAfterDispose()
    {
        var name = "ClipLume.Tests." + Guid.NewGuid().ToString("N");
        using (var primary = SingleInstanceService.Create(name))
        {
            Assert.IsTrue(primary.IsPrimary);
            using var duplicate = SingleInstanceService.Create(name);
            Assert.IsFalse(duplicate.IsPrimary);
        }

        using var replacement = SingleInstanceService.Create(name);
        Assert.IsTrue(replacement.IsPrimary);
    }

    [TestMethod]
    public void ScreenshotSessionsSurviveRepeatedCancelAndCompleteCycles()
    {
        for (var i = 0; i < 30; i++)
        {
            using var capture = CreateCapture();
            var session = CreateReadySession(capture);
            session.Cancel();
            Assert.AreEqual(ScreenshotSessionState.Cancelled, session.State);
        }

        for (var i = 0; i < 20; i++)
        {
            using var capture = CreateCapture();
            var session = CreateReadySession(capture);
            Assert.IsTrue(session.Complete());
            Assert.AreEqual(ScreenshotSessionState.Completing, session.State);
        }
    }

    [TestMethod]
    public void OverlayWindowsDetachAndReleaseSessionReferences()
    {
        StaTest.Run(() =>
        {
            RunWithTheme(application =>
            {
                var baselineWindows = application.Windows.Count;
                for (var i = 0; i < 30; i++)
                {
                    using var capture = CreateCapture();
                    var monitor = new MonitorInfo(
                        IntPtr.Zero,
                        capture.Bounds,
                        capture.Bounds,
                        1,
                        1);
                    var session = new ScreenshotSession(capture, [monitor]);
                    var window = new OverlayWindow(
                        session,
                        monitor,
                        new WindowHitTestService());
                    session.Attach(window);
                    session.Cancel();
                    session.CloseWindows();

                    Assert.AreEqual(
                        0,
                        AttachedWindowCount(session),
                        $"Cycle {i}");
                    Assert.IsNull(
                        SessionChangedDelegate(session),
                        $"Cycle {i}");
                }

                Assert.AreEqual(baselineWindows, application.Windows.Count);
            });
        });
    }

    [TestMethod]
    public void SettingsWindowCanBeOpenedAndClosedTwentyTimes()
    {
        StaTest.Run(() =>
        {
            RunWithTheme(application =>
            {
                var baselineWindows = application.Windows.Count;
                var saveCalls = 0;
                for (var i = 0; i < 20; i++)
                {
                    var coordinator = new SettingsSaveCoordinator(
                        () => AppSettings.Default.Clone(),
                        _ => new RecordingHotKeyUpdate(),
                        _ => true,
                        _ =>
                        {
                            saveCalls++;
                            return true;
                        });
                    var window = new SettingsWindow(
                        AppSettings.Default,
                        coordinator,
                        static () => null);
                    window.Show();
                    window.Close();
                }

                Assert.AreEqual(0, saveCalls);
                Assert.AreEqual(baselineWindows, application.Windows.Count);
            });
        });
    }

    [TestMethod]
    public void CacheFilesRemainUniqueInUnicodeAndSpacePath()
    {
        using var directory = TestDirectory.Create();
        var cache = Path.Combine(directory.Path, "\u4E2D\u6587 cache");
        var timestamp = new DateTimeOffset(
            2026,
            7,
            20,
            12,
            34,
            56,
            789,
            TimeSpan.Zero);
        var png = new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 };
        var files = Enumerable.Range(0, 20)
            .Select(_ => PngImageFileService.WriteUniqueCacheFile(
                cache,
                png,
                timestamp))
            .ToArray();

        Assert.AreEqual(20, files.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.IsTrue(files.All(File.Exists));
        Assert.IsTrue(files.All(path => path.EndsWith(".png", StringComparison.OrdinalIgnoreCase)));
    }

    [TestMethod]
    public void PackagePolicyRejectsUserData()
    {
        using var directory = TestDirectory.Create();
        File.WriteAllText(Path.Combine(directory.Path, "settings.json"), "{}");
        var result = InvokePackagePolicy(directory.Path);

        Assert.AreNotEqual(0, result.ExitCode);
        StringAssert.Contains(
            result.Error + result.Output,
            "forbidden file");
    }

    [TestMethod]
    public void ReleaseArtifactsAreIgnoredAndPackagesHaveStableNames()
    {
        var root = RepositoryRoot();
        var ignore = File.ReadAllText(Path.Combine(root, ".gitignore"));
        var packageScript = File.ReadAllText(Path.Combine(
            root,
            "scripts",
            "package-release.ps1"));

        StringAssert.Contains(ignore, "artifacts/");
        StringAssert.Contains(
            packageScript,
            "ClipLume-1.0.0-win-x64-framework-dependent.zip");
        StringAssert.Contains(
            packageScript,
            "ClipLume-1.0.0-win-x64-self-contained.zip");
    }

    [TestMethod]
    public void PublishScriptReturnsNonZeroOutsideRepositoryRoot()
    {
        using var directory = TestDirectory.Create();
        var script = Path.Combine(
            RepositoryRoot(),
            "scripts",
            "publish-framework-dependent.ps1");
        var result = RunPowerShell(
            directory.Path,
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-File",
            script);

        Assert.AreNotEqual(0, result.ExitCode);
        StringAssert.Contains(
            result.Error + result.Output,
            "repository root");
    }

    private static int[] ReadIconSizes(Stream source)
    {
        using var stream = new MemoryStream();
        source.CopyTo(stream);
        var bytes = stream.ToArray();
        Assert.IsTrue(bytes.Length >= 6);
        Assert.AreEqual((ushort)0, BitConverter.ToUInt16(bytes, 0));
        Assert.AreEqual((ushort)1, BitConverter.ToUInt16(bytes, 2));
        var count = BitConverter.ToUInt16(bytes, 4);
        Assert.IsTrue(bytes.Length >= 6 + (16 * count));

        return Enumerable.Range(0, count)
            .Select(index =>
            {
                var width = bytes[6 + (16 * index)];
                return width == 0 ? 256 : width;
            })
            .ToArray();
    }

    private static string Value(XDocument document, string elementName)
    {
        return document.Descendants(elementName).Single().Value;
    }

    private static bool IsWithin(string candidate, string directory)
    {
        var fullCandidate = Path.GetFullPath(candidate);
        var fullDirectory = Path.GetFullPath(directory)
            .TrimEnd(Path.DirectorySeparatorChar)
            + Path.DirectorySeparatorChar;
        return fullCandidate.StartsWith(
            fullDirectory,
            StringComparison.OrdinalIgnoreCase);
    }

    private static string RepositoryRoot()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null;
             directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "ClipLume.sln")))
            {
                return directory.FullName;
            }
        }

        throw new DirectoryNotFoundException("ClipLume repository root was not found.");
    }

    private static CapturedScreen CreateCapture()
    {
        var bounds = new PhysicalRect(0, 0, 120, 80);
        var stride = bounds.Width * 4;
        var bitmap = BitmapSource.Create(
            bounds.Width,
            bounds.Height,
            96,
            96,
            System.Windows.Media.PixelFormats.Bgra32,
            null,
            new byte[stride * bounds.Height],
            stride);
        bitmap.Freeze();
        return new CapturedScreen(bitmap, bounds);
    }

    private static ScreenshotSession CreateReadySession(CapturedScreen capture)
    {
        var monitor = new MonitorInfo(
            IntPtr.Zero,
            capture.Bounds,
            capture.Bounds,
            1,
            1);
        var session = new ScreenshotSession(capture, [monitor]);
        Assert.IsTrue(session.TryBeginSelection());
        Assert.IsTrue(session.UpdateSelection(new PhysicalRect(5, 5, 100, 60)));
        session.FinishRegionInteraction();
        return session;
    }

    private static int AttachedWindowCount(ScreenshotSession session)
    {
        var field = typeof(ScreenshotSession).GetField(
            "_windows",
            BindingFlags.Instance | BindingFlags.NonPublic);
        return ((System.Collections.ICollection?)field?.GetValue(session))?.Count
            ?? -1;
    }

    private static Delegate? SessionChangedDelegate(ScreenshotSession session)
    {
        var field = typeof(ScreenshotSession).GetField(
            "Changed",
            BindingFlags.Instance | BindingFlags.NonPublic);
        return field?.GetValue(session) as Delegate;
    }

    private static void RunWithTheme(Action<Application> action)
    {
        var ownsApplication = Application.Current is null;
        var application = Application.Current ?? new Application();
        try
        {
            if (!application.Resources.MergedDictionaries.Any(dictionary =>
                    dictionary.Source?.OriginalString.Contains(
                        "ClipLumeTheme.xaml",
                        StringComparison.Ordinal) == true))
            {
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "/ClipLume;component/Styles/ClipLumeTheme.xaml",
                        UriKind.Relative)
                });
            }

            action(application);
        }
        finally
        {
            if (ownsApplication)
            {
                application.Shutdown();
            }
        }
    }

    private static ProcessResult InvokePackagePolicy(string directory)
    {
        var common = Path.Combine(
            RepositoryRoot(),
            "scripts",
            "release-common.ps1");
        var command = $". '{EscapePowerShell(common)}'; " +
            $"Assert-CleanPackageContent -Directory '{EscapePowerShell(directory)}'";
        return RunPowerShell(
            RepositoryRoot(),
            "-NoProfile",
            "-ExecutionPolicy",
            "Bypass",
            "-Command",
            command);
    }

    private static string EscapePowerShell(string value)
    {
        return value.Replace("'", "''", StringComparison.Ordinal);
    }

    private static ProcessResult RunPowerShell(
        string workingDirectory,
        params string[] arguments)
    {
        var startInfo = new ProcessStartInfo("powershell.exe")
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments)
        {
            startInfo.ArgumentList.Add(argument);
        }

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException("PowerShell could not be started.");
        var output = process.StandardOutput.ReadToEnd();
        var error = process.StandardError.ReadToEnd();
        if (!process.WaitForExit(15000))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail("PowerShell validation did not exit within 15 seconds.");
        }

        return new ProcessResult(process.ExitCode, output, error);
    }

    private sealed record ProcessResult(
        int ExitCode,
        string Output,
        string Error);
}

internal sealed class ReleaseInMemoryStartupStore : IStartupStore
{
    private readonly Dictionary<string, string> _values =
        new(StringComparer.OrdinalIgnoreCase);

    public string? Read(string valueName)
    {
        return _values.GetValueOrDefault(valueName);
    }

    public void Write(string valueName, string command)
    {
        _values[valueName] = command;
    }

    public void Delete(string valueName)
    {
        _values.Remove(valueName);
    }
}
