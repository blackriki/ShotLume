using System.Windows.Media.Imaging;

namespace ShotLume.App.Output;

public sealed record ClipboardPayload(BitmapSource Bitmap, byte[] PngBytes, string FilePath);
