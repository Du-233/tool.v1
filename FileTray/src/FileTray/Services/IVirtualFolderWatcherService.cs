using System.IO;

namespace FileTray.Services;

public interface IVirtualFolderWatcherService
{
    event FileSystemEventHandler? FileCreated;
    event FileSystemEventHandler? FileDeleted;
    event RenamedEventHandler? FileRenamed;

    void StartWatching(string folderPath);
    void StopWatching();
}
