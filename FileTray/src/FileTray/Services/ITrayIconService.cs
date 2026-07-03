
namespace FileTray.Services;

public interface ITrayIconService
{
    void Initialize(System.Windows.Window mainWindow);

    void Show();

    void Hide();

    void Dispose();
}
