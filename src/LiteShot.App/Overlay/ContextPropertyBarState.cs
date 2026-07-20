using System.Windows.Media;
using LiteShot.App.Annotation;

namespace LiteShot.App.Overlay;

internal readonly record struct ContextPropertyBarState(
    AnnotationTool ActiveTool,
    bool IsVisible,
    bool ShowLineWidth,
    bool ShowColor,
    bool ShowFontSize,
    bool ShowFixedMosaicBlockSize,
    Color Color,
    double LineWidth,
    double FontSize,
    int MosaicBlockSize)
{
    public static readonly IReadOnlyList<double> LineWidths = [1, 3, 5, 8];

    public static readonly IReadOnlyList<double> FontSizes = [16, 20, 24, 32];

    public static ContextPropertyBarState FromSession(ScreenshotSession session)
    {
        var tool = session.Tool;
        var showLineWidth = tool is AnnotationTool.Rectangle
            or AnnotationTool.Arrow
            or AnnotationTool.Pen;
        var showColor = showLineWidth || tool == AnnotationTool.Text;
        var showFontSize = tool == AnnotationTool.Text;
        var showFixedMosaicBlockSize = tool == AnnotationTool.Mosaic;
        return new ContextPropertyBarState(
            tool,
            showLineWidth || showColor || showFontSize || showFixedMosaicBlockSize,
            showLineWidth,
            showColor,
            showFontSize,
            showFixedMosaicBlockSize,
            session.Style.Color,
            session.Style.LineWidth,
            session.Style.FontSize,
            AnnotationRenderer.MosaicBlockSize);
    }

    public bool IsLineWidthSelected(double candidate)
    {
        return Math.Abs(LineWidth - candidate) < 0.01;
    }

    public bool IsFontSizeSelected(double candidate)
    {
        return Math.Abs(FontSize - candidate) < 0.01;
    }

    public bool IsColorSelected(Color candidate)
    {
        return Color == candidate;
    }
}

internal static class ContextPropertyCommandRouter
{
    public static bool SetLineWidth(ScreenshotSession session, double lineWidth)
    {
        var state = ContextPropertyBarState.FromSession(session);
        if (!state.ShowLineWidth || !ContextPropertyBarState.LineWidths.Contains(lineWidth))
        {
            return false;
        }

        session.Style.LineWidth = lineWidth;
        return true;
    }

    public static bool SetColor(ScreenshotSession session, Color color)
    {
        if (!ContextPropertyBarState.FromSession(session).ShowColor)
        {
            return false;
        }

        session.Style.Color = color;
        return true;
    }

    public static bool SetFontSize(ScreenshotSession session, double fontSize)
    {
        var state = ContextPropertyBarState.FromSession(session);
        if (!state.ShowFontSize || !ContextPropertyBarState.FontSizes.Contains(fontSize))
        {
            return false;
        }

        session.Style.FontSize = fontSize;
        return true;
    }
}
