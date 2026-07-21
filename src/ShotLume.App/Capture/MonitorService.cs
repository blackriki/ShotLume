using System.Runtime.InteropServices;
using ShotLume.App.Geometry;

namespace ShotLume.App.Capture;

public sealed class MonitorService
{
    public IReadOnlyList<MonitorInfo> GetMonitors()
    {
        var monitors = new List<MonitorInfo>();
        EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, _, _, _) =>
        {
            var info = new MonitorInfoNative { cbSize = Marshal.SizeOf<MonitorInfoNative>() };
            if (GetMonitorInfo(monitor, ref info))
            {
                var dpiX = 96u;
                var dpiY = 96u;
                _ = GetDpiForMonitor(monitor, 0, out dpiX, out dpiY);
                monitors.Add(new MonitorInfo(
                    monitor,
                    ToPhysicalRect(info.rcMonitor),
                    ToPhysicalRect(info.rcWork),
                    dpiX / 96.0,
                    dpiY / 96.0));
            }

            return true;
        }, IntPtr.Zero);

        return monitors.OrderBy(monitor => monitor.Bounds.X).ThenBy(monitor => monitor.Bounds.Y).ToList();
    }

    private static PhysicalRect ToPhysicalRect(RectNative rect)
    {
        return new PhysicalRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
    }

    private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, IntPtr lprcMonitor, IntPtr dwData);

    [DllImport("user32.dll")]
    private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MonitorInfoNative lpmi);

    [DllImport("Shcore.dll")]
    private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

    [StructLayout(LayoutKind.Sequential)]
    private struct MonitorInfoNative
    {
        public int cbSize;
        public RectNative rcMonitor;
        public RectNative rcWork;
        public uint dwFlags;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RectNative
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }
}
