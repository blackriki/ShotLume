using ShotLume.App.Input;

namespace ShotLume.App.Settings;

internal enum SettingsSaveFailure
{
    None,
    InvalidHotKey,
    HotKeyConflict,
    StartupUpdate,
    Persistence,
    CommitHotKey
}

internal readonly record struct SettingsSaveResult(bool Success, SettingsSaveFailure Failure)
{
    public static SettingsSaveResult Succeeded => new(true, SettingsSaveFailure.None);

    public static SettingsSaveResult Failed(SettingsSaveFailure failure) => new(false, failure);
}

internal sealed class SettingsSaveCoordinator
{
    private readonly Func<AppSettings> _loadCurrent;
    private readonly Func<HotKeySettings, IHotKeyUpdate?> _beginHotKeyUpdate;
    private readonly Func<bool, bool> _setStartup;
    private readonly Func<AppSettings, bool> _saveSettings;

    public SettingsSaveCoordinator(
        Func<AppSettings> loadCurrent,
        Func<HotKeySettings, IHotKeyUpdate?> beginHotKeyUpdate,
        Func<bool, bool> setStartup,
        Func<AppSettings, bool> saveSettings)
    {
        _loadCurrent = loadCurrent;
        _beginHotKeyUpdate = beginHotKeyUpdate;
        _setStartup = setStartup;
        _saveSettings = saveSettings;
    }

    public SettingsSaveResult Save(AppSettings draft)
    {
        if (!HotKeySettings.IsValidMainKey(draft.HotKey.Key))
        {
            return SettingsSaveResult.Failed(SettingsSaveFailure.InvalidHotKey);
        }

        var original = _loadCurrent().Clone();
        var hotKeyChanged = !original.HotKey.ValueEquals(draft.HotKey);
        using var hotKeyUpdate = hotKeyChanged
            ? _beginHotKeyUpdate(draft.HotKey)
            : null;
        if (hotKeyChanged && hotKeyUpdate is null)
        {
            return SettingsSaveResult.Failed(SettingsSaveFailure.HotKeyConflict);
        }

        var startupChanged = original.StartWithWindows != draft.StartWithWindows;
        if (startupChanged && !_setStartup(draft.StartWithWindows))
        {
            _ = _setStartup(original.StartWithWindows);
            _ = hotKeyUpdate?.Rollback();
            return SettingsSaveResult.Failed(SettingsSaveFailure.StartupUpdate);
        }

        if (!_saveSettings(draft.Clone()))
        {
            RollbackStartup(startupChanged, original.StartWithWindows);
            _ = hotKeyUpdate?.Rollback();
            return SettingsSaveResult.Failed(SettingsSaveFailure.Persistence);
        }

        if (hotKeyUpdate is not null && !hotKeyUpdate.Commit())
        {
            _ = _saveSettings(original);
            RollbackStartup(startupChanged, original.StartWithWindows);
            _ = hotKeyUpdate.Rollback();
            return SettingsSaveResult.Failed(SettingsSaveFailure.CommitHotKey);
        }

        return SettingsSaveResult.Succeeded;
    }

    private void RollbackStartup(bool startupChanged, bool originalValue)
    {
        if (startupChanged)
        {
            _ = _setStartup(originalValue);
        }
    }
}
