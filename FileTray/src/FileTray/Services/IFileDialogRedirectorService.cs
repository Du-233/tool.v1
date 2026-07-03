namespace FileTray.Services;

public interface IFileDialogRedirectorService : IDisposable
{
    bool IsActive { get; }

    void Start();

    void Stop();

    event EventHandler<bool>? ActiveChanged;
}
