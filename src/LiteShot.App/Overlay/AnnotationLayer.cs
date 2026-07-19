using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using LiteShot.App.Annotation;
using LiteShot.App.Capture;
using LiteShot.App.Geometry;

namespace LiteShot.App.Overlay;

public sealed class AnnotationLayer : FrameworkElement
{
    private readonly ScreenshotSession _session;
    private readonly MonitorInfo _monitor;
    private PhysicalRect? _mosaicSelection;
    private MosaicRenderSource? _mosaicSource;
    private bool _previewRenderedForInteraction;

    public AnnotationLayer(ScreenshotSession session, MonitorInfo monitor)
    {
        _session = session;
        _monitor = monitor;
        IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        base.OnRender(drawingContext);
        if (_session.Selection is not { } selection)
        {
            return;
        }

        drawingContext.PushTransform(new TranslateTransform(
            _monitor.Dpi.PhysicalToDipX(selection.X - _monitor.Bounds.X),
            _monitor.Dpi.PhysicalToDipY(selection.Y - _monitor.Bounds.Y)));
        drawingContext.PushTransform(new ScaleTransform(1 / _monitor.Dpi.DpiScaleX, 1 / _monitor.Dpi.DpiScaleY));
        drawingContext.PushClip(new RectangleGeometry(new Rect(0, 0, selection.Width, selection.Height)));
        var mosaicSource = GetMosaicSource(selection);
        AnnotationRenderer.Render(drawingContext, _session.Annotations, mosaicSource);
        if (_session.PreviewAnnotation is { } preview)
        {
            AnnotationRenderer.Render(drawingContext, preview, mosaicSource);
            if (!_previewRenderedForInteraction)
            {
                _session.Log($"TemporaryAnnotationRendered Type={preview.GetType().Name}");
                _previewRenderedForInteraction = true;
            }
        }
        else
        {
            _previewRenderedForInteraction = false;
        }

        if (_session.SelectedAnnotationId is { } selectedId)
        {
            var selected = _session.Annotations.Items.FirstOrDefault(item => item.Id == selectedId);
            if (selected is not null)
            {
                AnnotationRenderer.RenderSelection(drawingContext, selected);
            }
        }

        drawingContext.Pop();
        drawingContext.Pop();
        drawingContext.Pop();
    }

    private MosaicRenderSource? GetMosaicSource(PhysicalRect selection)
    {
        var needsMosaic = _session.PreviewAnnotation is MosaicAnnotation
            || _session.Annotations.Items.Any(item => item is MosaicAnnotation);
        if (!needsMosaic)
        {
            return null;
        }

        if (_mosaicSource is not null && _mosaicSelection == selection)
        {
            return _mosaicSource;
        }

        BitmapSource cropped = GdiScreenCaptureService.Crop(
            _session.Capture.Bitmap,
            _session.Capture.Bounds,
            selection);
        _mosaicSource = AnnotationRenderer.CreateMosaicSource(cropped);
        _mosaicSelection = selection;
        return _mosaicSource;
    }
}
