using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace LiteShot.App.Annotation;

public static class AnnotationRenderer
{
    public static void Render(DrawingContext context, AnnotationDocument document)
    {
        foreach (var item in document.Items)
        {
            RenderItem(context, item);
        }
    }

    private static void RenderItem(DrawingContext context, AnnotationItem item)
    {
        var brush = new SolidColorBrush(item.Style.Color);
        var pen = new Pen(brush, item.Style.LineWidth)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };

        switch (item)
        {
            case RectangleAnnotation rectangle:
                context.DrawRectangle(null, pen, ToRect(rectangle.Rect));
                break;
            case ArrowAnnotation arrow:
                DrawArrow(context, pen, arrow.Start, arrow.End);
                break;
            case PenAnnotation freePen:
                DrawPen(context, pen, freePen.Points);
                break;
            case TextAnnotation text:
                DrawText(context, text, brush);
                break;
            case MosaicAnnotation mosaic:
                context.DrawRectangle(new SolidColorBrush(Color.FromArgb(150, 180, 180, 180)), null, ToRect(mosaic.Rect));
                var gridPen = new Pen(new SolidColorBrush(Color.FromArgb(120, 80, 80, 80)), 1);
                for (var x = mosaic.Rect.X; x < mosaic.Rect.Right; x += 12)
                {
                    context.DrawLine(gridPen, new Point(x, mosaic.Rect.Y), new Point(x, mosaic.Rect.Bottom));
                }

                for (var y = mosaic.Rect.Y; y < mosaic.Rect.Bottom; y += 12)
                {
                    context.DrawLine(gridPen, new Point(mosaic.Rect.X, y), new Point(mosaic.Rect.Right, y));
                }

                break;
        }
    }

    private static Rect ToRect(Geometry.PhysicalRect rect)
    {
        return new Rect(rect.X, rect.Y, rect.Width, rect.Height);
    }

    private static void DrawPen(DrawingContext context, Pen pen, IReadOnlyList<Point> points)
    {
        for (var i = 1; i < points.Count; i++)
        {
            context.DrawLine(pen, points[i - 1], points[i]);
        }
    }

    private static void DrawArrow(DrawingContext context, Pen pen, Point start, Point end)
    {
        context.DrawLine(pen, start, end);
        var vector = start - end;
        if (vector.Length < 1)
        {
            return;
        }

        vector.Normalize();
        var left = new Vector(vector.X * 14 - vector.Y * 7, vector.Y * 14 + vector.X * 7);
        var right = new Vector(vector.X * 14 + vector.Y * 7, vector.Y * 14 - vector.X * 7);
        context.DrawLine(pen, end, end + left);
        context.DrawLine(pen, end, end + right);
    }

    private static void DrawText(DrawingContext context, TextAnnotation item, Brush brush)
    {
        var formattedText = new FormattedText(
            item.Text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface("Microsoft YaHei UI"),
            item.Style.FontSize,
            brush,
            1);
        context.DrawText(formattedText, item.Origin);
    }
}
