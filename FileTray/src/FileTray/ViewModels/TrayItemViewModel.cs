
using CommunityToolkit.Mvvm.ComponentModel;
using FileTray.Helpers;
using FileTray.Models;
using System.IO;
using System.Windows.Media;

namespace FileTray.ViewModels;

public partial class TrayItemViewModel : ObservableObject, IEquatable<TrayItemViewModel>
{
    private readonly TrayItem _item;

    public string Id => _item.Id;

    public string OriginalPath => _item.OriginalPath;

    [ObservableProperty]
    private string _displayName;

    [ObservableProperty]
    private ImageSource? _icon;

    [ObservableProperty]
    private bool _isSelected;

    [ObservableProperty]
    private bool _isValid;

    [ObservableProperty]
    private string _fileSize = string.Empty;

    [ObservableProperty]
    private string _fileTypeDescription = string.Empty;

    [ObservableProperty]
    private string _modifiedDate = string.Empty;

    public TrayItemType ItemType => _item.ItemType;

    public TrayItemViewModel(TrayItem item)
    {
        _item = item;
        _displayName = item.DisplayName;
        _isValid = item.IsValid;
        UpdateIcon();
        RefreshFileInfo();
    }

    public bool Equals(TrayItemViewModel? other)
    {
        return other != null && Id == other.Id;
    }

    public override bool Equals(object? obj) => Equals(obj as TrayItemViewModel);

    public override int GetHashCode() => Id.GetHashCode();

    public void UpdateIcon()
    {
        if (IsValid)
            Icon = FileIconHelper.GetIcon(OriginalPath);
        else
            Icon = null;
    }

    public void UpdateValidity(bool isValid)
    {
        IsValid = isValid;
        _item.IsValid = isValid;
        UpdateIcon();
        RefreshFileInfo();
    }

    public void RefreshFileInfo()
    {
        if (!IsValid || string.IsNullOrEmpty(OriginalPath))
        {
            FileSize = string.Empty;
            FileTypeDescription = string.Empty;
            ModifiedDate = string.Empty;
            return;
        }

        try
        {
            if (ItemType == Models.TrayItemType.Directory)
            {
                FileSize = string.Empty;
                FileTypeDescription = "文件夹";
                var dirInfo = new DirectoryInfo(OriginalPath);
                if (dirInfo.Exists)
                {
                    ModifiedDate = dirInfo.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
                }
            }
            else
            {
                var fileInfo = new FileInfo(OriginalPath);
                if (fileInfo.Exists)
                {
                    FileSize = FormatFileSize(fileInfo.Length);
                    FileTypeDescription = GetFileTypeDescription(fileInfo.Extension);
                    ModifiedDate = fileInfo.LastWriteTime.ToString("yyyy-MM-dd HH:mm");
                }
            }
        }
        catch
        {
            FileSize = string.Empty;
            FileTypeDescription = string.Empty;
            ModifiedDate = string.Empty;
        }
    }

    private static string FormatFileSize(long bytes)
    {
        string[] sizes = { "B", "KB", "MB", "GB" };
        double len = bytes;
        int order = 0;
        while (len >= 1024 && order < sizes.Length - 1)
        {
            order++;
            len /= 1024;
        }
        return $"{len:0.##} {sizes[order]}";
    }

    private static string GetFileTypeDescription(string extension)
    {
        if (string.IsNullOrEmpty(extension))
            return "文件";

        return extension.ToLower() switch
        {
            ".txt" => "文本文件",
            ".pdf" => "PDF 文档",
            ".doc" or ".docx" => "Word 文档",
            ".xls" or ".xlsx" => "Excel 表格",
            ".ppt" or ".pptx" => "PowerPoint 演示文稿",
            ".jpg" or ".jpeg" => "JPEG 图片",
            ".png" => "PNG 图片",
            ".gif" => "GIF 图片",
            ".bmp" => "BMP 图片",
            ".mp4" => "MP4 视频",
            ".avi" => "AVI 视频",
            ".mkv" => "MKV 视频",
            ".mp3" => "MP3 音频",
            ".wav" => "WAV 音频",
            ".zip" => "ZIP 压缩文件",
            ".rar" => "RAR 压缩文件",
            ".7z" => "7Z 压缩文件",
            ".exe" => "应用程序",
            ".dll" => "动态链接库",
            ".cs" => "C# 源文件",
            ".js" => "JavaScript 文件",
            ".json" => "JSON 文件",
            ".xml" => "XML 文件",
            ".html" or ".htm" => "HTML 文件",
            ".css" => "CSS 样式表",
            _ => $"{extension.TrimStart('.').ToUpper()} 文件"
        };
    }
}
