
namespace FileTray.Services;

public interface IIntakeService
{
    List<string> ParseDroppedPaths(object data);

    List<string> ParseClipboardFiles();

    List<string>? ShowImportFileDialog();

    List<string>? ShowImportFolderDialog();

    bool ValidatePath(string path);
}
