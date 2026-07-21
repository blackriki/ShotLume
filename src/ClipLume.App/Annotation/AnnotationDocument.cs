namespace ClipLume.App.Annotation;

public sealed class AnnotationDocument
{
    private readonly List<AnnotationItem> _items = [];

    public IReadOnlyList<AnnotationItem> Items => _items;

    public void Add(AnnotationItem item)
    {
        _items.Add(item);
    }

    public bool Remove(Guid id)
    {
        var index = _items.FindIndex(item => item.Id == id);
        if (index < 0)
        {
            return false;
        }

        _items.RemoveAt(index);
        return true;
    }

    public AnnotationDocument Clone()
    {
        var clone = new AnnotationDocument();
        foreach (var item in _items)
        {
            clone.Add(CloneItem(item));
        }

        return clone;
    }

    private static AnnotationItem CloneItem(AnnotationItem item)
    {
        return item switch
        {
            RectangleAnnotation rectangle => new RectangleAnnotation(rectangle.Rect, rectangle.Style),
            ArrowAnnotation arrow => new ArrowAnnotation(arrow.Start, arrow.End, arrow.Style),
            PenAnnotation pen => new PenAnnotation(pen.Points, pen.Style),
            TextAnnotation text => new TextAnnotation(text.Origin, text.Text, text.Style),
            MosaicAnnotation mosaic => new MosaicAnnotation(mosaic.Rect, mosaic.Style),
            _ => throw new NotSupportedException(item.GetType().Name)
        };
    }
}
