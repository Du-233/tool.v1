
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace FileTray.Helpers;

public static class FileIconHelper
{
    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("shell32.dll", CharSet = CharSet.Auto)]
    private static extern IntPtr SHGetFileInfo(
        string pszPath,
        uint dwFileAttributes,
        ref SHFILEINFO psfi,
        uint cbSizeFileInfo,
        uint uFlags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct SHFILEINFO
    {
        public IntPtr hIcon;
        public int iIcon;
        public uint dwAttributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)]
        public string szDisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)]
        public string szTypeName;
    }

    private const uint SHGFI_ICON = 0x100;
    private const uint SHGFI_LARGEICON = 0x0;
    private const uint SHGFI_USEFILEATTRIBUTES = 0x10;
    private const uint FILE_ATTRIBUTE_DIRECTORY = 0x10;
    private const uint FILE_ATTRIBUTE_NORMAL = 0x80;

    public static ImageSource? GetIcon(string filePath)
    {
        try
        {
            bool isDirectory = Directory.Exists(filePath);
            uint flags = SHGFI_ICON | SHGFI_LARGEICON;

            if (!File.Exists(filePath) && !isDirectory)
            {
                return GetDefaultIcon();
            }

            if (isDirectory)
            {
                flags |= SHGFI_USEFILEATTRIBUTES;
            }

            var shfi = new SHFILEINFO();
            var hIcon = SHGetFileInfo(
                filePath,
                isDirectory ? FILE_ATTRIBUTE_DIRECTORY : FILE_ATTRIBUTE_NORMAL,
                ref shfi,
                (uint)Marshal.SizeOf(shfi),
                flags);

            if (hIcon == IntPtr.Zero || shfi.hIcon == IntPtr.Zero)
            {
                return GetDefaultIcon();
            }

            try
            {
                using var icon = Icon.FromHandle(shfi.hIcon);
                var bitmap = icon.ToBitmap();
                var hBitmap = bitmap.GetHbitmap();

                try
                {
                    var imageSource = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        System.Windows.Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());

                    imageSource.Freeze();
                    return imageSource;
                }
                finally
                {
                    DeleteObject(hBitmap);
                }
            }
            finally
            {
                DestroyIcon(shfi.hIcon);
            }
        }
        catch
        {
            return GetDefaultIcon();
        }
    }

    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(IntPtr hIcon);

    private static ImageSource? GetDefaultIcon()
    {
        try
        {
            uint flags = SHGFI_ICON | SHGFI_LARGEICON | SHGFI_USEFILEATTRIBUTES;
            var shfi = new SHFILEINFO();

            SHGetFileInfo(
                ".txt",
                FILE_ATTRIBUTE_NORMAL,
                ref shfi,
                (uint)Marshal.SizeOf(shfi),
                flags);

            if (shfi.hIcon == IntPtr.Zero)
                return null;

            try
            {
                using var icon = Icon.FromHandle(shfi.hIcon);
                var bitmap = icon.ToBitmap();
                var hBitmap = bitmap.GetHbitmap();

                try
                {
                    var imageSource = System.Windows.Interop.Imaging.CreateBitmapSourceFromHBitmap(
                        hBitmap,
                        IntPtr.Zero,
                        System.Windows.Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());

                    imageSource.Freeze();
                    return imageSource;
                }
                finally
                {
                    DeleteObject(hBitmap);
                }
            }
            finally
            {
                DestroyIcon(shfi.hIcon);
            }
        }
        catch
        {
            return null;
        }
    }
}
