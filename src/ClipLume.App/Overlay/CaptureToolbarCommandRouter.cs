namespace ClipLume.App.Overlay;

internal enum CaptureToolbarCommand
{
    Delete,
    Undo,
    Redo,
    Save,
    Cancel,
    Complete
}

internal static class CaptureToolbarCommandRouter
{
    public static void Execute(
        CaptureToolbarCommand command,
        ScreenshotSession session,
        Action save)
    {
        switch (command)
        {
            case CaptureToolbarCommand.Delete:
                session.DeleteSelected();
                break;
            case CaptureToolbarCommand.Undo:
                session.Undo();
                break;
            case CaptureToolbarCommand.Redo:
                session.Redo();
                break;
            case CaptureToolbarCommand.Save:
                save();
                break;
            case CaptureToolbarCommand.Cancel:
                session.Cancel();
                break;
            case CaptureToolbarCommand.Complete:
                session.Complete();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(command), command, null);
        }
    }
}
