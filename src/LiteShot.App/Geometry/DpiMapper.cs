namespace LiteShot.App.Geometry;

public sealed record DpiMapper(double DpiScaleX, double DpiScaleY)
{
    public double PhysicalToDipX(int x) => x / DpiScaleX;

    public double PhysicalToDipY(int y) => y / DpiScaleY;

    public int DipToPhysicalX(double x) => (int)Math.Round(x * DpiScaleX);

    public int DipToPhysicalY(double y) => (int)Math.Round(y * DpiScaleY);
}
