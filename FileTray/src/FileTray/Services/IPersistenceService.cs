
using FileTray.Models;

namespace FileTray.Services;

public interface IPersistenceService
{
    Task<List<TrayItem>> LoadAsync();

    Task SaveAsync(List<TrayItem> items);
}
