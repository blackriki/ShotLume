using System.Windows;
using LiteShot.App.Capture;
using LiteShot.App.Geometry;

namespace LiteShot.App.Overlay;

internal static class OverlayLayout
{
    public static ToolbarGroupLayout PositionToolbarGroup(
        Rect selection,
        Size toolbar,
        Size propertyBar,
        bool showPropertyBar,
        Size viewport,
        double selectionGap,
        double propertyGap)
    {
        var combinedWidth = showPropertyBar
            ? Math.Max(toolbar.Width, propertyBar.Width)
            : toolbar.Width;
        var combinedHeight = toolbar.Height
            + (showPropertyBar ? propertyGap + propertyBar.Height : 0);
        var maxX = Math.Max(0, viewport.Width - combinedWidth);
        var maxY = Math.Max(0, viewport.Height - combinedHeight);
        var x = Math.Clamp(selection.Left, 0, maxX);
        var below = selection.Bottom + selectionGap;
        double y;
        if (below + combinedHeight <= viewport.Height)
        {
            y = below;
        }
        else
        {
            var above = selection.Top - selectionGap - combinedHeight;
            y = above >= 0
                ? above
                : selection.Bottom - selectionGap - combinedHeight;
        }

        var toolbarPoint = new Point(x, Math.Clamp(y, 0, maxY));
        var propertyBarPoint = new Point(
            x,
            toolbarPoint.Y + toolbar.Height + propertyGap);
        return new ToolbarGroupLayout(
            toolbarPoint,
            propertyBarPoint,
            new Size(combinedWidth, combinedHeight));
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

internal readonly record struct ToolbarGroupLayout(
    Point ToolbarPoint,
    Point PropertyBarPoint,
    Size CombinedSize);
