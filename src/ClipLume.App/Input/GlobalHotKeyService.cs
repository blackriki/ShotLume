using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Input;
using ClipLume.App.Diagnostics;

namespace ClipLume.App.Input;

public sealed class GlobalHotKeyService : IDisposable
{
    private const int PrimaryHotKeyId = 100;
    private const int SecondaryHotKeyId = 101;
    private const int WmHotKey = 0x0312;
    private static readonly IntPtr HwndMessage = new(-3);
    private readonly FileLogger _logger;
    private readonly HwndSource _source;
    private int? _registeredId;
    private HotKeySettings? _registeredSettings;
    private int? _pendingId;

    public event EventHandler? HotKeyPressed;

    public GlobalHotKeyService(FileLogger logger)
    {
        _logger = logger;
        var parameters = new HwndSourceParameters("ClipLumeHotKeySink")
        {
            ParentWindow = HwndMessage,
            WindowStyle = 0
        };
        _source = new HwndSource(parameters);
        _source.AddHook(WndProc);
    }

    public bool Register(HotKeySettings settings)
    {
        using var update = BeginUpdate(settings);
        return update is not null && update.Commit();
    }

    internal IHotKeyUpdate? BeginUpdate(HotKeySettings settings)
    {
        if (!HotKeySettings.IsValidMainKey(settings.Key) || _pendingId is not null)
        {
            _logger.Error("Invalid or overlapping hotkey registration request.");
            return null;
        }

        if (_registeredSettings?.ValueEquals(settings) == true)
        {
            return new NoOpHotKeyUpdate();
        }

        var candidateId = _registeredId == PrimaryHotKeyId
            ? SecondaryHotKeyId
            : PrimaryHotKeyId;
        var modifiers = ToNativeModifiers(settings);
        var virtualKey = KeyInterop.VirtualKeyFromKey(settings.Key);
        if (!RegisterHotKey(_source.Handle, candidateId, modifiers, (uint)virtualKey))
        {
            _logger.Error($"RegisterHotKey failed for {settings}.");
            return null;
        }

        _pendingId = candidateId;
        return new PendingHotKeyUpdate(this, candidateId, settings.Clone());
    }

    public void Unregister()
    {
        if (_pendingId is { } pendingId)
        {
            _ = RollbackPending(pendingId);
        }

        if (_registeredId is not { } registeredId)
        {
            return;
        }

        if (UnregisterNative(registeredId))
        {
            _registeredId = null;
            _registeredSettings = null;
        }
    }

    public void Dispose()
    {
        Unregister();
        _source.RemoveHook(WndProc);
        _source.Dispose();
    }

    private bool CommitPending(int candidateId, HotKeySettings settings)
    {
        if (_pendingId != candidateId)
        {
            return false;
        }

        if (_registeredId is { } oldId && !UnregisterNative(oldId))
        {
            return false;
        }

        _registeredId = candidateId;
        _registeredSettings = settings.Clone();
        _pendingId = null;
        return true;
    }

    private bool RollbackPending(int candidateId)
    {
        if (_pendingId != candidateId)
        {
            return true;
        }

        if (!UnregisterNative(candidateId))
        {
            return false;
        }

        _pendingId = null;
        return true;
    }

    private bool UnregisterNative(int id)
    {
        if (UnregisterHotKey(_source.Handle, id))
        {
            return true;
        }

        _logger.Error($"UnregisterHotKey failed for id {id}.");
        return false;
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WmHotKey
            && (wParam.ToInt32() == _registeredId || wParam.ToInt32() == _pendingId))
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

    private sealed class PendingHotKeyUpdate : IHotKeyUpdate
    {
        private readonly GlobalHotKeyService _owner;
        private readonly int _candidateId;
        private readonly HotKeySettings _settings;
        private bool _finished;

        public PendingHotKeyUpdate(
            GlobalHotKeyService owner,
            int candidateId,
            HotKeySettings settings)
        {
            _owner = owner;
            _candidateId = candidateId;
            _settings = settings;
        }

        public bool Commit()
        {
            if (_finished)
            {
                return true;
            }

            _finished = _owner.CommitPending(_candidateId, _settings);
            return _finished;
        }

        public bool Rollback()
        {
            if (_finished)
            {
                return true;
            }

            _finished = _owner.RollbackPending(_candidateId);
            return _finished;
        }

        public void Dispose()
        {
            _ = Rollback();
        }
    }

    private sealed class NoOpHotKeyUpdate : IHotKeyUpdate
    {
        public bool Commit() => true;

        public bool Rollback() => true;

        public void Dispose()
        {
        }
    }
}
