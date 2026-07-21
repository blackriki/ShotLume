using System.Text.Json;
using ShotLume.App.Diagnostics;
using ShotLume.App.Input;

namespace ShotLume.App.Settings;

public sealed class AppSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    private readonly string _path;
    private readonly FileLogger _logger;

    public AppSettingsStore(string path, FileLogger logger)
    {
        _path = path;
        _logger = logger;
    }

    public AppSettings Load()
    {
        try
        {
            if (!File.Exists(_path))
            {
                var defaults = AppSettings.Default;
                Save(defaults);
                return defaults;
            }

            using var stream = File.OpenRead(_path);
            var settings = JsonSerializer.Deserialize<AppSettings>(stream, JsonOptions);
            return Normalize(settings);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            _logger.Error("Settings load failed; defaults will be used.", ex);
            var defaults = AppSettings.Default;
            Save(defaults);
            return defaults;
        }
    }

    public void Save(AppSettings settings)
    {
        _ = TrySave(settings);
    }

    public bool TrySave(AppSettings settings)
    {
        var temporaryPath = _path + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            using (var stream = File.Create(temporaryPath))
            {
                JsonSerializer.Serialize(stream, Normalize(settings), JsonOptions);
            }

            File.Move(temporaryPath, _path, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.Error("Settings save failed.", ex);
            return false;
        }
        finally
        {
            try
            {
                File.Delete(temporaryPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Error("Temporary settings cleanup failed.", ex);
            }
        }
    }

    private static AppSettings Normalize(AppSettings? settings)
    {
        settings ??= AppSettings.Default;
        settings.HotKey ??= HotKeySettings.Default;
        if (settings.HotKey.Key <= 0)
        {
            settings.HotKey = HotKeySettings.Default;
        }

        if (!string.Equals(settings.DefaultSaveFormat, "png", StringComparison.OrdinalIgnoreCase))
        {
            settings.DefaultSaveFormat = "png";
        }

        if (settings.LastLineWidth < 1 || settings.LastLineWidth > 20)
        {
            settings.LastLineWidth = 3;
        }

        if (settings.LastFontSize < 10 || settings.LastFontSize > 96)
        {
            settings.LastFontSize = 24;
        }

        if (string.IsNullOrWhiteSpace(settings.LastAnnotationColor))
        {
            settings.LastAnnotationColor = "#E53935";
        }
        else
        {
            try
            {
                _ = System.Windows.Media.ColorConverter.ConvertFromString(settings.LastAnnotationColor);
            }
            catch (Exception ex) when (ex is FormatException or NotSupportedException)
            {
                settings.LastAnnotationColor = "#E53935";
            }
        }

        return settings;
    }
}
