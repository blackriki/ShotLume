namespace ClipLume.App.Overlay;

public enum ScreenshotSessionState
{
    SelectingRegion,
    RegionReady,
    MovingRegion,
    ResizingRegion,
    AnnotationReady,
    DrawingAnnotation,
    EditingText,
    Completing,
    Cancelled
}
