using System.Runtime.InteropServices;

namespace FileTray.Native;

/// <summary>
/// COM interop for IFileOpenDialog.
/// Windows 限制：单个对话框无法同时选择文件和文件夹，因此提供两个独立方法。
/// </summary>
internal static class FileOpenDialogInterop
{
    private const uint FOS_PICKFOLDERS = 0x00000020;
    private const uint FOS_FORCEFILESYSTEM = 0x00000040;
    private const uint FOS_ALLOWMULTISELECT = 0x00000200;
    private const uint FOS_PATHMUSTEXIST = 0x00000800;
    private const uint FOS_FILEMUSTEXIST = 0x00001000;

    private const uint S_OK = 0;

    internal enum SIGDN : uint
    {
        SIGDN_FILESYSPATH = 0x80058000
    }

    [ComImport]
    [Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItem
    {
        void BindToHandler(IntPtr pbc, [In] ref Guid bhid, [In] ref Guid riid, out IntPtr ppv);
        void GetParent(out IShellItem? ppsi);
        void GetDisplayName([In] SIGDN sigdnName, [MarshalAs(UnmanagedType.LPWStr)] out string ppszName);
        void GetAttributes([In] uint sfgaoMask, out uint psfgaoAttribs);
        void Compare([In, MarshalAs(UnmanagedType.Interface)] IShellItem psi, [In] uint hint, out int piOrder);
    }

    [ComImport]
    [Guid("B63EA76D-1F85-456F-A19C-48159EFA858B")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IShellItemArray
    {
        void BindToHandler(IntPtr pbc, [In] ref Guid bhid, [In] ref Guid riid, out IntPtr ppv);
        void GetPropertyStore(int flags, [In] ref Guid riid, out IntPtr ppv);
        void GetPropertyDescriptionList(IntPtr keyType, [In] ref Guid riid, out IntPtr ppv);
        void GetAttributes(int attribFlags, uint sfgaoMask, out uint psfgaoAttribs);
        void GetCount(out uint pdwNumItems);
        void GetItemAt(uint dwIndex, out IShellItem? ppsi);
    }

    [ComImport]
    [Guid("D57C7288-D4AD-4768-BE02-9D969532D960")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IFileOpenDialog
    {
        [PreserveSig] uint Show([In] IntPtr hwndOwner);
        void SetFileTypes(uint cFileTypes, IntPtr rgFilterSpec);
        void SetFileTypeIndex(uint iFileType);
        void GetFileTypeIndex(out uint piFileType);
        void Advise(IntPtr pfde, out uint pdwCookie);
        void Unadvise(uint dwCookie);
        void SetOptions(uint fos);
        void GetOptions(out uint pfos);
        void SetDefaultFolder(IShellItem psi);
        void SetFolder(IShellItem psi);
        void GetFolder(out IShellItem? ppsi);
        void GetCurrentSelection(out IShellItem? ppsi);
        void SetFileName([MarshalAs(UnmanagedType.LPWStr)] string pszName);
        void GetFileName([MarshalAs(UnmanagedType.LPWStr)] out string pszName);
        void SetTitle([MarshalAs(UnmanagedType.LPWStr)] string pszTitle);
        void SetOkButtonLabel([MarshalAs(UnmanagedType.LPWStr)] string pszText);
        void SetFileNameLabel([MarshalAs(UnmanagedType.LPWStr)] string pszLabel);
        void GetResult(out IShellItem? ppsi);
        void AddPlace(IShellItem psi, int fdap);
        void SetDefaultExtension([MarshalAs(UnmanagedType.LPWStr)] string pszDefaultExtension);
        void Close(int hr);
        void SetClientGuid(ref Guid guid);
        void ClearClientData();
        void SetFilter(IntPtr pFilter);
        void GetResults(out IShellItemArray? ppenum);
        void GetSelectedItems(out IShellItemArray? ppsai);
    }

    [ComImport]
    [Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7")]
    internal class FileOpenDialogCOM { }

    /// <summary>
    /// 显示文件选择对话框（支持多选文件，不能选文件夹）
    /// </summary>
    public static List<string>? ShowFileDialog(IntPtr hwndOwner = default)
    {
        var dialog = (IFileOpenDialog)new FileOpenDialogCOM();

        dialog.GetOptions(out uint currentOptions);
        // 文件选择：不设置 FOS_PICKFOLDERS
        uint newOptions = currentOptions
            | FOS_ALLOWMULTISELECT
            | FOS_FILEMUSTEXIST
            | FOS_PATHMUSTEXIST
            | FOS_FORCEFILESYSTEM;
        newOptions &= ~FOS_PICKFOLDERS;
        dialog.SetOptions(newOptions);

        dialog.SetTitle("选择文件");

        return ShowDialogAndGetResults(dialog, hwndOwner);
    }

    /// <summary>
    /// 显示文件夹选择对话框（只能选文件夹，不能选文件）
    /// </summary>
    public static List<string>? ShowFolderDialog(IntPtr hwndOwner = default)
    {
        var dialog = (IFileOpenDialog)new FileOpenDialogCOM();

        dialog.GetOptions(out uint currentOptions);
        // 文件夹选择：设置 FOS_PICKFOLDERS，不设置 FOS_FILEMUSTEXIST
        uint newOptions = currentOptions
            | FOS_ALLOWMULTISELECT
            | FOS_PICKFOLDERS
            | FOS_PATHMUSTEXIST
            | FOS_FORCEFILESYSTEM;
        newOptions &= ~FOS_FILEMUSTEXIST;
        dialog.SetOptions(newOptions);

        dialog.SetTitle("选择文件夹");

        return ShowDialogAndGetResults(dialog, hwndOwner);
    }

    private static List<string>? ShowDialogAndGetResults(IFileOpenDialog dialog, IntPtr hwndOwner)
    {
        uint hr = dialog.Show(hwndOwner);

        if (hr != S_OK)
        {
            return null;
        }

        // 多选结果
        dialog.GetResults(out IShellItemArray? results);
        if (results != null)
        {
            results.GetCount(out uint count);
            var paths = new List<string>();
            for (uint i = 0; i < count; i++)
            {
                results.GetItemAt(i, out IShellItem? item);
                if (item != null)
                {
                    item.GetDisplayName(SIGDN.SIGDN_FILESYSPATH, out string path);
                    if (!string.IsNullOrEmpty(path))
                    {
                        paths.Add(path);
                    }
                }
            }
            if (paths.Count > 0) return paths;
        }

        // 单选结果
        dialog.GetResult(out IShellItem? singleResult);
        if (singleResult != null)
        {
            singleResult.GetDisplayName(SIGDN.SIGDN_FILESYSPATH, out string path);
            if (!string.IsNullOrEmpty(path))
            {
                return new List<string> { path };
            }
        }

        return null;
    }
}
