using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiteShot.App.Annotation;

namespace LiteShot.App.Output;

public sealed class PngImageFileService
{
    private readonly string _cacheDirectory;

    public PngImageFileService(string cacheDirectory)
    {
        _cacheDirectory = cacheDirectory;
    }

    public ClipboardPayload SaveToCache(BitmapSource bitmap)
    {
        Directory.CreateDirectory(_cacheDirectory);
        var pngBytes = EncodePng(bitmap);
        var filePath = Path.Combine(_cacheDirectory, $"Screenshot_{DateTimeOffset.Now:yyyyMMdd_HHmmss_fff}.png");
        File.WriteAllBytes(filePath, pngBytes);
        return new ClipboardPayload(bitmap, pngBytes, filePath);
    }

    public static byte[] EncodePng(BitmapSource bitmap)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }

    public static BitmapSource Compose(BitmapSource source, AnnotationDocument annotations)
    {
        if (annotations.Items.Count == 0)
        {
            return source;
        }

        var visual = new DrawingVisual();
        RenderOptions.SetBitmapScalingMode(visual, BitmapScalingMode.NearestNeighbor);
        var mosaicSource = annotations.Items.Any(item => item is MosaicAnnotation)
            ? AnnotationRenderer.CreateMosaicSource(source)
            : null;
        using (var context = visual.RenderOpen())
        {
            context.DrawImage(source, new Rect(0, 0, source.PixelWidth, source.PixelHeight));
            context.PushClip(new RectangleGeometry(new Rect(0, 0, source.PixelWidth, source.PixelHeight)));
            AnnotationRenderer.Render(context, annotations, mosaicSource);
            context.Pop();
        }

        var bitmap = new RenderTargetBitmap(source.PixelWidth, source.PixelHeight, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
