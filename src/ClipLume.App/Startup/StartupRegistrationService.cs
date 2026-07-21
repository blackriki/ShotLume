using ClipLume.App.Diagnostics;

namespace ClipLume.App.Startup;

public sealed class StartupRegistrationService
{
    public const string ValueName = "ClipLume";
    internal const string LegacyValueName = "LiteShot";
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
                _store.Delete(LegacyValueName);
            }
            else
            {
                _store.Delete(ValueName);
                _store.Delete(LegacyValueName);
            }

            var current = _store.Read(ValueName);
            var legacy = _store.Read(LegacyValueName);
            return enabled
                ? string.Equals(current, ExpectedCommand, StringComparison.OrdinalIgnoreCase) && legacy is null
                : current is null && legacy is null;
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
            var legacy = _store.Read(LegacyValueName);
            if (shouldBeEnabled &&
                (!string.Equals(current, ExpectedCommand, StringComparison.OrdinalIgnoreCase) || legacy is not null))
            {
                return TrySetEnabled(true);
            }

            if (!shouldBeEnabled && (current is not null || legacy is not null))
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
