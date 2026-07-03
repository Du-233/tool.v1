
using Microsoft.Win32;
using System.IO;

namespace FileTray.Services;

public class KnownFolderService : IKnownFolderService
{
    private const string ShellFolderKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Shell Folders";

    private readonly Dictionary<KnownFolderType, string> _folderMap = new()
    {
        { KnownFolderType.Desktop, "Desktop" },
        { KnownFolderType.Documents, "Personal" },
        { KnownFolderType.Downloads, "{374DE290-123F-4565-9164-39C4925E467B}" },
        { KnownFolderType.Pictures, "My Pictures" },
        { KnownFolderType.Music, "My Music" },
        { KnownFolderType.Videos, "My Video" },
        { KnownFolderType.Favorites, "Favorites" },
        { KnownFolderType.Contacts, "{56784854-C6CB-462B-8169-88E350ACB882}" },
        { KnownFolderType.SavedGames, "{4C5C32FF-BB9D-43B0-B5B4-2D72E54EAAA4}" }
    };

    public string? GetKnownFolderPath(string folderId)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(ShellFolderKey);
            if (key != null)
            {
                return key.GetValue(folderId) as string;
            }
        }
        catch
        {
        }

        return null;
    }

    public string? GetKnownFolderPath(KnownFolderType folderType)
    {
        if (_folderMap.TryGetValue(folderType, out var folderId))
        {
            return GetKnownFolderPath(folderId);
        }
        return null;
    }

    public bool IsKnownFolder(string path, out KnownFolderType? folderType)
    {
        folderType = null;

        try
        {
            var normalizedPath = Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);

            foreach (var (type, folderId) in _folderMap)
            {
                var knownPath = GetKnownFolderPath(folderId);
                if (!string.IsNullOrEmpty(knownPath))
                {
                    var normalizedKnownPath = Path.GetFullPath(knownPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (string.Equals(normalizedPath, normalizedKnownPath, StringComparison.OrdinalIgnoreCase))
                    {
                        folderType = type;
                        return true;
                    }
                }
            }
        }
        catch
        {
        }

        return false;
    }

    public Dictionary<string, string> GetAllKnownFolders()
    {
        var result = new Dictionary<string, string>();

        foreach (var (type, folderId) in _folderMap)
        {
            var path = GetKnownFolderPath(folderId);
            if (!string.IsNullOrEmpty(path))
            {
                result[type.ToString()] = path;
            }
        }

        return result;
    }
}
