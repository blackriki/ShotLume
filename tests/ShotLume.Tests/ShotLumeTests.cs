using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Runtime.ExceptionServices;
using ShotLume.App.Annotation;
using ShotLume.App.Capture;
using ShotLume.App.Diagnostics;
using ShotLume.App.Geometry;
using ShotLume.App.Input;
using ShotLume.App.Output;
using ShotLume.App.Overlay;
using ShotLume.App.Settings;
using ShotLume.App.Startup;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ShotLume.Tests;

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

    [TestMethod]
    public void MissingFontSizeUsesTheBackwardCompatibleDefault()
    {
        using var directory = TestDirectory.Create();
        var settingsPath = Path.Combine(directory.Path, "settings.json");
        File.WriteAllText(settingsPath, """{"StartWithWindows":true}""");
        var store = new AppSettingsStore(settingsPath, new FileLogger(directory.Path));

        var settings = store.Load();

        Assert.AreEqual(24, settings.LastFontSize);
        Assert.IsTrue(settings.StartWithWindows);
    }
}

[TestClass]
public sealed class SettingsEditorTests
{
    [TestMethod]
    public void EditorLoadsCurrentSettingsWithoutMutatingTheSource()
    {
        var source = AppSettings.Default;
        source.HotKey = new HotKeySettings { Alt = true, Control = false, Key = Key.B };
        source.StartWithWindows = true;
        source.LastLineWidth = 5;
        source.LastFontSize = 32;
        var editor = new SettingsEditorState(source);

        Assert.AreEqual("Alt+B", editor.HotKey.DisplayText);
        Assert.IsTrue(editor.StartWithWindows);
        Assert.IsTrue(editor.IsLineWidthSelected(5));
        Assert.IsTrue(editor.IsFontSizeSelected(32));

        editor.HotKey.SetControl(true);
        editor.StartWithWindows = false;
        editor.SelectLineWidth(1);

        Assert.IsFalse(source.HotKey.Control);
        Assert.IsTrue(source.StartWithWindows);
        Assert.AreEqual(5, source.LastLineWidth);
    }

    [TestMethod]
    public void MissingMainKeyDisablesSave()
    {
        var settings = AppSettings.Default;
        settings.HotKey.Key = Key.None;

        var editor = new SettingsEditorState(settings);

        Assert.IsFalse(editor.CanSave);
    }

    [TestMethod]
    public void InvalidMainKeysAreRejected()
    {
        var editor = new HotKeyEditorState(HotKeySettings.Default);

        Assert.IsFalse(editor.TrySetMainKey(Key.LeftCtrl));
        Assert.IsFalse(editor.TrySetMainKey(Key.RightAlt));
        Assert.IsFalse(editor.TrySetMainKey(Key.System));
        Assert.IsTrue(editor.TrySetMainKey(Key.F8));
        Assert.AreEqual(Key.F8, editor.Key);
    }

    [TestMethod]
    public void EditingTheHotKeyClearsAnInlineConflict()
    {
        var editor = new SettingsEditorState(AppSettings.Default);
        editor.SetSaveFailure(SettingsSaveFailure.HotKeyConflict);
        Assert.IsNotNull(editor.HotKeyError);

        editor.HotKey.SetShift(true);

        Assert.IsNull(editor.HotKeyError);
    }

    [TestMethod]
    public void AnnotationChoicesExposeExactlyOneSelectedValue()
    {
        var editor = new SettingsEditorState(AppSettings.Default);
        editor.SelectColor(Colors.Blue);
        editor.SelectLineWidth(8);
        editor.SelectFontSize(16);

        Assert.IsTrue(editor.IsColorSelected(Colors.Blue));
        Assert.IsFalse(editor.IsColorSelected(Colors.Red));
        Assert.AreEqual(1, SettingsEditorState.SupportedLineWidths.Count(editor.IsLineWidthSelected));
        Assert.AreEqual(1, SettingsEditorState.SupportedFontSizes.Count(editor.IsFontSizeSelected));
        Assert.IsTrue(editor.IsLineWidthSelected(8));
        Assert.IsTrue(editor.IsFontSizeSelected(16));
    }

    [TestMethod]
    public void PngIsStaticOutputInformation()
    {
        var editor = new SettingsEditorState(AppSettings.Default);

        Assert.AreEqual("PNG", editor.DefaultSaveFormatText);
        Assert.IsFalse(editor.HasInteractiveSaveFormatSelection);
        Assert.AreEqual("png", editor.CreateSettings().DefaultSaveFormat);
    }
}

[TestClass]
public sealed class SettingsSaveCoordinatorTests
{
    [TestMethod]
    public void ValidSettingsCommitOnlyAfterStartupAndPersistenceSucceed()
    {
        var current = AppSettings.Default;
        var draft = current.Clone();
        draft.HotKey.Key = Key.B;
        draft.StartWithWindows = true;
        var actions = new List<string>();
        var update = new RecordingHotKeyUpdate(
            commitResult: true,
            onCommit: () => actions.Add("commit"));
        AppSettings? persisted = null;
        var coordinator = new SettingsSaveCoordinator(
            () => current.Clone(),
            _ =>
            {
                actions.Add("register");
                return update;
            },
            _ =>
            {
                actions.Add("startup");
                return true;
            },
            settings =>
            {
                actions.Add("save");
                persisted = settings.Clone();
                return true;
            });

        var result = coordinator.Save(draft);

        Assert.IsTrue(result.Success);
        CollectionAssert.AreEqual(
            new[] { "register", "startup", "save", "commit" },
            actions);
        Assert.AreEqual(Key.B, persisted?.HotKey.Key);
        Assert.IsFalse(update.OldRegistrationActive);
    }

    [TestMethod]
    public void HotKeyConflictKeepsOriginalRegistrationAndDoesNotPersist()
    {
        var current = AppSettings.Default;
        var draft = current.Clone();
        draft.HotKey.Key = Key.B;
        var startupCalled = false;
        var saveCalled = false;
        var coordinator = new SettingsSaveCoordinator(
            () => current.Clone(),
            _ => null,
            _ =>
            {
                startupCalled = true;
                return true;
            },
            _ =>
            {
                saveCalled = true;
                return true;
            });

        var result = coordinator.Save(draft);

        Assert.AreEqual(SettingsSaveFailure.HotKeyConflict, result.Failure);
        Assert.IsFalse(startupCalled);
        Assert.IsFalse(saveCalled);
        Assert.AreEqual(Key.A, current.HotKey.Key);
    }

    [TestMethod]
    public void StartupFailureRollsBackCandidateAndSkipsPersistence()
    {
        var current = AppSettings.Default;
        var draft = current.Clone();
        draft.HotKey.Key = Key.B;
        draft.StartWithWindows = true;
        var update = new RecordingHotKeyUpdate();
        var saveCalled = false;
        var startupValues = new List<bool>();
        var coordinator = new SettingsSaveCoordinator(
            () => current.Clone(),
            _ => update,
            enabled =>
            {
                startupValues.Add(enabled);
                return false;
            },
            _ =>
            {
                saveCalled = true;
                return true;
            });

        var result = coordinator.Save(draft);

        Assert.AreEqual(SettingsSaveFailure.StartupUpdate, result.Failure);
        Assert.IsTrue(update.OldRegistrationActive);
        Assert.IsFalse(update.CandidateRegistrationActive);
        Assert.IsFalse(saveCalled);
        CollectionAssert.AreEqual(new[] { true, false }, startupValues);
    }

    [TestMethod]
    public void PersistenceFailureRestoresStartupAndCandidateRegistration()
    {
        var current = AppSettings.Default;
        var draft = current.Clone();
        draft.HotKey.Key = Key.B;
        draft.StartWithWindows = true;
        var update = new RecordingHotKeyUpdate();
        var startupValues = new List<bool>();
        var coordinator = new SettingsSaveCoordinator(
            () => current.Clone(),
            _ => update,
            enabled =>
            {
                startupValues.Add(enabled);
                return true;
            },
            _ => false);

        var result = coordinator.Save(draft);

        Assert.AreEqual(SettingsSaveFailure.Persistence, result.Failure);
        CollectionAssert.AreEqual(new[] { true, false }, startupValues);
        Assert.IsTrue(update.OldRegistrationActive);
        Assert.IsFalse(update.CandidateRegistrationActive);
    }

    [TestMethod]
    public void HotKeyCommitFailureRestoresPersistedAndStartupSettings()
    {
        var current = AppSettings.Default;
        var draft = current.Clone();
        draft.HotKey.Key = Key.B;
        draft.StartWithWindows = true;
        var update = new RecordingHotKeyUpdate(commitResult: false);
        var startupValues = new List<bool>();
        var savedValues = new List<AppSettings>();
        var coordinator = new SettingsSaveCoordinator(
            () => current.Clone(),
            _ => update,
            enabled =>
            {
                startupValues.Add(enabled);
                return true;
            },
            settings =>
            {
                savedValues.Add(settings.Clone());
                return true;
            });

        var result = coordinator.Save(draft);

        Assert.AreEqual(SettingsSaveFailure.CommitHotKey, result.Failure);
        Assert.AreEqual(2, savedValues.Count);
        Assert.AreEqual(Key.B, savedValues[0].HotKey.Key);
        Assert.AreEqual(Key.A, savedValues[1].HotKey.Key);
        CollectionAssert.AreEqual(new[] { true, false }, startupValues);
        Assert.IsTrue(update.OldRegistrationActive);
        Assert.IsFalse(update.CandidateRegistrationActive);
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
    public void DoubleClickCommitGateDefersCompletionUntilPointerUpCommit()
    {
        var session = CreateReadySession();
        var gate = new CaptureDoubleClickCommitGate();
        var completed = false;
        session.Completed += (_, _) => completed = true;

        Assert.IsTrue(gate.TryArm(session, ValidDoubleClick()));
        Assert.IsTrue(gate.IsPending);
        Assert.IsFalse(completed);
        Assert.AreEqual(ScreenshotSessionState.RegionReady, session.State);

        Assert.IsTrue(gate.TryCommit(session, static () => { }));
        Assert.IsFalse(gate.IsPending);
        Assert.IsTrue(completed);
        Assert.AreEqual(ScreenshotSessionState.Completing, session.State);
    }

    [TestMethod]
    public void DoubleClickCommitGateResetDiscardsPendingCompletion()
    {
        var session = CreateReadySession();
        var gate = new CaptureDoubleClickCommitGate();

        Assert.IsTrue(gate.TryArm(session, ValidDoubleClick()));
        gate.Reset();

        Assert.IsFalse(gate.TryCommit(
            session,
            () => Assert.Fail("A reset completion must not commit.")));
        Assert.AreEqual(ScreenshotSessionState.RegionReady, session.State);
    }

    [TestMethod]
    public void DoubleClickCommitGateRejectsInvalidInputBeforePointerUp()
    {
        var session = CreateReadySession();
        var gate = new CaptureDoubleClickCommitGate();

        Assert.IsFalse(gate.TryArm(
            session,
            ValidDoubleClick() with { IsUiInput = true }));
        Assert.IsFalse(gate.IsPending);
        Assert.AreEqual(ScreenshotSessionState.RegionReady, session.State);
    }

    [TestMethod]
    public void CompletionFailureRestoresTheInteractiveSession()
    {
        var session = CreateReadySession();
        session.Tool = AnnotationTool.Rectangle;
        session.Completed += (_, _) => session.ResumeAfterCompletionFailure();

        Assert.IsFalse(session.Complete());
        Assert.AreEqual(ScreenshotSessionState.AnnotationReady, session.State);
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
    [DataRow("ContextPropertyBar")]
    public void DoubleClickOnToolbarOrContextPropertyBarDoesNotComplete(string source)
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
    public void MainToolbarStateTracksOnlyToolAndCommandAvailability()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);

        var initial = CaptureToolbarState.FromSession(session);
        Assert.AreEqual(AnnotationTool.Select, initial.ActiveTool);
        Assert.IsFalse(initial.CanDelete);
        Assert.IsFalse(initial.CanUndo);
        Assert.IsFalse(initial.CanRedo);

        session.Tool = AnnotationTool.Pen;
        var pen = CaptureToolbarState.FromSession(session);
        Assert.AreEqual(AnnotationTool.Pen, pen.ActiveTool);
    }

    [TestMethod]
    public void SelectToolHidesTheContextPropertyBar()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);

        var state = ContextPropertyBarState.FromSession(session);

        Assert.IsFalse(state.IsVisible);
        Assert.IsFalse(state.ShowLineWidth);
        Assert.IsFalse(state.ShowColor);
        Assert.IsFalse(state.ShowFontSize);
    }

    [DataTestMethod]
    [DataRow(AnnotationTool.Rectangle)]
    [DataRow(AnnotationTool.Arrow)]
    [DataRow(AnnotationTool.Pen)]
    public void StrokeToolsShowLineWidthAndColor(AnnotationTool tool)
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);
        session.Tool = tool;

        var state = ContextPropertyBarState.FromSession(session);

        Assert.IsTrue(state.IsVisible);
        Assert.IsTrue(state.ShowLineWidth);
        Assert.IsTrue(state.ShowColor);
        Assert.IsFalse(state.ShowFontSize);
    }

    [TestMethod]
    public void TextToolShowsFontSizeAndColor()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);
        session.Tool = AnnotationTool.Text;

        var state = ContextPropertyBarState.FromSession(session);

        Assert.IsTrue(state.IsVisible);
        Assert.IsFalse(state.ShowLineWidth);
        Assert.IsTrue(state.ShowColor);
        Assert.IsTrue(state.ShowFontSize);
    }

    [TestMethod]
    public void MosaicHidesTheContextBarBecauseItsRendererParametersAreFixed()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);
        session.Tool = AnnotationTool.Mosaic;

        var state = ContextPropertyBarState.FromSession(session);

        Assert.IsFalse(state.IsVisible);
        Assert.IsFalse(state.ShowLineWidth);
        Assert.IsFalse(state.ShowColor);
        Assert.IsFalse(state.ShowFontSize);
        Assert.IsFalse(ContextPropertyCommandRouter.SetLineWidth(session, 8));
        Assert.IsFalse(ContextPropertyCommandRouter.SetFontSize(session, 32));
        Assert.AreEqual(AnnotationTool.Mosaic, session.Tool);
        Assert.IsFalse(typeof(ContextPropertyBarState).GetProperties().Any(property =>
            property.Name.Contains("Mosaic", StringComparison.Ordinal)));
        Assert.IsFalse(typeof(OverlayWindow).GetMethods(
                BindingFlags.Instance | BindingFlags.NonPublic)
            .Any(method => method.Name.Contains("FixedMosaic", StringComparison.Ordinal)));
    }

    [TestMethod]
    public void SwitchingBackToAToolRestoresTheCurrentSessionStyle()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);
        var blue = Color.FromRgb(22, 119, 255);
        session.Tool = AnnotationTool.Pen;
        Assert.IsTrue(ContextPropertyCommandRouter.SetLineWidth(session, 8));
        Assert.IsTrue(ContextPropertyCommandRouter.SetColor(session, blue));

        session.Tool = AnnotationTool.Text;
        Assert.IsTrue(ContextPropertyCommandRouter.SetFontSize(session, 32));
        session.Tool = AnnotationTool.Pen;

        var restored = ContextPropertyBarState.FromSession(session);
        Assert.IsTrue(restored.IsLineWidthSelected(8));
        Assert.IsTrue(restored.IsColorSelected(blue));
        Assert.AreEqual(32, session.Style.FontSize);
    }

    [TestMethod]
    public void PropertySelectionMatchesTheCurrentStyleValues()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);
        session.Tool = AnnotationTool.Text;
        session.Style.Color = Colors.Purple;
        session.Style.LineWidth = 3.005;
        session.Style.FontSize = 24;

        var state = ContextPropertyBarState.FromSession(session);

        Assert.IsTrue(state.IsLineWidthSelected(3));
        Assert.IsFalse(state.IsLineWidthSelected(5));
        Assert.IsTrue(state.IsFontSizeSelected(24));
        Assert.IsFalse(state.IsFontSizeSelected(20));
        Assert.IsTrue(state.IsColorSelected(Colors.Purple));
    }

    [TestMethod]
    public void PropertyCommandsDoNotChangeToolSelectionOrInteractionState()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);
        session.Tool = AnnotationTool.Pen;
        var expectedState = session.State;

        Assert.IsTrue(ContextPropertyCommandRouter.SetLineWidth(session, 5));
        Assert.IsTrue(ContextPropertyCommandRouter.SetColor(session, Colors.Green));

        Assert.AreEqual(AnnotationTool.Pen, session.Tool);
        Assert.AreEqual(expectedState, session.State);
        Assert.AreEqual(0, session.Annotations.Items.Count);
        Assert.IsNotNull(session.Selection);

        session.Tool = AnnotationTool.Text;
        expectedState = session.State;
        Assert.IsTrue(ContextPropertyCommandRouter.SetFontSize(session, 20));
        Assert.AreEqual(AnnotationTool.Text, session.Tool);
        Assert.AreEqual(expectedState, session.State);
    }

    [TestMethod]
    public void ThemeAndSettingsWindowLoadInARealWpfApplication()
    {
        StaTest.Run(() =>
        {
            var ownsApplication = Application.Current is null;
            var application = Application.Current ?? new Application();
            try
            {
                application.Resources.MergedDictionaries.Add(new ResourceDictionary
                {
                    Source = new Uri(
                        "/ShotLume;component/Styles/ShotLumeTheme.xaml",
                        UriKind.Relative)
                });
                var geometry = (Geometry)application.FindResource("Icon.Color");
                var mosaicGeometry = (GeometryGroup)application.FindResource("Icon.Mosaic");
                var toolbarHover = (SolidColorBrush)application.FindResource("Toolbar.Hover");
                var toolbarActive = (SolidColorBrush)application.FindResource("Toolbar.Active");
                var contextStyle = (Style)application.FindResource("ContextPropertyOptionStyle");

                Assert.IsTrue(geometry.Bounds.Height > geometry.Bounds.Width);
                Assert.IsTrue(geometry.Bounds.Top < 4);
                var mosaicRects = mosaicGeometry.Children
                    .Cast<RectangleGeometry>()
                    .ToArray();
                Assert.AreEqual(FillRule.EvenOdd, mosaicGeometry.FillRule);
                Assert.AreEqual(3, mosaicRects.Length);
                Assert.AreEqual(new Rect(3, 3, 14, 14), mosaicRects[0].Rect);
                Assert.AreEqual(new Rect(4.3, 4.3, 5.3, 5.3), mosaicRects[1].Rect);
                Assert.AreEqual(new Rect(10.4, 10.4, 5.3, 5.3), mosaicRects[2].Rect);
                Assert.IsTrue(mosaicRects[1].Rect.Right < mosaicRects[2].Rect.Left);
                Assert.IsTrue(mosaicRects[1].Rect.Bottom < mosaicRects[2].Rect.Top);
                Assert.AreNotEqual(toolbarHover.Color, toolbarActive.Color);
                Assert.IsTrue(contextStyle.Setters.Count > 0);

                var settings = AppSettings.Default;
                settings.HotKey.Shift = true;
                settings.StartWithWindows = true;
                var saveCalls = 0;
                var cacheCalls = 0;
                var coordinator = new SettingsSaveCoordinator(
                    () => settings.Clone(),
                    _ => new RecordingHotKeyUpdate(),
                    _ => true,
                    _ =>
                    {
                        saveCalls++;
                        return true;
                    });
                var window = new SettingsWindow(
                    settings,
                    coordinator,
                    () =>
                    {
                        cacheCalls++;
                        return null;
                    });

                Assert.AreEqual(520, window.Width);
                Assert.AreEqual(520, window.Height);
                Assert.AreEqual(480, window.MinWidth);
                Assert.AreEqual(440, window.MinHeight);
                Assert.AreEqual(
                    true,
                    ((System.Windows.Controls.Primitives.ToggleButton)window.FindName("ShiftSegment")).IsChecked);
                Assert.AreEqual(
                    true,
                    ((CheckBox)window.FindName("StartupToggle")).IsChecked);
                Assert.IsTrue(((Button)window.FindName("SaveButton")).IsEnabled);

                ((Button)window.FindName("OpenCacheButton")).RaiseEvent(
                    new RoutedEventArgs(Button.ClickEvent));
                Assert.AreEqual(1, cacheCalls);
                window.Close();
                Assert.AreEqual(0, saveCalls);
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
        Assert.IsTrue(ContextPropertyBarState.FromSession(session).IsVisible);

        CaptureToolbarCommandRouter.Execute(
            CaptureToolbarCommand.Undo,
            session,
            static () => { });
        Assert.AreEqual(AnnotationTool.Pen, session.Tool);
        Assert.IsTrue(ContextPropertyBarState.FromSession(session).IsVisible);

        CaptureToolbarCommandRouter.Execute(
            CaptureToolbarCommand.Redo,
            session,
            static () => { });
        Assert.AreEqual(AnnotationTool.Pen, session.Tool);
        Assert.IsTrue(ContextPropertyBarState.FromSession(session).IsVisible);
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
    public void ToolbarGroupPositionStaysWithinTheViewport()
    {
        var viewport = new Size(800, 600);
        var propertyBar = new Size(432, 41);
        var selections = new[]
        {
            new Rect(750, 20, 40, 80),
            new Rect(120, 550, 120, 40),
            new Rect(10, 0, 700, 600)
        };

        foreach (var selection in selections)
        {
            var layout = PositionToolbarGroup(
                selection,
                propertyBar,
                AnnotationTool.Rectangle,
                showPropertyBar: true,
                viewport);
            Assert.IsTrue(layout.ToolbarPoint.X >= 0);
            Assert.IsTrue(layout.ToolbarPoint.Y >= 0);
            Assert.AreEqual(layout.ToolbarPoint.X, layout.PropertyBarPoint.X);
            Assert.AreEqual(
                layout.ToolbarPoint.Y + 44 + 4,
                layout.PropertyBarPoint.Y);
            Assert.IsTrue(layout.CombinedPoint.X >= 0);
            Assert.IsTrue(layout.CombinedPoint.Y >= 0);
            Assert.IsTrue(layout.CombinedPoint.X + layout.CombinedSize.Width <= viewport.Width);
            Assert.IsTrue(layout.CombinedPoint.Y + layout.CombinedSize.Height <= viewport.Height);
            Assert.IsTrue(layout.PropertyPointerLeft >= 10);
            Assert.IsTrue(layout.PropertyPointerLeft + 8 + 10 <= propertyBar.Width);
        }
    }

    [DataTestMethod]
    [DataRow(AnnotationTool.Rectangle)]
    [DataRow(AnnotationTool.Arrow)]
    [DataRow(AnnotationTool.Pen)]
    [DataRow(AnnotationTool.Text)]
    public void ContextPointerTargetsTheActiveTool(AnnotationTool tool)
    {
        var propertyBar = new Size(432, 41);
        var layout = PositionToolbarGroup(
            new Rect(120, 100, 400, 250),
            propertyBar,
            tool,
            showPropertyBar: true,
            new Size(800, 600));
        var expectedCenter = layout.ToolbarPoint.X + ToolButtonCenterOffset(tool);
        var pointerCenter = layout.PropertyBarPoint.X
            + layout.PropertyPointerLeft
            + 4;

        Assert.AreEqual(expectedCenter, pointerCenter, 0.001);
    }

    [TestMethod]
    public void ContextBarOutlineConnectsThePointerWithoutAnInteriorSeam()
    {
        var outline = OverlayLayout.CreateContextBarOutline(
            new Size(432, 41),
            pointerLeft: 50,
            pointerWidth: 8,
            pointerHeight: 5,
            cornerRadius: 6,
            strokeThickness: 1);

        Assert.IsTrue(outline.IsFrozen);
        for (var y = 0.75; y <= 6.75; y += 0.5)
        {
            Assert.IsTrue(
                outline.FillContains(new Point(54, y)),
                $"The pointer and property surface are disconnected at y={y}.");
        }
    }

    [TestMethod]
    public void SwitchingFromMosaicRestoresTheContextBarAndPointerOutline()
    {
        using var capture = CreateCapture();
        var session = CreateReadySession(capture);
        session.Tool = AnnotationTool.Mosaic;
        Assert.IsFalse(ContextPropertyBarState.FromSession(session).IsVisible);

        session.Tool = AnnotationTool.Text;
        var state = ContextPropertyBarState.FromSession(session);
        var layout = PositionToolbarGroup(
            new Rect(120, 100, 400, 250),
            new Size(432, 41),
            state.ActiveTool,
            state.IsVisible,
            new Size(800, 600));
        var outline = OverlayLayout.CreateContextBarOutline(
            new Size(432, 41),
            layout.PropertyPointerLeft,
            pointerWidth: 8,
            pointerHeight: 5,
            cornerRadius: 6,
            strokeThickness: 1);

        Assert.IsTrue(state.IsVisible);
        Assert.AreEqual(layout.ToolbarPoint.X, layout.PropertyBarPoint.X);
        Assert.IsTrue(outline.FillContains(
            new Point(layout.PropertyPointerLeft + 4, 3)));
    }

    [TestMethod]
    public void SwitchingToolsMovesTheContextPointerWithTheActiveButton()
    {
        var selection = new Rect(120, 100, 400, 250);
        var propertyBar = new Size(432, 41);
        var rectangle = PositionToolbarGroup(
            selection,
            propertyBar,
            AnnotationTool.Rectangle,
            showPropertyBar: true,
            new Size(800, 600));
        var text = PositionToolbarGroup(
            selection,
            propertyBar,
            AnnotationTool.Text,
            showPropertyBar: true,
            new Size(800, 600));

        var rectanglePointer = rectangle.PropertyBarPoint.X + rectangle.PropertyPointerLeft;
        var textPointer = text.PropertyBarPoint.X + text.PropertyPointerLeft;
        Assert.AreEqual(102, textPointer - rectanglePointer, 0.001);
    }

    [DataTestMethod]
    [DataRow(-200d)]
    [DataRow(760d)]
    public void ClampedContextPointerStaysAlignedAndInsideSafeInsets(double selectionLeft)
    {
        var viewport = new Size(800, 600);
        var propertyBar = new Size(432, 41);
        var layout = PositionToolbarGroup(
            new Rect(selectionLeft, 100, 100, 180),
            propertyBar,
            AnnotationTool.Text,
            showPropertyBar: true,
            viewport);
        var pointerCenter = layout.PropertyBarPoint.X + layout.PropertyPointerLeft + 4;
        var activeToolCenter = layout.ToolbarPoint.X + ToolButtonCenterOffset(AnnotationTool.Text);

        Assert.AreEqual(activeToolCenter, pointerCenter, 0.001);
        Assert.IsTrue(layout.PropertyPointerLeft >= 10);
        Assert.IsTrue(layout.PropertyPointerLeft + 8 + 10 <= propertyBar.Width);
        Assert.IsTrue(layout.CombinedPoint.X >= 0);
        Assert.IsTrue(layout.CombinedPoint.X + layout.CombinedSize.Width <= viewport.Width);
    }

    [TestMethod]
    public void NarrowContextBarCentersOnTheActiveTool()
    {
        var propertyBar = new Size(180, 41);
        var layout = PositionToolbarGroup(
            new Rect(120, 100, 400, 250),
            propertyBar,
            AnnotationTool.Pen,
            showPropertyBar: true,
            new Size(800, 600));

        Assert.AreEqual(
            layout.ToolbarPoint.X + ToolButtonCenterOffset(AnnotationTool.Pen),
            layout.PropertyBarPoint.X + (propertyBar.Width / 2),
            0.001);
    }

    [TestMethod]
    public void ToolbarGroupMovesTogetherAboveWhenBelowDoesNotFit()
    {
        var selection = new Rect(120, 480, 300, 80);
        var propertyBar = new Size(432, 41);

        var layout = PositionToolbarGroup(
            selection,
            propertyBar,
            AnnotationTool.Rectangle,
            showPropertyBar: true,
            new Size(800, 600));

        Assert.IsTrue(layout.ToolbarPoint.Y + layout.CombinedSize.Height < selection.Top);
        Assert.AreEqual(layout.ToolbarPoint.X, layout.PropertyBarPoint.X);
        Assert.AreEqual(layout.ToolbarPoint.Y + 48, layout.PropertyBarPoint.Y);
    }

    [TestMethod]
    public void HiddenPropertyBarDoesNotReserveVerticalSpace()
    {
        var layout = PositionToolbarGroup(
            new Rect(100, 100, 200, 100),
            new Size(432, 41),
            AnnotationTool.Select,
            showPropertyBar: false,
            new Size(800, 600));

        Assert.AreEqual(44, layout.CombinedSize.Height);
        Assert.AreEqual(0, layout.PropertyPointerLeft);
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

    [TestMethod]
    public void ContextPropertyBarInputIsHandledBeforeCanvasInput()
    {
        StaTest.Run(() =>
        {
            var toolbar = new Grid();
            var propertyBar = new Grid();
            var option = new Button();
            var outside = new Border();
            propertyBar.Children.Add(option);
            var eventArgs = new RoutedEventArgs(Button.ClickEvent);

            Assert.IsTrue(OverlayInputRouting.IsUiInput(option, toolbar, propertyBar));
            Assert.IsTrue(OverlayInputRouting.TryHandleUiInput(
                eventArgs,
                option,
                toolbar,
                propertyBar));
            Assert.IsTrue(eventArgs.Handled);
            Assert.IsFalse(OverlayInputRouting.IsUiInput(outside, toolbar, propertyBar));
        });
    }

    [TestMethod]
    public void OverlayNoLongerContainsALegacyPropertyPopupPath()
    {
        var fields = typeof(OverlayWindow).GetFields(
            BindingFlags.Instance | BindingFlags.NonPublic);
        var methods = typeof(OverlayWindow).GetMethods(
            BindingFlags.Instance | BindingFlags.NonPublic);

        Assert.IsFalse(fields.Any(field => typeof(Popup).IsAssignableFrom(field.FieldType)));
        Assert.IsFalse(methods.Any(method =>
            method.Name.Contains("PropertyPopup", StringComparison.Ordinal)));
    }

    private static ToolbarGroupLayout PositionToolbarGroup(
        Rect selection,
        Size propertyBar,
        AnnotationTool tool,
        bool showPropertyBar,
        Size viewport)
    {
        return OverlayLayout.PositionToolbarGroup(
            selection,
            new Size(446, 44),
            propertyBar,
            showPropertyBar,
            ToolButtonCenterOffset(tool),
            viewport,
            selectionGap: 8,
            propertyGap: 4,
            pointerWidth: 8,
            pointerSafeInset: 10);
    }

    private static double ToolButtonCenterOffset(AnnotationTool tool)
    {
        return OverlayLayout.ToolButtonCenterOffset(
            tool,
            toolbarBorderThickness: 1,
            toolbarPadding: new Thickness(6, 0, 6, 0),
            buttonSize: 32,
            buttonMargin: new Thickness(1, 0, 1, 0));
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
            Assert.IsTrue(ClipboardService.ContainsPayload(
                data,
                "C:\\Temp\\Screenshot.png"));
            Assert.IsFalse(ClipboardService.ContainsPayload(
                data,
                "C:\\Temp\\Another.png"));
        });
    }

    [TestMethod]
    public void ClipboardVerificationRejectsDisposedPngStream()
    {
        StaTest.Run(() =>
        {
            var bitmap = CreateBitmap();
            var pngStream = new MemoryStream(PngImageFileService.EncodePng(bitmap), writable: false);
            var data = ClipboardService.CreateDataObject(bitmap, pngStream, "C:\\Temp\\Screenshot.png");
            pngStream.Dispose();

            Assert.IsFalse(ClipboardService.ContainsPayload(
                data,
                "C:\\Temp\\Screenshot.png"));
        });
    }

    [TestMethod]
    public void ClipboardVerificationRejectsInvalidPngData()
    {
        StaTest.Run(() =>
        {
            var bitmap = CreateBitmap();
            using var pngStream = new MemoryStream([1, 2, 3, 4], writable: false);
            var data = ClipboardService.CreateDataObject(
                bitmap,
                pngStream,
                "C:\\Temp\\Screenshot.png");

            Assert.IsFalse(ClipboardService.ContainsPayload(
                data,
                "C:\\Temp\\Screenshot.png"));
        });
    }

    [DataTestMethod]
    [DataRow("mstsc")]
    [DataRow("MSTSC")]
    [DataRow("rdpclip")]
    public void RemoteDesktopClipboardOverwriteIsRestoredDuringGuard(string ownerProcessName)
    {
        var now = DateTimeOffset.UtcNow;

        Assert.IsTrue(ClipboardService.ShouldRestoreRemoteDesktopOverwrite(
            protectedSequence: 100,
            observedSequence: 101,
            ownerProcessName,
            restoreCount: 0,
            observedAt: now,
            expiresAt: now + ClipboardService.RemoteDesktopGuardDuration));
    }

    [TestMethod]
    public void UnchangedClipboardIsNotRestored()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.IsFalse(ClipboardService.ShouldRestoreRemoteDesktopOverwrite(
            protectedSequence: 100,
            observedSequence: 100,
            ownerProcessName: "mstsc",
            restoreCount: 0,
            observedAt: now,
            expiresAt: now + ClipboardService.RemoteDesktopGuardDuration));
    }

    [TestMethod]
    public void NonRemoteDesktopClipboardOwnerCancelsRestore()
    {
        var now = DateTimeOffset.UtcNow;

        Assert.IsFalse(ClipboardService.ShouldRestoreRemoteDesktopOverwrite(
            protectedSequence: 100,
            observedSequence: 101,
            ownerProcessName: "explorer",
            restoreCount: 0,
            observedAt: now,
            expiresAt: now + ClipboardService.RemoteDesktopGuardDuration));
    }

    [TestMethod]
    public void ExpiredOrExhaustedGuardDoesNotRestoreClipboard()
    {
        var now = DateTimeOffset.UtcNow;
        Assert.IsFalse(ClipboardService.ShouldRestoreRemoteDesktopOverwrite(
            protectedSequence: 100,
            observedSequence: 101,
            ownerProcessName: "mstsc",
            restoreCount: 0,
            observedAt: now,
            expiresAt: now - TimeSpan.FromMilliseconds(1)));
        Assert.IsFalse(ClipboardService.ShouldRestoreRemoteDesktopOverwrite(
            protectedSequence: 100,
            observedSequence: 101,
            ownerProcessName: "mstsc",
            restoreCount: ClipboardService.MaxRemoteDesktopRestoreAttempts,
            observedAt: now,
            expiresAt: now + ClipboardService.RemoteDesktopGuardDuration));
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
        var service = new StartupRegistrationService(store, "C:\\Tools\\ShotLume.exe", new FileLogger(directory.Path));
        service.Reconcile(true);
        Assert.AreEqual("\"C:\\Tools\\ShotLume.exe\" --startup", store.Read(StartupRegistrationService.ValueName));
        service.Reconcile(false);
        Assert.IsNull(store.Read(StartupRegistrationService.ValueName));
    }

    [TestMethod]
    public void ReconcileRemovesFormerProductStartupValues()
    {
        using var directory = TestDirectory.Create();
        var store = new InMemoryStartupStore();
        foreach (var legacyValueName in StartupRegistrationService.LegacyValueNames)
        {
            store.Write(
                legacyValueName,
                $"\"C:\\Tools\\{legacyValueName}.exe\" --startup");
        }

        var service = new StartupRegistrationService(
            store,
            "C:\\Tools\\ShotLume.exe",
            new FileLogger(directory.Path));

        Assert.IsTrue(service.Reconcile(shouldBeEnabled: true));
        Assert.AreEqual(
            "\"C:\\Tools\\ShotLume.exe\" --startup",
            store.Read(StartupRegistrationService.ValueName));
        Assert.IsTrue(StartupRegistrationService.LegacyValueNames.All(
            name => store.Read(name) is null));

        foreach (var legacyValueName in StartupRegistrationService.LegacyValueNames)
        {
            store.Write(
                legacyValueName,
                $"\"C:\\Tools\\{legacyValueName}.exe\" --startup");
        }

        Assert.IsTrue(service.Reconcile(shouldBeEnabled: false));
        Assert.IsNull(store.Read(StartupRegistrationService.ValueName));
        Assert.IsTrue(StartupRegistrationService.LegacyValueNames.All(
            name => store.Read(name) is null));
    }

    [TestMethod]
    public void StartupWriteFailureIsReportedWithoutAFalseEnabledState()
    {
        using var directory = TestDirectory.Create();
        var store = new InMemoryStartupStore { ThrowOnWrite = true };
        var service = new StartupRegistrationService(
            store,
            "C:\\Tools\\ShotLume.exe",
            new FileLogger(directory.Path));

        Assert.IsFalse(service.TrySetEnabled(true));
        Assert.IsNull(store.Read(StartupRegistrationService.ValueName));
    }
}

internal sealed class InMemoryStartupStore : IStartupStore
{
    private readonly Dictionary<string, string> _values = new(StringComparer.OrdinalIgnoreCase);

    public bool ThrowOnWrite { get; set; }

    public string? Read(string valueName) => _values.GetValueOrDefault(valueName);

    public void Write(string valueName, string command)
    {
        if (ThrowOnWrite)
        {
            throw new UnauthorizedAccessException("Test startup write failure.");
        }

        _values[valueName] = command;
    }

    public void Delete(string valueName) => _values.Remove(valueName);
}

internal sealed class RecordingHotKeyUpdate : IHotKeyUpdate
{
    private readonly bool _commitResult;
    private readonly Action? _onCommit;
    private bool _finished;

    public RecordingHotKeyUpdate(bool commitResult = true, Action? onCommit = null)
    {
        _commitResult = commitResult;
        _onCommit = onCommit;
    }

    public bool OldRegistrationActive { get; private set; } = true;

    public bool CandidateRegistrationActive { get; private set; } = true;

    public bool Commit()
    {
        _onCommit?.Invoke();
        if (!_commitResult)
        {
            return false;
        }

        OldRegistrationActive = false;
        _finished = true;
        return true;
    }

    public bool Rollback()
    {
        if (_finished)
        {
            return true;
        }

        CandidateRegistrationActive = false;
        _finished = true;
        return true;
    }

    public void Dispose()
    {
        _ = Rollback();
    }
}

internal static class StaTest
{
    private static readonly StaThreadHost Host = new();

    public static void Run(Action action)
    {
        Host.Run(action);
    }

    private sealed class StaThreadHost
    {
        private readonly ManualResetEventSlim _ready = new();
        private readonly Thread _thread;
        private System.Windows.Threading.Dispatcher _dispatcher = null!;
        private Exception? _startupFailure;

        public StaThreadHost()
        {
            _thread = new Thread(ThreadMain)
            {
                IsBackground = true,
                Name = "ShotLume.Tests.STA"
            };
            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();
            _ready.Wait();

            if (_startupFailure is not null)
            {
                ExceptionDispatchInfo.Capture(_startupFailure).Throw();
            }
        }

        public void Run(Action action)
        {
            if (_dispatcher.CheckAccess())
            {
                action();
                return;
            }

            _dispatcher.Invoke(action);
        }

        private void ThreadMain()
        {
            try
            {
                _ = new Application
                {
                    ShutdownMode = ShutdownMode.OnExplicitShutdown
                };
                _dispatcher = System.Windows.Threading.Dispatcher.CurrentDispatcher;
            }
            catch (Exception ex)
            {
                _startupFailure = ex;
            }
            finally
            {
                _ready.Set();
            }

            if (_startupFailure is null)
            {
                System.Windows.Threading.Dispatcher.Run();
            }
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
        var path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ShotLume.Tests", Guid.NewGuid().ToString("N"));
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
