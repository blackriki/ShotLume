using System.Windows.Media.Imaging;

namespace LiteShot.App.Output;

public sealed record ClipboardPayload(BitmapSource Bitmap, byte[] PngBytes, string FilePath);
