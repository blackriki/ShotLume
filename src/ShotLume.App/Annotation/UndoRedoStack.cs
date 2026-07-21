namespace ShotLume.App.Annotation;

public sealed class UndoRedoStack
{
    private readonly Stack<AnnotationDocument> _undo = [];
    private readonly Stack<AnnotationDocument> _redo = [];

    public bool CanUndo => _undo.Count > 0;

    public bool CanRedo => _redo.Count > 0;

    public void Push(AnnotationDocument document)
    {
        _undo.Push(document.Clone());
        _redo.Clear();
    }

    public AnnotationDocument Undo(AnnotationDocument current)
    {
        if (!CanUndo)
        {
            return current;
        }

        _redo.Push(current.Clone());
        return _undo.Pop();
    }

    public AnnotationDocument Redo(AnnotationDocument current)
    {
        if (!CanRedo)
        {
            return current;
        }

        _undo.Push(current.Clone());
        return _redo.Pop();
    }
}
