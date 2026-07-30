namespace ShotLume.App.Overlay;

internal readonly record struct CaptureDoubleClickContext(
    bool IsInsideSelection,
    bool IsUiInput,
    bool IsResizeHandle,
    bool HasPointerInteraction,
    bool HasActiveTextEditor);

internal static class CaptureDoubleClickCompletion
{
    public static bool CanComplete(
        ScreenshotSession session,
        CaptureDoubleClickContext context)
    {
        return session.CanCompleteFromDoubleClick
            && context.IsInsideSelection
            && !context.IsUiInput
            && !context.IsResizeHandle
            && !context.HasPointerInteraction
            && !context.HasActiveTextEditor;
    }

    public static bool TryComplete(
        ScreenshotSession session,
        CaptureDoubleClickContext context,
        Action clearTransientInput)
    {
        if (!CanComplete(session, context))
        {
            return false;
        }

        clearTransientInput();
        return session.Complete();
    }
}

internal sealed class CaptureDoubleClickCommitGate
{
    private CaptureDoubleClickContext? _pendingContext;

    public bool IsPending => _pendingContext is not null;

    public bool TryArm(
        ScreenshotSession session,
        CaptureDoubleClickContext context)
    {
        if (!CaptureDoubleClickCompletion.CanComplete(session, context))
        {
            return false;
        }

        _pendingContext = context;
        return true;
    }

    public bool TryCommit(
        ScreenshotSession session,
        Action clearTransientInput)
    {
        if (_pendingContext is not { } context)
        {
            return false;
        }

        _pendingContext = null;
        return CaptureDoubleClickCompletion.TryComplete(
            session,
            context,
            clearTransientInput);
    }

    public void Reset()
    {
        _pendingContext = null;
    }
}
