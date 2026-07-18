using LiteShot.App.Geometry;

namespace LiteShot.App.Capture;

public sealed record MonitorInfo(IntPtr Handle, PhysicalRect Bounds, PhysicalRect WorkArea, double DpiScaleX, double DpiScaleY)
{
    public DpiMapper Dpi => new(DpiScaleX, DpiScaleY);
}
