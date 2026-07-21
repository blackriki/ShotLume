using ShotLume.App.Annotation;

namespace ShotLume.App.Overlay;

internal readonly record struct CaptureToolbarState(
    AnnotationTool ActiveTool,
    bool CanDelete,
    bool CanUndo,
    bool CanRedo)
{
    public static CaptureToolbarState FromSession(ScreenshotSession session)
    {
        return new CaptureToolbarState(
            session.Tool,
            session.CanDelete,
            session.CanUndo,
            session.CanRedo);
    }
}
