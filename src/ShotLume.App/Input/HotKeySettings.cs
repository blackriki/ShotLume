using System.Text.Json.Serialization;
using System.Windows.Input;

namespace ShotLume.App.Input;

public sealed class HotKeySettings
{
    public bool Control { get; set; } = true;

    public bool Alt { get; set; } = true;

    public bool Shift { get; set; }

    public bool Windows { get; set; }

    public Key Key { get; set; } = Key.A;

    [JsonIgnore]
    public static HotKeySettings Default => new();

    public HotKeySettings Clone()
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

    public bool ValueEquals(HotKeySettings? other)
    {
        return other is not null
            && Control == other.Control
            && Alt == other.Alt
            && Shift == other.Shift
            && Windows == other.Windows
            && Key == other.Key;
    }

    public static bool IsValidMainKey(Key key)
    {
        return key is not (
                Key.None
                or Key.LeftCtrl
                or Key.RightCtrl
                or Key.LeftAlt
                or Key.RightAlt
                or Key.LeftShift
                or Key.RightShift
                or Key.LWin
                or Key.RWin
                or Key.System
                or Key.ImeProcessed
                or Key.DeadCharProcessed)
            && KeyInterop.VirtualKeyFromKey(key) != 0;
    }

    public override string ToString()
    {
        var parts = new List<string>();
        if (Control)
        {
            parts.Add("Ctrl");
        }

        if (Alt)
        {
            parts.Add("Alt");
        }

        if (Shift)
        {
            parts.Add("Shift");
        }

        if (Windows)
        {
            parts.Add("Win");
        }

        parts.Add(Key.ToString());
        return string.Join("+", parts);
    }
}
