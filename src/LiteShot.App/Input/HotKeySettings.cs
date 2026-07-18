using System.Text.Json.Serialization;
using System.Windows.Input;

namespace LiteShot.App.Input;

public sealed class HotKeySettings
{
    public bool Control { get; set; } = true;

    public bool Alt { get; set; } = true;

    public bool Shift { get; set; }

    public bool Windows { get; set; }

    public Key Key { get; set; } = Key.A;

    [JsonIgnore]
    public static HotKeySettings Default => new();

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
