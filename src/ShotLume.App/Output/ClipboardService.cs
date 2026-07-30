using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media.Imaging;

namespace ShotLume.App.Output;

public sealed class ClipboardService
{
    public const string PngFormat = "PNG";
    internal const int VerificationDelayMilliseconds = 120;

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
                Thread.Sleep(VerificationDelayMilliseconds);
                if (ContainsPayload(Clipboard.GetDataObject(), payload.FilePath))
                {
                    return;
                }

                throw new COMException("Clipboard ownership verification failed.");
            }
            catch (COMException) when (attempt < maxAttempts)
            {
                Thread.Sleep(80);
            }
        }
    }

    internal static bool ContainsPayload(IDataObject? dataObject, string filePath)
    {
        if (dataObject is null
            || !dataObject.GetDataPresent(PngFormat, autoConvert: false)
            || !dataObject.GetDataPresent(DataFormats.Bitmap, autoConvert: false)
            || !dataObject.GetDataPresent(DataFormats.FileDrop, autoConvert: false))
        {
            return false;
        }

        if (dataObject.GetData(DataFormats.FileDrop, autoConvert: false) is not string[] files)
        {
            return false;
        }

        var expectedPath = Path.GetFullPath(filePath);
        return files.Any(path => string.Equals(
            Path.GetFullPath(path),
            expectedPath,
            StringComparison.OrdinalIgnoreCase));
    }
}
