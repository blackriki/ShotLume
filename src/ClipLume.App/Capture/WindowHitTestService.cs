using System.Diagnostics;
using System.Runtime.InteropServices;
using ClipLume.App.Geometry;

namespace ClipLume.App.Capture;

public sealed class WindowHitTestService
{
    public PhysicalRect? HitTest(int physicalX, int physicalY)
    {
        var hwnd = WindowFromPoint(new PointNative(physicalX, physicalY));
        hwnd = GetAncestor(hwnd, 2);
        if (hwnd == IntPtr.Zero || !IsWindowVisible(hwnd))
        {
            return null;
        }

        GetWindowThreadProcessId(hwnd, out var processId);
        if (processId == Environment.ProcessId)
        {
            return null;
        }

        if (!GetWindowRect(hwnd, out var rect))
        {
            return null;
        }

        var result = new PhysicalRect(rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top);
        return result.IsEmpty ? null : result;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr WindowFromPoint(PointNative point);

    [DllImport("user32.dll")]
    private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out RectNative rect);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out int processId);

    [StructLayout(LayoutKind.Sequential)]
    private struct PointNative
    {
        public PointNative(int x, int y)
        {
            X = x;
            Y = y;
        }

        public int X;

        public int Y;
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
