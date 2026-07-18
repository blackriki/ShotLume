using System.Globalization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace LiteShot.App.Output;

public sealed class ClipboardTestImageService
{
    private const int Width = 640;
    private const int Height = 360;
    private readonly string _cacheDirectory;

    public ClipboardTestImageService(string cacheDirectory)
    {
        _cacheDirectory = cacheDirectory;
    }

    public string CopyTestImageToClipboard(ClipboardService clipboardService)
    {
        Directory.CreateDirectory(_cacheDirectory);

        var now = DateTimeOffset.Now;
        var bitmap = CreateTestBitmap(now);
        var pngBytes = PngImageFileService.EncodePng(bitmap);
        var filePath = Path.Combine(_cacheDirectory, $"Screenshot_{now:yyyyMMdd_HHmmss_fff}.png");

        File.WriteAllBytes(filePath, pngBytes);
        clipboardService.SetClipboard(new ClipboardPayload(bitmap, pngBytes, filePath));

        return filePath;
    }

    private static RenderTargetBitmap CreateTestBitmap(DateTimeOffset now)
    {
        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            var bounds = new Rect(0, 0, Width, Height);
            var background = new LinearGradientBrush(
                Color.FromRgb(244, 248, 252),
                Color.FromRgb(222, 233, 245),
                45);
            context.DrawRectangle(background, null, bounds);

            var borderPen = new Pen(new SolidColorBrush(Color.FromRgb(45, 65, 85)), 2);
            context.DrawRectangle(null, borderPen, new Rect(1, 1, Width - 2, Height - 2));

            DrawText(context, "LiteShot Clipboard Test", 34, 48, 38, FontWeights.SemiBold);
            DrawText(context, now.ToString("yyyy-MM-dd HH:mm:ss.fff zzz", CultureInfo.CurrentCulture), 32, 122, 24, FontWeights.Normal);
            DrawText(context, $"Image size: {Width} x {Height}", 32, 168, 24, FontWeights.Normal);
            DrawText(context, "PNG + Bitmap + FileDrop", 32, 236, 30, FontWeights.Medium);
        }

        var bitmap = new RenderTargetBitmap(Width, Height, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }

    private static void DrawText(DrawingContext context, string text, double x, double y, double size, FontWeight weight)
    {
        var formattedText = new FormattedText(
            text,
            CultureInfo.CurrentCulture,
            FlowDirection.LeftToRight,
            new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, weight, FontStretches.Normal),
            size,
            new SolidColorBrush(Color.FromRgb(28, 38, 48)),
            VisualTreeHelper.GetDpi(new DrawingVisual()).PixelsPerDip);

        context.DrawText(formattedText, new Point(x, y));
    }

}
