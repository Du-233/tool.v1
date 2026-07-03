
using FileTray.Models;
using Microsoft.Extensions.Options;

namespace FileTray.Services;

public class UndoService : IUndoService
{
    private readonly Stack<OperationRecord> _stack = new();
    private readonly object _lock = new();
    private readonly int _maxSteps;

    public UndoService(IOptions<AppSettings> settings)
    {
        _maxSteps = settings.Value.MaxUndoSteps;
    }

    public void Record(OperationRecord record)
    {
        lock (_lock)
        {
            if (_stack.Count >= _maxSteps)
            {
                var temp = new Stack<OperationRecord>();
                while (_stack.Count > 0)
                    temp.Push(_stack.Pop());
                temp.Pop();
                while (temp.Count > 0)
                    _stack.Push(temp.Pop());
            }
            _stack.Push(record);
        }
    }

    public OperationRecord? Undo()
    {
        lock (_lock)
        {
            return _stack.Count > 0 ? _stack.Pop() : null;
        }
    }

    public bool CanUndo()
    {
        lock (_lock)
        {
            return _stack.Count > 0;
        }
    }

    public void Clear()
    {
        lock (_lock)
        {
            _stack.Clear();
        }
    }
}
