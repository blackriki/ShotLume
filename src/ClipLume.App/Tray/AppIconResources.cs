using System.Drawing;
using System.Security;
using System.Windows;
using Microsoft.Win32;

namespace ClipLume.App.Tray;

internal static class AppIconResources
{
    internal const string AppIconPath = "Assets/AppIcon.ico";
    internal const string LightTrayIconPath = "Assets/TrayIconLight.ico";
    internal const string DarkTrayIconPath = "Assets/TrayIconDark.ico";

    public static Icon CreateTrayIcon()
    {
        return LoadTrayIcon(useLightGlyph: !IsSystemLightTheme());
    }

    internal static Icon LoadTrayIcon(bool useLightGlyph)
    {
        var path = useLightGlyph ? LightTrayIconPath : DarkTrayIconPath;
        using var stream = OpenResource(path);
        using var icon = new Icon(stream);
        return (Icon)icon.Clone();
    }

    internal static Stream OpenResource(string relativePath)
    {
        var resource = Application.GetResourceStream(new Uri(
            $"pack://application:,,,/ClipLume;component/{relativePath}",
            UriKind.Absolute));
        return resource?.Stream
            ?? throw new InvalidOperationException(
                $"Embedded application resource was not found: {relativePath}");
    }

    private static bool IsSystemLightTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is int value
                && value != 0;
        }
        catch (Exception ex) when (ex is IOException
            or UnauthorizedAccessException
            or SecurityException)
        {
            return false;
        }
    }
}
