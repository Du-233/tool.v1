
using System.IO;
using System.Windows;

namespace FileTray.Services;

public class TrayIconService : ITrayIconService
{
    private Window? _mainWindow;
    private System.Windows.Forms.NotifyIcon? _notifyIcon;

    public void Initialize(Window mainWindow)
    {
        _mainWindow = mainWindow;

        var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("FileTray.assets.tray-icon.ico");
        var icon = stream != null ? new System.Drawing.Icon(stream, 40, 40) : System.Drawing.SystemIcons.Application;

        _notifyIcon = new System.Windows.Forms.NotifyIcon
        {
            Icon = icon,
            Text = "FileTray",
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (_mainWindow == null) return;

            if (e.Button == System.Windows.Forms.MouseButtons.Left)
            {
                if (_mainWindow.IsVisible)
                    _mainWindow.Hide();
                else
                    _mainWindow.Show();
            }
            else if (e.Button == System.Windows.Forms.MouseButtons.Right)
            {
                var contextMenu = new System.Windows.Forms.ContextMenuStrip();
                contextMenu.Items.Add("显示", null, (_, _) => _mainWindow.Show());
                contextMenu.Items.Add("隐藏", null, (_, _) => _mainWindow.Hide());
                contextMenu.Items.Add("-");
                contextMenu.Items.Add("创建桌面快捷方式", null, (_, _) => CreateDesktopShortcut());
                contextMenu.Items.Add("-");
                contextMenu.Items.Add("退出", null, (_, _) => System.Windows.Application.Current.Shutdown());
                _notifyIcon.ContextMenuStrip = contextMenu;
                _notifyIcon.ContextMenuStrip.Show(System.Windows.Forms.Control.MousePosition);
            }
        };
    }

    private void CreateDesktopShortcut()
    {
        try
        {
            var exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName;
            if (string.IsNullOrEmpty(exePath))
            {
                System.Windows.MessageBox.Show("无法获取程序路径", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var shortcutPath = Path.Combine(desktopPath, "FileTray.lnk");

            // 使用 WSH 创建快捷方式
            Type? shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType != null)
            {
                dynamic? shell = Activator.CreateInstance(shellType);
                if (shell != null)
                {
                    dynamic shortcut = shell.CreateShortcut(shortcutPath);
                    shortcut.TargetPath = exePath;
                    shortcut.WorkingDirectory = Path.GetDirectoryName(exePath);
                    shortcut.Description = "FileTray 文件暂存箱";
                    shortcut.Save();
                    
                    System.Windows.MessageBox.Show("桌面快捷方式已创建", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
                    return;
                }
            }

            // 备选方案：直接复制 exe 到桌面
            var desktopExePath = Path.Combine(desktopPath, "FileTray.exe");
            if (!File.Exists(desktopExePath))
            {
                File.Copy(exePath, desktopExePath, true);
                System.Windows.MessageBox.Show("已复制程序到桌面", "完成", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            else
            {
                System.Windows.MessageBox.Show("桌面已存在 FileTray.exe", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show($"创建快捷方式失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    public void Show()
    {
        _notifyIcon?.ShowBalloonTip(1000, "FileTray", "暂存箱已启动", System.Windows.Forms.ToolTipIcon.Info);
    }

    public void Hide()
    {
        if (_notifyIcon != null)
        {
            _notifyIcon.Visible = false;
        }
    }

    public void Dispose()
    {
        _notifyIcon?.Dispose();
    }
}
