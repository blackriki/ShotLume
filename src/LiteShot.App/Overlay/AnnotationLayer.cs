using System.Windows;
using System.Windows.Media;
using LiteShot.App.Annotation;
using LiteShot.App.Capture;

namespace LiteShot.App.Overlay;

public sealed class AnnotationLayer : FrameworkElement
{
    private readonly ScreenshotSession _session;
    private readonly MonitorInfo _monitor;

    public AnnotationLayer(ScreenshotSession session, MonitorInfo monitor)
    {
        _session = session;
        _monitor = monitor;
        IsHitTestVisible = false;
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
        AnnotationRenderer.Render(drawingContext, _session.Annotations);
        drawingContext.Pop();
        drawingContext.Pop();
    }
}
