using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using FileTray.Models;

namespace FileTray.Services;

public class FileDialogRedirectorService : IFileDialogRedirectorService
{
    private readonly string _shellSyncPath;
    private readonly ILogger<FileDialogRedirectorService> _logger;

    private System.Threading.Timer? _timer;
    private readonly ConcurrentDictionary<IntPtr, DateTime> _processedHandles = new();

    // --- Win32 API ---
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    [DllImport("user32.dll", CharSet = CharSet.Auto)]
    private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpWindowText, int nMaxCount);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    private const int SW_RESTORE = 9;

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

    [StructLayout(LayoutKind.Sequential)]
    private struct INPUT
    {
        public uint type;
        public INPUTUNION u;
    }

    [StructLayout(LayoutKind.Explicit)]
    private struct INPUTUNION
    {
        [FieldOffset(0)] public KEYBDINPUT ki;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KEYBDINPUT
    {
        public ushort wVk;
        public ushort wScan;
        public uint dwFlags;
        public uint time;
        public IntPtr dwExtraInfo;
    }

    private const uint INPUT_KEYBOARD = 1;
    private const uint KEYEVENTF_KEYUP = 0x0002;
    private const uint KEYEVENTF_UNICODE = 0x0004;

    private const byte VK_RETURN = 0x0D;
    private const byte VK_LCONTROL = 0xA2;
    private const byte VK_L = 0x4C;
    private const byte VK_A = 0x41;
    private const byte VK_D = 0x44;       // Alt+D 聚焦地址栏
    private const byte VK_V = 0x56;       // Ctrl+V 粘贴
    private const byte VK_MENU = 0x12;    // Alt 键

    // 剪贴板相关
    private const uint CF_UNICODETEXT = 13;
    private const uint GMEM_MOVEABLE = 0x0002;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool OpenClipboard(IntPtr hWndNewOwner);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool CloseClipboard();

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetClipboardData(uint uFormat, IntPtr hMem);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr GetClipboardData(uint uFormat);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool IsClipboardFormatAvailable(uint uFormat);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool EmptyClipboard();

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalAlloc(uint uFlags, UIntPtr dwBytes);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalLock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalUnlock(IntPtr hMem);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GlobalFree(IntPtr hMem);

    public bool IsActive { get; private set; }

    public event EventHandler<bool>? ActiveChanged;

    public FileDialogRedirectorService(
        IOptions<AppSettings> settings,
        ILogger<FileDialogRedirectorService> logger)
    {
        _shellSyncPath = Environment.ExpandEnvironmentVariables(settings.Value.ShellSyncPath);
        _logger = logger;
    }

    public void Start()
    {
        if (IsActive) return;

        if (!Directory.Exists(_shellSyncPath))
        {
            Directory.CreateDirectory(_shellSyncPath);
        }

        _processedHandles.Clear();
        _timer = new System.Threading.Timer(OnTimerCallback, null, 500, 500);
        IsActive = true;
        ActiveChanged?.Invoke(this, true);
        _logger.LogInformation("FileDialogRedirector started, target: {Path}", _shellSyncPath);
    }

    public void Stop()
    {
        if (!IsActive) return;

        _timer?.Dispose();
        _timer = null;
        _processedHandles.Clear();
        IsActive = false;
        ActiveChanged?.Invoke(this, false);
        _logger.LogInformation("FileDialogRedirector stopped");
    }

    public void Dispose()
    {
        Stop();
        GC.SuppressFinalize(this);
    }

    private void OnTimerCallback(object? state)
    {
        if (!IsActive) return;

        try
        {
            CleanupStaleHandles();

            // 方法1: 检查前台窗口（文件对话框弹出时通常是前台窗口）
            var foreground = GetForegroundWindow();
            if (foreground != IntPtr.Zero)
            {
                ProcessWindow(foreground);
            }

            // 方法2: 枚举所有窗口（兜底，防止前台窗口检测遗漏）
            EnumWindows((hwnd, lParam) =>
            {
                try
                {
                    if (hwnd != foreground)
                    {
                        ProcessWindow(hwnd);
                    }
                }
                catch { }
                return true;
            }, IntPtr.Zero);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error in timer callback");
        }
    }

    private void ProcessWindow(IntPtr hwnd)
    {
        if (!IsWindowVisible(hwnd)) return;

        // 跳过自身进程
        GetWindowThreadProcessId(hwnd, out uint processId);
        if (processId == Environment.ProcessId) return;

        // 检查类名 - 标准对话框类名 #32770
        var sb = new StringBuilder(256);
        GetClassName(hwnd, sb, 256);
        var className = sb.ToString();

        if (className != "#32770") return;

        // 原子性地标记为已处理，防止重复处理（TOCTOU 修复）
        if (!_processedHandles.TryAdd(hwnd, DateTime.Now)) return;

        var titleSb = new StringBuilder(256);
        GetWindowText(hwnd, titleSb, 256);
        var title = titleSb.ToString();

        _logger.LogDebug("Detected potential dialog #{Hwnd}, title: {Title}", hwnd, title);

        // 在后台线程处理
        Task.Run(() => ProcessDialogAsync(hwnd));
    }

    /// <summary>
    /// 通过多维度判断是否为真正的文件打开/保存对话框。
    /// 同时检查标题关键词 + 子窗口控件（按钮文本 + 文件控件类名），
    /// 总分 >= 2 即判定为文件对话框（避免漏掉现代浏览器的文件对话框）。
    /// </summary>
    private bool IsFileDialog(IntPtr hwnd)
    {
        if (!IsWindow(hwnd) || !IsWindowVisible(hwnd))
            return false;

        int score = 0;
        bool hasOpenSaveButton = false;
        bool hasFileDialogControl = false;

        // 维度1: 标题关键词
        var titleSb = new StringBuilder(256);
        GetWindowText(hwnd, titleSb, 256);
        var title = titleSb.ToString();

        if (!string.IsNullOrEmpty(title))
        {
            if (title.Contains("打开") || title.Contains("保存") || title.Contains("另存为") ||
                title.Contains("Open", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("Save", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("Browse", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("选择") || title.Contains("上传") || title.Contains("导入") ||
                title.Contains("Export", StringComparison.OrdinalIgnoreCase) ||
                title.Contains("Import", StringComparison.OrdinalIgnoreCase))
            {
                score++;
                _logger.LogDebug("IsFileDialog: title match '{Title}' (+1)", title);
            }
        }

        // 维度2: 子窗口控件
        EnumChildWindows(hwnd, (childHwnd, lParam) =>
        {
            try
            {
                var classSb = new StringBuilder(256);
                GetClassName(childHwnd, classSb, 256);
                var childClass = classSb.ToString();

                // 文件对话框特有控件（扩展列表以覆盖更多版本）
                if (childClass == "ComboBoxEx32" ||          // 经典对话框：文件名下拉框
                    childClass == "DUIViewWndClassName" ||   // 现代对话框：文件列表视图
                    childClass == "DirectUIHWND" ||           // Win10/11 DirectUI 容器
                    childClass == "SysListView32")            // 经典对话框：文件列表
                {
                    hasFileDialogControl = true;
                }

                // 检查按钮文本
                var textSb = new StringBuilder(256);
                GetWindowText(childHwnd, textSb, 256);
                var buttonText = textSb.ToString().Trim();

                if (!string.IsNullOrEmpty(buttonText))
                {
                    if (buttonText.Contains("打开") || buttonText.Contains("保存") ||
                        buttonText.Contains("Open", StringComparison.OrdinalIgnoreCase) ||
                        buttonText.Contains("Save", StringComparison.OrdinalIgnoreCase))
                    {
                        hasOpenSaveButton = true;
                    }
                }
            }
            catch { }
            return true;
        }, IntPtr.Zero);

        if (hasFileDialogControl) score++;
        if (hasOpenSaveButton) score++;

        _logger.LogDebug("IsFileDialog: title={Title}, hasControl={Ctrl}, hasButton={Btn}, score={Score}/3",
            title, hasFileDialogControl, hasOpenSaveButton, score);

        // 总分 >= 2 即判定为文件对话框（标题+控件 或 标题+按钮 或 控件+按钮）
        return score >= 2;
    }

    private async Task ProcessDialogAsync(IntPtr hwnd)
    {
        try
        {
            // 等待对话框完全初始化
            await Task.Delay(500);

            if (!IsWindow(hwnd) || !IsWindowVisible(hwnd))
            {
                _logger.LogDebug("Dialog {Hwnd} closed before processing", hwnd);
                return;
            }

            // 验证是否为真正的文件对话框（避免对属性、设置等非文件对话框操作）
            if (!IsFileDialog(hwnd))
            {
                _logger.LogDebug("Dialog {Hwnd} is not a file dialog, skipping", hwnd);
                return;
            }

            _logger.LogInformation("Confirmed file dialog #{Hwnd}, processing redirect", hwnd);

            var folderPath = _shellSyncPath.TrimEnd('\\') + '\\';

            // 将对话框置于前台
            BringWindowToFront(hwnd);
            await Task.Delay(250);

            // 步骤1: 激活地址栏（依次尝试 Alt+D、Ctrl+L、F4）
            await TryFocusAddressBarAsync();

            // 步骤2: Ctrl+A 全选地址栏现有内容
            SendCtrlPlusKey(VK_A);
            await Task.Delay(80);

            // 步骤3: 输入路径（先尝试剪贴板粘贴，失败则逐字符输入）
            if (!await TryInputPathViaClipboardAsync(folderPath))
            {
                _logger.LogDebug("Clipboard paste failed, falling back to TypeString");
                TypeString(folderPath);
            }

            // 步骤4: 按回车确认跳转到虚拟文件夹
            await Task.Delay(100);
            SendKeyDown(VK_RETURN);
            await Task.Delay(30);
            SendKeyUp(VK_RETURN);
            await Task.Delay(200);

            _logger.LogInformation("Redirected dialog {Hwnd} to virtual folder: {Path}", hwnd, folderPath);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ProcessDialogAsync failed for {Hwnd}", hwnd);
        }
    }

    /// <summary>
    /// 激活地址栏编辑模式：依次尝试 Alt+D、Ctrl+L、F4。
    /// 三种方式覆盖不同版本的 Windows 文件对话框。
    /// </summary>
    private async Task<bool> TryFocusAddressBarAsync()
    {
        // 方法1: Alt+D（现代对话框最可靠）
        _logger.LogDebug("Trying Alt+D to focus address bar");
        SendKeyDown(VK_MENU);
        await Task.Delay(30);
        SendKeyDown(VK_D);
        await Task.Delay(30);
        SendKeyUp(VK_D);
        await Task.Delay(30);
        SendKeyUp(VK_MENU);
        await Task.Delay(300);

        // 方法2: Ctrl+L（部分应用/浏览器的文件对话框支持）
        _logger.LogDebug("Trying Ctrl+L as fallback");
        SendCtrlPlusKey(VK_L);
        await Task.Delay(200);

        // 方法3: F4（资源管理器风格对话框的地址栏快捷键）
        _logger.LogDebug("Trying F4 as final fallback");
        SendKeyDown(0x73); // VK_F4
        await Task.Delay(50);
        SendKeyUp(0x73);
        await Task.Delay(200);

        _logger.LogDebug("Address bar focus sequence completed");
        return true;
    }

    /// <summary>
    /// 发送 Ctrl+组合键的便捷方法
    /// </summary>
    private void SendCtrlPlusKey(byte vk)
    {
        SendKeyDown(VK_LCONTROL);
        Thread.Sleep(20);
        SendKeyDown(vk);
        Thread.Sleep(20);
        SendKeyUp(vk);
        Thread.Sleep(20);
        SendKeyUp(VK_LCONTROL);
    }

    /// <summary>
    /// 通过剪贴板粘贴路径（保存/恢复用户原有剪贴板内容）。
    /// 剪贴板粘贴比逐字符输入更可靠，尤其对长路径和特殊字符。
    /// </summary>
    private async Task<bool> TryInputPathViaClipboardAsync(string path)
    {
        string? savedClipboard = null;

        try
        {
            // 保存用户当前剪贴板文本
            savedClipboard = GetClipboardText();

            // 设置路径到剪贴板
            if (!SetClipboardText(path))
            {
                _logger.LogWarning("Failed to set clipboard text");
                return false;
            }

            await Task.Delay(100);

            // 发送 Ctrl+V 粘贴
            SendCtrlPlusKey(VK_V);
            await Task.Delay(300);

            _logger.LogDebug("Path pasted via clipboard");
            return true;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Clipboard paste failed");
            return false;
        }
        finally
        {
            // 恢复用户剪贴板（延迟恢复，确保粘贴操作已完成）
            if (savedClipboard != null)
            {
                await Task.Delay(200);
                SetClipboardText(savedClipboard);
                _logger.LogDebug("Clipboard restored");
            }
        }
    }

    /// <summary>
    /// 读取剪贴板文本（Unicode）
    /// </summary>
    private string? GetClipboardText()
    {
        try
        {
            for (int i = 0; i < 5; i++)
            {
                if (OpenClipboard(IntPtr.Zero))
                {
                    try
                    {
                        if (!IsClipboardFormatAvailable(CF_UNICODETEXT))
                            return null;

                        var handle = GetClipboardData(CF_UNICODETEXT);
                        if (handle == IntPtr.Zero)
                            return null;

                        var ptr = GlobalLock(handle);
                        if (ptr == IntPtr.Zero)
                            return null;

                        try
                        {
                            return Marshal.PtrToStringUni(ptr);
                        }
                        finally
                        {
                            GlobalUnlock(handle);
                        }
                    }
                    finally
                    {
                        CloseClipboard();
                    }
                }
                Thread.Sleep(50);
            }
        }
        catch { }
        return null;
    }

    /// <summary>
    /// 写入剪贴板文本（Unicode）
    /// </summary>
    private bool SetClipboardText(string text)
    {
        try
        {
            for (int i = 0; i < 5; i++)
            {
                if (OpenClipboard(IntPtr.Zero))
                {
                    try
                    {
                        // 写入前必须清空
                        if (!EmptyClipboard())
                        {
                            continue;
                        }

                        var bytes = (UIntPtr)((text.Length + 1) * 2);
                        var hGlobal = GlobalAlloc(GMEM_MOVEABLE, bytes);
                        if (hGlobal == IntPtr.Zero)
                            return false;

                        var ptr = GlobalLock(hGlobal);
                        if (ptr == IntPtr.Zero)
                        {
                            GlobalFree(hGlobal);
                            return false;
                        }

                        try
                        {
                            Marshal.Copy(text.ToCharArray(), 0, ptr, text.Length);
                            // 末尾 \0 已由 GlobalAlloc 零初始化保证
                        }
                        finally
                        {
                            GlobalUnlock(hGlobal);
                        }

                        var result = SetClipboardData(CF_UNICODETEXT, hGlobal);
                        if (result == IntPtr.Zero)
                        {
                            GlobalFree(hGlobal);
                            return false;
                        }

                        // SetClipboardData 成功后，内存所有权转移给系统，不可 GlobalFree
                        return true;
                    }
                    finally
                    {
                        CloseClipboard();
                    }
                }
                Thread.Sleep(50);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "SetClipboardText failed");
        }
        return false;
    }

    /// <summary>
    /// 将窗口置于前台
    /// </summary>
    private void BringWindowToFront(IntPtr hwnd)
    {
        try
        {
            var foreHwnd = GetForegroundWindow();
            if (foreHwnd == hwnd) return;

            uint foreThread = GetWindowThreadProcessId(foreHwnd, out _);
            uint currentThread = GetCurrentThreadId();

            if (foreThread != currentThread)
            {
                AttachThreadInput(currentThread, foreThread, true);
                SetForegroundWindow(hwnd);
                AttachThreadInput(currentThread, foreThread, false);
            }
            else
            {
                SetForegroundWindow(hwnd);
            }

            ShowWindow(hwnd, SW_RESTORE);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "BringWindowToFront failed");
        }
    }

    private void SendKeyDown(byte vk)
    {
        var inputs = new INPUT[1];
        inputs[0].type = INPUT_KEYBOARD;
        inputs[0].u.ki = new KEYBDINPUT
        {
            wVk = vk,
            wScan = 0,
            dwFlags = 0,
            time = 0,
            dwExtraInfo = IntPtr.Zero
        };
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    private void SendKeyUp(byte vk)
    {
        var inputs = new INPUT[1];
        inputs[0].type = INPUT_KEYBOARD;
        inputs[0].u.ki = new KEYBDINPUT
        {
            wVk = vk,
            wScan = 0,
            dwFlags = KEYEVENTF_KEYUP,
            time = 0,
            dwExtraInfo = IntPtr.Zero
        };
        SendInput(1, inputs, Marshal.SizeOf<INPUT>());
    }

    /// <summary>
    /// 通过 SendInput 逐字符输入字符串（Unicode 模式，支持中文路径）
    /// </summary>
    private void TypeString(string text)
    {
        foreach (char c in text)
        {
            var inputs = new INPUT[2];

            inputs[0].type = INPUT_KEYBOARD;
            inputs[0].u.ki = new KEYBDINPUT
            {
                wVk = 0,
                wScan = (ushort)c,
                dwFlags = KEYEVENTF_UNICODE,
                time = 0,
                dwExtraInfo = IntPtr.Zero
            };

            inputs[1].type = INPUT_KEYBOARD;
            inputs[1].u.ki = new KEYBDINPUT
            {
                wVk = 0,
                wScan = (ushort)c,
                dwFlags = KEYEVENTF_UNICODE | KEYEVENTF_KEYUP,
                time = 0,
                dwExtraInfo = IntPtr.Zero
            };

            SendInput(2, inputs, Marshal.SizeOf<INPUT>());
            Thread.Sleep(5);
        }
    }

    private void CleanupStaleHandles()
    {
        var now = DateTime.Now;
        foreach (var kvp in _processedHandles)
        {
            if (!IsWindow(kvp.Key) || (now - kvp.Value).TotalSeconds > 30)
            {
                _processedHandles.TryRemove(kvp.Key, out _);
            }
        }
    }
}
