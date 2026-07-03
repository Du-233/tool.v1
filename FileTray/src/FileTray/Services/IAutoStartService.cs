
namespace FileTray.Services;

public interface IAutoStartService
{
    bool IsAutoStartEnabled();

    bool EnableAutoStart(bool enable);
}
