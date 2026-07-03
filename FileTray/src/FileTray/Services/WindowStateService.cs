
using System.IO;
using System.Text.Json;
using System.Windows;

namespace FileTray.Services;

public class WindowStateService
{
    private readonly string _stateFilePath;
    private readonly JsonSerializerOptions _jsonOptions = new()
    {
        WriteIndented = true
    };

    public WindowStateService()
    {
        var appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var appFolder = Path.Combine(appDataPath, "FileTray");
        Directory.CreateDirectory(appFolder);
        _stateFilePath = Path.Combine(appFolder, "window-state.json");
    }

    public void SaveWindowState(Window window)
    {
        var state = new WindowState
        {
            Left = window.Left,
            Top = window.Top,
            Width = window.Width,
            Height = window.Height
        };

        var json = JsonSerializer.Serialize(state, _jsonOptions);
        File.WriteAllText(_stateFilePath, json);
    }

    public void RestoreWindowState(Window window)
    {
        if (File.Exists(_stateFilePath))
        {
            try
            {
                var json = File.ReadAllText(_stateFilePath);
                var state = JsonSerializer.Deserialize<WindowState>(json);

                if (state != null && state.Width > 0 && state.Height > 0)
                {
                    window.Width = state.Width;
                    window.Height = state.Height;

                    var screenWidth = System.Windows.SystemParameters.PrimaryScreenWidth;
                    var screenHeight = System.Windows.SystemParameters.PrimaryScreenHeight;

                    var left = state.Left;
                    var top = state.Top;

                    if (left + window.Width > screenWidth) left = screenWidth - window.Width;
                    if (top + window.Height > screenHeight) top = screenHeight - window.Height;
                    if (left < 0) left = 0;
                    if (top < 0) top = 0;

                    window.Left = left;
                    window.Top = top;
                }
            }
            catch
            {
            }
        }
    }

    private class WindowState
    {
        public double Left { get; set; }
        public double Top { get; set; }
        public double Width { get; set; }
        public double Height { get; set; }
    }
}
