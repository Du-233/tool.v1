using Microsoft.Extensions.Logging;
using System.IO;

namespace FileTray.Services;

public class VirtualFolderWatcherService : IVirtualFolderWatcherService
{
    private readonly ILogger<VirtualFolderWatcherService> _logger;
    private FileSystemWatcher? _watcher;
    private readonly object _lock = new();

    public event FileSystemEventHandler? FileCreated;
    public event FileSystemEventHandler? FileDeleted;
    public event RenamedEventHandler? FileRenamed;

    public VirtualFolderWatcherService(ILogger<VirtualFolderWatcherService> logger)
    {
        _logger = logger;
    }

    public void StartWatching(string folderPath)
    {
        lock (_lock)
        {
            StopWatching();

            if (!Directory.Exists(folderPath))
            {
                Directory.CreateDirectory(folderPath);
            }

            _watcher = new FileSystemWatcher(folderPath)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                EnableRaisingEvents = true
            };

            _watcher.Created += (s, e) => OnFileCreated(e);
            _watcher.Deleted += (s, e) => OnFileDeleted(e);
            _watcher.Renamed += (s, e) => OnFileRenamed(e);

            _watcher.Error += (s, e) =>
            {
                _logger.LogError(e.GetException(), "File system watcher error in {Path}", folderPath);
            };

            _logger.LogInformation("Started watching virtual folder: {Path}", folderPath);
        }
    }

    public void StopWatching()
    {
        lock (_lock)
        {
            if (_watcher != null)
            {
                _watcher.EnableRaisingEvents = false;
                _watcher.Dispose();
                _watcher = null;
                _logger.LogInformation("Stopped watching virtual folder");
            }
        }
    }

    protected virtual void OnFileCreated(FileSystemEventArgs e) => FileCreated?.Invoke(this, e);
    protected virtual void OnFileDeleted(FileSystemEventArgs e) => FileDeleted?.Invoke(this, e);
    protected virtual void OnFileRenamed(RenamedEventArgs e) => FileRenamed?.Invoke(this, e);
}
