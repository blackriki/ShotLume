using LiteShot.App.Annotation;

namespace LiteShot.App.Overlay;

internal readonly record struct CaptureToolbarState(
    AnnotationTool ActiveTool,
    bool CanDelete,
    bool CanUndo,
    bool CanRedo,
    bool ShowColor,
    bool ShowLineWidth,
    bool ShowFontSize,
    bool ShowMosaicSize)
{
    public static CaptureToolbarState FromSession(ScreenshotSession session)
    {
        var tool = session.Tool;
        return new CaptureToolbarState(
            tool,
            session.CanDelete,
            session.CanUndo,
            session.CanRedo,
            tool is AnnotationTool.Rectangle
                or AnnotationTool.Arrow
                or AnnotationTool.Pen
                or AnnotationTool.Text,
            tool is AnnotationTool.Rectangle
                or AnnotationTool.Arrow
                or AnnotationTool.Pen,
            tool == AnnotationTool.Text,
            ShowMosaicSize: false);
    }

    public static bool IsLineWidthSelected(double currentLineWidth, double candidateLineWidth)
    {
        return Math.Abs(currentLineWidth - candidateLineWidth) < 0.01;
    }
}
