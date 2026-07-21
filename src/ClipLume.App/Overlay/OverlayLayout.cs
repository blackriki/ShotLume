using System.Windows;
using System.Windows.Media;
using ClipLume.App.Annotation;
using ClipLume.App.Capture;
using ClipLume.App.Geometry;

namespace ClipLume.App.Overlay;

internal static class OverlayLayout
{
    public static ToolbarGroupLayout PositionToolbarGroup(
        Rect selection,
        Size toolbar,
        Size propertyBar,
        bool showPropertyBar,
        double activeToolCenterOffset,
        Size viewport,
        double selectionGap,
        double propertyGap,
        double pointerWidth,
        double pointerSafeInset)
    {
        var propertyOffset = showPropertyBar && propertyBar.Width <= toolbar.Width * 0.75
            ? activeToolCenterOffset - (propertyBar.Width / 2)
            : 0;
        var minOffset = showPropertyBar
            ? Math.Min(0, propertyOffset)
            : 0;
        var maxOffset = showPropertyBar
            ? Math.Max(toolbar.Width, propertyOffset + propertyBar.Width)
            : toolbar.Width;
        var combinedWidth = maxOffset - minOffset;
        var combinedHeight = toolbar.Height
            + (showPropertyBar ? propertyGap + propertyBar.Height : 0);
        var maxX = Math.Max(0, viewport.Width - combinedWidth);
        var maxY = Math.Max(0, viewport.Height - combinedHeight);
        var groupX = Math.Clamp(selection.Left + minOffset, 0, maxX);
        var toolbarX = groupX - minOffset;
        var propertyBarX = toolbarX + propertyOffset;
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

        var toolbarPoint = new Point(toolbarX, Math.Clamp(y, 0, maxY));
        var propertyBarPoint = new Point(
            propertyBarX,
            toolbarPoint.Y + toolbar.Height + propertyGap);
        var availablePointerInset = Math.Max(0, (propertyBar.Width - pointerWidth) / 2);
        var safeInset = Math.Min(pointerSafeInset, availablePointerInset);
        var pointerLeft = showPropertyBar
            ? Math.Clamp(
                toolbarPoint.X + activeToolCenterOffset - propertyBarPoint.X - (pointerWidth / 2),
                safeInset,
                Math.Max(safeInset, propertyBar.Width - pointerWidth - safeInset))
            : 0;
        return new ToolbarGroupLayout(
            toolbarPoint,
            propertyBarPoint,
            new Point(groupX, toolbarPoint.Y),
            new Size(combinedWidth, combinedHeight),
            pointerLeft);
    }

    public static double ToolButtonCenterOffset(
        AnnotationTool tool,
        double toolbarBorderThickness,
        Thickness toolbarPadding,
        double buttonSize,
        Thickness buttonMargin)
    {
        var index = tool switch
        {
            AnnotationTool.Select => 0,
            AnnotationTool.Rectangle => 1,
            AnnotationTool.Arrow => 2,
            AnnotationTool.Pen => 3,
            AnnotationTool.Text => 4,
            AnnotationTool.Mosaic => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(tool), tool, null)
        };
        var buttonSlotWidth = buttonMargin.Left + buttonSize + buttonMargin.Right;
        return toolbarBorderThickness
            + toolbarPadding.Left
            + (index * buttonSlotWidth)
            + buttonMargin.Left
            + (buttonSize / 2);
    }

    public static System.Windows.Media.Geometry CreateContextBarOutline(
        Size size,
        double pointerLeft,
        double pointerWidth,
        double pointerHeight,
        double cornerRadius,
        double strokeThickness)
    {
        if (size.Width <= 0 || size.Height <= pointerHeight)
        {
            return System.Windows.Media.Geometry.Empty;
        }

        var inset = Math.Max(0, strokeThickness / 2);
        var left = inset;
        var top = pointerHeight + inset;
        var right = size.Width - inset;
        var bottom = size.Height - inset;
        var radius = Math.Clamp(
            cornerRadius,
            0,
            Math.Min((right - left) / 2, (bottom - top) / 2));
        var minimumPointerLeft = left + radius;
        var maximumPointerLeft = right - radius - pointerWidth;
        var actualPointerLeft = maximumPointerLeft >= minimumPointerLeft
            ? Math.Clamp(pointerLeft, minimumPointerLeft, maximumPointerLeft)
            : Math.Max(left, (size.Width - pointerWidth) / 2);
        var pointerRight = actualPointerLeft + pointerWidth;
        var pointerApex = new Point(actualPointerLeft + (pointerWidth / 2), inset);

        var outline = new StreamGeometry();
        using (var context = outline.Open())
        {
            context.BeginFigure(
                new Point(left + radius, top),
                isFilled: true,
                isClosed: true);
            context.LineTo(new Point(actualPointerLeft, top), isStroked: true, isSmoothJoin: false);
            context.LineTo(pointerApex, isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(pointerRight, top), isStroked: true, isSmoothJoin: true);
            context.LineTo(new Point(right - radius, top), isStroked: true, isSmoothJoin: false);
            context.ArcTo(
                new Point(right, top + radius),
                new Size(radius, radius),
                rotationAngle: 0,
                isLargeArc: false,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: true);
            context.LineTo(new Point(right, bottom - radius), isStroked: true, isSmoothJoin: false);
            context.ArcTo(
                new Point(right - radius, bottom),
                new Size(radius, radius),
                rotationAngle: 0,
                isLargeArc: false,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: true);
            context.LineTo(new Point(left + radius, bottom), isStroked: true, isSmoothJoin: false);
            context.ArcTo(
                new Point(left, bottom - radius),
                new Size(radius, radius),
                rotationAngle: 0,
                isLargeArc: false,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: true);
            context.LineTo(new Point(left, top + radius), isStroked: true, isSmoothJoin: false);
            context.ArcTo(
                new Point(left + radius, top),
                new Size(radius, radius),
                rotationAngle: 0,
                isLargeArc: false,
                SweepDirection.Clockwise,
                isStroked: true,
                isSmoothJoin: true);
        }

        outline.Freeze();
        return outline;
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
    Point CombinedPoint,
    Size CombinedSize,
    double PropertyPointerLeft);
