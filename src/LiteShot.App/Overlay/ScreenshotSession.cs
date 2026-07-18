using LiteShot.App.Annotation;
using LiteShot.App.Capture;
using LiteShot.App.Geometry;

namespace LiteShot.App.Overlay;

public sealed class ScreenshotSession
{
    private readonly List<OverlayWindow> _windows = [];

    public ScreenshotSession(CapturedScreen capture, IReadOnlyList<MonitorInfo> monitors)
    {
        Capture = capture;
        Monitors = monitors;
    }

    public event EventHandler? Changed;

    public event EventHandler? Completed;

    public event EventHandler? Cancelled;

    public CapturedScreen Capture { get; }

    public IReadOnlyList<MonitorInfo> Monitors { get; }

    public PhysicalRect? Selection { get; private set; }

    public AnnotationDocument Annotations { get; set; } = new();

    public UndoRedoStack UndoRedo { get; } = new();

    public AnnotationTool Tool { get; set; } = AnnotationTool.Select;

    public AnnotationStyle Style { get; } = new();

    public Guid? SelectedAnnotationId { get; set; }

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

    public void SetSelection(PhysicalRect? selection)
    {
        Selection = selection is { IsEmpty: false } value ? value.Intersect(Capture.Bounds) : null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void AddAnnotation(AnnotationItem item)
    {
        UndoRedo.Push(Annotations);
        Annotations.Add(item);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void DeleteSelected()
    {
        if (SelectedAnnotationId is null)
        {
            return;
        }

        UndoRedo.Push(Annotations);
        Annotations.Remove(SelectedAnnotationId.Value);
        SelectedAnnotationId = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Undo()
    {
        Annotations = UndoRedo.Undo(Annotations);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Redo()
    {
        Annotations = UndoRedo.Redo(Annotations);
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Complete()
    {
        Completed?.Invoke(this, EventArgs.Empty);
    }

    public void Cancel()
    {
        Cancelled?.Invoke(this, EventArgs.Empty);
    }

    public void CloseWindows()
    {
        foreach (var window in _windows.ToList())
        {
            window.Close();
        }
    }
}
