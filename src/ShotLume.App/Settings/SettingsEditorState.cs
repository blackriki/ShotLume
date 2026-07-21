using System.Windows.Input;
using System.Windows.Media;

namespace ShotLume.App.Settings;

internal sealed class SettingsEditorState
{
    public static readonly double[] SupportedLineWidths = [1, 3, 5, 8];
    public static readonly double[] SupportedFontSizes = [16, 20, 24, 32];
    private readonly AppSettings _draft;

    public SettingsEditorState(AppSettings settings)
    {
        _draft = settings.Clone();
        HotKey = new HotKeyEditorState(_draft.HotKey);
        HotKey.Changed += (_, _) =>
        {
            HotKeyError = null;
            Changed?.Invoke(this, EventArgs.Empty);
        };
        _draft.LastLineWidth = Closest(SupportedLineWidths, _draft.LastLineWidth);
        _draft.LastFontSize = Closest(SupportedFontSizes, _draft.LastFontSize);
    }

    public event EventHandler? Changed;

    public HotKeyEditorState HotKey { get; }

    public bool StartWithWindows
    {
        get => _draft.StartWithWindows;
        set
        {
            if (_draft.StartWithWindows == value)
            {
                return;
            }

            _draft.StartWithWindows = value;
            StartupError = null;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }

    public string AnnotationColor => _draft.LastAnnotationColor;

    public string DefaultSaveFormatText => "PNG";

    public bool HasInteractiveSaveFormatSelection => false;

    public double LineWidth => _draft.LastLineWidth;

    public double FontSize => _draft.LastFontSize;

    public string? HotKeyError { get; private set; }

    public string? StartupError { get; private set; }

    public string? GeneralError { get; private set; }

    public string? CacheError { get; private set; }

    public bool CanSave => HotKey.IsValid
        && HotKeyError is null
        && StartupError is null;

    public void SelectColor(Color color)
    {
        _draft.LastAnnotationColor = color.ToString();
        GeneralError = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool IsColorSelected(Color color)
    {
        try
        {
            return (Color)ColorConverter.ConvertFromString(_draft.LastAnnotationColor) == color;
        }
        catch (Exception ex) when (ex is FormatException or NotSupportedException)
        {
            return false;
        }
    }

    public void SelectLineWidth(double value)
    {
        if (!SupportedLineWidths.Contains(value))
        {
            return;
        }

        _draft.LastLineWidth = value;
        GeneralError = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SelectFontSize(double value)
    {
        if (!SupportedFontSizes.Contains(value))
        {
            return;
        }

        _draft.LastFontSize = value;
        GeneralError = null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool IsLineWidthSelected(double value)
    {
        return Math.Abs(_draft.LastLineWidth - value) < 0.01;
    }

    public bool IsFontSizeSelected(double value)
    {
        return Math.Abs(_draft.LastFontSize - value) < 0.01;
    }

    public AppSettings CreateSettings()
    {
        var result = _draft.Clone();
        result.HotKey = HotKey.ToSettings();
        result.DefaultSaveFormat = "png";
        return result;
    }

    public void SetSaveFailure(SettingsSaveFailure failure)
    {
        HotKeyError = failure switch
        {
            SettingsSaveFailure.InvalidHotKey => "请选择有效的主键。",
            SettingsSaveFailure.HotKeyConflict => "该快捷键已被其他程序占用，请更换组合。",
            _ => null
        };
        StartupError = failure == SettingsSaveFailure.StartupUpdate
            ? "无法更新开机启动设置，请检查当前用户权限。"
            : null;
        GeneralError = failure is SettingsSaveFailure.Persistence
            or SettingsSaveFailure.CommitHotKey
            ? "设置未能保存，原有设置仍然有效。"
            : null;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetHotKeyValidationError(string? message)
    {
        HotKeyError = message;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetCacheFailure(string? message)
    {
        CacheError = message;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static double Closest(double[] values, double value)
    {
        return values.MinBy(candidate => Math.Abs(candidate - value));
    }
}
