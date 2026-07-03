
using FileTray.Models;

namespace FileTray.Services;

public interface ITrayManager
{
    Task InitializeAsync();

    Task<Result<List<TrayItem>>> AddItemsAsync(IEnumerable<string> paths);

    Task<Result> RemoveItemsAsync(IEnumerable<string> itemIds);

    Task<Result> ClearAllAsync();

    Task<Result<OperationType?>> UndoAsync();

    IReadOnlyList<TrayItem> GetAllItems();

    IReadOnlyList<TrayItem> GetSelectedItems();

    void SetSelection(IEnumerable<string> itemIds);
}

public class Result
{
    public bool Success { get; private set; }
    public string? ErrorMessage { get; private set; }
    public string? WarningMessage { get; private set; }
    public ErrorCode? ErrorCode { get; private set; }

    protected Result(bool success, string? errorMessage = null, ErrorCode? errorCode = null, string? warningMessage = null)
    {
        Success = success;
        ErrorMessage = errorMessage;
        ErrorCode = errorCode;
        WarningMessage = warningMessage;
    }

    public static Result Ok() => new(true);
    public static Result Fail(string errorMessage, ErrorCode errorCode) => new(false, errorMessage, errorCode);
}

public class Result<T> : Result
{
    public T? Value { get; private set; }

    private Result(bool success, T? value = default, string? errorMessage = null, ErrorCode? errorCode = null, string? warningMessage = null)
        : base(success, errorMessage, errorCode, warningMessage)
    {
        Value = value;
    }

    public static Result<T> Ok(T value) => new(true, value);
    public static Result<T> Ok(T value, string warningMessage) => new(true, value, null, null, warningMessage);
    public new static Result<T> Fail(string errorMessage, ErrorCode errorCode) => new(false, default, errorMessage, errorCode);
}

public enum ErrorCode
{
    MaxItemsReached,
    AllItemsInvalid,
    SymlinkPermissionDenied
}
