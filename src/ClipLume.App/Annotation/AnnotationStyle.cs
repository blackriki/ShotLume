using System.Windows.Media;

namespace ClipLume.App.Annotation;

public sealed class AnnotationStyle
{
    public Color Color { get; set; } = Color.FromRgb(229, 57, 53);

    public double LineWidth { get; set; } = 3;

    public double FontSize { get; set; } = 24;

    public AnnotationStyle Clone()
    {
        return new AnnotationStyle
        {
            Color = Color,
            LineWidth = LineWidth,
            FontSize = FontSize
        };
    }
}
