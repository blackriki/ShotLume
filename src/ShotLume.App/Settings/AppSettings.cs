using ShotLume.App.Input;

namespace ShotLume.App.Settings;

public sealed class AppSettings
{
    public HotKeySettings HotKey { get; set; } = HotKeySettings.Default;

    public bool StartWithWindows { get; set; }

    public string DefaultSaveFormat { get; set; } = "png";

    public string LastAnnotationColor { get; set; } = "#E53935";

    public double LastLineWidth { get; set; } = 3;

    public double LastFontSize { get; set; } = 24;

    public static AppSettings Default => new();

    public AppSettings Clone()
    {
        return new AppSettings
        {
            HotKey = HotKey.Clone(),
            StartWithWindows = StartWithWindows,
            DefaultSaveFormat = DefaultSaveFormat,
            LastAnnotationColor = LastAnnotationColor,
            LastLineWidth = LastLineWidth,
            LastFontSize = LastFontSize
        };
    }
}
