namespace ShotLume.App.Output;

public static class ShotLumePaths
{
    private static string LocalAppDataDirectory =>
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);

    internal static IReadOnlyList<string> LegacySettingsFilePaths
    {
        get =>
        [
            Path.Combine(LocalAppDataDirectory, "ClipLume", "settings.json"),
            Path.Combine(LocalAppDataDirectory, "LiteShot", "settings.json")
        ];
    }

    public static string AppDataDirectory
    {
        get
        {
            return Path.Combine(LocalAppDataDirectory, "ShotLume");
        }
    }

    public static string ClipboardCacheDirectory
    {
        get => Path.Combine(AppDataDirectory, "ClipboardCache");
    }

    public static string LogDirectory => Path.Combine(AppDataDirectory, "Logs");

    public static string SettingsFilePath => Path.Combine(AppDataDirectory, "settings.json");

    public static string ExecutablePath => Environment.ProcessPath ?? System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
}
