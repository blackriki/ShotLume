using System.Windows;
using ShotLume.App.Geometry;

namespace ShotLume.App.Annotation;

public abstract class AnnotationItem
{
    protected AnnotationItem(AnnotationStyle style)
    {
        Style = style.Clone();
    }

    public Guid Id { get; } = Guid.NewGuid();

    public AnnotationStyle Style { get; }
}

public sealed class RectangleAnnotation : AnnotationItem
{
    public RectangleAnnotation(PhysicalRect rect, AnnotationStyle style) : base(style)
    {
        Rect = rect;
    }

    public PhysicalRect Rect { get; set; }
}

public sealed class ArrowAnnotation : AnnotationItem
{
    public ArrowAnnotation(Point start, Point end, AnnotationStyle style) : base(style)
    {
        Start = start;
        End = end;
    }

    public Point Start { get; set; }

    public Point End { get; set; }
}

public sealed class PenAnnotation : AnnotationItem
{
    public PenAnnotation(IReadOnlyList<Point> points, AnnotationStyle style) : base(style)
    {
        Points = points.ToList();
    }

    public List<Point> Points { get; }
}

public sealed class TextAnnotation : AnnotationItem
{
    public TextAnnotation(Point origin, string text, AnnotationStyle style) : base(style)
    {
        Origin = origin;
        Text = text;
    }

    public Point Origin { get; set; }

    public string Text { get; set; }
}

public sealed class MosaicAnnotation : AnnotationItem
{
    public MosaicAnnotation(PhysicalRect rect, AnnotationStyle style) : base(style)
    {
        Rect = rect;
    }

    public PhysicalRect Rect { get; set; }
}
