using LiteShot.App.Annotation;
using LiteShot.App.Capture;
using LiteShot.App.Diagnostics;
using LiteShot.App.Geometry;

namespace LiteShot.App.Overlay;

public sealed class ScreenshotSession
{
    public const int MinimumSelectionSize = 8;

    private readonly List<OverlayWindow> _windows = [];
    private readonly FileLogger? _logger;
    private AnnotationTool _tool = AnnotationTool.Select;

    public ScreenshotSession(
        CapturedScreen capture,
        IReadOnlyList<MonitorInfo> monitors,
        FileLogger? logger = null)
    {
        Capture = capture;
        Monitors = monitors;
        _logger = logger;
    }

    public event EventHandler? Changed;

    public event EventHandler? Completed;

    public event EventHandler? Cancelled;

    public CapturedScreen Capture { get; }

    public IReadOnlyList<MonitorInfo> Monitors { get; }

    public PhysicalRect? Selection { get; private set; }

    public AnnotationDocument Annotations { get; set; } = new();

    public UndoRedoStack UndoRedo { get; } = new();

    public ScreenshotSessionState State { get; private set; } = ScreenshotSessionState.SelectingRegion;

    public AnnotationTool Tool
    {
        get => _tool;
        set
        {
            if (_tool == value || IsTerminal)
            {
                return;
            }

            _tool = value;
            PreviewAnnotation = null;
            SelectedAnnotationId = null;
            State = Selection is null
                ? ScreenshotSessionState.SelectingRegion
                : value == AnnotationTool.Select
                    ? ScreenshotSessionState.RegionReady
                    : ScreenshotSessionState.AnnotationReady;
            Log($"ToolChanged Tool={value} State={State}");
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public AnnotationStyle Style { get; } = new();

    public Guid? SelectedAnnotationId { get; private set; }

    public AnnotationItem? PreviewAnnotation { get; private set; }

    public bool CanDelete => SelectedAnnotationId is not null;

    public bool CanUndo => UndoRedo.CanUndo;

    public bool CanRedo => UndoRedo.CanRedo;

    public bool CanCompleteFromDoubleClick =>
        Selection is not null
        && State is ScreenshotSessionState.RegionReady
            or ScreenshotSessionState.AnnotationReady;

    private bool IsTerminal =>
        State is ScreenshotSessionState.Completing or ScreenshotSessionState.Cancelled;

    public void Attach(OverlayWindow window)
    {
        _windows.Add(window);
    }

    public void Show()
    {
        foreach (var window in _windows)
        {
            window.Show();
        }
    }

    public bool TryBeginSelection()
    {
        if (Selection is not null || IsTerminal)
        {
            return false;
        }

        State = ScreenshotSessionState.SelectingRegion;
        Log("RegionSelectionStarted");
        Log($"InteractionStarted State={State}");
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TryBeginRegionAdjustment(SelectionHandle handle)
    {
        if (Selection is null
            || Tool != AnnotationTool.Select
            || State is not (ScreenshotSessionState.RegionReady or ScreenshotSessionState.AnnotationReady)
            || handle == SelectionHandle.None)
        {
            return false;
        }

        if (handle == SelectionHandle.Move)
        {
            State = ScreenshotSessionState.MovingRegion;
        }
        else
        {
            if (Annotations.Items.Count > 0)
            {
                return false;
            }

            State = ScreenshotSessionState.ResizingRegion;
        }

        Log($"RegionResizeStarted Handle={handle} State={State}");
        Log($"InteractionStarted State={State}");
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool UpdateSelection(PhysicalRect? selection)
    {
        if (State is not (ScreenshotSessionState.SelectingRegion
            or ScreenshotSessionState.MovingRegion
            or ScreenshotSessionState.ResizingRegion))
        {
            return false;
        }

        if (State == ScreenshotSessionState.ResizingRegion && Annotations.Items.Count > 0)
        {
            return false;
        }

        Selection = selection is { IsEmpty: false } value
            ? State == ScreenshotSessionState.MovingRegion
                ? ConstrainMove(value)
                : value.Intersect(Capture.Bounds)
            : null;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void FinishRegionInteraction()
    {
        if (State is not (ScreenshotSessionState.SelectingRegion
            or ScreenshotSessionState.MovingRegion
            or ScreenshotSessionState.ResizingRegion))
        {
            return;
        }

        if (Selection is not { } selection
            || selection.Width < MinimumSelectionSize
            || selection.Height < MinimumSelectionSize)
        {
            Selection = null;
            State = ScreenshotSessionState.SelectingRegion;
        }
        else
        {
            State = Tool == AnnotationTool.Select
                ? ScreenshotSessionState.RegionReady
                : ScreenshotSessionState.AnnotationReady;
        }

        Log($"InteractionCompleted State={State} Selection={Selection}");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool TryBeginAnnotation()
    {
        if (Selection is null
            || State != ScreenshotSessionState.AnnotationReady
            || !IsDrawingTool(Tool))
        {
            return false;
        }

        State = ScreenshotSessionState.DrawingAnnotation;
        Log($"AnnotationStarted Tool={Tool}");
        Log($"InteractionStarted State={State}");
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public bool TryBeginTextEditing()
    {
        if (Selection is null
            || Tool != AnnotationTool.Text
            || State != ScreenshotSessionState.AnnotationReady)
        {
            return false;
        }

        State = ScreenshotSessionState.EditingText;
        Log("TextEditingStarted");
        Log($"InteractionStarted State={State}");
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void FinishAnnotationInteraction()
    {
        if (State != ScreenshotSessionState.DrawingAnnotation)
        {
            return;
        }

        PreviewAnnotation = null;
        State = ScreenshotSessionState.AnnotationReady;
        Log($"InteractionCompleted State={State}");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void FinishTextEditing()
    {
        if (State != ScreenshotSessionState.EditingText)
        {
            return;
        }

        State = ScreenshotSessionState.AnnotationReady;
        Log($"InteractionCompleted State={State}");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public ScreenshotCancelAction GetCancelAction(bool hasPointerInteraction)
    {
        if (State == ScreenshotSessionState.EditingText)
        {
            return ScreenshotCancelAction.CancelText;
        }

        if (hasPointerInteraction || State == ScreenshotSessionState.DrawingAnnotation)
        {
            return ScreenshotCancelAction.CancelInteraction;
        }

        if (Tool != AnnotationTool.Select)
        {
            return ScreenshotCancelAction.ExitTool;
        }

        if (SelectedAnnotationId is not null)
        {
            return ScreenshotCancelAction.ClearAnnotationSelection;
        }

        return ScreenshotCancelAction.CancelSession;
    }

    public void AddAnnotation(AnnotationItem item)
    {
        PreviewAnnotation = null;
        UndoRedo.Push(Annotations);
        Annotations.Add(item);
        SelectedAnnotationId = null;
        State = Tool == AnnotationTool.Select
            ? ScreenshotSessionState.RegionReady
            : ScreenshotSessionState.AnnotationReady;
        Log($"AnnotationCommitted Type={item.GetType().Name} Count={Annotations.Items.Count}");
        Log($"InteractionCompleted State={State}");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetPreviewAnnotation(AnnotationItem? item)
    {
        if (item is not null && State != ScreenshotSessionState.DrawingAnnotation)
        {
            return;
        }

        if (PreviewAnnotation is null && item is not null)
        {
            Log($"TemporaryAnnotationCreated Type={item.GetType().Name}");
        }

        PreviewAnnotation = item;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SelectAnnotation(Guid? id)
    {
        var validId = id is not null && Annotations.Items.Any(item => item.Id == id)
            ? id
            : null;
        if (SelectedAnnotationId == validId)
        {
            return;
        }

        SelectedAnnotationId = validId;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteAnnotation(Guid id)
    {
        if (!Annotations.Items.Any(item => item.Id == id))
        {
            return;
        }

        UndoRedo.Push(Annotations);
        Annotations.Remove(id);
        if (SelectedAnnotationId == id)
        {
            SelectedAnnotationId = null;
        }

        Log($"Delete Count={Annotations.Items.Count}");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteSelected()
    {
        if (SelectedAnnotationId is null)
        {
            return;
        }

        DeleteAnnotation(SelectedAnnotationId.Value);
    }

    public void Undo()
    {
        if (!UndoRedo.CanUndo)
        {
            return;
        }

        PreviewAnnotation = null;
        Annotations = UndoRedo.Undo(Annotations);
        SelectedAnnotationId = null;
        State = Tool == AnnotationTool.Select
            ? ScreenshotSessionState.RegionReady
            : ScreenshotSessionState.AnnotationReady;
        Log($"Undo Count={Annotations.Items.Count}");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        if (!UndoRedo.CanRedo)
        {
            return;
        }

        PreviewAnnotation = null;
        Annotations = UndoRedo.Redo(Annotations);
        SelectedAnnotationId = null;
        State = Tool == AnnotationTool.Select
            ? ScreenshotSessionState.RegionReady
            : ScreenshotSessionState.AnnotationReady;
        Log($"Redo Count={Annotations.Items.Count}");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool Complete()
    {
        if (Selection is null
            || State is ScreenshotSessionState.SelectingRegion
                or ScreenshotSessionState.MovingRegion
                or ScreenshotSessionState.ResizingRegion
                or ScreenshotSessionState.DrawingAnnotation
                or ScreenshotSessionState.EditingText
                or ScreenshotSessionState.Completing
                or ScreenshotSessionState.Cancelled)
        {
            return false;
        }

        State = ScreenshotSessionState.Completing;
        Completed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public void Cancel()
    {
        if (IsTerminal)
        {
            return;
        }

        State = ScreenshotSessionState.Cancelled;
        Cancelled?.Invoke(this, EventArgs.Empty);
    }

    public bool ContainsDesktopPoint(System.Windows.Point desktopPoint)
    {
        return Selection is { } selection
            && desktopPoint.X >= selection.X
            && desktopPoint.X <= selection.Right
            && desktopPoint.Y >= selection.Y
            && desktopPoint.Y <= selection.Bottom;
    }

    public System.Windows.Point ToAnnotationPoint(System.Windows.Point desktopPoint)
    {
        var selection = Selection
            ?? throw new InvalidOperationException("A selection is required for annotation coordinates.");
        return new System.Windows.Point(
            Math.Clamp(desktopPoint.X - selection.X, 0, selection.Width),
            Math.Clamp(desktopPoint.Y - selection.Y, 0, selection.Height));
    }

    public void CloseWindows()
    {
        foreach (var window in _windows.ToList())
        {
            window.Close();
        }
    }

    private PhysicalRect ConstrainMove(PhysicalRect selection)
    {
        var x = Math.Clamp(
            selection.X,
            Capture.Bounds.X,
            Math.Max(Capture.Bounds.X, Capture.Bounds.Right - selection.Width));
        var y = Math.Clamp(
            selection.Y,
            Capture.Bounds.Y,
            Math.Max(Capture.Bounds.Y, Capture.Bounds.Bottom - selection.Height));
        return selection with { X = x, Y = y };
    }

    private static bool IsDrawingTool(AnnotationTool tool)
    {
        return tool is AnnotationTool.Rectangle
            or AnnotationTool.Arrow
            or AnnotationTool.Pen
            or AnnotationTool.Mosaic;
    }

    internal void Log(string message)
    {
        _logger?.Info(message);
    }
}
