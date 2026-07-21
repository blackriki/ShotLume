namespace ClipLume.App.Output;

public static class ClipLumePaths
{
    internal static string LegacyAppDataDirectory
    {
        get
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "LiteShot");
        }
    }

    public static string AppDataDirectory
    {
        get
        {
            var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return Path.Combine(localAppData, "ClipLume");
        }
    }

    public static string ClipboardCacheDirectory
    {
        get => Path.Combine(AppDataDirectory, "ClipboardCache");
    }

    public static string LogDirectory => Path.Combine(AppDataDirectory, "Logs");

    public static string SettingsFilePath => Path.Combine(AppDataDirectory, "settings.json");

    internal static string LegacySettingsFilePath => Path.Combine(LegacyAppDataDirectory, "settings.json");

    public static string ExecutablePath => Environment.ProcessPath ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
}
