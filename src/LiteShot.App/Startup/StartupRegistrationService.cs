using LiteShot.App.Diagnostics;

namespace LiteShot.App.Startup;

public sealed class StartupRegistrationService
{
    public const string ValueName = "LiteShot";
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
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _logger.Error("Startup registration update failed.", ex);
        }
    }

    public void Reconcile(bool shouldBeEnabled)
    {
        try
        {
            var current = _store.Read(ValueName);
            if (shouldBeEnabled && !string.Equals(current, ExpectedCommand, StringComparison.OrdinalIgnoreCase))
            {
                SetEnabled(true);
            }
            else if (!shouldBeEnabled && current is not null)
            {
                SetEnabled(false);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            _logger.Error("Startup registration reconciliation failed.", ex);
        }
    }

    private static string Quote(string path)
    {
        return "\"" + path.Replace("\"", "\\\"", StringComparison.Ordinal) + "\"";
    }
}
