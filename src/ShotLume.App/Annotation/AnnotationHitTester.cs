using System.Windows;
using ShotLume.App.Geometry;

namespace ShotLume.App.Annotation;

public static class AnnotationHitTester
{
    public static AnnotationItem? HitTest(AnnotationDocument document, Point point)
    {
        for (var index = document.Items.Count - 1; index >= 0; index--)
        {
            var item = document.Items[index];
            if (Contains(item, point))
            {
                return item;
            }
        }

        return null;
    }

    public static Rect GetBounds(AnnotationItem item)
    {
        var padding = Math.Max(4, item.Style.LineWidth + 2);
        var bounds = item switch
        {
            RectangleAnnotation rectangle => ToRect(rectangle.Rect),
            MosaicAnnotation mosaic => ToRect(mosaic.Rect),
            ArrowAnnotation arrow => FromPoints([arrow.Start, arrow.End]),
            PenAnnotation pen => FromPoints(pen.Points),
            TextAnnotation text => GetTextBounds(text),
            _ => Rect.Empty
        };

        if (!bounds.IsEmpty)
        {
            bounds.Inflate(padding, padding);
        }

        return bounds;
    }

    private static bool Contains(AnnotationItem item, Point point)
    {
        var tolerance = Math.Max(5, item.Style.LineWidth + 3);
        return item switch
        {
            RectangleAnnotation rectangle => Contains(rectangle.Rect, point, tolerance),
            MosaicAnnotation mosaic => Contains(mosaic.Rect, point, 0),
            ArrowAnnotation arrow => DistanceToSegment(point, arrow.Start, arrow.End) <= tolerance,
            PenAnnotation pen => ContainsSegment(pen.Points, point, tolerance),
            TextAnnotation text => ContainsText(text, point),
            _ => false
        };
    }

    private static bool Contains(PhysicalRect rect, Point point, double tolerance)
    {
        return point.X >= rect.X - tolerance
            && point.X <= rect.Right + tolerance
            && point.Y >= rect.Y - tolerance
            && point.Y <= rect.Bottom + tolerance;
    }

    private static bool ContainsSegment(IReadOnlyList<Point> points, Point point, double tolerance)
    {
        for (var index = 1; index < points.Count; index++)
        {
            if (DistanceToSegment(point, points[index - 1], points[index]) <= tolerance)
            {
                return true;
            }
        }

        return false;
    }

    private static bool ContainsText(TextAnnotation text, Point point)
    {
        return GetTextBounds(text).Contains(point);
    }

    private static double DistanceToSegment(Point point, Point start, Point end)
    {
        var segment = end - start;
        var lengthSquared = segment.LengthSquared;
        if (lengthSquared <= double.Epsilon)
        {
            return (point - start).Length;
        }

        var fromStart = point - start;
        var ratio = Math.Clamp(Vector.Multiply(fromStart, segment) / lengthSquared, 0, 1);
        var nearest = start + (segment * ratio);
        return (point - nearest).Length;
    }

    private static Rect ToRect(PhysicalRect rect)
    {
        return new Rect(rect.X, rect.Y, rect.Width, rect.Height);
    }

    private static Rect FromPoints(IReadOnlyList<Point> points)
    {
        if (points.Count == 0)
        {
            return Rect.Empty;
        }

        var left = points.Min(point => point.X);
        var top = points.Min(point => point.Y);
        var right = points.Max(point => point.X);
        var bottom = points.Max(point => point.Y);
        return new Rect(new Point(left, top), new Point(right, bottom));
    }

    private static Rect GetTextBounds(TextAnnotation text)
    {
        var lines = text.Text.Split('\n');
        var longestLine = lines.Max(line => line.Length);
        var width = Math.Max(text.Style.FontSize, longestLine * text.Style.FontSize);
        var height = Math.Max(text.Style.FontSize, lines.Length * text.Style.FontSize * 1.4);
        return new Rect(text.Origin.X, text.Origin.Y, width, height);
    }
}
