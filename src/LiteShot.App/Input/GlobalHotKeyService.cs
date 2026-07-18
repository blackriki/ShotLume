using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Input;
using LiteShot.App.Diagnostics;

namespace LiteShot.App.Input;

public sealed class GlobalHotKeyService : IDisposable
{
    private const int HotKeyId = 100;
    private const int WmHotKey = 0x0312;
    private static readonly IntPtr HwndMessage = new(-3);
    private readonly FileLogger _logger;
    private readonly HwndSource _source;
    private bool _registered;

    public event EventHandler? HotKeyPressed;

    public GlobalHotKeyService(FileLogger logger)
    {
        _logger = logger;
        var parameters = new HwndSourceParameters("LiteShotHotKeySink")
        {
            ParentWindow = HwndMessage,
            WindowStyle = 0
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    public bool Register(HotKeySettings settings)
    {
        Unregister();

        var modifiers = ToNativeModifiers(settings);
        var virtualKey = KeyInterop.VirtualKeyFromKey(settings.Key);
        if (virtualKey == 0)
        {
            _logger.Error("Invalid hotkey key.");
            return false;
        }

        _registered = RegisterHotKey(_source.Handle, HotKeyId, modifiers, (uint)virtualKey);
        if (!_registered)
        {
            _logger.Error($"RegisterHotKey failed for {settings}.");
        }

        return _registered;
    }

    public void Unregister()
    {
        if (!_registered)
        {
            return;
        }

        if (!UnregisterHotKey(_source.Handle, HotKeyId))
        {
            _logger.Error("UnregisterHotKey failed.");
        }

        _registered = false;
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotKey && wParam.ToInt32() == HotKeyId)
        {
            handled = true;
            HotKeyPressed?.Invoke(this, EventArgs.Empty);
        }

        return IntPtr.Zero;
    }

    private static uint ToNativeModifiers(HotKeySettings settings)
    {
        uint modifiers = 0;
        if (settings.Alt)
        {
            modifiers |= 0x0001;
        }

        if (settings.Control)
        {
            modifiers |= 0x0002;
        }

        if (settings.Shift)
        {
            modifiers |= 0x0004;
        }

        if (settings.Windows)
        {
            modifiers |= 0x0008;
        }

        return modifiers;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
}
