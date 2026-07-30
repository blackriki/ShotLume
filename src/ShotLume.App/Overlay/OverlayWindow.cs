using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using ShotLume.App.Annotation;
using ShotLume.App.Capture;
using ShotLume.App.Geometry;
using ShotLume.App.Output;
using Microsoft.Win32;
using ShapePath = System.Windows.Shapes.Path;

namespace ShotLume.App.Overlay;

public sealed class OverlayWindow : Window
{
    private static readonly (string ResourceKey, string Name)[] AnnotationPalette =
    [
        ("Annotation.Red", "\u7EA2\u8272"),
        ("Annotation.Orange", "\u6A59\u8272"),
        ("Annotation.Yellow", "\u9EC4\u8272"),
        ("Annotation.Green", "\u7EFF\u8272"),
        ("Annotation.Blue", "\u84DD\u8272"),
        ("Annotation.Purple", "\u7D2B\u8272"),
        ("Annotation.Black", "\u9ED1\u8272"),
        ("Annotation.White", "\u767D\u8272")
    ];

    private readonly ScreenshotSession _session;
    private readonly MonitorInfo _monitor;
    private readonly WindowHitTestService _windowHitTestService;
    private readonly CaptureDoubleClickCommitGate _doubleClickCommitGate = new();
    private readonly Canvas _canvas = new() { ClipToBounds = true };
    private readonly ShapePath _dimVisual = new() { IsHitTestVisible = false };
    private readonly Rectangle _selectionVisual = new() { Fill = Brushes.Transparent, IsHitTestVisible = false };
    private readonly Rectangle _snapVisual = new() { StrokeThickness = 1, Fill = Brushes.Transparent, Visibility = Visibility.Collapsed, IsHitTestVisible = false };
    private readonly AnnotationLayer _annotationLayer;
    private readonly TextBlock _sizeText = new() { Foreground = Brushes.White, IsHitTestVisible = false };
    private readonly Border _sizeBadge = new() { IsHitTestVisible = false };
    private readonly StackPanel _toolbar = new() { Orientation = Orientation.Horizontal };
    private readonly Border _toolbarContainer = new();
    private readonly StackPanel _contextPropertyBar = new() { Orientation = Orientation.Horizontal };
    private readonly Border _contextPropertyBarContainer = new();
    private readonly Grid _contextPropertyBarHost = new() { Background = Brushes.Transparent };
    private readonly Canvas _contextPropertyBarSurfaceLayer = new() { IsHitTestVisible = false };
    private readonly ShapePath _contextPropertyBarSurface = new()
    {
        IsHitTestVisible = false,
        Stretch = Stretch.None,
        HorizontalAlignment = HorizontalAlignment.Left,
        VerticalAlignment = VerticalAlignment.Top
    };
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
    private ContextPropertyBarState? _renderedContextPropertyState;
    private Point _dragStartDip;
    private PhysicalRect? _selectionAtDragStart;
    private SelectionHandle _dragHandle = SelectionHandle.None;
    private bool _dragging;
    private bool _creatingSelection;
    private List<Point>? _penPoints;
    private TextBox? _textEditor;
    private Point _textEditStartDip;
    private int _textEditStartedTimestamp;
    private bool _textCompositionActive;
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
            Environment.GetEnvironmentVariable("SHOTLUME_INTERACTION_DEBUG"),
            "1",
            StringComparison.Ordinal);
        Title = interactionDebugEnabled ? "ShotLume Overlay" : string.Empty;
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

        ApplyVisualResources();
        AddScreenshotImage();
        _canvas.Children.Add(_dimVisual);
        _canvas.Children.Add(_snapVisual);
        _canvas.Children.Add(_annotationLayer);
        _canvas.Children.Add(_selectionVisual);
        BuildSelectionHandles();
        _canvas.Children.Add(_sizeBadge);
        BuildToolbar();
        _canvas.Children.Add(_toolbarContainer);
        _toolbarContainer.Visibility = Visibility.Collapsed;
        _canvas.Children.Add(_contextPropertyBarHost);
        _contextPropertyBarHost.Visibility = Visibility.Collapsed;
#if DEBUG
        if (interactionDebugEnabled)
        {
            Panel.SetZIndex(_debugText, 1000);
            Canvas.SetLeft(_debugText, 8);
            Canvas.SetTop(_debugText, 8);
            _canvas.Children.Add(_debugText);
        }
#endif

        _session.Changed += OnSessionChanged;
        Closed += OnClosed;
        MouseDown += OnMouseDown;
        MouseMove += OnMouseMove;
        MouseUp += OnMouseUp;
        PreviewMouseLeftButtonDown += OnPreviewMouseLeftButtonDown;
        PreviewMouseLeftButtonUp += OnPreviewMouseLeftButtonUp;
        PreviewMouseRightButtonDown += OnPreviewMouseRightButtonDown;
        PreviewMouseRightButtonUp += OnPreviewMouseRightButtonUp;
        ContextMenuOpening += OnContextMenuOpening;
        PreviewKeyDown += OnPreviewKeyDown;
        KeyDown += OnKeyDown;
        Loaded += (_, _) =>
        {
            Focus();
            Redraw();
            UpdateDebugInfo();
        };
    }

    private void OnSessionChanged(object? sender, EventArgs e)
    {
        Redraw();
        _annotationLayer.InvalidateVisual();
        UpdateDebugInfo();
    }

    private void OnClosed(object? sender, EventArgs e)
    {
        _doubleClickCommitGate.Reset();
        if (Mouse.Captured == this)
        {
            ReleaseMouseCapture();
        }

        _session.Changed -= OnSessionChanged;
        Closed -= OnClosed;
    }

    private void ApplyVisualResources()
    {
        _selectionVisual.Stroke = Resource<Brush>("Accent.Selection");
        _selectionVisual.StrokeThickness = 1 / Math.Max(_monitor.DpiScaleX, _monitor.DpiScaleY);
        _snapVisual.Stroke = Resource<Brush>("Accent.Selection");
        _dimVisual.Fill = Resource<Brush>("Overlay.InitialDim");

        _sizeText.FontFamily = new FontFamily("Segoe UI Variable, Microsoft YaHei UI, Segoe UI");
        _sizeText.FontSize = Resource<double>("SizeBadge.FontSize");
        _sizeText.FontWeight = FontWeights.SemiBold;
        _sizeBadge.Background = Resource<Brush>("Toolbar.SizeBadge");
        _sizeBadge.CornerRadius = Resource<CornerRadius>("SizeBadge.CornerRadius");
        _sizeBadge.Padding = Resource<Thickness>("SizeBadge.Padding");
        _sizeBadge.Child = _sizeText;

        _toolbarContainer.Height = Resource<double>("Toolbar.Height");
        _toolbarContainer.Padding = Resource<Thickness>("Toolbar.Padding");
        _toolbarContainer.Background = Resource<Brush>("Toolbar.Surface");
        _toolbarContainer.BorderBrush = Resource<Brush>("Toolbar.Border");
        _toolbarContainer.BorderThickness = new Thickness(1);
        _toolbarContainer.CornerRadius = Resource<CornerRadius>("Toolbar.CornerRadius");
        _toolbarContainer.Child = _toolbar;
        _toolbarContainer.SnapsToDevicePixels = true;

        var contextBarHeight = Resource<double>("ContextBar.Height");
        var pointerHeight = Resource<double>("ContextBar.PointerHeight");
        _contextPropertyBarHost.Height = contextBarHeight + pointerHeight;
        _contextPropertyBarSurfaceLayer.Children.Add(_contextPropertyBarSurface);
        _contextPropertyBarHost.Children.Add(_contextPropertyBarSurfaceLayer);
        _contextPropertyBarHost.Children.Add(_contextPropertyBarContainer);
        _contextPropertyBarHost.MouseDown += (_, e) => e.Handled = true;

        _contextPropertyBarContainer.Height = contextBarHeight;
        _contextPropertyBarContainer.Margin = new Thickness(0, pointerHeight, 0, 0);
        _contextPropertyBarContainer.Padding = Resource<Thickness>("ContextBar.Padding");
        _contextPropertyBarContainer.Background = Brushes.Transparent;
        _contextPropertyBarContainer.BorderThickness = new Thickness(0);
        _contextPropertyBarContainer.CornerRadius = Resource<CornerRadius>("ContextBar.CornerRadius");
        _contextPropertyBarContainer.Child = _contextPropertyBar;
        _contextPropertyBarContainer.SnapsToDevicePixels = true;

        _contextPropertyBarSurface.Fill = Resource<Brush>("Toolbar.ContextSurface");
        _contextPropertyBarSurface.Stroke = Resource<Brush>("Toolbar.Border");
        _contextPropertyBarSurface.StrokeThickness = 1;
        _contextPropertyBarSurface.StrokeLineJoin = PenLineJoin.Round;
        _contextPropertyBarSurface.SnapsToDevicePixels = true;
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
            Stretch = Stretch.Fill
        });
    }

    private void BuildToolbar()
    {
        AddToolButton("Icon.Select", AnnotationTool.Select, "\u9009\u62E9\u548C\u8C03\u6574");
        AddToolButton("Icon.Rectangle", AnnotationTool.Rectangle, "\u77E9\u5F62");
        AddToolButton("Icon.Arrow", AnnotationTool.Arrow, "\u7BAD\u5934");
        AddToolButton("Icon.Pen", AnnotationTool.Pen, "\u753B\u7B14");
        AddToolButton("Icon.Text", AnnotationTool.Text, "\u6587\u5B57");
        AddToolButton("Icon.Mosaic", AnnotationTool.Mosaic, "\u9A6C\u8D5B\u514B");
        AddSeparator();

        _deleteButton = AddCommandButton(
            _toolbar,
            "Icon.Delete",
            () => ExecuteToolbarCommand(CaptureToolbarCommand.Delete),
            "\u5220\u9664 (Delete)");
        _undoButton = AddCommandButton(
            _toolbar,
            "Icon.Undo",
            () => ExecuteToolbarCommand(CaptureToolbarCommand.Undo),
            "\u64A4\u9500 (Ctrl+Z)");
        _redoButton = AddCommandButton(
            _toolbar,
            "Icon.Redo",
            () => ExecuteToolbarCommand(CaptureToolbarCommand.Redo),
            "\u91CD\u505A (Ctrl+Y)");
        AddSeparator();

        AddCommandButton(
            _toolbar,
            "Icon.Save",
            () => ExecuteToolbarCommand(CaptureToolbarCommand.Save),
            "\u4FDD\u5B58 PNG");
        AddCommandButton(
            _toolbar,
            "Icon.Cancel",
            () => ExecuteToolbarCommand(CaptureToolbarCommand.Cancel),
            "\u53D6\u6D88\u622A\u56FE (Esc)");
        AddCommandButton(
            _toolbar,
            "Icon.Complete",
            () => ExecuteToolbarCommand(CaptureToolbarCommand.Complete),
            "\u5B8C\u6210\u5E76\u590D\u5236 (Enter)",
            "ToolbarPrimaryButtonStyle");
        UpdateToolButtons();
    }

    private void BuildSelectionHandles()
    {
        for (var index = 0; index < 8; index++)
        {
            var corner = index is 0 or 2 or 4 or 6;
            var horizontalEdge = index is 1 or 5;
            var handle = new Rectangle
            {
                Width = corner
                    ? Resource<double>("Selection.CornerHandleSize")
                    : horizontalEdge
                        ? Resource<double>("Selection.EdgeHandleLong")
                        : Resource<double>("Selection.EdgeHandleShort"),
                Height = corner
                    ? Resource<double>("Selection.CornerHandleSize")
                    : horizontalEdge
                        ? Resource<double>("Selection.EdgeHandleShort")
                        : Resource<double>("Selection.EdgeHandleLong"),
                Fill = Brushes.White,
                Stroke = Resource<Brush>("Accent.Selection"),
                StrokeThickness = 1,
                RadiusX = 2,
                RadiusY = 2,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed
            };
            _selectionHandles.Add(handle);
            _canvas.Children.Add(handle);
        }
    }

    private void AddToolButton(string iconKey, AnnotationTool tool, string toolTip)
    {
        var button = AddCommandButton(_toolbar, iconKey, () =>
        {
            _session.Tool = tool;
        }, toolTip);
        _toolButtons.Add(tool, button);
    }

    private Button AddCommandButton(
        Panel target,
        string iconKey,
        Action action,
        string toolTip,
        string styleKey = "ToolbarIconButtonStyle")
    {
        var button = CreateIconButton(iconKey, toolTip, styleKey);
        button.Click += (_, e) =>
        {
            FinishTextEdit(commit: true);
            action();
            Focus();
            e.Handled = true;
        };
        target.Children.Add(button);
        return button;
    }

    private Button CreateIconButton(string iconKey, string toolTip, string styleKey)
    {
        var button = new Button
        {
            Content = CreateIcon(iconKey),
            Style = Resource<Style>(styleKey),
            ToolTip = toolTip
        };
        AutomationProperties.SetName(button, toolTip);
        return button;
    }

    private FrameworkElement CreateIcon(string iconKey)
    {
        var usesFill = iconKey is "Icon.Mosaic"
            or "Icon.LineWidth"
            or "Icon.MosaicSize"
            or "Icon.Overflow";
        var icon = new ShapePath
        {
            Data = Resource<System.Windows.Media.Geometry>(iconKey),
            Width = Resource<double>("Toolbar.IconSize"),
            Height = Resource<double>("Toolbar.IconSize"),
            Stretch = Stretch.None,
            StrokeThickness = usesFill ? 0 : 1.75,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            StrokeLineJoin = PenLineJoin.Round,
            SnapsToDevicePixels = true
        };
        icon.SetBinding(usesFill ? Shape.FillProperty : Shape.StrokeProperty, new Binding(nameof(Control.Foreground))
        {
            RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
        });
        return icon;
    }

    private Border AddSeparator()
    {
        var separator = new Border
        {
            Style = Resource<Style>("ToolbarSeparatorStyle")
        };
        _toolbar.Children.Add(separator);
        return separator;
    }

    private void ExecuteToolbarCommand(CaptureToolbarCommand command)
    {
        CaptureToolbarCommandRouter.Execute(command, _session, SavePng);
    }

    private ContextPropertyBarState UpdateContextPropertyBar()
    {
        var state = ContextPropertyBarState.FromSession(_session);
        if (_renderedContextPropertyState == state)
        {
            return state;
        }

        _contextPropertyBar.Children.Clear();
        if (state.ShowLineWidth)
        {
            AddContextLabel("\u7C97\u7EC6");
            AddLineWidthOptions(state);
        }

        if (state.ShowFontSize)
        {
            AddContextLabel("\u5B57\u53F7");
            AddFontSizeOptions(state);
        }

        if (state.ShowColor)
        {
            AddContextSeparator();
            AddContextLabel("\u989C\u8272");
            AddColorOptions(state);
        }

        _renderedContextPropertyState = state;
        return state;
    }

    private Size MeasureContextPropertyBar()
    {
        var totalHeight = Resource<double>("ContextBar.Height")
            + Resource<double>("ContextBar.PointerHeight");
        _contextPropertyBar.InvalidateMeasure();
        _contextPropertyBarContainer.InvalidateMeasure();
        _contextPropertyBarHost.InvalidateMeasure();
        _contextPropertyBarContainer.Measure(new Size(double.PositiveInfinity, totalHeight));

        var measuredSize = new Size(
            Math.Ceiling(_contextPropertyBarContainer.DesiredSize.Width),
            totalHeight);
        _contextPropertyBarHost.Width = measuredSize.Width;
        _contextPropertyBarHost.Measure(measuredSize);
        return measuredSize;
    }

    private void AddContextLabel(string text)
    {
        _contextPropertyBar.Children.Add(new TextBlock
        {
            Text = text,
            Style = Resource<Style>("ContextPropertyLabelStyle")
        });
    }

    private void AddLineWidthOptions(ContextPropertyBarState state)
    {
        foreach (var width in ContextPropertyBarState.LineWidths)
        {
            var line = new Rectangle
            {
                Width = 22,
                Height = Math.Max(1, width),
                RadiusX = width / 2,
                RadiusY = width / 2,
                VerticalAlignment = VerticalAlignment.Center
            };
            line.SetBinding(Shape.FillProperty, new Binding(nameof(Control.Foreground))
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
            });

            var button = CreateContextOptionButton(
                line,
                $"\u7EBF\u5BBD {width:0}",
                34,
                () => ContextPropertyCommandRouter.SetLineWidth(_session, width));
            button.Tag = state.IsLineWidthSelected(width) ? "Active" : null;
            _contextPropertyBar.Children.Add(button);
        }
    }

    private void AddFontSizeOptions(ContextPropertyBarState state)
    {
        foreach (var size in ContextPropertyBarState.FontSizes)
        {
            var label = new TextBlock
            {
                Text = size.ToString("0"),
                VerticalAlignment = VerticalAlignment.Center
            };
            var button = CreateContextOptionButton(
                label,
                $"\u5B57\u53F7 {size:0}",
                36,
                () => ContextPropertyCommandRouter.SetFontSize(_session, size));
            button.Tag = state.IsFontSizeSelected(size) ? "Active" : null;
            _contextPropertyBar.Children.Add(button);
        }
    }

    private void AddColorOptions(ContextPropertyBarState state)
    {
        foreach (var (resourceKey, name) in AnnotationPalette)
        {
            var brush = Resource<SolidColorBrush>(resourceKey);
            var swatch = new Border
            {
                Width = 16,
                Height = 16,
                Background = brush,
                BorderBrush = Resource<Brush>("Toolbar.Border"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4)
            };
            var button = CreateContextOptionButton(
                swatch,
                name,
                28,
                () => ContextPropertyCommandRouter.SetColor(_session, brush.Color));
            button.Tag = state.IsColorSelected(brush.Color) ? "Active" : null;
            _contextPropertyBar.Children.Add(button);
        }
    }

    private Button CreateContextOptionButton(
        UIElement content,
        string accessibleName,
        double width,
        Func<bool> apply)
    {
        var button = new Button
        {
            Width = width,
            Content = content,
            Style = Resource<Style>("ContextPropertyOptionStyle"),
            ToolTip = accessibleName
        };
        AutomationProperties.SetName(button, accessibleName);
        button.Click += (_, e) =>
        {
            if (apply())
            {
                _renderedContextPropertyState = null;
                Redraw();
            }

            e.Handled = true;
        };
        return button;
    }

    private void AddContextSeparator()
    {
        _contextPropertyBar.Children.Add(new Border
        {
            Style = Resource<Style>("ContextPropertySeparatorStyle")
        });
    }

    private void OnPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ClickCount < 2)
        {
            return;
        }

        var point = e.GetPosition(this);
        var cancelledInitialTextClick = TryCancelInitialTextClick(e, point);
        var hitHandle = HitSelectionHandle(point);
        var context = new CaptureDoubleClickContext(
            IsInsideSelection: IsInsideSelection(point),
            IsUiInput: !cancelledInitialTextClick && IsUiInput(e.OriginalSource),
            IsResizeHandle: hitHandle is not (SelectionHandle.None or SelectionHandle.Move),
            HasPointerInteraction: _dragging
                || _penPoints is not null
                || _session.State == ScreenshotSessionState.DrawingAnnotation,
            HasActiveTextEditor: _textEditor is not null);
        if (!_doubleClickCommitGate.TryArm(_session, context))
        {
            return;
        }

        e.Handled = true;
        Mouse.Capture(this, CaptureMode.SubTree);
    }

    private void OnPreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || !_doubleClickCommitGate.IsPending)
        {
            return;
        }

        e.Handled = true;
        if (Mouse.Captured == this)
        {
            ReleaseMouseCapture();
        }

        Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Background,
            () => _doubleClickCommitGate.TryCommit(_session, () =>
            {
                _penPoints = null;
                _session.SetPreviewAnnotation(null);
            }));
    }

    private void OnMouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left)
        {
            return;
        }

        if (e.OriginalSource is DependencyObject source
            && OverlayInputRouting.TryHandleUiInput(
                e,
                source,
                _toolbarContainer,
                _contextPropertyBarHost,
                _textEditor))
        {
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
                BeginTextEdit(_dragStartDip, e.Timestamp);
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

        if (e.Key == Key.Enter)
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

    private void OnPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        e.Handled = true;
        CancelCapture();
    }

    private void OnPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Right)
        {
            return;
        }

        CaptureMouse();
        e.Handled = true;
    }

    private void OnPreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Right)
        {
            return;
        }

        e.Handled = true;
        if (!_dragging && IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        CancelCapture();
    }

    private static void OnContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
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

    private void CancelCapture()
    {
        if (IsMouseCaptured)
        {
            ReleaseMouseCapture();
        }

        _session.Cancel();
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

    private void Redraw()
    {
        var selection = _session.Selection;
        _selectionVisual.Visibility = selection is null ? Visibility.Collapsed : Visibility.Visible;
        _sizeBadge.Visibility = Visibility.Collapsed;
        _toolbarContainer.Visibility = Visibility.Collapsed;
        _contextPropertyBarHost.Visibility = Visibility.Hidden;
        var showResizeHandles = selection is not null && _session.Annotations.Items.Count == 0;
        foreach (var handle in _selectionHandles)
        {
            handle.Visibility = showResizeHandles ? Visibility.Visible : Visibility.Collapsed;
        }

        UpdateToolButtons();
        var contextPropertyState = UpdateContextPropertyBar();
        UpdateDimVisual(selection);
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
        var isToolbarHost = OverlayLayout.IsToolbarHost(
            selection.Value,
            _monitor,
            _session.Monitors);
        if (!isToolbarHost)
        {
            return;
        }

        _sizeText.Text = $"{selection.Value.Width} \u00D7 {selection.Value.Height} px";
        _sizeBadge.Visibility = Visibility.Visible;
        _sizeBadge.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var badgePoint = OverlayLayout.PositionSizeBadge(
            dip,
            _sizeBadge.DesiredSize,
            new Size(Width, Height),
            Resource<double>("SizeBadge.Gap"));
        Canvas.SetLeft(_sizeBadge, badgePoint.X);
        Canvas.SetTop(_sizeBadge, badgePoint.Y);

        _toolbarContainer.Visibility = Visibility.Visible;
        _toolbarContainer.Measure(new Size(double.PositiveInfinity, Resource<double>("Toolbar.Height")));
        var contextPropertyBarSize = Size.Empty;
        if (contextPropertyState.IsVisible)
        {
            contextPropertyBarSize = MeasureContextPropertyBar();
            _contextPropertyBarHost.Visibility = Visibility.Visible;
        }

        var activeToolCenterOffset = OverlayLayout.ToolButtonCenterOffset(
            contextPropertyState.ActiveTool,
            _toolbarContainer.BorderThickness.Left,
            Resource<Thickness>("Toolbar.Padding"),
            Resource<double>("Toolbar.ButtonSize"),
            Resource<Thickness>("Toolbar.ButtonMargin"));
        var layout = OverlayLayout.PositionToolbarGroup(
            dip,
            _toolbarContainer.DesiredSize,
            contextPropertyBarSize,
            contextPropertyState.IsVisible,
            activeToolCenterOffset,
            new Size(Width, Height),
            Resource<double>("Toolbar.Gap"),
            Resource<double>("ContextBar.Gap"),
            Resource<double>("ContextBar.PointerWidth"),
            Resource<double>("ContextBar.PointerSafeInset"));
        Canvas.SetLeft(_toolbarContainer, layout.ToolbarPoint.X);
        Canvas.SetTop(_toolbarContainer, layout.ToolbarPoint.Y);
        if (contextPropertyState.IsVisible)
        {
            Canvas.SetLeft(_contextPropertyBarHost, layout.PropertyBarPoint.X);
            Canvas.SetTop(_contextPropertyBarHost, layout.PropertyBarPoint.Y);
            _contextPropertyBarSurface.Data = OverlayLayout.CreateContextBarOutline(
                new Size(
                    contextPropertyBarSize.Width,
                    contextPropertyBarSize.Height),
                layout.PropertyPointerLeft,
                Resource<double>("ContextBar.PointerWidth"),
                Resource<double>("ContextBar.PointerHeight"),
                Resource<CornerRadius>("ContextBar.CornerRadius").TopLeft,
                _contextPropertyBarSurface.StrokeThickness);
        }
    }

    private void UpdateDimVisual(PhysicalRect? selection)
    {
        var geometry = new GeometryGroup
        {
            FillRule = FillRule.EvenOdd
        };
        geometry.Children.Add(new RectangleGeometry(new Rect(0, 0, Width, Height)));
        if (selection is not null)
        {
            geometry.Children.Add(new RectangleGeometry(ToLocalDip(selection.Value)));
        }

        geometry.Freeze();
        _dimVisual.Data = geometry;
        _dimVisual.Fill = selection is null
            ? Resource<Brush>("Overlay.InitialDim")
            : Resource<Brush>("Overlay.Dim");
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
            $"SelectedAnnotation: {_session.SelectedAnnotationId?.ToString() ?? "<none>"}";
#endif
    }

    private void UpdateToolButtons()
    {
        var state = CaptureToolbarState.FromSession(_session);
        foreach (var pair in _toolButtons)
        {
            pair.Value.Tag = pair.Key == state.ActiveTool
                ? "Active"
                : null;
        }

        if (_deleteButton is not null)
        {
            _deleteButton.IsEnabled = state.CanDelete;
        }

        if (_undoButton is not null)
        {
            _undoButton.IsEnabled = state.CanUndo;
        }

        if (_redoButton is not null)
        {
            _redoButton.IsEnabled = state.CanRedo;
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
            var handle = _selectionHandles[index];
            Canvas.SetLeft(handle, positions[index].X - (handle.Width / 2));
            Canvas.SetTop(handle, positions[index].Y - (handle.Height / 2));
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
        return SelectionHitTester.HitTest(
            rect,
            point,
            Resource<double>("Selection.HandleHitTolerance"));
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

    private bool IsUiInput(object originalSource)
    {
        if (originalSource is not DependencyObject source)
        {
            return false;
        }

        return OverlayInputRouting.IsUiInput(
            source,
            _toolbarContainer,
            _contextPropertyBarHost,
            _textEditor);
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

    private T Resource<T>(string key)
    {
        return (T)FindResource(key);
    }

    private void BeginTextEdit(Point point, int timestamp)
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
        _textEditStartDip = point;
        _textEditStartedTimestamp = timestamp;
        _textCompositionActive = false;
        _textEditor.PreviewKeyDown += OnTextEditorPreviewKeyDown;
        TextCompositionManager.AddPreviewTextInputStartHandler(
            _textEditor,
            OnTextCompositionStarted);
        TextCompositionManager.AddPreviewTextInputHandler(
            _textEditor,
            OnTextCompositionCompleted);
        InputMethod.SetIsInputMethodEnabled(_textEditor, true);
        Canvas.SetLeft(_textEditor, left);
        Canvas.SetTop(_textEditor, top);
        _canvas.Children.Add(_textEditor);
        _textEditor.Focus();
    }

    private bool TryCancelInitialTextClick(MouseButtonEventArgs e, Point point)
    {
        if (_textEditor is null
            || _session.State != ScreenshotSessionState.EditingText
            || _textCompositionActive
            || !string.IsNullOrEmpty(_textEditor.Text)
            || e.OriginalSource is not DependencyObject source
            || !OverlayInputRouting.IsWithin(_textEditor, source))
        {
            return false;
        }

        var elapsed = unchecked((uint)(e.Timestamp - _textEditStartedTimestamp));
        var doubleClickSize = System.Windows.Forms.SystemInformation.DoubleClickSize;
        var doubleClickWidth = _monitor.Dpi.PhysicalToDipX(doubleClickSize.Width);
        var doubleClickHeight = _monitor.Dpi.PhysicalToDipY(doubleClickSize.Height);
        if (elapsed > System.Windows.Forms.SystemInformation.DoubleClickTime
            || Math.Abs(point.X - _textEditStartDip.X) > doubleClickWidth
            || Math.Abs(point.Y - _textEditStartDip.Y) > doubleClickHeight)
        {
            return false;
        }

        return FinishTextEdit(commit: false);
    }

    private void OnTextCompositionStarted(object sender, TextCompositionEventArgs e)
    {
        _textCompositionActive = true;
    }

    private void OnTextCompositionCompleted(object sender, TextCompositionEventArgs e)
    {
        _textCompositionActive = false;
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
        TextCompositionManager.RemovePreviewTextInputStartHandler(
            _textEditor,
            OnTextCompositionStarted);
        TextCompositionManager.RemovePreviewTextInputHandler(
            _textEditor,
            OnTextCompositionCompleted);
        _canvas.Children.Remove(_textEditor);
        _textEditor = null;
        _textCompositionActive = false;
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
