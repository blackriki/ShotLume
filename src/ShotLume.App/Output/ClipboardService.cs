using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ShotLume.App.Diagnostics;

namespace ShotLume.App.Output;

public sealed class ClipboardService : IDisposable
{
    public const string PngFormat = "PNG";
    internal const int VerificationDelayMilliseconds = 120;
    internal static readonly TimeSpan RemoteDesktopGuardDuration = TimeSpan.FromSeconds(3);
    internal const int MaxRemoteDesktopRestoreAttempts = 2;
    private const int WmClipboardUpdate = 0x031D;
    private static readonly IntPtr HwndMessage = new(-3);
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
    private readonly FileLogger? _logger;
    private readonly DispatcherTimer _guardTimer;
    private MemoryStream? _currentPngStream;
    private HwndSource? _guardWindow;
    private ClipboardPayload? _guardPayload;
    private uint _guardSequence;
    private DateTimeOffset _guardExpiresAt;
    private int _guardRestoreCount;
    private bool _guardListenerRegistered;
    private bool _guardRestorePending;
    private bool _disposed;

    public ClipboardService(FileLogger? logger = null)
    {
        _logger = logger;
        _guardTimer = new DispatcherTimer
        {
            Interval = RemoteDesktopGuardDuration
        };
        _guardTimer.Tick += OnGuardTimerTick;
    }

    public static DataObject CreateDataObject(BitmapSource bitmap, Stream pngStream, string filePath)
    {
        ArgumentNullException.ThrowIfNull(pngStream);

        var dataObject = new DataObject();
        dataObject.SetData(PngFormat, pngStream);
        dataObject.SetData(DataFormats.Bitmap, bitmap);
        dataObject.SetData(DataFormats.FileDrop, new[] { filePath });
        return dataObject;
    }

    public void SetClipboard(ClipboardPayload payload)
    {
        SetClipboardCore(payload, protectFromRemoteDesktopOverwrite: true);
    }

    private void SetClipboardCore(
        ClipboardPayload payload,
        bool protectFromRemoteDesktopOverwrite)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (!File.Exists(payload.FilePath))
        {
            throw new FileNotFoundException("Clipboard FileDrop source does not exist.", payload.FilePath);
        }

        var candidatePngStream = new MemoryStream(payload.PngBytes, writable: false);
        var dataObject = CreateDataObject(payload.Bitmap, candidatePngStream, payload.FilePath);
        var retained = false;
        const int maxAttempts = 8;
        try
        {
            for (var attempt = 1; attempt <= maxAttempts; attempt++)
            {
                try
                {
                    candidatePngStream.Position = 0;
                    Clipboard.SetDataObject(dataObject, copy: true);
                    Thread.Sleep(VerificationDelayMilliseconds);
                    if (ContainsPayload(Clipboard.GetDataObject(), payload.FilePath))
                    {
                        var previous = _currentPngStream;
                        _currentPngStream = candidatePngStream;
                        retained = true;
                        previous?.Dispose();
                        if (protectFromRemoteDesktopOverwrite)
                        {
                            ArmRemoteDesktopGuard(payload);
                        }

                        return;
                    }

                    throw new COMException("Clipboard ownership verification failed.");
                }
                catch (COMException) when (attempt < maxAttempts)
                {
                    Thread.Sleep(80);
                }
            }
        }
        finally
        {
            if (!retained)
            {
                candidatePngStream.Dispose();
            }
        }
    }

    internal static bool ShouldRestoreRemoteDesktopOverwrite(
        uint protectedSequence,
        uint observedSequence,
        string? ownerProcessName,
        int restoreCount,
        DateTimeOffset observedAt,
        DateTimeOffset expiresAt)
    {
        return observedSequence != protectedSequence
            && restoreCount < MaxRemoteDesktopRestoreAttempts
            && observedAt <= expiresAt
            && (string.Equals(ownerProcessName, "mstsc", StringComparison.OrdinalIgnoreCase)
                || string.Equals(ownerProcessName, "rdpclip", StringComparison.OrdinalIgnoreCase));
    }

    internal static bool ContainsPayload(IDataObject? dataObject, string filePath)
    {
        if (dataObject is null
            || !dataObject.GetDataPresent(PngFormat, autoConvert: false)
            || !dataObject.GetDataPresent(DataFormats.Bitmap, autoConvert: false)
            || !dataObject.GetDataPresent(DataFormats.FileDrop, autoConvert: false))
        {
            return false;
        }

        if (dataObject.GetData(PngFormat, autoConvert: false) is not Stream pngStream
            || !HasPngSignature(pngStream)
            || dataObject.GetData(DataFormats.Bitmap, autoConvert: false) is null)
        {
            return false;
        }

        if (dataObject.GetData(DataFormats.FileDrop, autoConvert: false) is not string[] files)
        {
            return false;
        }

        var expectedPath = Path.GetFullPath(filePath);
        return files.Any(path => string.Equals(
            Path.GetFullPath(path),
            expectedPath,
            StringComparison.OrdinalIgnoreCase));
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        DisarmRemoteDesktopGuard();
        _guardTimer.Tick -= OnGuardTimerTick;
        if (_guardWindow is not null)
        {
            _guardWindow.RemoveHook(OnGuardWindowMessage);
            _guardWindow.Dispose();
            _guardWindow = null;
        }

        _currentPngStream?.Dispose();
        _currentPngStream = null;
    }

    private void ArmRemoteDesktopGuard(ClipboardPayload payload)
    {
        if (!EnsureGuardListener())
        {
            return;
        }

        _guardPayload = payload;
        _guardSequence = GetClipboardSequenceNumber();
        _guardExpiresAt = DateTimeOffset.UtcNow + RemoteDesktopGuardDuration;
        _guardRestoreCount = 0;
        _guardRestorePending = false;
        _guardTimer.Stop();
        _guardTimer.Start();
    }

    private bool EnsureGuardListener()
    {
        try
        {
            if (_guardWindow is null)
            {
                _guardWindow = new HwndSource(new HwndSourceParameters("ShotLumeClipboardGuard")
                {
                    ParentWindow = HwndMessage,
                    WindowStyle = 0,
                    Width = 0,
                    Height = 0
                });
                _guardWindow.AddHook(OnGuardWindowMessage);
            }

            if (_guardListenerRegistered)
            {
                return true;
            }

            if (!AddClipboardFormatListener(_guardWindow.Handle))
            {
                throw new Win32Exception(Marshal.GetLastWin32Error());
            }

            _guardListenerRegistered = true;
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
        {
            _logger?.Error("Clipboard overwrite guard could not start.", ex);
            return false;
        }
    }

    private IntPtr OnGuardWindowMessage(
        IntPtr hwnd,
        int message,
        IntPtr wParam,
        IntPtr lParam,
        ref bool handled)
    {
        _ = hwnd;
        _ = wParam;
        _ = lParam;
        _ = handled;

        var payload = _guardPayload;
        if (message != WmClipboardUpdate || payload is null || _guardRestorePending)
        {
            return IntPtr.Zero;
        }

        var observedSequence = GetClipboardSequenceNumber();
        if (observedSequence == _guardSequence)
        {
            return IntPtr.Zero;
        }

        var ownerProcessName = GetClipboardOwnerProcessName();
        if (!ShouldRestoreRemoteDesktopOverwrite(
                _guardSequence,
                observedSequence,
                ownerProcessName,
                _guardRestoreCount,
                DateTimeOffset.UtcNow,
                _guardExpiresAt))
        {
            DisarmRemoteDesktopGuard();
            return IntPtr.Zero;
        }

        _guardRestorePending = true;
        _guardWindow?.Dispatcher.BeginInvoke(
            DispatcherPriority.Background,
            () => RestoreAfterRemoteDesktopOverwrite(payload));
        return IntPtr.Zero;
    }

    private void RestoreAfterRemoteDesktopOverwrite(ClipboardPayload payload)
    {
        try
        {
            if (!ReferenceEquals(payload, _guardPayload)
                || DateTimeOffset.UtcNow > _guardExpiresAt)
            {
                DisarmRemoteDesktopGuard();
                return;
            }

            SetClipboardCore(payload, protectFromRemoteDesktopOverwrite: false);
            _guardSequence = GetClipboardSequenceNumber();
            _guardRestoreCount++;
            _logger?.Info(
                $"Clipboard restored after Remote Desktop overwrite. Attempt={_guardRestoreCount}.");
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException)
        {
            _logger?.Error("Clipboard restore after Remote Desktop overwrite failed.", ex);
            DisarmRemoteDesktopGuard();
        }
        finally
        {
            _guardRestorePending = false;
        }
    }

    private void OnGuardTimerTick(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        if (DateTimeOffset.UtcNow >= _guardExpiresAt)
        {
            DisarmRemoteDesktopGuard();
        }
    }

    private void DisarmRemoteDesktopGuard()
    {
        _guardTimer.Stop();
        _guardPayload = null;
        _guardRestorePending = false;
        if (_guardListenerRegistered && _guardWindow is not null)
        {
            if (!RemoveClipboardFormatListener(_guardWindow.Handle))
            {
                _logger?.Error(
                    "Clipboard overwrite guard could not stop.",
                    new Win32Exception(Marshal.GetLastWin32Error()));
            }

            _guardListenerRegistered = false;
        }
    }

    private static string? GetClipboardOwnerProcessName()
    {
        var owner = GetClipboardOwner();
        if (owner == IntPtr.Zero)
        {
            return null;
        }

        _ = GetWindowThreadProcessId(owner, out var processId);
        if (processId == 0)
        {
            return null;
        }

        try
        {
            using var process = Process.GetProcessById((int)processId);
            return process.ProcessName;
        }
        catch (ArgumentException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    private static bool HasPngSignature(Stream stream)
    {
        if (!stream.CanRead || !stream.CanSeek)
        {
            return false;
        }

        var originalPosition = stream.Position;
        try
        {
            stream.Position = 0;
            Span<byte> signature = stackalloc byte[PngSignature.Length];
            return stream.Read(signature) == signature.Length
                && signature.SequenceEqual(PngSignature);
        }
        catch (ObjectDisposedException)
        {
            return false;
        }
        catch (IOException)
        {
            return false;
        }
        finally
        {
            if (stream.CanSeek)
            {
                stream.Position = originalPosition;
            }
        }
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool AddClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RemoveClipboardFormatListener(IntPtr hwnd);

    [DllImport("user32.dll")]
    private static extern uint GetClipboardSequenceNumber();

    [DllImport("user32.dll")]
    private static extern IntPtr GetClipboardOwner();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
}
