using FileTray.Models;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using System.IO;

namespace FileTray.Services;

public class VirtualFolderInitializer : IVirtualFolderInitializer
{
    private readonly ISymbolicLinkService _symbolicLinkService;
    private readonly ITrayManager _trayManager;
    private readonly IPersistenceService _persistenceService;
    private readonly string _shellSyncPath;
    private readonly ILogger<VirtualFolderInitializer> _logger;

    public VirtualFolderInitializer(
        ISymbolicLinkService symbolicLinkService,
        ITrayManager trayManager,
        IPersistenceService persistenceService,
        IOptions<AppSettings> settings,
        ILogger<VirtualFolderInitializer> logger)
    {
        _symbolicLinkService = symbolicLinkService;
        _trayManager = trayManager;
        _persistenceService = persistenceService;
        _shellSyncPath = Environment.ExpandEnvironmentVariables(settings.Value.ShellSyncPath);
        _logger = logger;
    }

    public async Task InitializeAsync()
    {
        try
        {
            // 1. 创建虚拟文件夹目录
            if (!Directory.Exists(_shellSyncPath))
            {
                Directory.CreateDirectory(_shellSyncPath);
                _logger.LogInformation("Created virtual folder: {Path}", _shellSyncPath);
            }

            // 2. 清理孤立链接
            await _symbolicLinkService.CleanupOrphanedLinksAsync(_shellSyncPath);
            _logger.LogDebug("Cleaned orphaned links in virtual folder");

            // 3. 为缺失符号链接的有效 TrayItem 重建链接
            var items = _trayManager.GetAllItems();
            bool hasChanges = false;
            foreach (var item in items)
            {
                if (!item.IsValid)
                {
                    continue;
                }

                if (!File.Exists(item.OriginalPath) && !Directory.Exists(item.OriginalPath))
                {
                    continue;
                }

                // 检查符号链接是否存在
                var needRebuild = string.IsNullOrEmpty(item.SymlinkPath)
                                  || (!File.Exists(item.SymlinkPath) && !Directory.Exists(item.SymlinkPath));

                if (needRebuild)
                {
                    var newSymlink = _symbolicLinkService.CreateSymbolicLinkWithConflict(item.OriginalPath, _shellSyncPath);
                    item.SymlinkPath = newSymlink;
                    hasChanges = true;
                    _logger.LogDebug("Rebuilt symlink for {Original}: {Symlink}", item.OriginalPath, newSymlink);
                }
            }

            // 4. 持久化重建的符号链接路径
            if (hasChanges)
            {
                await _persistenceService.SaveAsync(items.ToList());
                _logger.LogDebug("Persisted rebuilt symlink paths");
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to initialize virtual folder: {Path}", _shellSyncPath);
        }
    }
}
