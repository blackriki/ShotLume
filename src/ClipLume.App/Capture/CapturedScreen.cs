using System.Windows.Media.Imaging;
using ClipLume.App.Geometry;

namespace ClipLume.App.Capture;

public sealed class CapturedScreen : IDisposable
{
    public CapturedScreen(BitmapSource bitmap, PhysicalRect bounds)
    {
        Bitmap = bitmap;
        Bounds = bounds;
    }

    public BitmapSource Bitmap { get; }

    public PhysicalRect Bounds { get; }

    public void Dispose()
    {
        // WPF BitmapSource instances are managed. The underlying GDI handles are released by the capture service.
    }
}
