namespace ClipLume.App.Input;

internal interface IHotKeyUpdate : IDisposable
{
    bool Commit();

    bool Rollback();
}
