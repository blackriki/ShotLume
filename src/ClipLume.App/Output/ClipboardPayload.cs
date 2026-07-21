using System.Windows.Media.Imaging;

namespace ClipLume.App.Output;

public sealed record ClipboardPayload(BitmapSource Bitmap, byte[] PngBytes, string FilePath);
