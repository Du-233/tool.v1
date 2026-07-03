
using FileTray.Models;
using Microsoft.Extensions.Options;
using System.IO;

namespace FileTray.Services;

public class TrayManager : ITrayManager
{
    private readonly List<TrayItem> _items = new();
    private readonly HashSet<string> _selectedIds = new();
    private readonly object _lock = new();
    private readonly IPersistenceService _persistenceService;
    private readonly IUndoService _undoService;
    private readonly ISymbolicLinkService _symbolicLinkService;
    private readonly string _shellSyncPath;
    private readonly int _maxItems;

    public TrayManager(IPersistenceService persistenceService, IUndoService undoService,
                       ISymbolicLinkService symbolicLinkService, IOptions<AppSettings> settings)
    {
        _persistenceService = persistenceService;
        _undoService = undoService;
        _symbolicLinkService = symbolicLinkService;
        _maxItems = settings.Value.MaxItems;
        _shellSyncPath = Environment.ExpandEnvironmentVariables(settings.Value.ShellSyncPath);
    }

    public async Task InitializeAsync()
    {
        var persistedItems = await _persistenceService.LoadAsync();
        lock (_lock)
        {
            foreach (var item in persistedItems)
            {
                _items.Add(item);
            }
        }
    }

    public async Task<Result<List<TrayItem>>> AddItemsAsync(IEnumerable<string> paths)
    {
        var validPaths = paths.Where(p => !string.IsNullOrEmpty(p)).ToList();
        
        // 在 lock 内快速检查数量限制和获取已存在路径集合
        List<TrayItem> currentItemsSnapshot;
        HashSet<string> existingOriginalPaths;
        HashSet<string> existingSymlinkPaths;
        
        lock (_lock)
        {
            if (_items.Count + validPaths.Count > _maxItems)
            {
                return Result<List<TrayItem>>.Fail($"暂存箱已满（{_items.Count}/{_maxItems}），请先清理", ErrorCode.MaxItemsReached);
            }

            currentItemsSnapshot = _items.ToList();
            existingOriginalPaths = currentItemsSnapshot.Select(i => NormalizePath(i.OriginalPath)).ToHashSet(StringComparer.OrdinalIgnoreCase);
            existingSymlinkPaths = currentItemsSnapshot.Where(i => !string.IsNullOrEmpty(i.SymlinkPath))
                                             .Select(i => NormalizePath(i.SymlinkPath!))
                                             .ToHashSet(StringComparer.OrdinalIgnoreCase);
        }
        
        var newItems = new List<TrayItem>();
        var itemsToAdd = new List<TrayItem>();
        
        foreach (var path in validPaths)
        {
            // 规范化路径
            var normalizedPath = NormalizePath(path);
            
            // 如果是符号链接，先解析原始路径
            string originalPath = normalizedPath;
            if (_symbolicLinkService.IsSymbolicLink(normalizedPath))
            {
                var resolved = _symbolicLinkService.ResolveSymbolicLink(normalizedPath);
                if (!string.IsNullOrEmpty(resolved))
                {
                    originalPath = NormalizePath(resolved);
                }
            }
            
            // 跳过已存在的文件（按原始路径去重）
            if (existingOriginalPaths.Contains(originalPath))
            {
                continue;
            }
            
            // 跳过已存在的符号链接路径（防止符号链接本身被当作新文件添加）
            if (existingSymlinkPaths.Contains(normalizedPath))
            {
                continue;
            }
            
            if (File.Exists(originalPath) || Directory.Exists(originalPath))
            {
                var item = new TrayItem
                {
                    OriginalPath = originalPath,
                    DisplayName = Path.GetFileName(originalPath),
                    ItemType = Directory.Exists(path) ? TrayItemType.Directory : TrayItemType.File,
                    IsValid = true
                };
                
                // 创建符号链接到虚拟文件夹
                var symlinkPath = _symbolicLinkService.CreateSymbolicLinkWithConflict(item.OriginalPath, _shellSyncPath);
                item.SymlinkPath = symlinkPath;
                
                itemsToAdd.Add(item);
                // 将新添加的路径加入已存在集合，防止批量添加中的重复
                existingOriginalPaths.Add(originalPath);
                if (!string.IsNullOrEmpty(symlinkPath))
                {
                    existingSymlinkPaths.Add(NormalizePath(symlinkPath));
                }
            }
        }

        // 在 lock 内将新 items 添加到 _items 并记录 undo
        if (itemsToAdd.Any())
        {
            List<TrayItem> itemsToSave;
            lock (_lock)
            {
                foreach (var item in itemsToAdd)
                {
                    _items.Add(item);
                }
                newItems = itemsToAdd;
                
                _undoService.Record(new OperationRecord
                {
                    Type = OperationType.Intake,
                    AffectedItems = newItems.Select(i => CloneItem(i)).ToList()
                });
                itemsToSave = _items.ToList();
            }
            await _persistenceService.SaveAsync(itemsToSave);
        }

        return Result<List<TrayItem>>.Ok(newItems);
    }

    // 规范化路径：转为绝对路径、统一分隔符、去掉末尾分隔符、处理..\.
    private static string NormalizePath(string path)
    {
        if (string.IsNullOrEmpty(path)) return path;
        
        try
        {
            // 转为绝对路径
            if (!Path.IsPathRooted(path))
            {
                path = Path.GetFullPath(path);
            }
            
            // 统一使用反斜杠（Windows标准）
            path = path.Replace('/', '\\');
            
            // 去掉末尾的反斜杠（目录路径除外，但我们统一处理）
            path = path.TrimEnd('\\', ' ', '\t');
            
            // 使用 Path.GetFullPath 进一步规范化（解析 ..\. 等）
            path = Path.GetFullPath(path);
            
            return path;
        }
        catch
        {
            // 规范化失败时返回原始路径
            return path.Trim();
        }
    }

    public async Task<Result> RemoveItemsAsync(IEnumerable<string> itemIds)
    {
        List<TrayItem> removedItems;
        lock (_lock)
        {
            removedItems = _items.Where(i => itemIds.Contains(i.Id)).ToList();
        }
        
        if (removedItems.Any())
        {
            _undoService.Record(new OperationRecord
            {
                Type = OperationType.Delete,
                AffectedItems = removedItems.Select(i => CloneItem(i)).ToList()
            });

            foreach (var item in removedItems)
            {
                // 删除虚拟文件夹中的符号链接（失败不阻断）
                if (!string.IsNullOrEmpty(item.SymlinkPath))
                {
                    _symbolicLinkService.DeleteSymbolicLink(item.SymlinkPath);
                }
            }

            List<TrayItem> itemsToSave;
            lock (_lock)
            {
                foreach (var item in removedItems)
                {
                    _items.Remove(item);
                    _selectedIds.Remove(item.Id);
                }
                itemsToSave = _items.ToList();
            }
            await _persistenceService.SaveAsync(itemsToSave);
        }

        return Result.Ok();
    }

    public async Task<Result> ClearAllAsync()
    {
        List<TrayItem> itemsToClear;
        lock (_lock)
        {
            itemsToClear = _items.ToList();
        }

        if (itemsToClear.Any())
        {
            _undoService.Record(new OperationRecord
            {
                Type = OperationType.Clear,
                AffectedItems = itemsToClear.Select(i => CloneItem(i)).ToList()
            });

            // 清空虚拟文件夹中的所有符号链接
            foreach (var item in itemsToClear)
            {
                if (!string.IsNullOrEmpty(item.SymlinkPath))
                {
                    _symbolicLinkService.DeleteSymbolicLink(item.SymlinkPath);
                }
            }

            lock (_lock)
            {
                _items.Clear();
                _selectedIds.Clear();
            }

            await _persistenceService.SaveAsync(new List<TrayItem>());
        }

        return Result.Ok();
    }

    public async Task<Result<OperationType?>> UndoAsync()
    {
        var record = _undoService.Undo();
        if (record == null)
        {
            return Result<OperationType?>.Ok(null);
        }

        switch (record.Type)
        {
            case OperationType.Intake:
                List<TrayItem> itemsToRemove;
                lock (_lock)
                {
                    itemsToRemove = _items.Where(i => record.AffectedItems.Any(a => a.Id == i.Id)).ToList();
                }
                foreach (var item in itemsToRemove)
                {
                    if (!string.IsNullOrEmpty(item.SymlinkPath))
                    {
                        _symbolicLinkService.DeleteSymbolicLink(item.SymlinkPath);
                    }
                }
                lock (_lock)
                {
                    foreach (var item in itemsToRemove)
                    {
                        _items.Remove(item);
                    }
                }
                break;

            case OperationType.Delete:
                foreach (var item in record.AffectedItems)
                {
                    // 重建符号链接
                    var newSymlink = _symbolicLinkService.CreateSymbolicLinkWithConflict(item.OriginalPath, _shellSyncPath);
                    item.SymlinkPath = newSymlink;
                }
                lock (_lock)
                {
                    foreach (var item in record.AffectedItems)
                    {
                        _items.Add(item);
                    }
                }
                break;

            case OperationType.Clear:
                foreach (var item in record.AffectedItems)
                {
                    // 重建符号链接
                    var newSymlink = _symbolicLinkService.CreateSymbolicLinkWithConflict(item.OriginalPath, _shellSyncPath);
                    item.SymlinkPath = newSymlink;
                }
                lock (_lock)
                {
                    _items.AddRange(record.AffectedItems);
                }
                break;
        }

        List<TrayItem> itemsToSave;
        lock (_lock)
        {
            itemsToSave = _items.ToList();
        }
        await _persistenceService.SaveAsync(itemsToSave);
        return Result<OperationType?>.Ok(record.Type);
    }

    public IReadOnlyList<TrayItem> GetAllItems()
    {
        lock (_lock)
        {
            return _items.ToList().AsReadOnly();
        }
    }

    public IReadOnlyList<TrayItem> GetSelectedItems()
    {
        lock (_lock)
        {
            return _items.Where(i => _selectedIds.Contains(i.Id)).ToList().AsReadOnly();
        }
    }

    public void SetSelection(IEnumerable<string> itemIds)
    {
        lock (_lock)
        {
            _selectedIds.Clear();
            foreach (var id in itemIds)
            {
                if (_items.Any(i => i.Id == id))
                    _selectedIds.Add(id);
            }
        }
    }

    private TrayItem CloneItem(TrayItem item)
    {
        return new TrayItem
        {
            Id = item.Id,
            OriginalPath = item.OriginalPath,
            DisplayName = item.DisplayName,
            ItemType = item.ItemType,
            AddedAt = item.AddedAt,
            IsValid = item.IsValid,
            SymlinkPath = item.SymlinkPath
        };
    }
}
