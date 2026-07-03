
using FileTray.Models;
using FileTray.ViewModels;
using System.IO;

namespace FileTray.Services;

public class FileSystemWatcherService : IDisposable
{
    private readonly Dictionary<string, FileSystemWatcher> _watchers = new();
    private readonly IPersistenceService _persistenceService;
    private readonly object _lock = new();

    public event Action<TrayItem>? FileInvalidated;

    public FileSystemWatcherService(IPersistenceService persistenceService)
    {
        _persistenceService = persistenceService;
    }

    public void WatchItem(TrayItem item)
    {
        if (!item.IsValid) return;

        var directory = item.ItemType == TrayItemType.Directory
            ? item.OriginalPath
            : Path.GetDirectoryName(item.OriginalPath);

        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            item.IsValid = false;
            FileInvalidated?.Invoke(item);
            return;
        }

        lock (_lock)
        {
            var watcher = new FileSystemWatcher(directory)
            {
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                IncludeSubdirectories = false,
                SynchronizingObject = null // 使用线程池触发事件
            };

            watcher.Deleted += (_, e) => HandleFileChange(item, e.FullPath);
            watcher.Renamed += (_, e) => HandleFileRename(item, e.OldFullPath, e.FullPath);

            _watchers[item.Id] = watcher;
            watcher.EnableRaisingEvents = true;
        }
    }

    public void UnwatchItem(string itemId)
    {
        lock (_lock)
        {
            if (_watchers.TryGetValue(itemId, out var watcher))
            {
                watcher.Dispose();
                _watchers.Remove(itemId);
            }
        }
    }

    public void UnwatchAll()
    {
        lock (_lock)
        {
            foreach (var watcher in _watchers.Values)
            {
                watcher.Dispose();
            }
            _watchers.Clear();
        }
    }

    public bool ValidateItem(TrayItem item)
    {
        var isValid = item.ItemType switch
        {
            TrayItemType.File => File.Exists(item.OriginalPath),
            TrayItemType.Directory => Directory.Exists(item.OriginalPath),
            _ => false
        };

        if (item.IsValid && !isValid)
        {
            item.IsValid = false;
            FileInvalidated?.Invoke(item);
        }

        return isValid;
    }

    public void ValidateAllItems(List<TrayItem> items)
    {
        foreach (var item in items)
        {
            ValidateItem(item);
        }
    }

    private void HandleFileChange(TrayItem item, string changedPath)
    {
        if (string.Equals(item.OriginalPath, changedPath, StringComparison.OrdinalIgnoreCase))
        {
            item.IsValid = false;
            FileInvalidated?.Invoke(item);
        }
    }

    private void HandleFileRename(TrayItem item, string oldPath, string newPath)
    {
        if (string.Equals(item.OriginalPath, oldPath, StringComparison.OrdinalIgnoreCase))
        {
            item.IsValid = false;
            FileInvalidated?.Invoke(item);
        }
    }

    public void Dispose()
    {
        UnwatchAll();
        GC.SuppressFinalize(this);
    }
}
