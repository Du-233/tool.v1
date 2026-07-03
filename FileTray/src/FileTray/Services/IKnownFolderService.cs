
namespace FileTray.Services;

public interface IKnownFolderService
{
    string? GetKnownFolderPath(string folderId);

    string? GetKnownFolderPath(KnownFolderType folderType);

    bool IsKnownFolder(string path, out KnownFolderType? folderType);

    Dictionary<string, string> GetAllKnownFolders();
}

public enum KnownFolderType
{
    Desktop,
    Documents,
    Downloads,
    Pictures,
    Music,
    Videos,
    Favorites,
    Contacts,
    SavedGames,
    None
}
