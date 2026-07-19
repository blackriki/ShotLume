using System.Windows;
using LiteShot.App.Capture;
using LiteShot.App.Geometry;

namespace LiteShot.App.Overlay;

internal static class OverlayLayout
{
    public static Point PositionToolbar(
        Rect selection,
        Size toolbar,
        Size viewport,
        double gap)
    {
        var maxX = Math.Max(0, viewport.Width - toolbar.Width);
        var maxY = Math.Max(0, viewport.Height - toolbar.Height);
        var x = Math.Clamp(selection.Left, 0, maxX);
        var below = selection.Bottom + gap;
        if (below + toolbar.Height <= viewport.Height)
        {
            return new Point(x, Math.Clamp(below, 0, maxY));
        }

        var above = selection.Top - gap - toolbar.Height;
        if (above >= 0)
        {
            return new Point(x, Math.Clamp(above, 0, maxY));
        }

        var inside = selection.Bottom - gap - toolbar.Height;
        return new Point(x, Math.Clamp(inside, 0, maxY));
    }

    public static Point PositionSizeBadge(
        Rect selection,
        Size badge,
        Size viewport,
        double gap)
    {
        var maxX = Math.Max(0, viewport.Width - badge.Width);
        var maxY = Math.Max(0, viewport.Height - badge.Height);
        var x = Math.Clamp(selection.Left, 0, maxX);
        var above = selection.Top - gap - badge.Height;
        var y = above >= 0
            ? above
            : selection.Top + gap;
        return new Point(x, Math.Clamp(y, 0, maxY));
    }

    public static bool IsToolbarHost(
        PhysicalRect selection,
        MonitorInfo current,
        IReadOnlyList<MonitorInfo> monitors)
    {
        MonitorInfo? host = null;
        long largestArea = -1;
        foreach (var monitor in monitors)
        {
            var intersection = selection.Intersect(monitor.Bounds);
            var area = (long)intersection.Width * intersection.Height;
            if (area > largestArea)
            {
                host = monitor;
                largestArea = area;
            }
        }

        return current == host;
    }
}
