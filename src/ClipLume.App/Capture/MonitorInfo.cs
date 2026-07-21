using ClipLume.App.Geometry;

namespace ClipLume.App.Capture;

public sealed record MonitorInfo(IntPtr Handle, PhysicalRect Bounds, PhysicalRect WorkArea, double DpiScaleX, double DpiScaleY)
{
    public DpiMapper Dpi => new(DpiScaleX, DpiScaleY);
}
