
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FileTray.Models;
using FileTray.Services;
using Microsoft.Extensions.Options;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Windows;

namespace FileTray.ViewModels;

public enum ViewMode
{
    Grid,
    List
}

public partial class MainViewModel : ObservableObject
{
    private readonly ITrayManager _trayManager;
    private readonly IIntakeService _intakeService;
    private readonly IUndoService _undoService;
    private readonly FileSystemWatcherService _fileWatcherService;
    private readonly IVirtualFolderWatcherService _folderWatcherService;
    private readonly ISymbolicLinkService _symbolicLinkService;
    private readonly IFileDialogRedirectorService _fileDialogRedirectorService;
    private readonly string _shellSyncPath;

    [ObservableProperty]
    private ObservableCollection<TrayItemViewModel> _items = new();

    [ObservableProperty]
    private bool _hasItems;

    [ObservableProperty]
    private int _itemCount;

    [ObservableProperty]
    private bool _canUndo;

    [ObservableProperty]
    private ViewMode _currentViewMode = ViewMode.Grid;

    [ObservableProperty]
    private bool _isFileDialogRedirectActive = true;

    public MainViewModel(ITrayManager trayManager, IIntakeService intakeService, IUndoService undoService,
                        FileSystemWatcherService fileWatcherService,
                        IOptions<AppSettings> settings,
                        IVirtualFolderWatcherService folderWatcherService, ISymbolicLinkService symbolicLinkService,
                        IFileDialogRedirectorService fileDialogRedirectorService)
    {
        _trayManager = trayManager;
        _intakeService = intakeService;
        _undoService = undoService;
        _fileWatcherService = fileWatcherService;
        _folderWatcherService = folderWatcherService;
        _symbolicLinkService = symbolicLinkService;
        _fileDialogRedirectorService = fileDialogRedirectorService;
        _shellSyncPath = Environment.ExpandEnvironmentVariables(settings.Value.ShellSyncPath);

        _fileWatcherService.FileInvalidated += OnFileInvalidated;
        _folderWatcherService.FileCreated += OnFolderFileCreated;
        _folderWatcherService.FileDeleted += OnFolderFileDeleted;
        _folderWatcherService.FileRenamed += OnFolderFileRenamed;
    }

    public void Initialize()
    {
        foreach (var item in _trayManager.GetAllItems())
        {
            _fileWatcherService.ValidateItem(item);
            var viewModel = new TrayItemViewModel(item);
            Items.Add(viewModel);
            _fileWatcherService.WatchItem(item);
        }
        UpdateStats();
    }

    [RelayCommand]
    public void ToggleView()
    {
        CurrentViewMode = CurrentViewMode == ViewMode.Grid ? ViewMode.List : ViewMode.Grid;
    }

    [RelayCommand]
    public void ToggleFileDialogRedirect()
    {
        if (IsFileDialogRedirectActive)
        {
            _fileDialogRedirectorService.Stop();
            IsFileDialogRedirectActive = false;
        }
        else
        {
            _fileDialogRedirectorService.Start();
            IsFileDialogRedirectActive = true;
        }
    }

    [RelayCommand]
    public async Task ImportFilesAsync()
    {
        var paths = _intakeService.ShowImportFileDialog();
        if (paths != null && paths.Any())
        {
            await AddItems(paths);
        }
    }

    [RelayCommand]
    public async Task ImportFolderAsync()
    {
        var paths = _intakeService.ShowImportFolderDialog();
        if (paths != null && paths.Any())
        {
            await AddItems(paths);
        }
    }

    [RelayCommand]
    public async Task ClearAllAsync()
    {
        if (!HasItems) return;

        var result = System.Windows.MessageBox.Show("确定要清空暂存箱吗？此操作可撤销。", "确认清空",
            MessageBoxButton.OKCancel, MessageBoxImage.Question);

        if (result == MessageBoxResult.OK)
        {
            await _trayManager.ClearAllAsync();
            foreach (var item in Items)
            {
                _fileWatcherService.UnwatchItem(item.Id);
            }
            Items.Clear();
            UpdateStats();
        }
    }

    [RelayCommand]
    public async Task AddItemsFromClipboardAsync()
    {
        var paths = _intakeService.ParseClipboardFiles();
        if (paths.Any())
        {
            await AddItems(paths);
        }
    }

    public async Task AddItems(List<string> paths)
    {
        var result = await _trayManager.AddItemsAsync(paths);
        if (!result.Success)
        {
            System.Windows.MessageBox.Show(result.ErrorMessage, "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        if (result.Value != null)
        {
            foreach (var item in result.Value)
            {
                var viewModel = new TrayItemViewModel(item);
                Items.Add(viewModel);
                _fileWatcherService.WatchItem(item);
            }
            UpdateStats();
        }
    }

    [RelayCommand]
    public void OpenItem(TrayItemViewModel item)
    {
        if (!item.IsValid)
        {
            System.Windows.MessageBox.Show("文件已被移动或删除，建议从暂存箱移除", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo(item.OriginalPath) { UseShellExecute = true });
        }
        catch
        {
            System.Windows.MessageBox.Show("无法打开文件", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    public void LocateInExplorer(TrayItemViewModel item)
    {
        if (!item.IsValid)
        {
            System.Windows.MessageBox.Show("文件已被移动或删除，无法定位", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{item.OriginalPath}\"") { UseShellExecute = true });
        }
        catch
        {
            System.Windows.MessageBox.Show("无法在资源管理器中定位", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    [RelayCommand]
    public async Task RemoveItemsAsync()
    {
        var selectedItems = Items.Where(i => i.IsSelected).ToList();
        if (!selectedItems.Any()) return;

        var ids = selectedItems.Select(i => i.Id).ToList();
        await _trayManager.RemoveItemsAsync(ids);

        foreach (var item in selectedItems)
        {
            _fileWatcherService.UnwatchItem(item.Id);
            Items.Remove(item);
        }
        UpdateStats();
    }

    [RelayCommand]
    public async Task RemoveItemAsync(TrayItemViewModel item)
    {
        _fileWatcherService.UnwatchItem(item.Id);
        await _trayManager.RemoveItemsAsync(new[] { item.Id });
        Items.Remove(item);
        UpdateStats();
    }

    [RelayCommand]
    public async Task UndoAsync()
    {
        var result = await _trayManager.UndoAsync();
        if (result.Success && result.Value.HasValue)
        {
            foreach (var item in Items)
            {
                _fileWatcherService.UnwatchItem(item.Id);
            }
            Items.Clear();
            foreach (var item in _trayManager.GetAllItems())
            {
                _fileWatcherService.ValidateItem(item);
                Items.Add(new TrayItemViewModel(item));
                _fileWatcherService.WatchItem(item);
            }
            UpdateStats();
        }
    }

    [RelayCommand]
    public void SelectAll()
    {
        foreach (var item in Items)
        {
            item.IsSelected = true;
        }
    }

    [RelayCommand]
    public void DeselectAll()
    {
        foreach (var item in Items)
        {
            item.IsSelected = false;
        }
    }

    [RelayCommand]
    public void CopySelectedToClipboard()
    {
        var selectedItems = Items.Where(i => i.IsValid && i.IsSelected).ToList();
        if (!selectedItems.Any())
        {
            selectedItems = Items.Where(i => i.IsValid).Take(1).ToList();
        }

        if (selectedItems.Any())
        {
            var paths = selectedItems.Select(i => i.OriginalPath).ToArray();
            var data = new System.Windows.DataObject();
            data.SetData(System.Windows.DataFormats.FileDrop, paths);
            System.Windows.Clipboard.SetDataObject(data, true);
        }
    }

    [RelayCommand]
    public void OpenVirtualFolder()
    {
        try
        {
            if (!Directory.Exists(_shellSyncPath))
            {
                Directory.CreateDirectory(_shellSyncPath);
            }
            Process.Start(new ProcessStartInfo("explorer.exe", _shellSyncPath) { UseShellExecute = true });
        }
        catch
        {
            System.Windows.MessageBox.Show("无法打开虚拟文件夹", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public List<string> GetSelectedPaths()
    {
        return Items.Where(i => i.IsSelected).Select(i => i.OriginalPath).ToList();
    }

    public List<string> GetAllValidPaths()
    {
        return Items.Where(i => i.IsValid).Select(i => i.OriginalPath).ToList();
    }

    private void OnFileInvalidated(TrayItem item)
    {
        System.Windows.Application.Current.Dispatcher.InvokeAsync(() =>
        {
            var viewModel = Items.FirstOrDefault(i => i.Id == item.Id);
            if (viewModel != null)
            {
                viewModel.UpdateValidity(false);
            }
        });
    }

    private async void OnFolderFileCreated(object? sender, FileSystemEventArgs e)
    {
        // 检查是否已存在该 SymlinkPath 的项（避免自身操作触发循环）
        var existingItems = _trayManager.GetAllItems();
        if (existingItems.Any(item => !string.IsNullOrEmpty(item.SymlinkPath) &&
            item.SymlinkPath.Equals(e.FullPath, StringComparison.OrdinalIgnoreCase)))
        {
            return; // 已存在的符号链接，跳过
        }

        // 解析符号链接获取原始路径
        string originalPath = e.FullPath;
        if (_symbolicLinkService.IsSymbolicLink(e.FullPath))
        {
            var resolved = _symbolicLinkService.ResolveSymbolicLink(e.FullPath);
            if (!string.IsNullOrEmpty(resolved))
            {
                originalPath = resolved;
            }
        }

        // 检查原始路径是否已在暂存箱中
        if (existingItems.Any(item => item.OriginalPath.Equals(originalPath, StringComparison.OrdinalIgnoreCase)))
        {
            return; // 原始文件已存在，跳过
        }

        // 添加到暂存箱
        await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
        {
            await AddItems(new List<string> { originalPath });
        });
    }

    private async void OnFolderFileDeleted(object? sender, FileSystemEventArgs e)
    {
        await System.Windows.Application.Current.Dispatcher.InvokeAsync(async () =>
        {
            var itemToRemove = Items.FirstOrDefault(i =>
            {
                var trayItem = _trayManager.GetAllItems().FirstOrDefault(t => t.Id == i.Id);
                return trayItem != null && !string.IsNullOrEmpty(trayItem.SymlinkPath) &&
                       trayItem.SymlinkPath.Equals(e.FullPath, StringComparison.OrdinalIgnoreCase);
            });

            if (itemToRemove != null)
            {
                await RemoveItemAsync(itemToRemove);
            }
        });
    }

    private void OnFolderFileRenamed(object? sender, RenamedEventArgs e)
    {
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            var trayItem = _trayManager.GetAllItems().FirstOrDefault(t =>
                !string.IsNullOrEmpty(t.SymlinkPath) &&
                t.SymlinkPath.Equals(e.OldFullPath, StringComparison.OrdinalIgnoreCase));

            if (trayItem != null)
            {
                trayItem.SymlinkPath = e.FullPath;
                trayItem.DisplayName = Path.GetFileName(e.FullPath);

                var viewModel = Items.FirstOrDefault(i => i.Id == trayItem.Id);
                if (viewModel != null)
                {
                    viewModel.DisplayName = Path.GetFileName(e.FullPath);
                }
            }
        });
    }

    private void UpdateStats()
    {
        HasItems = Items.Count > 0;
        ItemCount = Items.Count;
        CanUndo = _undoService.CanUndo();
    }
}
