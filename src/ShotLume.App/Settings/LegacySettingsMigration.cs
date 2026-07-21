using ShotLume.App.Diagnostics;

namespace ShotLume.App.Settings;

internal static class LegacySettingsMigration
{
    public static bool TryCopy(
        IEnumerable<string> legacyPaths,
        string currentPath,
        FileLogger logger)
    {
        if (File.Exists(currentPath))
        {
            return false;
        }

        foreach (var legacyPath in legacyPaths.Where(File.Exists))
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(currentPath)!);
                File.Copy(legacyPath, currentPath, overwrite: false);
                logger.Info("Former product settings copied to ShotLume.");
                return true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                logger.Error("Legacy settings migration failed.", ex);
            }
        }

        return false;
    }
}
