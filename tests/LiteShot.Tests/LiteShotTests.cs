using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.ExceptionServices;
using LiteShot.App.Annotation;
using LiteShot.App.Diagnostics;
using LiteShot.App.Geometry;
using LiteShot.App.Input;
using LiteShot.App.Output;
using LiteShot.App.Settings;
using LiteShot.App.Startup;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace LiteShot.Tests;

[TestClass]
public sealed class CacheCleanupServiceTests
{
    [TestMethod]
    public void KeepsProtectedFileWhenOverAgeAndOverBudget()
    {
        using var directory = TestDirectory.Create();
        var now = new DateTimeOffset(2026, 7, 18, 12, 0, 0, TimeSpan.Zero);
        var protectedFile = directory.WriteFile("Screenshot_protected.png", 1024, now.AddDays(-30));
        directory.WriteFile("Screenshot_old.png", 1024, now.AddDays(-30));

        var candidates = CacheCleanupService.GetCleanupCandidates(
            directory.Path,
            new CachePolicy(TimeSpan.FromDays(7), 1),
            now,
            protectedFile);

        Assert.IsFalse(candidates.Any(file => SamePath(file.FullName, protectedFile)));
        Assert.IsTrue(candidates.Any(file => file.Name == "Screenshot_old.png"));
    }

    [TestMethod]
    public void DeletesOldFilesBeforeBudgetCleanup()
    {
        using var directory = TestDirectory.Create();
        var now = new DateTimeOffset(2026, 7, 18, 12, 0, 0, TimeSpan.Zero);
        directory.WriteFile("Screenshot_old.png", 10, now.AddDays(-8));
        directory.WriteFile("Screenshot_new_a.png", 10, now.AddMinutes(-3));
        directory.WriteFile("Screenshot_new_b.png", 10, now.AddMinutes(-2));

        var candidates = CacheCleanupService.GetCleanupCandidates(
            directory.Path,
            new CachePolicy(TimeSpan.FromDays(7), 15),
            now,
            protectedFullPath: null);

        Assert.IsTrue(candidates.Any(file => file.Name == "Screenshot_old.png"));
        Assert.IsTrue(candidates.Any(file => file.Name == "Screenshot_new_a.png"));
        Assert.IsFalse(candidates.Any(file => file.Name == "Screenshot_new_b.png"));
    }

    private static bool SamePath(string left, string right)
    {
        return string.Equals(Path.GetFullPath(left), Path.GetFullPath(right), StringComparison.OrdinalIgnoreCase);
    }
}

[TestClass]
public sealed class SettingsTests
{
    [TestMethod]
    public void SavesLoadsAndFallsBackForCorruptJson()
    {
        using var directory = TestDirectory.Create();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        var store = new AppSettingsStore(settingsPath, new FileLogger(directory.Path));
        var settings = AppSettings.Default;
        settings.StartWithWindows = true;
        settings.HotKey = new HotKeySettings { Alt = true, Control = false, Key = Key.A };
        store.Save(settings);

        var loaded = store.Load();
        Assert.IsTrue(loaded.StartWithWindows);
        Assert.IsTrue(loaded.HotKey.Alt);
        Assert.IsFalse(loaded.HotKey.Control);
        Assert.AreEqual(Key.A, loaded.HotKey.Key);

        File.WriteAllText(settingsPath, "{ bad json");
        var fallback = store.Load();
        Assert.IsTrue(fallback.HotKey.Control);
        Assert.IsTrue(fallback.HotKey.Alt);
        Assert.AreEqual(Key.A, fallback.HotKey.Key);
        Assert.IsNotNull(System.Text.Json.JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(settingsPath)));
    }

    [TestMethod]
    public void HotKeySerializes()
    {
        var hotKey = new HotKeySettings
        {
            Control = true,
            Alt = true,
            Shift = false,
            Windows = false,
            Key = Key.A
        };

        Assert.AreEqual("Ctrl+Alt+A", hotKey.ToString());
    }
}

[TestClass]
public sealed class GeometryTests
{
    [TestMethod]
    public void NormalizesAndClipsSelection()
    {
        var rect = PhysicalRect.Normalize(30, 40, 10, 5);
        Assert.AreEqual(new PhysicalRect(10, 5, 20, 35), rect);
        Assert.AreEqual(new PhysicalRect(10, 5, 5, 10), rect.Intersect(new PhysicalRect(0, 0, 15, 15)));
    }

    [TestMethod]
    public void ConvertsDipAndPhysicalCoordinates()
    {
        var dpi = new DpiMapper(1.5, 2);
        Assert.AreEqual(15, dpi.DipToPhysicalX(10));
        Assert.AreEqual(20, dpi.DipToPhysicalY(10));
        Assert.AreEqual(10, dpi.PhysicalToDipX(15), 0.001);
    }

    [TestMethod]
    public void SupportsNegativeMonitorCoordinates()
    {
        var virtualBounds = new PhysicalRect(-1920, 0, 3840, 1080);
        var selection = new PhysicalRect(-1800, 100, 500, 400);
        Assert.AreEqual(selection, selection.Intersect(virtualBounds));
    }
}

[TestClass]
public sealed class AnnotationTests
{
    [TestMethod]
    public void UndoRedoRestoresDocuments()
    {
        var document = new AnnotationDocument();
        var stack = new UndoRedoStack();
        stack.Push(document);
        document.Add(new RectangleAnnotation(new PhysicalRect(0, 0, 10, 10), new AnnotationStyle()));

        document = stack.Undo(document);
        Assert.AreEqual(0, document.Items.Count);
        document = stack.Redo(document);
        Assert.AreEqual(1, document.Items.Count);
    }

    [TestMethod]
    public void AnnotationModelStoresAllMilestoneTools()
    {
        var style = new AnnotationStyle();
        var document = new AnnotationDocument();
        document.Add(new RectangleAnnotation(new PhysicalRect(0, 0, 10, 10), style));
        document.Add(new ArrowAnnotation(new Point(0, 0), new Point(10, 10), style));
        document.Add(new PenAnnotation([new Point(0, 0), new Point(1, 1)], style));
        document.Add(new TextAnnotation(new Point(3, 4), "\u4E2D\u6587\u6D4B\u8BD5", style));
        document.Add(new MosaicAnnotation(new PhysicalRect(2, 2, 8, 8), style));
        Assert.AreEqual(5, document.Items.Count);
    }
}

[TestClass]
public sealed class OutputTests
{
    [TestMethod]
    public void DataObjectContainsExpectedFormats()
    {
        StaTest.Run(() =>
        {
            var bitmap = CreateBitmap();
            using var pngStream = new MemoryStream(PngImageFileService.EncodePng(bitmap), writable: false);
            var data = ClipboardService.CreateDataObject(bitmap, pngStream, "C:\\Temp\\Screenshot.png");
            Assert.IsTrue(data.GetDataPresent(ClipboardService.PngFormat));
            Assert.IsTrue(data.GetDataPresent(DataFormats.Bitmap));
            Assert.IsTrue(data.GetDataPresent(DataFormats.FileDrop));
        });
    }

    [TestMethod]
    public void PngCachePayloadIsCreated()
    {
        StaTest.Run(() =>
        {
            using var directory = TestDirectory.Create();
            var bitmap = CreateBitmap();
            var service = new PngImageFileService(directory.Path);
            var payload = service.SaveToCache(bitmap);
            Assert.IsTrue(File.Exists(payload.FilePath));
            Assert.IsTrue(payload.PngBytes.Length > 8);
        });
    }

    private static BitmapSource CreateBitmap()
    {
        var bitmap = new RenderTargetBitmap(8, 8, 96, 96, PixelFormats.Pbgra32);
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(Brushes.Red, null, new Rect(0, 0, 8, 8));
        }

        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}

[TestClass]
public sealed class StartupTests
{
    [TestMethod]
    public void ReconcilesRegistryIntent()
    {
        using var directory = TestDirectory.Create();
        var store = new InMemoryStartupStore();
        var service = new StartupRegistrationService(store, "C:\\Tools\\LiteShot.exe", new FileLogger(directory.Path));
        service.Reconcile(true);
        Assert.AreEqual("\"C:\\Tools\\LiteShot.exe\" --startup", store.Read(StartupRegistrationService.ValueName));
        service.Reconcile(false);
        Assert.IsNull(store.Read(StartupRegistrationService.ValueName));
    }
}

internal sealed class InMemoryStartupStore : IStartupStore
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public string? Read(string valueName) => _values.GetValueOrDefault(valueName);

    public void Write(string valueName, string command) => _values[valueName] = command;

    public void Delete(string valueName) => _values.Remove(valueName);
}

internal static class StaTest
{
    public static void Run(Action action)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                failure = ex;
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}

internal sealed class TestDirectory : IDisposable
{
    public string Path { get; }

    private TestDirectory(string path)
    {
        Path = path;
    }

    public static TestDirectory Create()
    {
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "LiteShot.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return new TestDirectory(path);
    }

    public string WriteFile(string name, int bytes, DateTimeOffset lastWriteTime)
    {
        var path = System.IO.Path.Combine(Path, name);
        File.WriteAllBytes(path, Enumerable.Repeat((byte)42, bytes).ToArray());
        File.SetLastWriteTimeUtc(path, lastWriteTime.UtcDateTime);
        return path;
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _ = ex;
        }
    }
}
