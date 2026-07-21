using System.Windows;

namespace ShotLume.App.Overlay;

public static class SelectionHitTester
{
    public static SelectionHandle HitTest(Rect selection, Point point, double tolerance)
    {
        var hitRect = selection;
        hitRect.Inflate(tolerance, tolerance);
        if (!hitRect.Contains(point))
        {
            return SelectionHandle.None;
        }

        var left = Math.Abs(point.X - selection.Left) <= tolerance;
        var right = Math.Abs(point.X - selection.Right) <= tolerance;
        var top = Math.Abs(point.Y - selection.Top) <= tolerance;
        var bottom = Math.Abs(point.Y - selection.Bottom) <= tolerance;
        if (left && top) return SelectionHandle.TopLeft;
        if (right && top) return SelectionHandle.TopRight;
        if (right && bottom) return SelectionHandle.BottomRight;
        if (left && bottom) return SelectionHandle.BottomLeft;
        if (top) return SelectionHandle.Top;
        if (right) return SelectionHandle.Right;
        if (bottom) return SelectionHandle.Bottom;
        if (left) return SelectionHandle.Left;
        return selection.Contains(point) ? SelectionHandle.Move : SelectionHandle.None;
    }
}
