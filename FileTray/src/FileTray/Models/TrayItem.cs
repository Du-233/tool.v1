
namespace FileTray.Models;

public class TrayItem
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    public string OriginalPath { get; set; } = string.Empty;

    public string DisplayName { get; set; } = string.Empty;

    public TrayItemType ItemType { get; set; } = TrayItemType.File;

    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    public bool IsValid { get; set; } = true;

    public string? SymlinkPath { get; set; }
}

public enum TrayItemType
{
    File,
    Directory
}
