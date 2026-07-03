
using System.IO;
using System.Windows;
using FileTray.Native;

namespace FileTray.Services;

public class IntakeService : IIntakeService
{
    public List<string> ParseDroppedPaths(object data)
    {
        if (data is System.Windows.IDataObject wpfData)
        {
            if (wpfData.GetDataPresent(System.Windows.DataFormats.FileDrop))
            {
                var paths = wpfData.GetData(System.Windows.DataFormats.FileDrop) as string[];
                return paths?.ToList() ?? new List<string>();
            }
        }
        return new List<string>();
    }

    public List<string> ParseClipboardFiles()
    {
        if (System.Windows.Clipboard.ContainsFileDropList())
        {
            var files = System.Windows.Clipboard.GetFileDropList();
            return files.Cast<string>().ToList();
        }
        return new List<string>();
    }

    public List<string>? ShowImportFileDialog()
    {
        return FileOpenDialogInterop.ShowFileDialog();
    }

    public List<string>? ShowImportFolderDialog()
    {
        return FileOpenDialogInterop.ShowFolderDialog();
    }

    public bool ValidatePath(string path)
    {
        try
        {
            return File.Exists(path) || Directory.Exists(path);
        }
        catch
        {
            return false;
        }
    }
}
