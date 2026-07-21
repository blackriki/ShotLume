using ClipLume.App.Diagnostics;

namespace ClipLume.App.Settings;

internal static class LegacySettingsMigration
{
    public static bool TryCopy(string legacyPath, string currentPath, FileLogger logger)
    {
        if (File.Exists(currentPath) || !File.Exists(legacyPath))
        {
            return false;
        }

        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(currentPath)!);
            File.Copy(legacyPath, currentPath, overwrite: false);
            logger.Info("Legacy LiteShot settings copied to ClipLume.");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.Error("Legacy settings migration failed.", ex);
            return false;
        }
    }
}
