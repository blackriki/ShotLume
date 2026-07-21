using ShotLume.App.Diagnostics;

namespace ShotLume.App.Startup;

public sealed class StartupRegistrationService
{
    public const string ValueName = "ShotLume";
    internal static IReadOnlyList<string> LegacyValueNames { get; } =
        ["ClipLume", "LiteShot"];
    private readonly IStartupStore _store;
    private readonly string _executablePath;
    private readonly FileLogger _logger;

    public StartupRegistrationService(IStartupStore store, string executablePath, FileLogger logger)
    {
        _store = store;
        _executablePath = executablePath;
        _logger = logger;
    }

    public string ExpectedCommand => Quote(_executablePath) + " --startup";

    public bool IsEnabled()
    {
        try
        {
            return string.Equals(_store.Read(ValueName), ExpectedCommand, StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _logger.Error("Startup registration read failed.", ex);
            return false;
        }
    }

    public void SetEnabled(bool enabled)
    {
        _ = TrySetEnabled(enabled);
    }

    public bool TrySetEnabled(bool enabled)
    {
        try
        {
            if (enabled)
            {
                _store.Write(ValueName, ExpectedCommand);
            }
            else
            {
                _store.Delete(ValueName);
            }

            foreach (var legacyValueName in LegacyValueNames)
            {
                _store.Delete(legacyValueName);
            }

            var current = _store.Read(ValueName);
            var hasLegacyValue = LegacyValueNames.Any(name => _store.Read(name) is not null);
            return enabled
                ? string.Equals(current, ExpectedCommand, StringComparison.OrdinalIgnoreCase) && !hasLegacyValue
                : current is null && !hasLegacyValue;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _logger.Error("Startup registration update failed.", ex);
            return false;
        }
    }

    public bool Reconcile(bool shouldBeEnabled)
    {
        try
        {
            var current = _store.Read(ValueName);
            var hasLegacyValue = LegacyValueNames.Any(name => _store.Read(name) is not null);
            if (shouldBeEnabled &&
                (!string.Equals(current, ExpectedCommand, StringComparison.OrdinalIgnoreCase) || hasLegacyValue))
            {
                return TrySetEnabled(true);
            }

            if (!shouldBeEnabled && (current is not null || hasLegacyValue))
            {
                return TrySetEnabled(false);
            }

            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _logger.Error("Startup registration reconciliation failed.", ex);
            return false;
        }
    }

    private static string Quote(string path)
    {
        return "\"" + path.Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
    }
}
