using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using LiteShot.App.Annotation;
using LiteShot.App.Capture;
using LiteShot.App.Diagnostics;
using LiteShot.App.Geometry;
using LiteShot.App.Output;
using Microsoft.Win32;

namespace LiteShot.App.Overlay;

public sealed class OverlayWindow : Window
{
    private const double HandleDip = 7;
    private readonly ScreenshotSession _session;
    private readonly MonitorInfo _monitor;
    private readonly WindowHitTestService _windowHitTestService;
    private readonly Canvas _canvas = new();
    private readonly Rectangle _selectionVisual = new() { Stroke = Brushes.DeepSkyBlue, StrokeThickness = 2, Fill = Brushes.Transparent, IsHitTestVisible = false };
    private readonly Rectangle _snapVisual = new() { Stroke = Brushes.Orange, StrokeThickness = 2, Fill = Brushes.Transparent, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private readonly AnnotationLayer _annotationLayer;
    private readonly TextBlock _sizeText = new() { Foreground = Brushes.White, Background = Brushes.Black, Padding = new Thickness(4, 2, 4, 2), IsHitTestVisible = false };
    private readonly StackPanel _toolbar = new() { Orientation = Orientation.Horizontal, Background = Brushes.White };
#if DEBUG
    private readonly TextBlock _debugText = new()
    {
        Foreground = Brushes.White,
        Background = new SolidColorBrush(Color.FromArgb(220, 0, 0, 0)),
        Padding = new Thickness(6),
        FontFamily = new FontFamily("Consolas"),
        FontSize = 12,
        IsHitTestVisible = false
    };
#endif
    private readonly Dictionary<AnnotationTool, Button> _toolButtons = [];
    private readonly List<Rectangle> _selectionHandles = [];
    private Button _deleteButton = null!;
    private Button _undoButton = null!;
    private Button _redoButton = null!;
    private Point _dragStartDip;
    private PhysicalRect? _selectionAtDragStart;
    private SelectionHandle _dragHandle = SelectionHandle.None;
    private bool _dragging;
    private bool _creatingSelection;
    private List<Point>? _penPoints;
    private TextBox? _textEditor;
    private SelectionHandle _currentHitHandle = SelectionHandle.None;

    public OverlayWindow(ScreenshotSession session, MonitorInfo monitor, WindowHitTestService windowHitTestService)
    {
        _session = session;
        _monitor = monitor;
        _windowHitTestService = windowHitTestService;
        _annotationLayer = new AnnotationLayer(session, monitor);
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
#if DEBUG
        var interactionDebugEnabled = string.Equals(
            Environment.GetEnvironmentVariable("LITESHOT_INTERACTION_DEBUG"),
            "1",
            StringComparison.Ordinal);
        Title = interactionDebugEnabled
            ? $"LiteShot Overlay [{BuildInfo.CommitHash}]"
            : string.Empty;
        ShowInTaskbar = interactionDebugEnabled;
#else
        ShowInTaskbar = false;
#endif
        Topmost = true;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        Left = monitor.Dpi.PhysicalToDipX(monitor.Bounds.X);
        Top = monitor.Dpi.PhysicalToDipY(monitor.Bounds.Y);
        Width = monitor.Dpi.PhysicalToDipX(monitor.Bounds.Width);
        Height = monitor.Dpi.PhysicalToDipY(monitor.Bounds.Height);
        _annotationLayer.Width = Width;
        _annotationLayer.Height = Height;
        Content = _canvas;
        Cursor = Cursors.Cross;

        AddScreenshotImage();
        _canvas.Children.Add(_snapVisual);
        _canvas.Children.Add(_annotationLayer);
        _canvas.Children.Add(_selectionVisual);
        BuildSelectionHandles();
        _canvas.Children.Add(_sizeText);
        BuildToolbar();
        _canvas.Children.Add(_toolbar);
        _toolbar.Visibility = Visibility.Collapsed;
#if DEBUG
        if (interactionDebugEnabled)
        {
            Panel.SetZIndex(_debugText, 1000);
            Canvas.SetLeft(_debugText, 8);
            Canvas.SetTop(_debugText, 8);
            _canvas.Children.Add(_debugText);
        }
#endif

        _session.Changed += (_, _) =>
        {
            Redraw();
            _annotationLayer.InvalidateVisual();
            UpdateDebugInfo();
        };
        MouseDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseUp += OnMouseUp;
        PreviewMouseRightButtonDown += OnMouseRightButtonDown;
        KeyDown += OnKeyDown;
        Loaded += (_, _) =>
        {
            Focus();
            UpdateDebugInfo();
        };
    }

    private void AddScreenshotImage()
    {
        var local = new Int32Rect(
            _monitor.Bounds.X - _session.Capture.Bounds.X,
            _monitor.Bounds.Y - _session.Capture.Bounds.Y,
            _monitor.Bounds.Width,
            _monitor.Bounds.Height);
        var cropped = new CroppedBitmap(_session.Capture.Bitmap, local);
        cropped.Freeze();
        _canvas.Children.Add(new Image
        {
            Source = cropped,
            Width = Width,
            Height = Height,
            Stretch = Stretch.Fill,
            Opacity = 0.84
        });
    }

    private void BuildToolbar()
    {
        AddToolButton("\u9009", AnnotationTool.Select, "\u9009\u62E9\u548C\u8C03\u6574\u622A\u56FE\u533A\u57DF");
        AddToolButton("\u77E9", AnnotationTool.Rectangle, "\u77E9\u5F62");
        AddToolButton("\u7BAD", AnnotationTool.Arrow, "\u7BAD\u5934");
        AddToolButton("\u7B14", AnnotationTool.Pen, "\u81EA\u7531\u753B\u7B14");
        AddToolButton("\u5B57", AnnotationTool.Text, "\u6587\u5B57");
        AddToolButton("\u7801", AnnotationTool.Mosaic, "\u9A6C\u8D5B\u514B");
        _deleteButton = AddCommandButton("\u5220", () => _session.DeleteSelected(), "\u5220\u9664\u9009\u4E2D\u6807\u6CE8");
        _undoButton = AddCommandButton("\u64A4", () => _session.Undo(), "\u64A4\u9500");
        _redoButton = AddCommandButton("\u91CD", () => _session.Redo(), "\u91CD\u505A");
        AddCommandButton("\u5B58", SavePng, "\u4FDD\u5B58 PNG");
        AddCommandButton("\u5B8C", () => _session.Complete(), "\u5B8C\u6210 (Enter)");
        UpdateToolButtons();
    }

    private void BuildSelectionHandles()
    {
        for (var index = 0; index < 8; index++)
        {
            var handle = new Rectangle
            {
                Width = 8,
                Height = 8,
                Fill = Brushes.White,
                Stroke = Brushes.DeepSkyBlue,
                StrokeThickness = 1,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _selectionHandles.Add(handle);
            _canvas.Children.Add(handle);
        }
    }

    private void AddToolButton(string text, AnnotationTool tool, string toolTip)
    {
        var button = AddCommandButton(text, () =>
        {
            _session.Tool = tool;
        }, toolTip);
        _toolButtons.Add(tool, button);
    }

    private Button AddCommandButton(string text, Action action, string toolTip)
    {
        var button = new Button
        {
            Content = text,
            MinWidth = 34,
            Height = 28,
            Margin = new Thickness(2),
            ToolTip = toolTip
        };
        button.Click += (_, _) =>
        {
            FinishTextEdit(commit: true);
            action();
            Focus();
        };
        _toolbar.Children.Add(button);
        return button;
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (IsEditorOrToolbarInput(e.OriginalSource))
        {
            e.Handled = true;
            return;
        }

        Focus();
        if (FinishTextEdit(commit: true))
        {
            e.Handled = true;
            return;
        }

        _dragStartDip = e.GetPosition(this);
        _currentHitHandle = HitSelectionHandle(_dragStartDip);
        _session.Log(
            $"MouseDown Tool={_session.Tool} State={_session.State} " +
            $"Point={_dragStartDip.X:F1},{_dragStartDip.Y:F1} Hit={_currentHitHandle}");
        if (e.ClickCount == 2 && CanCompleteFromDoubleClick(_dragStartDip))
        {
            _session.Complete();
            e.Handled = true;
            return;
        }

        _selectionAtDragStart = _session.Selection;
        _creatingSelection = false;
        _dragHandle = SelectionHandle.None;

        if (_session.Selection is null)
        {
            if (!_session.TryBeginSelection())
            {
                e.Handled = true;
                return;
            }

            var snapped = CurrentSnapRect(_dragStartDip);
            if (snapped is not null)
            {
                _session.UpdateSelection(snapped.Value);
                _session.FinishRegionInteraction();
                e.Handled = true;
                return;
            }

            _dragHandle = SelectionHandle.BottomRight;
            _creatingSelection = true;
            StartDragging();
            var physical = ToPhysical(_dragStartDip);
            _session.UpdateSelection(new PhysicalRect((int)physical.X, (int)physical.Y, 1, 1));
            e.Handled = true;
            return;
        }

        if (_session.Tool == AnnotationTool.Text)
        {
            if (IsInsideSelection(_dragStartDip))
            {
                BeginTextEdit(_dragStartDip);
            }

            e.Handled = true;
            return;
        }

        if (_session.Tool is AnnotationTool.Rectangle
            or AnnotationTool.Arrow
            or AnnotationTool.Mosaic
            or AnnotationTool.Pen)
        {
            if (IsInsideSelection(_dragStartDip) && _session.TryBeginAnnotation())
            {
                _penPoints = _session.Tool == AnnotationTool.Pen
                    ? [ToSelectionPoint(_dragStartDip)]
                    : null;
                StartDragging();
                UpdateAnnotationPreview(_dragStartDip);
            }

            e.Handled = true;
            return;
        }

        var insideSelection = IsInsideSelection(_dragStartDip);
        if (insideSelection)
        {
            var annotation = AnnotationHitTester.HitTest(
                _session.Annotations,
                ToSelectionPoint(_dragStartDip));
            if (annotation is not null)
            {
                _session.SelectAnnotation(annotation.Id);
                e.Handled = true;
                return;
            }
        }

        _session.SelectAnnotation(null);
        _dragHandle = _currentHitHandle;
        if (!insideSelection && _dragHandle == SelectionHandle.None)
        {
            e.Handled = true;
            return;
        }

        if (_session.TryBeginRegionAdjustment(_dragHandle))
        {
            StartDragging();
        }

        e.Handled = true;
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var point = e.GetPosition(this);
        if (!_dragging)
        {
            UpdateSnap(point);
            _currentHitHandle = HitSelectionHandle(point);
            UpdateDebugInfo();
            Cursor = CursorForPoint(point);
            return;
        }

        if (_session.State == ScreenshotSessionState.DrawingAnnotation
            && _session.Tool == AnnotationTool.Pen
            && _penPoints is not null)
        {
            var next = ToSelectionPoint(point);
            if (_penPoints.Count == 0 || (next - _penPoints[^1]).Length >= 0.5)
            {
                _penPoints.Add(next);
                UpdateAnnotationPreview(point);
            }

            return;
        }

        if (_session.State == ScreenshotSessionState.DrawingAnnotation
            && _session.Tool is AnnotationTool.Rectangle or AnnotationTool.Arrow or AnnotationTool.Mosaic)
        {
            UpdateAnnotationPreview(point);
            return;
        }

        if (_session.State is ScreenshotSessionState.SelectingRegion
            or ScreenshotSessionState.MovingRegion
            or ScreenshotSessionState.ResizingRegion)
        {
            UpdateSelectionDrag(point);
        }
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_dragging)
        {
            return;
        }

        var end = e.GetPosition(this);
        StopDragging();

        if (_session.State == ScreenshotSessionState.DrawingAnnotation
            && _session.Tool == AnnotationTool.Pen)
        {
            var points = _penPoints;
            _penPoints = null;
            _session.SetPreviewAnnotation(null);
            if (points is { Count: > 1 })
            {
                _session.AddAnnotation(new PenAnnotation(points, _session.Style));
            }
            else
            {
                _session.FinishAnnotationInteraction();
            }

            e.Handled = true;
            return;
        }

        if (_session.State == ScreenshotSessionState.DrawingAnnotation
            && _session.Tool is AnnotationTool.Rectangle or AnnotationTool.Arrow or AnnotationTool.Mosaic)
        {
            var annotation = CreateDragAnnotation(end);
            _session.SetPreviewAnnotation(null);
            if (annotation is not null)
            {
                _session.AddAnnotation(annotation);
            }
            else
            {
                _session.FinishAnnotationInteraction();
            }

            e.Handled = true;
            return;
        }

        UpdateSelectionDrag(end);
        _session.FinishRegionInteraction();
        e.Handled = true;
    }

    private void UpdateSelectionDrag(Point point)
    {
        var start = ToPhysical(_dragStartDip);
        var current = ToPhysical(point);
        if (_creatingSelection)
        {
            _session.UpdateSelection(PhysicalRect.Normalize(
                (int)start.X,
                (int)start.Y,
                (int)current.X,
                (int)current.Y));
            return;
        }

        if (_selectionAtDragStart is { } original && _dragHandle == SelectionHandle.Move)
        {
            _session.UpdateSelection(original.Offset(
                (int)(current.X - start.X),
                (int)(current.Y - start.Y)));
            return;
        }

        if (_selectionAtDragStart is { } rect && _dragHandle != SelectionHandle.None)
        {
            var left = rect.X;
            var top = rect.Y;
            var right = rect.Right;
            var bottom = rect.Bottom;
            if (_dragHandle is SelectionHandle.Left or SelectionHandle.TopLeft or SelectionHandle.BottomLeft)
            {
                left = Math.Min((int)current.X, right - ScreenshotSession.MinimumSelectionSize);
            }

            if (_dragHandle is SelectionHandle.Right or SelectionHandle.TopRight or SelectionHandle.BottomRight)
            {
                right = Math.Max((int)current.X, left + ScreenshotSession.MinimumSelectionSize);
            }

            if (_dragHandle is SelectionHandle.Top or SelectionHandle.TopLeft or SelectionHandle.TopRight)
            {
                top = Math.Min((int)current.Y, bottom - ScreenshotSession.MinimumSelectionSize);
            }

            if (_dragHandle is SelectionHandle.Bottom or SelectionHandle.BottomLeft or SelectionHandle.BottomRight)
            {
                bottom = Math.Max((int)current.Y, top + ScreenshotSession.MinimumSelectionSize);
            }

            _session.UpdateSelection(new PhysicalRect(left, top, right - left, bottom - top));
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (_textEditor is not null)
        {
            return;
        }

        if (e.Key == Key.Escape)
        {
            HandleLayeredCancel();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter)
        {
            _session.Complete();
            e.Handled = true;
        }
        else if (e.Key == Key.Delete)
        {
            _session.DeleteSelected();
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z)
        {
            _session.Undo();
            e.Handled = true;
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Y)
        {
            _session.Redo();
            e.Handled = true;
        }
    }

    private void OnMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        HandleLayeredCancel();
        e.Handled = true;
    }

    private void UpdateAnnotationPreview(Point end)
    {
        AnnotationItem? preview;
        if (_session.Tool == AnnotationTool.Pen)
        {
            preview = _penPoints is { Count: > 1 }
                ? new PenAnnotation(_penPoints, _session.Style)
                : null;
        }
        else
        {
            preview = CreateDragAnnotation(end);
        }

        _session.SetPreviewAnnotation(preview);
    }

    private AnnotationItem? CreateDragAnnotation(Point end)
    {
        var startPoint = ToSelectionPoint(_dragStartDip);
        var endPoint = ToSelectionPoint(end);
        if (_session.Tool == AnnotationTool.Arrow)
        {
            return (endPoint - startPoint).Length >= 1
                ? new ArrowAnnotation(startPoint, endPoint, _session.Style)
                : null;
        }

        var rect = PhysicalRect.Normalize(
            (int)startPoint.X,
            (int)startPoint.Y,
            (int)endPoint.X,
            (int)endPoint.Y);
        if (rect.IsEmpty)
        {
            return null;
        }

        return _session.Tool switch
        {
            AnnotationTool.Rectangle => new RectangleAnnotation(rect, _session.Style),
            AnnotationTool.Mosaic => new MosaicAnnotation(rect, _session.Style),
            _ => null
        };
    }

    private bool CancelCurrentInteraction(bool restoreSelection)
    {
        var hadInteraction = _dragging
            || _penPoints is not null
            || _session.PreviewAnnotation is not null
            || _session.State is ScreenshotSessionState.DrawingAnnotation
                or ScreenshotSessionState.MovingRegion
                or ScreenshotSessionState.ResizingRegion;
        if (!hadInteraction)
        {
            return false;
        }

        StopDragging();
        _penPoints = null;
        _session.SetPreviewAnnotation(null);
        if (_session.State == ScreenshotSessionState.DrawingAnnotation)
        {
            _session.FinishAnnotationInteraction();
        }
        else if (_session.State is ScreenshotSessionState.SelectingRegion
            or ScreenshotSessionState.MovingRegion
            or ScreenshotSessionState.ResizingRegion)
        {
            if (restoreSelection)
            {
                _session.UpdateSelection(_selectionAtDragStart);
            }

            _session.FinishRegionInteraction();
        }

        return true;
    }

    private void HandleLayeredCancel()
    {
        var hasPointerInteraction = _dragging
            || _penPoints is not null
            || _session.PreviewAnnotation is not null;
        switch (_session.GetCancelAction(hasPointerInteraction))
        {
            case ScreenshotCancelAction.CancelText:
                FinishTextEdit(commit: false);
                Focus();
                break;
            case ScreenshotCancelAction.CancelInteraction:
                CancelCurrentInteraction(restoreSelection: true);
                break;
            case ScreenshotCancelAction.ExitTool:
                _session.Tool = AnnotationTool.Select;
                break;
            case ScreenshotCancelAction.ClearAnnotationSelection:
                _session.SelectAnnotation(null);
                break;
            case ScreenshotCancelAction.CancelSession:
                _session.Cancel();
                break;
        }
    }

    private void StartDragging()
    {
        _dragging = true;
        CaptureMouse();
        UpdateDebugInfo();
    }

    private void StopDragging()
    {
        _dragging = false;
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        UpdateDebugInfo();
    }

    private bool CanCompleteFromDoubleClick(Point point)
    {
        if (!_session.CanCompleteFromDoubleClick || !IsInsideSelection(point))
        {
            return false;
        }

        if (AnnotationHitTester.HitTest(_session.Annotations, ToSelectionPoint(point)) is not null)
        {
            return false;
        }

        return HitSelectionHandle(point) == SelectionHandle.Move;
    }

    private void Redraw()
    {
        var selection = _session.Selection;
        _selectionVisual.Visibility = selection is null ? Visibility.Collapsed : Visibility.Visible;
        _sizeText.Visibility = selection is null ? Visibility.Collapsed : Visibility.Visible;
        _toolbar.Visibility = selection is null ? Visibility.Collapsed : Visibility.Visible;
        var showResizeHandles = selection is not null && _session.Annotations.Items.Count == 0;
        foreach (var handle in _selectionHandles)
        {
            handle.Visibility = showResizeHandles ? Visibility.Visible : Visibility.Collapsed;
        }

        UpdateToolButtons();
        if (selection is null)
        {
            return;
        }

        var dip = ToLocalDip(selection.Value);
        Canvas.SetLeft(_selectionVisual, dip.X);
        Canvas.SetTop(_selectionVisual, dip.Y);
        _selectionVisual.Width = dip.Width;
        _selectionVisual.Height = dip.Height;
        PositionSelectionHandles(dip);
        _sizeText.Text = $"{selection.Value.Width} x {selection.Value.Height}";
        Canvas.SetLeft(_sizeText, dip.X);
        Canvas.SetTop(_sizeText, Math.Max(0, dip.Y - 28));
        Canvas.SetLeft(_toolbar, Math.Min(Math.Max(0, dip.X), Math.Max(0, Width - 430)));
        Canvas.SetTop(_toolbar, dip.Y + dip.Height + 8 < Height ? dip.Y + dip.Height + 8 : Math.Max(0, dip.Y - 38));
    }

    private void UpdateDebugInfo()
    {
#if DEBUG
        _debugText.Text =
            $"ActiveTool: {_session.Tool}\n" +
            $"InteractionState: {_session.State}\n" +
            $"Selection: {_session.Selection is not null}\n" +
            $"Selection Rect: {_session.Selection?.ToString() ?? "<none>"}\n" +
            $"MouseCaptured: {IsMouseCaptured}\n" +
            $"HitHandle: {_currentHitHandle}\n" +
            $"TemporaryAnnotation: {_session.PreviewAnnotation?.GetType().Name ?? "<none>"}\n" +
            $"AnnotationCount: {_session.Annotations.Items.Count}\n" +
            $"SelectedAnnotation: {_session.SelectedAnnotationId?.ToString() ?? "<none>"}\n" +
            $"Commit: {BuildInfo.CommitHash}";
#endif
    }

    private void UpdateToolButtons()
    {
        foreach (var pair in _toolButtons)
        {
            pair.Value.Background = pair.Key == _session.Tool
                ? Brushes.LightSkyBlue
                : SystemColors.ControlBrush;
        }

        if (_deleteButton is not null)
        {
            _deleteButton.IsEnabled = _session.CanDelete;
        }

        if (_undoButton is not null)
        {
            _undoButton.IsEnabled = _session.CanUndo;
        }

        if (_redoButton is not null)
        {
            _redoButton.IsEnabled = _session.CanRedo;
        }
    }

    private void PositionSelectionHandles(Rect selection)
    {
        var centerX = selection.Left + (selection.Width / 2);
        var centerY = selection.Top + (selection.Height / 2);
        var positions = new[]
        {
            new Point(selection.Left, selection.Top),
            new Point(centerX, selection.Top),
            new Point(selection.Right, selection.Top),
            new Point(selection.Right, centerY),
            new Point(selection.Right, selection.Bottom),
            new Point(centerX, selection.Bottom),
            new Point(selection.Left, selection.Bottom),
            new Point(selection.Left, centerY)
        };

        for (var index = 0; index < _selectionHandles.Count; index++)
        {
            Canvas.SetLeft(_selectionHandles[index], positions[index].X - 4);
            Canvas.SetTop(_selectionHandles[index], positions[index].Y - 4);
        }
    }

    private void UpdateSnap(Point point)
    {
        if (_session.Selection is not null)
        {
            _snapVisual.Visibility = Visibility.Collapsed;
            return;
        }

        var snap = CurrentSnapRect(point);
        if (snap is null)
        {
            _snapVisual.Visibility = Visibility.Collapsed;
            return;
        }

        var dip = ToLocalDip(snap.Value);
        _snapVisual.Visibility = Visibility.Visible;
        Canvas.SetLeft(_snapVisual, dip.X);
        Canvas.SetTop(_snapVisual, dip.Y);
        _snapVisual.Width = dip.Width;
        _snapVisual.Height = dip.Height;
    }

    private PhysicalRect? CurrentSnapRect(Point dip)
    {
        var physical = ToPhysical(dip);
        return _windowHitTestService.HitTest((int)physical.X, (int)physical.Y)?.Intersect(_session.Capture.Bounds);
    }

    private SelectionHandle HitSelectionHandle(Point point)
    {
        if (_session.Selection is not { } selection)
        {
            return SelectionHandle.None;
        }

        var rect = ToLocalDip(selection);
        return SelectionHitTester.HitTest(rect, point, HandleDip);
    }

    private static Cursor CursorForHandle(SelectionHandle handle)
    {
        return handle switch
        {
            SelectionHandle.TopLeft or SelectionHandle.BottomRight => Cursors.SizeNWSE,
            SelectionHandle.TopRight or SelectionHandle.BottomLeft => Cursors.SizeNESW,
            SelectionHandle.Top or SelectionHandle.Bottom => Cursors.SizeNS,
            SelectionHandle.Left or SelectionHandle.Right => Cursors.SizeWE,
            SelectionHandle.Move => Cursors.SizeAll,
            _ => Cursors.Cross
        };
    }

    private Cursor CursorForPoint(Point point)
    {
        if (_session.Selection is null)
        {
            return CursorForHandle(HitSelectionHandle(point));
        }

        if (_session.Tool == AnnotationTool.Select)
        {
            var insideSelection = IsInsideSelection(point);
            if (insideSelection
                && AnnotationHitTester.HitTest(_session.Annotations, ToSelectionPoint(point)) is not null)
            {
                return Cursors.Hand;
            }

            var handle = HitSelectionHandle(point);
            if (_session.Annotations.Items.Count > 0 && handle != SelectionHandle.Move)
            {
                return Cursors.Arrow;
            }

            return handle != SelectionHandle.None
                ? CursorForHandle(handle)
                : Cursors.Arrow;
        }

        if (!IsInsideSelection(point))
        {
            return Cursors.Arrow;
        }

        return _session.Tool switch
        {
            AnnotationTool.Text => Cursors.IBeam,
            _ => Cursors.Cross
        };
    }

    private bool IsInsideSelection(Point dip)
    {
        if (_session.Selection is not { } selection)
        {
            return false;
        }

        return _session.ContainsDesktopPoint(ToPhysical(dip));
    }

    private bool IsEditorOrToolbarInput(object originalSource)
    {
        if (originalSource is not DependencyObject source)
        {
            return false;
        }

        return ReferenceEquals(source, _toolbar)
            || _toolbar.IsAncestorOf(source)
            || _textEditor is not null
                && (ReferenceEquals(source, _textEditor) || _textEditor.IsAncestorOf(source));
    }

    private Point ToPhysical(Point dip)
    {
        return new Point(
            _monitor.Bounds.X + _monitor.Dpi.DipToPhysicalX(dip.X),
            _monitor.Bounds.Y + _monitor.Dpi.DipToPhysicalY(dip.Y));
    }

    private Point ToSelectionPoint(Point dip)
    {
        return _session.ToAnnotationPoint(ToPhysical(dip));
    }

    private Rect ToLocalDip(PhysicalRect rect)
    {
        return new Rect(
            _monitor.Dpi.PhysicalToDipX(rect.X - _monitor.Bounds.X),
            _monitor.Dpi.PhysicalToDipY(rect.Y - _monitor.Bounds.Y),
            _monitor.Dpi.PhysicalToDipX(rect.Width),
            _monitor.Dpi.PhysicalToDipY(rect.Height));
    }

    private void BeginTextEdit(Point point)
    {
        if (_session.Selection is not { } selection || !_session.TryBeginTextEditing())
        {
            return;
        }

        var selectionDip = ToLocalDip(selection);
        var left = Math.Clamp(point.X, selectionDip.Left, Math.Max(selectionDip.Left, selectionDip.Right - 1));
        var top = Math.Clamp(point.Y, selectionDip.Top, Math.Max(selectionDip.Top, selectionDip.Bottom - 1));
        var availableWidth = Math.Max(1, selectionDip.Right - left);
        _textEditor = new TextBox
        {
            MinWidth = Math.Min(120, availableWidth),
            MaxWidth = availableWidth,
            MaxHeight = Math.Max(1, selectionDip.Bottom - top),
            FontSize = _session.Style.FontSize,
            AcceptsReturn = false,
            TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        _textEditor.PreviewKeyDown += OnTextEditorPreviewKeyDown;
        InputMethod.SetIsInputMethodEnabled(_textEditor, true);
        Canvas.SetLeft(_textEditor, left);
        Canvas.SetTop(_textEditor, top);
        _canvas.Children.Add(_textEditor);
        _textEditor.Focus();
    }

    private void OnTextEditorPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            FinishTextEdit(commit: true);
            Focus();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            FinishTextEdit(commit: false);
            Focus();
            e.Handled = true;
        }
    }

    private bool FinishTextEdit(bool commit)
    {
        if (_textEditor is null)
        {
            return false;
        }

        var text = _textEditor.Text;
        var origin = ToSelectionPoint(new Point(Canvas.GetLeft(_textEditor), Canvas.GetTop(_textEditor)));
        _textEditor.PreviewKeyDown -= OnTextEditorPreviewKeyDown;
        _canvas.Children.Remove(_textEditor);
        _textEditor = null;
        if (commit && !string.IsNullOrWhiteSpace(text))
        {
            _session.AddAnnotation(new TextAnnotation(origin, text, _session.Style));
        }
        else
        {
            _session.FinishTextEditing();
        }

        return true;
    }

    private void SavePng()
    {
        if (_session.Selection is not { IsEmpty: false } selection)
        {
            return;
        }

        var dialog = new SaveFileDialog
        {
            Title = "\u4FDD\u5B58\u622A\u56FE",
            Filter = "PNG \u56FE\u7247|*.png",
            FileName = $"Screenshot_{DateTimeOffset.Now:yyyyMMdd_HHmmss}.png",
            AddExtension = true,
            DefaultExt = ".png"
        };

        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        var cropped = GdiScreenCaptureService.Crop(_session.Capture.Bitmap, _session.Capture.Bounds, selection);
        var composed = PngImageFileService.Compose(cropped, _session.Annotations);
        File.WriteAllBytes(dialog.FileName, PngImageFileService.EncodePng(composed));
    }
}
