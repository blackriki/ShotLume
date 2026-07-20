using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LiteShot.App.Annotation;

public static class AnnotationRenderer
{
    internal const int MosaicBlockSize = 12;

    public static void Render(
        DrawingContext context,
        AnnotationDocument document,
        MosaicRenderSource? mosaicSource = null)
    {
        foreach (var item in document.Items)
        {
            Render(context, item, mosaicSource);
        }
    }

    public static void Render(
        DrawingContext context,
        AnnotationItem item,
        MosaicRenderSource? mosaicSource = null)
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
                DrawMosaic(context, mosaic, mosaicSource);
                break;
        }
    }

    public static MosaicRenderSource CreateMosaicSource(BitmapSource source)
    {
        var width = Math.Max(1, (source.PixelWidth + MosaicBlockSize - 1) / MosaicBlockSize);
        var height = Math.Max(1, (source.PixelHeight + MosaicBlockSize - 1) / MosaicBlockSize);
        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.HighQuality);
        using (var context = visual.RenderOpen())
        {
            context.DrawImage(source, new Rect(0, 0, width, height));
        }

        var pixels = new RenderTargetBitmap(width, height, 96, 96, PixelFormats.Pbgra32);
        pixels.Render(visual);
        pixels.Freeze();
        return new MosaicRenderSource(pixels, source.PixelWidth, source.PixelHeight);
    }

    public static void RenderSelection(DrawingContext context, AnnotationItem item)
    {
        var bounds = AnnotationHitTester.GetBounds(item);
        if (bounds.IsEmpty)
        {
            return;
        }

        var pen = new Pen(Brushes.DeepSkyBlue, 1.5)
        {
            DashStyle = DashStyles.Dash
        };
        context.DrawRectangle(null, pen, bounds);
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

    private static void DrawMosaic(
        DrawingContext context,
        MosaicAnnotation item,
        MosaicRenderSource? source)
    {
        if (source is null)
        {
            return;
        }

        var bounds = new Geometry.PhysicalRect(0, 0, source.Width, source.Height);
        var clipped = item.Rect.Intersect(bounds);
        if (clipped.IsEmpty)
        {
            return;
        }

        context.PushClip(new RectangleGeometry(ToRect(clipped)));
        context.DrawImage(source.Bitmap, new Rect(0, 0, source.Width, source.Height));
        context.Pop();
    }
}

public sealed record MosaicRenderSource(BitmapSource Bitmap, int Width, int Height);
