using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using LiteShot.App.Annotation;
using LiteShot.App.Capture;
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
    private readonly Rectangle _selectionVisual = new() { Stroke = Brushes.DeepSkyBlue, StrokeThickness = 2, Fill = Brushes.Transparent };
    private readonly Rectangle _snapVisual = new() { Stroke = Brushes.Orange, StrokeThickness = 2, Fill = Brushes.Transparent, Visibility = Visibility.Collapsed };
    private readonly AnnotationLayer _annotationLayer;
    private readonly TextBlock _sizeText = new() { Foreground = Brushes.White, Background = Brushes.Black, Padding = new Thickness(4, 2, 4, 2) };
    private readonly StackPanel _toolbar = new() { Orientation = Orientation.Horizontal, Background = Brushes.White };
    private Point _dragStartDip;
    private PhysicalRect? _selectionAtDragStart;
    private SelectionHandle _dragHandle = SelectionHandle.None;
    private bool _dragging;
    private List<Point>? _penPoints;
    private TextBox? _textEditor;

    public OverlayWindow(ScreenshotSession session, MonitorInfo monitor, WindowHitTestService windowHitTestService)
    {
        _session = session;
        _monitor = monitor;
        _windowHitTestService = windowHitTestService;
        _annotationLayer = new AnnotationLayer(session, monitor);
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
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
        _canvas.Children.Add(_sizeText);
        BuildToolbar();
        _canvas.Children.Add(_toolbar);
        _toolbar.Visibility = Visibility.Collapsed;

        _session.Changed += (_, _) =>
        {
            Redraw();
            _annotationLayer.InvalidateVisual();
        };
        MouseDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseUp += OnMouseUp;
        MouseRightButtonDown += (_, _) => _session.Cancel();
        KeyDown += OnKeyDown;
        Loaded += (_, _) => Focus();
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
        AddToolButton("\u9009", AnnotationTool.Select);
        AddToolButton("\u77E9", AnnotationTool.Rectangle);
        AddToolButton("\u7BAD", AnnotationTool.Arrow);
        AddToolButton("\u7B14", AnnotationTool.Pen);
        AddToolButton("\u5B57", AnnotationTool.Text);
        AddToolButton("\u7801", AnnotationTool.Mosaic);
        AddToolButton("\u5220", AnnotationTool.Eraser);
        AddCommandButton("\u64A4", () => _session.Undo());
        AddCommandButton("\u91CD", () => _session.Redo());
        AddCommandButton("\u5B58", SavePng);
        AddCommandButton("\u5B8C", () => _session.Complete());
    }

    private void AddToolButton(string text, AnnotationTool tool)
    {
        AddCommandButton(text, () =>
        {
            _session.Tool = tool;
            if (tool == AnnotationTool.Eraser)
            {
                _session.DeleteSelected();
                _session.Tool = AnnotationTool.Select;
            }
        });
    }

    private void AddCommandButton(string text, Action action)
    {
        var button = new Button { Content = text, MinWidth = 34, Height = 28, Margin = new Thickness(2) };
        button.Click += (_, _) => action();
        _toolbar.Children.Add(button);
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        Focus();
        if (TryFinishTextEdit())
        {
            return;
        }

        _dragStartDip = e.GetPosition(this);
        _selectionAtDragStart = _session.Selection;
        _dragging = true;
        CaptureMouse();

        if (_session.Selection is null)
        {
            var snapped = CurrentSnapRect(_dragStartDip);
            if (snapped is not null)
            {
                _session.SetSelection(snapped.Value);
                _dragging = false;
                ReleaseMouseCapture();
                return;
            }

            _dragHandle = SelectionHandle.BottomRight;
            var physical = ToPhysical(_dragStartDip);
            _session.SetSelection(new PhysicalRect((int)physical.X, (int)physical.Y, 1, 1));
            return;
        }

        if (_session.Tool == AnnotationTool.Text)
        {
            BeginTextEdit(_dragStartDip);
            _dragging = false;
            ReleaseMouseCapture();
            return;
        }

        if (_session.Tool is AnnotationTool.Rectangle or AnnotationTool.Arrow or AnnotationTool.Mosaic or AnnotationTool.Pen)
        {
            _penPoints = _session.Tool == AnnotationTool.Pen ? [ToSelectionPoint(_dragStartDip)] : null;
            return;
        }

        _dragHandle = HitSelectionHandle(_dragStartDip);
        if (_dragHandle == SelectionHandle.None)
        {
            _dragHandle = SelectionHandle.BottomRight;
            var physical = ToPhysical(_dragStartDip);
            _session.SetSelection(new PhysicalRect((int)physical.X, (int)physical.Y, 1, 1));
        }
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        var point = e.GetPosition(this);
        if (!_dragging)
        {
            UpdateSnap(point);
            Cursor = CursorForHandle(HitSelectionHandle(point));
            return;
        }

        if (_session.Tool == AnnotationTool.Pen && _penPoints is not null)
        {
            _penPoints.Add(ToSelectionPoint(point));
            return;
        }

        if (_session.Tool is AnnotationTool.Rectangle or AnnotationTool.Arrow or AnnotationTool.Mosaic)
        {
            return;
        }

        UpdateSelectionDrag(point);
    }

    private void OnMouseUp(object sender, MouseButtonEventArgs e)
    {
        if (!_dragging)
        {
            return;
        }

        var end = e.GetPosition(this);
        _dragging = false;
        ReleaseMouseCapture();

        if (_session.Tool == AnnotationTool.Pen && _penPoints is not null && _penPoints.Count > 1)
        {
            _session.AddAnnotation(new PenAnnotation(_penPoints, _session.Style));
            _penPoints = null;
            return;
        }

        if (_session.Tool is AnnotationTool.Rectangle or AnnotationTool.Mosaic)
        {
            var startPoint = ToSelectionPoint(_dragStartDip);
            var endPoint = ToSelectionPoint(end);
            var rect = PhysicalRect.Normalize((int)startPoint.X, (int)startPoint.Y, (int)endPoint.X, (int)endPoint.Y);
            if (!rect.IsEmpty)
            {
                _session.AddAnnotation(_session.Tool == AnnotationTool.Rectangle
                    ? new RectangleAnnotation(rect, _session.Style)
                    : new MosaicAnnotation(rect, _session.Style));
            }
            return;
        }

        if (_session.Tool == AnnotationTool.Arrow)
        {
            _session.AddAnnotation(new ArrowAnnotation(ToSelectionPoint(_dragStartDip), ToSelectionPoint(end), _session.Style));
            return;
        }

        UpdateSelectionDrag(end);
    }

    private void UpdateSelectionDrag(Point point)
    {
        var start = ToPhysical(_dragStartDip);
        var current = ToPhysical(point);
        if (_selectionAtDragStart is { } original && _dragHandle == SelectionHandle.Move)
        {
            _session.SetSelection(original.Offset((int)(current.X - start.X), (int)(current.Y - start.Y)));
            return;
        }

        if (_selectionAtDragStart is { } rect && _dragHandle != SelectionHandle.BottomRight)
        {
            var left = rect.X;
            var top = rect.Y;
            var right = rect.Right;
            var bottom = rect.Bottom;
            if (_dragHandle is SelectionHandle.Left or SelectionHandle.TopLeft or SelectionHandle.BottomLeft) left = (int)current.X;
            if (_dragHandle is SelectionHandle.Right or SelectionHandle.TopRight or SelectionHandle.BottomRight) right = (int)current.X;
            if (_dragHandle is SelectionHandle.Top or SelectionHandle.TopLeft or SelectionHandle.TopRight) top = (int)current.Y;
            if (_dragHandle is SelectionHandle.Bottom or SelectionHandle.BottomLeft or SelectionHandle.BottomRight) bottom = (int)current.Y;
            _session.SetSelection(PhysicalRect.Normalize(left, top, right, bottom));
            return;
        }

        _session.SetSelection(PhysicalRect.Normalize((int)start.X, (int)start.Y, (int)current.X, (int)current.Y));
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            if (!TryFinishTextEdit())
            {
                _session.Cancel();
            }
        }
        else if (e.Key == Key.Enter)
        {
            if (!TryFinishTextEdit())
            {
                _session.Complete();
            }
        }
        else if (e.Key == Key.Delete)
        {
            _session.DeleteSelected();
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Z)
        {
            _session.Undo();
        }
        else if (Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.Y)
        {
            _session.Redo();
        }
    }

    private void Redraw()
    {
        var selection = _session.Selection;
        _selectionVisual.Visibility = selection is null ? Visibility.Collapsed : Visibility.Visible;
        _sizeText.Visibility = selection is null ? Visibility.Collapsed : Visibility.Visible;
        _toolbar.Visibility = selection is null ? Visibility.Collapsed : Visibility.Visible;
        if (selection is null)
        {
            return;
        }

        var dip = ToLocalDip(selection.Value);
        Canvas.SetLeft(_selectionVisual, dip.X);
        Canvas.SetTop(_selectionVisual, dip.Y);
        _selectionVisual.Width = dip.Width;
        _selectionVisual.Height = dip.Height;
        _sizeText.Text = $"{selection.Value.Width} x {selection.Value.Height}";
        Canvas.SetLeft(_sizeText, dip.X);
        Canvas.SetTop(_sizeText, Math.Max(0, dip.Y - 28));
        Canvas.SetLeft(_toolbar, Math.Min(Math.Max(0, dip.X), Math.Max(0, Width - 430)));
        Canvas.SetTop(_toolbar, dip.Y + dip.Height + 8 < Height ? dip.Y + dip.Height + 8 : Math.Max(0, dip.Y - 38));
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
        if (!rect.Contains(point))
        {
            return SelectionHandle.None;
        }

        var left = Math.Abs(point.X - rect.Left) <= HandleDip;
        var right = Math.Abs(point.X - rect.Right) <= HandleDip;
        var top = Math.Abs(point.Y - rect.Top) <= HandleDip;
        var bottom = Math.Abs(point.Y - rect.Bottom) <= HandleDip;
        if (left && top) return SelectionHandle.TopLeft;
        if (right && top) return SelectionHandle.TopRight;
        if (right && bottom) return SelectionHandle.BottomRight;
        if (left && bottom) return SelectionHandle.BottomLeft;
        if (top) return SelectionHandle.Top;
        if (right) return SelectionHandle.Right;
        if (bottom) return SelectionHandle.Bottom;
        if (left) return SelectionHandle.Left;
        return SelectionHandle.Move;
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

    private Point ToPhysical(Point dip)
    {
        return new Point(
            _monitor.Bounds.X + _monitor.Dpi.DipToPhysicalX(dip.X),
            _monitor.Bounds.Y + _monitor.Dpi.DipToPhysicalY(dip.Y));
    }

    private Point ToSelectionPoint(Point dip)
    {
        var physical = ToPhysical(dip);
        var selection = _session.Selection ?? _monitor.Bounds;
        return new Point(physical.X - selection.X, physical.Y - selection.Y);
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
        if (_session.Selection is null)
        {
            return;
        }

        _textEditor = new TextBox
        {
            MinWidth = 120,
            FontSize = _session.Style.FontSize,
            AcceptsReturn = true
        };
        Canvas.SetLeft(_textEditor, point.X);
        Canvas.SetTop(_textEditor, point.Y);
        _canvas.Children.Add(_textEditor);
        _textEditor.Focus();
    }

    private bool TryFinishTextEdit()
    {
        if (_textEditor is null)
        {
            return false;
        }

        var text = _textEditor.Text;
        var origin = ToSelectionPoint(new Point(Canvas.GetLeft(_textEditor), Canvas.GetTop(_textEditor)));
        _canvas.Children.Remove(_textEditor);
        _textEditor = null;
        if (!string.IsNullOrWhiteSpace(text))
        {
            _session.AddAnnotation(new TextAnnotation(origin, text, _session.Style));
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
