using System.Runtime.InteropServices;
using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiteShot.App.Diagnostics;
using LiteShot.App.Geometry;

namespace LiteShot.App.Capture;

public sealed class GdiScreenCaptureService
{
    private const int Srccopy = 0x00CC0020;
    private readonly FileLogger _logger;

    public GdiScreenCaptureService(FileLogger logger)
    {
        _logger = logger;
    }

    public CapturedScreen CaptureVirtualScreen()
    {
        var x = GetSystemMetrics(76);
        var y = GetSystemMetrics(77);
        var width = GetSystemMetrics(78);
        var height = GetSystemMetrics(79);
        return Capture(new PhysicalRect(x, y, width, height));
    }

    public CapturedScreen Capture(PhysicalRect bounds)
    {
        if (bounds.IsEmpty)
        {
            throw new ArgumentOutOfRangeException(nameof(bounds), "Capture bounds must have a positive size.");
        }

        var screenDc = GetDC(IntPtr.Zero);
        if (screenDc == IntPtr.Zero)
        {
            throw NativeFailure("GetDC");
        }

        var memoryDc = IntPtr.Zero;
        var bitmapHandle = IntPtr.Zero;
        var oldObject = IntPtr.Zero;
        try
        {
            memoryDc = CreateCompatibleDC(screenDc);
            if (memoryDc == IntPtr.Zero)
            {
                throw NativeFailure("CreateCompatibleDC");
            }

            bitmapHandle = CreateCompatibleBitmap(screenDc, bounds.Width, bounds.Height);
            if (bitmapHandle == IntPtr.Zero)
            {
                throw NativeFailure("CreateCompatibleBitmap");
            }

            oldObject = SelectObject(memoryDc, bitmapHandle);
            if (oldObject == IntPtr.Zero || oldObject == new IntPtr(-1))
            {
                oldObject = IntPtr.Zero;
                throw NativeFailure("SelectObject");
            }

            if (!BitBlt(memoryDc, 0, 0, bounds.Width, bounds.Height, screenDc, bounds.X, bounds.Y, Srccopy))
            {
                throw NativeFailure("BitBlt");
            }

            var source = Imaging.CreateBitmapSourceFromHBitmap(
                bitmapHandle,
                IntPtr.Zero,
                Int32Rect.Empty,
                BitmapSizeOptions.FromEmptyOptions());
            source.Freeze();
            return new CapturedScreen(source, bounds);
        }
        catch (Exception ex)
        {
            _logger.Error("Screen capture failed.", ex);
            throw;
        }
        finally
        {
            if (oldObject != IntPtr.Zero && memoryDc != IntPtr.Zero)
            {
                SelectObject(memoryDc, oldObject);
            }

            if (bitmapHandle != IntPtr.Zero)
            {
                DeleteObject(bitmapHandle);
            }

            if (memoryDc != IntPtr.Zero)
            {
                DeleteDC(memoryDc);
            }

            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    public static BitmapSource Crop(BitmapSource source, PhysicalRect sourceBounds, PhysicalRect selection)
    {
        var clipped = selection.Intersect(sourceBounds);
        if (clipped.IsEmpty)
        {
            throw new InvalidOperationException("Selection is empty.");
        }

        var local = new Int32Rect(clipped.X - sourceBounds.X, clipped.Y - sourceBounds.Y, clipped.Width, clipped.Height);
        var cropped = new CroppedBitmap(source, local);
        cropped.Freeze();
        return cropped;
    }

    private static Win32Exception NativeFailure(string operation)
    {
        return new Win32Exception(Marshal.GetLastWin32Error(), operation + " failed.");
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleDC(IntPtr hdc);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr CreateCompatibleBitmap(IntPtr hdc, int cx, int cy);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern IntPtr SelectObject(IntPtr hdc, IntPtr h);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool BitBlt(IntPtr hdc, int x, int y, int cx, int cy, IntPtr hdcSrc, int x1, int y1, int rop);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteObject(IntPtr ho);

    [DllImport("gdi32.dll", SetLastError = true)]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int nIndex);
}
