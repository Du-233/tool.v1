
using FileTray.Models;

namespace FileTray.Services;

public interface IUndoService
{
    void Record(OperationRecord record);

    OperationRecord? Undo();

    bool CanUndo();

    void Clear();
}
