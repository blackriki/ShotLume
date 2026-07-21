using ShotLume.App.Geometry;

namespace ShotLume.App.Capture;

public sealed record MonitorInfo(IntPtr Handle, PhysicalRect Bounds, PhysicalRect WorkArea, double DpiScaleX, double DpiScaleY)
{
    public DpiMapper Dpi => new(DpiScaleX, DpiScaleY);
}
