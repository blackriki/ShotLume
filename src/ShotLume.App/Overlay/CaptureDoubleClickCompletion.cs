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
