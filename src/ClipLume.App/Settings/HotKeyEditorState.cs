using System.Windows.Input;
using ClipLume.App.Input;

namespace ClipLume.App.Settings;

internal sealed class HotKeyEditorState
{
    private bool _control;
    private bool _alt;
    private bool _shift;
    private bool _windows;

    public HotKeyEditorState(HotKeySettings settings)
    {
        _control = settings.Control;
        _alt = settings.Alt;
        _shift = settings.Shift;
        _windows = settings.Windows;
        Key = settings.Key;
    }

    public event EventHandler? Changed;

    public bool Control => _control;

    public bool Alt => _alt;

    public bool Shift => _shift;

    public bool Windows => _windows;

    public Key Key { get; private set; }

    public bool IsValid => HotKeySettings.IsValidMainKey(Key);

    public string DisplayText => ToSettings().ToString();

    public void SetControl(bool value) => SetModifier(ref _control, value);

    public void SetAlt(bool value) => SetModifier(ref _alt, value);

    public void SetShift(bool value) => SetModifier(ref _shift, value);

    public void SetWindows(bool value) => SetModifier(ref _windows, value);

    public bool TrySetMainKey(Key key)
    {
        if (!HotKeySettings.IsValidMainKey(key))
        {
            return false;
        }

        Key = key;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    public HotKeySettings ToSettings()
    {
        return new HotKeySettings
        {
            Control = Control,
            Alt = Alt,
            Shift = Shift,
            Windows = Windows,
            Key = Key
        };
    }

    private void SetModifier(ref bool field, bool value)
    {
        if (field == value)
        {
            return;
        }

        field = value;
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
