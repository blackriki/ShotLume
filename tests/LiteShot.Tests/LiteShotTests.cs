using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.ExceptionServices;
using LiteShot.App.Annotation;
using LiteShot.App.Capture;
using LiteShot.App.Diagnostics;
using LiteShot.App.Geometry;
using LiteShot.App.Input;
using LiteShot.App.Output;
using LiteShot.App.Overlay;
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

    [TestMethod]
    public void EraserHitTestReturnsTopmostAnnotation()
    {
        var style = new AnnotationStyle();
        var rectangle = new RectangleAnnotation(new PhysicalRect(0, 0, 40, 40), style);
        var arrow = new ArrowAnnotation(new Point(0, 0), new Point(40, 40), style);
        var document = new AnnotationDocument();
        document.Add(rectangle);
        document.Add(arrow);

        Assert.AreSame(arrow, AnnotationHitTester.HitTest(document, new Point(20, 20)));
        Assert.AreSame(rectangle, AnnotationHitTester.HitTest(document, new Point(30, 5)));
        Assert.IsNull(AnnotationHitTester.HitTest(document, new Point(80, 80)));
    }
}

[TestClass]
public sealed class ScreenshotSessionTests
{
    [TestMethod]
    public void SelectionCanOnlyBeCreatedOnceAndToolChangesPreserveIt()
    {
        var session = CreateReadySession(new PhysicalRect(20, 30, 120, 80));
        var original = session.Selection;

        Assert.IsFalse(session.TryBeginSelection());
        session.Tool = AnnotationTool.Pen;

        Assert.AreEqual(ScreenshotSessionState.AnnotationReady, session.State);
        Assert.AreEqual(original, session.Selection);
        Assert.IsFalse(session.UpdateSelection(new PhysicalRect(0, 0, 40, 40)));
        Assert.AreEqual(original, session.Selection);
    }

    [TestMethod]
    public void PenDrawingKeepsThePenToolActive()
    {
        var session = CreateReadySession();
        session.Tool = AnnotationTool.Pen;

        Assert.IsTrue(session.TryBeginAnnotation());
        session.SetPreviewAnnotation(new PenAnnotation(
            [new Point(1, 1), new Point(10, 10)],
            session.Style));
        session.AddAnnotation(new PenAnnotation(
            [new Point(1, 1), new Point(10, 10)],
            session.Style));

        Assert.AreEqual(AnnotationTool.Pen, session.Tool);
        Assert.AreEqual(ScreenshotSessionState.AnnotationReady, session.State);
        Assert.AreEqual(1, session.Annotations.Items.Count);
    }

    [TestMethod]
    public void RectangleAndArrowPreviewsUpdateWhileDrawing()
    {
        var session = CreateReadySession();
        session.Tool = AnnotationTool.Rectangle;
        Assert.IsTrue(session.TryBeginAnnotation());
        session.SetPreviewAnnotation(new RectangleAnnotation(
            new PhysicalRect(2, 3, 10, 12),
            session.Style));
        session.SetPreviewAnnotation(new RectangleAnnotation(
            new PhysicalRect(2, 3, 30, 40),
            session.Style));

        var rectangle = session.PreviewAnnotation as RectangleAnnotation;
        Assert.IsNotNull(rectangle);
        Assert.AreEqual(new PhysicalRect(2, 3, 30, 40), rectangle.Rect);

        session.FinishAnnotationInteraction();
        session.Tool = AnnotationTool.Arrow;
        Assert.IsTrue(session.TryBeginAnnotation());
        session.SetPreviewAnnotation(new ArrowAnnotation(
            new Point(1, 2),
            new Point(50, 60),
            session.Style));

        var arrow = session.PreviewAnnotation as ArrowAnnotation;
        Assert.IsNotNull(arrow);
        Assert.AreEqual(new Point(50, 60), arrow.End);
    }

    [TestMethod]
    public void AnnotationCoordinatesAreLocalAndClamped()
    {
        var session = CreateReadySession(new PhysicalRect(-100, 50, 200, 100));

        Assert.IsTrue(session.ContainsDesktopPoint(new Point(-50, 75)));
        Assert.AreEqual(new Point(50, 25), session.ToAnnotationPoint(new Point(-50, 75)));
        Assert.AreEqual(new Point(0, 100), session.ToAnnotationPoint(new Point(-500, 500)));
    }

    [TestMethod]
    public void DeleteRequiresSelectionAndSupportsUndoRedo()
    {
        var session = CreateReadySession();
        var first = new RectangleAnnotation(new PhysicalRect(1, 1, 10, 10), session.Style);
        var second = new ArrowAnnotation(new Point(2, 2), new Point(20, 20), session.Style);
        session.AddAnnotation(first);
        session.AddAnnotation(second);

        session.DeleteSelected();
        Assert.AreEqual(2, session.Annotations.Items.Count);

        session.SelectAnnotation(second.Id);
        session.DeleteSelected();
        Assert.AreEqual(1, session.Annotations.Items.Count);
        session.Undo();
        Assert.AreEqual(2, session.Annotations.Items.Count);
        session.Redo();
        Assert.AreEqual(1, session.Annotations.Items.Count);
    }

    [TestMethod]
    public void NewAnnotationClearsRedoStack()
    {
        var session = CreateReadySession();
        session.AddAnnotation(new RectangleAnnotation(
            new PhysicalRect(1, 1, 10, 10),
            session.Style));
        session.Undo();
        Assert.IsTrue(session.CanRedo);

        session.AddAnnotation(new ArrowAnnotation(
            new Point(2, 2),
            new Point(20, 20),
            session.Style));

        Assert.IsFalse(session.CanRedo);
    }

    [TestMethod]
    public void ExistingAnnotationsLockResizeButAllowMove()
    {
        var session = CreateReadySession(new PhysicalRect(20, 30, 120, 80));
        var annotation = new RectangleAnnotation(
            new PhysicalRect(5, 6, 20, 30),
            session.Style);
        session.AddAnnotation(annotation);
        var localBounds = annotation.Rect;

        Assert.IsFalse(session.TryBeginRegionAdjustment(SelectionHandle.Right));
        Assert.IsTrue(session.TryBeginRegionAdjustment(SelectionHandle.Move));
        Assert.IsTrue(session.UpdateSelection(new PhysicalRect(40, 50, 120, 80)));
        session.FinishRegionInteraction();

        Assert.AreEqual(new PhysicalRect(40, 50, 120, 80), session.Selection);
        Assert.AreEqual(localBounds, annotation.Rect);
    }

    [DataTestMethod]
    [DataRow(AnnotationTool.Select)]
    [DataRow(AnnotationTool.Rectangle)]
    [DataRow(AnnotationTool.Arrow)]
    [DataRow(AnnotationTool.Pen)]
    [DataRow(AnnotationTool.Text)]
    [DataRow(AnnotationTool.Mosaic)]
    public void DoubleClickInsideSelectionCompletesForEveryIdleTool(AnnotationTool tool)
    {
        var session = CreateReadySession();
        session.Tool = tool;
        var annotationCount = session.Annotations.Items.Count;
        var completed = false;
        session.Completed += (_, _) => completed = true;

        var result = CaptureDoubleClickCompletion.TryComplete(
            session,
            ValidDoubleClick(),
            static () => { });

        Assert.IsTrue(result);
        Assert.IsTrue(completed);
        Assert.AreEqual(ScreenshotSessionState.Completing, session.State);
        Assert.AreEqual(annotationCount, session.Annotations.Items.Count);
    }

    [TestMethod]
    public void DoubleClickClearsTransientInputBeforeCompletion()
    {
        var session = CreateReadySession();
        session.Tool = AnnotationTool.Rectangle;
        var transientInputCleared = false;
        session.Completed += (_, _) => Assert.IsTrue(transientInputCleared);

        var result = CaptureDoubleClickCompletion.TryComplete(
            session,
            ValidDoubleClick(),
            () =>
            {
                transientInputCleared = true;
                session.SetPreviewAnnotation(null);
            });

        Assert.IsTrue(result);
        Assert.IsTrue(transientInputCleared);
        Assert.IsNull(session.PreviewAnnotation);
        Assert.AreEqual(0, session.Annotations.Items.Count);
    }

    [DataTestMethod]
    [DataRow("Toolbar")]
    [DataRow("PropertyPopup")]
    public void DoubleClickOnToolbarOrPropertyPopupDoesNotComplete(string source)
    {
        var session = CreateReadySession();
        var context = ValidDoubleClick() with { IsUiInput = true };

        Assert.IsFalse(CaptureDoubleClickCompletion.TryComplete(
            session,
            context,
            () => Assert.Fail($"{source} input must not prepare completion.")));
        Assert.AreEqual(ScreenshotSessionState.RegionReady, session.State);
    }

    [TestMethod]
    public void DoubleClickWhileEditingTextDoesNotComplete()
    {
        var session = CreateReadySession();
        session.Tool = AnnotationTool.Text;
        Assert.IsTrue(session.TryBeginTextEditing());

        var context = ValidDoubleClick() with { HasActiveTextEditor = true };
        Assert.IsFalse(CaptureDoubleClickCompletion.TryComplete(
            session,
            context,
            static () => { }));
        Assert.AreEqual(ScreenshotSessionState.EditingText, session.State);
    }

    [DataTestMethod]
    [DataRow(SelectionHandle.Move, ScreenshotSessionState.MovingRegion)]
    [DataRow(SelectionHandle.Right, ScreenshotSessionState.ResizingRegion)]
    public void DoubleClickWhileMovingOrResizingDoesNotComplete(
        SelectionHandle handle,
        ScreenshotSessionState expectedState)
    {
        var session = CreateReadySession();
        Assert.IsTrue(session.TryBeginRegionAdjustment(handle));
        Assert.AreEqual(expectedState, session.State);

        Assert.IsFalse(CaptureDoubleClickCompletion.TryComplete(
            session,
            ValidDoubleClick() with { HasPointerInteraction = true },
            static () => { }));
        Assert.AreEqual(expectedState, session.State);
    }

    [TestMethod]
    public void DoubleClickWhileDrawingDoesNotComplete()
    {
        var session = CreateReadySession();
        session.Tool = AnnotationTool.Pen;
        Assert.IsTrue(session.TryBeginAnnotation());

        Assert.IsFalse(CaptureDoubleClickCompletion.TryComplete(
            session,
            ValidDoubleClick() with { HasPointerInteraction = true },
            static () => { }));
        Assert.AreEqual(ScreenshotSessionState.DrawingAnnotation, session.State);
    }

    [TestMethod]
    public void DoubleClickOutsideSelectionOrOnResizeHandleDoesNotComplete()
    {
        var outsideSession = CreateReadySession();
        Assert.IsFalse(CaptureDoubleClickCompletion.TryComplete(
            outsideSession,
            ValidDoubleClick() with { IsInsideSelection = false },
            static () => { }));

        var handleSession = CreateReadySession();
        Assert.IsFalse(CaptureDoubleClickCompletion.TryComplete(
            handleSession,
            ValidDoubleClick() with { IsResizeHandle = true },
            static () => { }));
    }

    [TestMethod]
    public void DoubleClickDoesNotReenterTerminalSession()
    {
        var completingSession = CreateReadySession();
        Assert.IsTrue(completingSession.Complete());
        Assert.IsFalse(CaptureDoubleClickCompletion.TryComplete(
            completingSession,
            ValidDoubleClick(),
            static () => { }));

        var cancelledSession = CreateReadySession();
        cancelledSession.Cancel();
        Assert.IsFalse(CaptureDoubleClickCompletion.TryComplete(
            cancelledSession,
            ValidDoubleClick(),
            static () => { }));
    }

    [DataTestMethod]
    [DataRow(AnnotationTool.Rectangle)]
    [DataRow(AnnotationTool.Arrow)]
    [DataRow(AnnotationTool.Pen)]
    [DataRow(AnnotationTool.Mosaic)]
    public void NormalDrawingDragCanStillStartAndFinish(AnnotationTool tool)
    {
        var session = CreateReadySession();
        session.Tool = tool;

        Assert.IsTrue(session.TryBeginAnnotation());
        Assert.AreEqual(ScreenshotSessionState.DrawingAnnotation, session.State);

        session.FinishAnnotationInteraction();
        Assert.AreEqual(ScreenshotSessionState.AnnotationReady, session.State);
        Assert.AreEqual(0, session.Annotations.Items.Count);
    }

    [DataTestMethod]
    [DataRow(AnnotationTool.Select)]
    [DataRow(AnnotationTool.Rectangle)]
    [DataRow(AnnotationTool.Arrow)]
    [DataRow(AnnotationTool.Pen)]
    [DataRow(AnnotationTool.Text)]
    [DataRow(AnnotationTool.Mosaic)]
    public void DirectCancelEndsTheEntireSessionForEveryActiveTool(AnnotationTool tool)
    {
        var session = CreateReadySession();
        session.Tool = tool;
        if (tool == AnnotationTool.Text)
        {
            Assert.IsTrue(session.TryBeginTextEditing());
        }
        else if (tool != AnnotationTool.Select)
        {
            Assert.IsTrue(session.TryBeginAnnotation());
        }

        session.Cancel();

        Assert.AreEqual(ScreenshotSessionState.Cancelled, session.State);
    }

    [TestMethod]
    public void TextEditingBlocksWholeScreenshotCompletion()
    {
        var session = CreateReadySession();
        session.Tool = AnnotationTool.Text;

        Assert.IsTrue(session.TryBeginTextEditing());
        Assert.IsFalse(session.Complete());
        Assert.AreEqual(ScreenshotSessionState.EditingText, session.State);

        session.FinishTextEditing();
        Assert.AreEqual(ScreenshotSessionState.AnnotationReady, session.State);
    }

    [TestMethod]
    public void TooSmallSelectionReturnsToInitialSelectionState()
    {
        var session = CreateSession();
        Assert.IsTrue(session.TryBeginSelection());
        Assert.IsTrue(session.UpdateSelection(new PhysicalRect(10, 10, 3, 4)));

        session.FinishRegionInteraction();

        Assert.IsNull(session.Selection);
        Assert.AreEqual(ScreenshotSessionState.SelectingRegion, session.State);
    }

    [TestMethod]
    public void MovingSelectionAtDesktopEdgePreservesItsSize()
    {
        var session = CreateReadySession(new PhysicalRect(20, 30, 120, 80));
        Assert.IsTrue(session.TryBeginRegionAdjustment(SelectionHandle.Move));
        Assert.IsTrue(session.UpdateSelection(new PhysicalRect(-500, -500, 120, 80)));
        session.FinishRegionInteraction();

        Assert.AreEqual(new PhysicalRect(-200, -100, 120, 80), session.Selection);
    }

    [TestMethod]
    public void SelectionHitTestSupportsAllEdgesCornersAndOutsideTolerance()
    {
        var selection = new Rect(20, 30, 100, 80);

        Assert.AreEqual(SelectionHandle.Left, SelectionHitTester.HitTest(selection, new Point(17, 70), 7));
        Assert.AreEqual(SelectionHandle.Right, SelectionHitTester.HitTest(selection, new Point(123, 70), 7));
        Assert.AreEqual(SelectionHandle.Top, SelectionHitTester.HitTest(selection, new Point(70, 27), 7));
        Assert.AreEqual(SelectionHandle.Bottom, SelectionHitTester.HitTest(selection, new Point(70, 113), 7));
        Assert.AreEqual(SelectionHandle.TopLeft, SelectionHitTester.HitTest(selection, new Point(17, 27), 7));
        Assert.AreEqual(SelectionHandle.TopRight, SelectionHitTester.HitTest(selection, new Point(123, 27), 7));
        Assert.AreEqual(SelectionHandle.BottomLeft, SelectionHitTester.HitTest(selection, new Point(17, 113), 7));
        Assert.AreEqual(SelectionHandle.BottomRight, SelectionHitTester.HitTest(selection, new Point(123, 113), 7));
        Assert.AreEqual(SelectionHandle.Move, SelectionHitTester.HitTest(selection, new Point(70, 70), 7));
        Assert.AreEqual(SelectionHandle.None, SelectionHitTester.HitTest(selection, new Point(0, 0), 7));
    }

    private static ScreenshotSession CreateReadySession()
    {
        return CreateReadySession(new PhysicalRect(0, 0, 100, 80));
    }

    private static CaptureDoubleClickContext ValidDoubleClick()
    {
        return new CaptureDoubleClickContext(
            IsInsideSelection: true,
            IsUiInput: false,
            IsResizeHandle: false,
            HasPointerInteraction: false,
            HasActiveTextEditor: false);
    }

    private static ScreenshotSession CreateReadySession(PhysicalRect selection)
    {
        var session = CreateSession();
        Assert.IsTrue(session.TryBeginSelection());
        Assert.IsTrue(session.UpdateSelection(selection));
        session.FinishRegionInteraction();
        Assert.AreEqual(ScreenshotSessionState.RegionReady, session.State);
        return session;
    }

    private static ScreenshotSession CreateSession()
    {
        var bounds = new PhysicalRect(-200, -100, 600, 400);
        var stride = bounds.Width * 4;
        var bitmap = BitmapSource.Create(
            bounds.Width,
            bounds.Height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            new byte[stride * bounds.Height],
            stride);
        bitmap.Freeze();
        var monitor = new MonitorInfo(IntPtr.Zero, bounds, bounds, 1, 1);
        return new ScreenshotSession(new CapturedScreen(bitmap, bounds), [monitor]);
    }
}

[TestClass]
public sealed class CaptureUiTests
{
    [TestMethod]
    public void ToolbarStateTracksActiveToolAndAvailableProperties()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);

        var initial = CaptureToolbarState.FromSession(session);
        Assert.AreEqual(AnnotationTool.Select, initial.ActiveTool);
        Assert.IsFalse(initial.ShowColor);
        Assert.IsFalse(initial.ShowLineWidth);
        Assert.IsFalse(initial.ShowFontSize);

        session.Tool = AnnotationTool.Pen;
        var pen = CaptureToolbarState.FromSession(session);
        Assert.AreEqual(AnnotationTool.Pen, pen.ActiveTool);
        Assert.IsTrue(pen.ShowColor);
        Assert.IsTrue(pen.ShowLineWidth);
        Assert.IsFalse(pen.ShowFontSize);

        session.Tool = AnnotationTool.Text;
        var text = CaptureToolbarState.FromSession(session);
        Assert.IsTrue(text.ShowColor);
        Assert.IsFalse(text.ShowLineWidth);
        Assert.IsTrue(text.ShowFontSize);

        session.Tool = AnnotationTool.Mosaic;
        var mosaic = CaptureToolbarState.FromSession(session);
        Assert.IsFalse(mosaic.ShowColor);
        Assert.IsFalse(mosaic.ShowLineWidth);
        Assert.IsFalse(mosaic.ShowFontSize);
        Assert.IsFalse(mosaic.ShowMosaicSize);
    }

    [TestMethod]
    public void LineWidthSelectionMatchesTheCurrentStyleValue()
    {
        Assert.IsTrue(CaptureToolbarState.IsLineWidthSelected(3, 3));
        Assert.IsTrue(CaptureToolbarState.IsLineWidthSelected(3, 3.005));
        Assert.IsFalse(CaptureToolbarState.IsLineWidthSelected(3, 5));
    }

    [TestMethod]
    public void ColorToolbarIconUsesATallDropletSilhouette()
    {
        StaTest.Run(() =>
        {
            var ownsApplication = Application.Current is null;
            var application = Application.Current ?? new Application();
            try
            {
                var dictionary = new ResourceDictionary
                {
                    Source = new Uri(
                        "/LiteShot.App;component/Icons/ToolbarIcons.xaml",
                        UriKind.Relative)
                };
                var geometry = (Geometry)dictionary["Icon.Color"];

                Assert.IsTrue(geometry.Bounds.Height > geometry.Bounds.Width);
                Assert.IsTrue(geometry.Bounds.Top < 4);
            }
            finally
            {
                if (ownsApplication)
                {
                    application.Shutdown();
                }
            }
        });
    }

    [TestMethod]
    public void DeleteUndoAndRedoAvailabilityReflectsSessionState()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);

        var empty = CaptureToolbarState.FromSession(session);
        Assert.IsFalse(empty.CanDelete);
        Assert.IsFalse(empty.CanUndo);
        Assert.IsFalse(empty.CanRedo);

        var annotation = new RectangleAnnotation(
            new PhysicalRect(2, 3, 20, 16),
            session.Style);
        session.AddAnnotation(annotation);
        var added = CaptureToolbarState.FromSession(session);
        Assert.IsFalse(added.CanDelete);
        Assert.IsTrue(added.CanUndo);
        Assert.IsFalse(added.CanRedo);

        session.SelectAnnotation(annotation.Id);
        Assert.IsTrue(CaptureToolbarState.FromSession(session).CanDelete);
        session.Undo();
        var undone = CaptureToolbarState.FromSession(session);
        Assert.IsFalse(undone.CanDelete);
        Assert.IsFalse(undone.CanUndo);
        Assert.IsTrue(undone.CanRedo);
    }

    [TestMethod]
    public void EditToolbarCommandsDoNotChangeTheActiveTool()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);
        session.Tool = AnnotationTool.Pen;
        var annotation = new RectangleAnnotation(
            new PhysicalRect(2, 3, 20, 16),
            session.Style);
        session.AddAnnotation(annotation);
        session.SelectAnnotation(annotation.Id);

        CaptureToolbarCommandRouter.Execute(
            CaptureToolbarCommand.Delete,
            session,
            static () => { });
        Assert.AreEqual(AnnotationTool.Pen, session.Tool);

        CaptureToolbarCommandRouter.Execute(
            CaptureToolbarCommand.Undo,
            session,
            static () => { });
        Assert.AreEqual(AnnotationTool.Pen, session.Tool);

        CaptureToolbarCommandRouter.Execute(
            CaptureToolbarCommand.Redo,
            session,
            static () => { });
        Assert.AreEqual(AnnotationTool.Pen, session.Tool);
    }

    [TestMethod]
    public void OutputToolbarCommandsInvokeExistingActions()
    {
        using var completeCapture = CreateCapture();
        var completeSession = CreateReadySession(completeCapture);
        var completed = false;
        var saved = false;
        completeSession.Completed += (_, _) => completed = true;

        CaptureToolbarCommandRouter.Execute(
            CaptureToolbarCommand.Save,
            completeSession,
            () => saved = true);
        Assert.IsTrue(saved);
        Assert.AreEqual(AnnotationTool.Select, completeSession.Tool);

        CaptureToolbarCommandRouter.Execute(
            CaptureToolbarCommand.Complete,
            completeSession,
            static () => { });
        Assert.IsTrue(completed);

        using var cancelCapture = CreateCapture();
        var cancelSession = CreateReadySession(cancelCapture);
        var cancelled = false;
        cancelSession.Cancelled += (_, _) => cancelled = true;
        CaptureToolbarCommandRouter.Execute(
            CaptureToolbarCommand.Cancel,
            cancelSession,
            static () => { });
        Assert.IsTrue(cancelled);
    }

    [TestMethod]
    public void ToolbarPositionStaysWithinTheViewport()
    {
        var viewport = new Size(400, 300);
        var toolbar = new Size(280, 44);
        var selections = new[]
        {
            new Rect(350, 20, 40, 80),
            new Rect(120, 250, 120, 40),
            new Rect(10, 0, 300, 300)
        };

        foreach (var selection in selections)
        {
            var point = OverlayLayout.PositionToolbar(selection, toolbar, viewport, 8);
            Assert.IsTrue(point.X >= 0);
            Assert.IsTrue(point.Y >= 0);
            Assert.IsTrue(point.X + toolbar.Width <= viewport.Width);
            Assert.IsTrue(point.Y + toolbar.Height <= viewport.Height);
        }
    }

    [TestMethod]
    public void SizeBadgePositionStaysWithinTheViewport()
    {
        var viewport = new Size(300, 200);
        var badge = new Size(104, 24);
        var selections = new[]
        {
            new Rect(-40, 2, 200, 100),
            new Rect(270, 170, 80, 20)
        };

        foreach (var selection in selections)
        {
            var point = OverlayLayout.PositionSizeBadge(selection, badge, viewport, 6);
            Assert.IsTrue(point.X >= 0);
            Assert.IsTrue(point.Y >= 0);
            Assert.IsTrue(point.X + badge.Width <= viewport.Width);
            Assert.IsTrue(point.Y + badge.Height <= viewport.Height);
        }
    }

    [TestMethod]
    public void ToolbarUsesTheMonitorWithTheLargestSelectionArea()
    {
        var left = new MonitorInfo(
            new IntPtr(1),
            new PhysicalRect(-1920, 0, 1920, 1080),
            new PhysicalRect(-1920, 0, 1920, 1040),
            1,
            1);
        var right = new MonitorInfo(
            new IntPtr(2),
            new PhysicalRect(0, 0, 1920, 1080),
            new PhysicalRect(0, 0, 1920, 1040),
            1.5,
            1.5);
        var selection = new PhysicalRect(-200, 100, 800, 500);

        Assert.IsFalse(OverlayLayout.IsToolbarHost(selection, left, [left, right]));
        Assert.IsTrue(OverlayLayout.IsToolbarHost(selection, right, [left, right]));
    }

    [TestMethod]
    public void ToolbarInputIsRecognizedAsUiRatherThanCanvasInput()
    {
        StaTest.Run(() =>
        {
            var toolbar = new Grid();
            var button = new Button();
            var outside = new Border();
            toolbar.Children.Add(button);

            Assert.IsTrue(OverlayInputRouting.IsWithin(toolbar, toolbar));
            Assert.IsTrue(OverlayInputRouting.IsWithin(toolbar, button));
            Assert.IsFalse(OverlayInputRouting.IsWithin(toolbar, outside));
        });
    }

    private static CapturedScreen CreateCapture()
    {
        var bounds = new PhysicalRect(-200, -100, 600, 400);
        var stride = bounds.Width * 4;
        var bitmap = BitmapSource.Create(
            bounds.Width,
            bounds.Height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            new byte[stride * bounds.Height],
            stride);
        bitmap.Freeze();
        return new CapturedScreen(bitmap, bounds);
    }

    private static ScreenshotSession CreateReadySession(CapturedScreen capture)
    {
        var monitor = new MonitorInfo(IntPtr.Zero, capture.Bounds, capture.Bounds, 1, 1);
        var session = new ScreenshotSession(capture, [monitor]);
        Assert.IsTrue(session.TryBeginSelection());
        Assert.IsTrue(session.UpdateSelection(new PhysicalRect(0, 0, 100, 80)));
        session.FinishRegionInteraction();
        return session;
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

    [TestMethod]
    public void ComposeAppliesRealMosaicOnlyInsideAnnotation()
    {
        StaTest.Run(() =>
        {
            var source = CreateCheckerboardBitmap(24, 12);
            var annotations = new AnnotationDocument();
            annotations.Add(new MosaicAnnotation(new PhysicalRect(0, 0, 12, 12), new AnnotationStyle()));

            var composed = PngImageFileService.Compose(source, annotations);

            CollectionAssert.AreEqual(ReadPixel(composed, 1, 1), ReadPixel(composed, 2, 1));
            CollectionAssert.AreNotEqual(ReadPixel(composed, 13, 1), ReadPixel(composed, 14, 1));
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

    private static BitmapSource CreateCheckerboardBitmap(int width, int height)
    {
        var stride = width * 4;
        var pixels = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = (y * stride) + (x * 4);
                pixels[offset] = (x + y) % 2 == 0 ? (byte)0 : (byte)255;
                pixels[offset + 1] = 0;
                pixels[offset + 2] = (x + y) % 2 == 0 ? (byte)255 : (byte)0;
                pixels[offset + 3] = 255;
            }
        }

        var bitmap = BitmapSource.Create(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null,
            pixels,
            stride);
        bitmap.Freeze();
        return bitmap;
    }

    private static byte[] ReadPixel(BitmapSource bitmap, int x, int y)
    {
        var converted = bitmap.Format == PixelFormats.Bgra32
            ? bitmap
            : new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
        var pixel = new byte[4];
        converted.CopyPixels(new Int32Rect(x, y, 1, 1), pixel, 4, 0);
        return pixel;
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
