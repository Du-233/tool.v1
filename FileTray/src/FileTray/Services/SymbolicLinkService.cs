
using Microsoft.Extensions.Logging;
using System.IO;

namespace FileTray.Services;

public class SymbolicLinkService : ISymbolicLinkService
{
    private readonly ILogger<SymbolicLinkService> _logger;

    public SymbolicLinkService(ILogger<SymbolicLinkService> logger)
    {
        _logger = logger;
    }

    public bool CreateSymbolicLink(string sourcePath, string symlinkPath)
    {
        try
        {
            if (File.Exists(symlinkPath) || Directory.Exists(symlinkPath))
            {
                return false;
            }

            var directory = Path.GetDirectoryName(symlinkPath);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                Directory.CreateDirectory(directory);
            }

            if (Directory.Exists(sourcePath))
            {
                System.IO.Directory.CreateSymbolicLink(symlinkPath, sourcePath);
            }
            else
            {
                File.CreateSymbolicLink(symlinkPath, sourcePath);
            }

            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create symbolic link: {Source} -> {Target}", sourcePath, symlinkPath);
            return false;
        }
    }

    public string? CreateSymbolicLinkWithConflict(string sourcePath, string targetDir)
    {
        try
        {
            if (!Directory.Exists(targetDir))
            {
                Directory.CreateDirectory(targetDir);
            }

            var fileName = Path.GetFileName(sourcePath);
            var baseName = Path.GetFileNameWithoutExtension(fileName);
            var extension = Path.GetExtension(fileName);
            var symlinkPath = Path.Combine(targetDir, fileName);
            int counter = 1;

            while (File.Exists(symlinkPath) || Directory.Exists(symlinkPath))
            {
                var newName = $"{baseName} ({counter}){extension}";
                symlinkPath = Path.Combine(targetDir, newName);
                counter++;
            }

            if (CreateSymbolicLink(sourcePath, symlinkPath))
            {
                return symlinkPath;
            }
            return null;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to create symbolic link with conflict: {Source} -> {Dir}", sourcePath, targetDir);
            return null;
        }
    }

    public bool DeleteSymbolicLink(string symlinkPath)
    {
        try
        {
            if (IsSymbolicLink(symlinkPath))
            {
                if (Directory.Exists(symlinkPath))
                {
                    Directory.Delete(symlinkPath);
                }
                else if (File.Exists(symlinkPath))
                {
                    File.Delete(symlinkPath);
                }
                return true;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to delete symbolic link: {Path}", symlinkPath);
        }

        return false;
    }

    public string? ResolveSymbolicLink(string symlinkPath)
    {
        try
        {
            if (File.Exists(symlinkPath))
            {
                var info = new FileInfo(symlinkPath);
                return info.LinkTarget;
            }
            else if (Directory.Exists(symlinkPath))
            {
                var info = new DirectoryInfo(symlinkPath);
                return info.LinkTarget;
            }
        }
        catch
        {
        }

        return null;
    }

    public bool IsSymbolicLink(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
            }
            else if (Directory.Exists(path))
            {
                return File.GetAttributes(path).HasFlag(FileAttributes.ReparsePoint);
            }
        }
        catch
        {
        }

        return false;
    }

    public Task SyncToShellFolderAsync(List<string> filePaths, string shellFolderPath)
    {
        try
        {
            if (!Directory.Exists(shellFolderPath))
            {
                Directory.CreateDirectory(shellFolderPath);
            }

            foreach (var filePath in filePaths)
            {
                var fileName = Path.GetFileName(filePath);
                var symlinkPath = Path.Combine(shellFolderPath, fileName);

                if (File.Exists(filePath) || Directory.Exists(filePath))
                {
                    CreateSymbolicLink(filePath, symlinkPath);
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to sync to shell folder: {Path}", shellFolderPath);
        }

        return Task.CompletedTask;
    }

    public Task CleanupOrphanedLinksAsync(string shellFolderPath)
    {
        try
        {
            if (!Directory.Exists(shellFolderPath))
            {
                return Task.CompletedTask;
            }

            var files = Directory.GetFiles(shellFolderPath);
            var directories = Directory.GetDirectories(shellFolderPath);

            foreach (var file in files)
            {
                if (IsSymbolicLink(file))
                {
                    var target = ResolveSymbolicLink(file);
                    if (string.IsNullOrEmpty(target) || !File.Exists(target))
                    {
                        DeleteSymbolicLink(file);
                    }
                }
            }

            foreach (var dir in directories)
            {
                if (IsSymbolicLink(dir))
                {
                    var target = ResolveSymbolicLink(dir);
                    if (string.IsNullOrEmpty(target) || !Directory.Exists(target))
                    {
                        DeleteSymbolicLink(dir);
                    }
                }
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to cleanup orphaned links in: {Path}", shellFolderPath);
        }

        return Task.CompletedTask;
    }
}
