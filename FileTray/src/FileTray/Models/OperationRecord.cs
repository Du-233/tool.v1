
namespace FileTray.Models;

public class OperationRecord
{
    public OperationType Type { get; set; }

    public List<TrayItem> AffectedItems { get; set; } = new();

    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public enum OperationType
{
    Intake,
    Delete,
    Clear
}
