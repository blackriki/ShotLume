using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace LiteShot.App.Output;

public sealed class ClipboardService
{
    public const string PngFormat = "PNG";

    public static DataObject CreateDataObject(BitmapSource bitmap, Stream pngStream, string filePath)
    {
        ArgumentNullException.ThrowIfNull(pngStream);

        var dataObject = new DataObject();
        dataObject.SetData(PngFormat, pngStream);
        dataObject.SetData(DataFormats.Bitmap, bitmap);
        dataObject.SetData(DataFormats.FileDrop, new[] { filePath });
        return dataObject;
    }

    public void SetClipboard(ClipboardPayload payload)
    {
        if (!File.Exists(payload.FilePath))
        {
            throw new FileNotFoundException("Clipboard FileDrop source does not exist.", payload.FilePath);
        }

        using var pngStream = new MemoryStream(payload.PngBytes, writable: false);
        var dataObject = CreateDataObject(payload.Bitmap, pngStream, payload.FilePath);
        const int maxAttempts = 8;
        for (var attempt = 1; attempt <= maxAttempts; attempt++)
        {
            try
            {
                pngStream.Position = 0;
                Clipboard.SetDataObject(dataObject, copy: true);
                return;
            }
            catch (COMException) when (attempt < maxAttempts)
            {
                Thread.Sleep(80);
            }
        }
    }
}
