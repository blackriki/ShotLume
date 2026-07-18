using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace LiteShot.App.Settings;

public sealed class SettingsWindow : Window
{
    private readonly CheckBox _ctrl = new() { Content = "Ctrl" };
    private readonly CheckBox _alt = new() { Content = "Alt" };
    private readonly CheckBox _shift = new() { Content = "Shift" };
    private readonly CheckBox _win = new() { Content = "Win" };
    private readonly TextBox _key = new() { Width = 80 };
    private readonly CheckBox _startup = new() { Content = "\u5F00\u673A\u81EA\u52A8\u542F\u52A8" };
    private readonly ComboBox _format = new() { Width = 120 };
    private readonly TextBox _color = new() { Width = 120 };
    private readonly TextBox _lineWidth = new() { Width = 120 };
    private readonly TextBox _fontSize = new() { Width = 120 };

    public SettingsWindow(AppSettings settings)
    {
        Settings = Clone(settings);
        Title = "LiteShot \u8BBE\u7F6E";
        Width = 380;
        Height = 360;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Content = BuildContent();
        LoadValues();
    }

    public AppSettings Settings { get; private set; }

    private UIElement BuildContent()
    {
        var panel = new StackPanel { Margin = new Thickness(18) };
        panel.Children.Add(new TextBlock { Text = "\u622A\u56FE\u5FEB\u6377\u952E", FontWeight = FontWeights.SemiBold });
        panel.Children.Add(new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Margin = new Thickness(0, 8, 0, 14),
            Children = { _ctrl, _alt, _shift, _win, new TextBlock { Text = " Key: ", VerticalAlignment = VerticalAlignment.Center }, _key }
        });

        panel.Children.Add(_startup);
        panel.Children.Add(Label("\u9ED8\u8BA4\u4FDD\u5B58\u683C\u5F0F"));
        _format.Items.Add("png");
        panel.Children.Add(_format);
        panel.Children.Add(Label("\u4E0A\u6B21\u6807\u6CE8\u989C\u8272"));
        panel.Children.Add(_color);
        panel.Children.Add(Label("\u4E0A\u6B21\u7EBF\u5BBD"));
        panel.Children.Add(_lineWidth);
        panel.Children.Add(Label("\u4E0A\u6B21\u5B57\u53F7"));
        panel.Children.Add(_fontSize);

        var buttons = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 18, 0, 0)
        };
        var ok = new Button { Content = "\u4FDD\u5B58", Width = 76, Margin = new Thickness(6, 0, 0, 0) };
        ok.Click += (_, _) => SaveAndClose();
        var cancel = new Button { Content = "\u53D6\u6D88", Width = 76, Margin = new Thickness(6, 0, 0, 0) };
        cancel.Click += (_, _) => DialogResult = false;
        buttons.Children.Add(cancel);
        buttons.Children.Add(ok);
        panel.Children.Add(buttons);
        return panel;
    }

    private static TextBlock Label(string text)
    {
        return new TextBlock { Text = text, Margin = new Thickness(0, 12, 0, 4) };
    }

    private void LoadValues()
    {
        _ctrl.IsChecked = Settings.HotKey.Control;
        _alt.IsChecked = Settings.HotKey.Alt;
        _shift.IsChecked = Settings.HotKey.Shift;
        _win.IsChecked = Settings.HotKey.Windows;
        _key.Text = Settings.HotKey.Key.ToString();
        _startup.IsChecked = Settings.StartWithWindows;
        _format.SelectedItem = "png";
        _color.Text = Settings.LastAnnotationColor;
        _lineWidth.Text = Settings.LastLineWidth.ToString(System.Globalization.CultureInfo.InvariantCulture);
        _fontSize.Text = Settings.LastFontSize.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    private void SaveAndClose()
    {
        if (!Enum.TryParse<Key>(_key.Text.Trim(), ignoreCase: true, out var key) || key == Key.None)
        {
            MessageBox.Show(this, "\u8BF7\u8F93\u5165\u6709\u6548\u4E3B\u952E\uFF0C\u4F8B\u5982 A\u3002", "LiteShot", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        Settings.HotKey.Control = _ctrl.IsChecked == true;
        Settings.HotKey.Alt = _alt.IsChecked == true;
        Settings.HotKey.Shift = _shift.IsChecked == true;
        Settings.HotKey.Windows = _win.IsChecked == true;
        Settings.HotKey.Key = key;
        Settings.StartWithWindows = _startup.IsChecked == true;
        Settings.DefaultSaveFormat = "png";
        Settings.LastAnnotationColor = string.IsNullOrWhiteSpace(_color.Text) ? "#E53935" : _color.Text.Trim();
        Settings.LastLineWidth = ParseDouble(_lineWidth.Text, 3);
        Settings.LastFontSize = ParseDouble(_fontSize.Text, 24);
        DialogResult = true;
    }

    private static double ParseDouble(string text, double fallback)
    {
        return double.TryParse(text, System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var value)
            ? value
            : fallback;
    }

    private static AppSettings Clone(AppSettings settings)
    {
        return new AppSettings
        {
            HotKey = new()
            {
                Control = settings.HotKey.Control,
                Alt = settings.HotKey.Alt,
                Shift = settings.HotKey.Shift,
                Windows = settings.HotKey.Windows,
                Key = settings.HotKey.Key
            },
            StartWithWindows = settings.StartWithWindows,
            DefaultSaveFormat = settings.DefaultSaveFormat,
            LastAnnotationColor = settings.LastAnnotationColor,
            LastLineWidth = settings.LastLineWidth,
            LastFontSize = settings.LastFontSize
        };
    }
}
