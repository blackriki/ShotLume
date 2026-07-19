using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using LiteShot.App.Output;
using ShapePath = System.Windows.Shapes.Path;

namespace LiteShot.App.Settings;

public partial class SettingsWindow : Window
{
    private static readonly (string ResourceKey, string Name)[] Palette =
    [
        ("Annotation.Red", "红色"),
        ("Annotation.Orange", "橙色"),
        ("Annotation.Yellow", "黄色"),
        ("Annotation.Green", "绿色"),
        ("Annotation.Blue", "蓝色"),
        ("Annotation.Purple", "紫色"),
        ("Annotation.Black", "黑色"),
        ("Annotation.White", "白色")
    ];

    private readonly SettingsEditorState _editor;
    private readonly SettingsSaveCoordinator _saveCoordinator;
    private readonly Func<string?> _openCacheDirectory;
    private readonly List<ColorChoice> _colorChoices = [];
    private readonly List<ValueChoice> _lineWidthChoices = [];
    private readonly List<ValueChoice> _fontSizeChoices = [];
    private bool _recordingMainKey;

    internal SettingsWindow(
        AppSettings settings,
        SettingsSaveCoordinator saveCoordinator,
        Func<string?> openCacheDirectory)
    {
        _editor = new SettingsEditorState(settings);
        _saveCoordinator = saveCoordinator;
        _openCacheDirectory = openCacheDirectory;
        InitializeComponent();

        CachePathText.Text = LiteShotPaths.ClipboardCacheDirectory;
        CachePathText.ToolTip = LiteShotPaths.ClipboardCacheDirectory;
        BuildColorOptions();
        BuildLineWidthOptions();
        BuildFontSizeOptions();
        _editor.Changed += OnEditorChanged;
        UpdateVisualState();
    }

    private void BuildColorOptions()
    {
        foreach (var (resourceKey, name) in Palette)
        {
            var brush = Resource<SolidColorBrush>(resourceKey);
            var swatch = new Border
            {
                Width = 22,
                Height = 22,
                Background = brush,
                BorderBrush = brush.Color == Colors.White
                    ? Resource<Brush>("Border.Strong")
                    : Brushes.Transparent,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(4)
            };
            var check = new ShapePath
            {
                Data = Resource<System.Windows.Media.Geometry>("Icon.Complete"),
                Width = 12,
                Height = 12,
                Stroke = brush.Color is var color && (color == Colors.White || color == Colors.Yellow)
                    ? Resource<Brush>("Text.Primary")
                    : Brushes.White,
                StrokeThickness = 2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            };
            var content = new Grid();
            content.Children.Add(swatch);
            content.Children.Add(check);

            var button = new Button
            {
                Content = content,
                Style = Resource<Style>("SettingsColorButtonStyle"),
                ToolTip = name
            };
            AutomationProperties.SetName(button, name);
            button.Click += (_, e) =>
            {
                _editor.SelectColor(brush.Color);
                e.Handled = true;
            };
            ColorOptions.Children.Add(button);
            _colorChoices.Add(new ColorChoice(button, check, brush.Color));
        }
    }

    private void BuildLineWidthOptions()
    {
        foreach (var width in SettingsEditorState.SupportedLineWidths)
        {
            var line = new Rectangle
            {
                Width = 20,
                Height = width,
                RadiusX = width / 2,
                RadiusY = width / 2
            };
            line.SetBinding(Shape.FillProperty, new Binding(nameof(Control.Foreground))
            {
                RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor, typeof(Control), 1)
            });
            var button = CreateChoiceButton(line, $"线宽 {width:0}");
            button.Click += (_, e) =>
            {
                _editor.SelectLineWidth(width);
                e.Handled = true;
            };
            LineWidthOptions.Children.Add(button);
            _lineWidthChoices.Add(new ValueChoice(button, width));
        }
    }

    private void BuildFontSizeOptions()
    {
        foreach (var size in SettingsEditorState.SupportedFontSizes)
        {
            var label = new TextBlock
            {
                Text = size.ToString("0"),
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center
            };
            var button = CreateChoiceButton(label, $"字号 {size:0}");
            button.Click += (_, e) =>
            {
                _editor.SelectFontSize(size);
                e.Handled = true;
            };
            FontSizeOptions.Children.Add(button);
            _fontSizeChoices.Add(new ValueChoice(button, size));
        }
    }

    private Button CreateChoiceButton(UIElement content, string name)
    {
        var button = new Button
        {
            Content = content,
            Style = Resource<Style>("SettingsChoiceButtonStyle"),
            ToolTip = name
        };
        AutomationProperties.SetName(button, name);
        return button;
    }

    private void OnModifierChanged(object sender, RoutedEventArgs e)
    {
        _editor.HotKey.SetControl(CtrlSegment.IsChecked == true);
        _editor.HotKey.SetAlt(AltSegment.IsChecked == true);
        _editor.HotKey.SetShift(ShiftSegment.IsChecked == true);
        _editor.HotKey.SetWindows(WinSegment.IsChecked == true);
        e.Handled = true;
    }

    private void OnMainKeyClick(object sender, RoutedEventArgs e)
    {
        _recordingMainKey = true;
        MainKeyButton.Content = "请按键";
        MainKeyButton.Focus();
        e.Handled = true;
    }

    private void OnMainKeyPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (!_recordingMainKey)
        {
            return;
        }

        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_editor.HotKey.TrySetMainKey(key))
        {
            _recordingMainKey = false;
        }
        else
        {
            _editor.SetHotKeyValidationError("请按字母、数字或功能键作为主键。");
        }

        UpdateVisualState();
        e.Handled = true;
    }

    private void OnMainKeyLostFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_recordingMainKey)
        {
            return;
        }

        _recordingMainKey = false;
        UpdateVisualState();
    }

    private void OnStartupChanged(object sender, RoutedEventArgs e)
    {
        _editor.StartWithWindows = StartupToggle.IsChecked == true;
        e.Handled = true;
    }

    private void OnOpenCacheDirectory(object sender, RoutedEventArgs e)
    {
        _editor.SetCacheFailure(_openCacheDirectory());
        e.Handled = true;
    }

    private void OnSave(object sender, RoutedEventArgs e)
    {
        if (!_editor.CanSave)
        {
            _editor.SetSaveFailure(SettingsSaveFailure.InvalidHotKey);
            e.Handled = true;
            return;
        }

        var result = _saveCoordinator.Save(_editor.CreateSettings());
        if (result.Success)
        {
            Close();
        }
        else
        {
            _editor.SetSaveFailure(result.Failure);
        }

        e.Handled = true;
    }

    private void OnCancel(object sender, RoutedEventArgs e)
    {
        Close();
        e.Handled = true;
    }

    private void OnWindowPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape)
        {
            return;
        }

        Close();
        e.Handled = true;
    }

    private void OnEditorChanged(object? sender, EventArgs e)
    {
        UpdateVisualState();
    }

    private void UpdateVisualState()
    {
        CtrlSegment.IsChecked = _editor.HotKey.Control;
        AltSegment.IsChecked = _editor.HotKey.Alt;
        ShiftSegment.IsChecked = _editor.HotKey.Shift;
        WinSegment.IsChecked = _editor.HotKey.Windows;
        MainKeyButton.Content = _recordingMainKey
            ? "请按键"
            : _editor.HotKey.Key.ToString();
        CurrentHotKeyText.Text = $"当前组合：{_editor.HotKey.DisplayText}";
        StartupToggle.IsChecked = _editor.StartWithWindows;
        SaveButton.IsEnabled = _editor.CanSave;

        SetError(HotKeyErrorPanel, HotKeyErrorText, _editor.HotKeyError);
        SetError(StartupErrorPanel, StartupErrorText, _editor.StartupError);
        SetError(CacheErrorPanel, CacheErrorText, _editor.CacheError);
        SetError(GeneralErrorPanel, GeneralErrorText, _editor.GeneralError);

        foreach (var choice in _colorChoices)
        {
            var selected = _editor.IsColorSelected(choice.Color);
            choice.Button.Tag = selected ? "Active" : null;
            choice.Check.Visibility = selected ? Visibility.Visible : Visibility.Collapsed;
        }

        foreach (var choice in _lineWidthChoices)
        {
            choice.Button.Tag = _editor.IsLineWidthSelected(choice.Value)
                ? "Active"
                : null;
        }

        foreach (var choice in _fontSizeChoices)
        {
            choice.Button.Tag = _editor.IsFontSizeSelected(choice.Value)
                ? "Active"
                : null;
        }
    }

    private static void SetError(FrameworkElement panel, TextBlock textBlock, string? message)
    {
        textBlock.Text = message ?? string.Empty;
        panel.Visibility = string.IsNullOrWhiteSpace(message)
            ? Visibility.Collapsed
            : Visibility.Visible;
    }

    private T Resource<T>(string key)
    {
        return (T)FindResource(key);
    }

    private sealed record ColorChoice(Button Button, ShapePath Check, Color Color);

    private sealed record ValueChoice(Button Button, double Value);
}
