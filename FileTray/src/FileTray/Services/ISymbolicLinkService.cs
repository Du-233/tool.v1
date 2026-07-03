
namespace FileTray.Services;

public interface ISymbolicLinkService
{
    bool CreateSymbolicLink(string sourcePath, string symlinkPath);

    string? CreateSymbolicLinkWithConflict(string sourcePath, string targetDir);

    bool DeleteSymbolicLink(string symlinkPath);

    string? ResolveSymbolicLink(string symlinkPath);

    bool IsSymbolicLink(string path);

    Task SyncToShellFolderAsync(List<string> filePaths, string shellFolderPath);

    Task CleanupOrphanedLinksAsync(string shellFolderPath);
}
