
using System.ComponentModel.DataAnnotations;

namespace FileTray.Models;

public class AppSettings
{
    [Range(1, 1000)]
    public int MaxItems { get; set; } = 200;

    [Range(1, 100)]
    public int MaxUndoSteps { get; set; } = 50;

    public bool AutoStart { get; set; } = false;

    public bool AlwaysOnTop { get; set; } = true;

    public string ShellSyncPath { get; set; } = "%LOCALAPPDATA%\\FileTray\\VirtualFolder";

    public PersistenceSettings Persistence { get; set; } = new();

    public LoggingSettings Logging { get; set; } = new();
}

public class PersistenceSettings
{
    public string FilePath { get; set; } = "%LOCALAPPDATA%\\FileTray\\tray-data.json";
}

public class LoggingSettings
{
    public string Path { get; set; } = "%LOCALAPPDATA%\\FileTray\\logs\\";
    public string MinimumLevel { get; set; } = "Information";
}
