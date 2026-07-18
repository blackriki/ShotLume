namespace LiteShot.App.Geometry;

public readonly record struct PhysicalRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public static PhysicalRect Normalize(int x1, int y1, int x2, int y2)
    {
        var left = Math.Min(x1, x2);
        var top = Math.Min(y1, y2);
        var right = Math.Max(x1, x2);
        var bottom = Math.Max(y1, y2);
        return new PhysicalRect(left, top, right - left, bottom - top);
    }

    public PhysicalRect Offset(int dx, int dy)
    {
        return this with { X = X + dx, Y = Y + dy };
    }

    public PhysicalRect Intersect(PhysicalRect bounds)
    {
        var left = Math.Max(X, bounds.X);
        var top = Math.Max(Y, bounds.Y);
        var right = Math.Min(Right, bounds.Right);
        var bottom = Math.Min(Bottom, bounds.Bottom);
        return right <= left || bottom <= top
            ? new PhysicalRect(left, top, 0, 0)
            : new PhysicalRect(left, top, right - left, bottom - top);
    }
}
