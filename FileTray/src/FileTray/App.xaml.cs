
using FileTray.Models;
using FileTray.Services;
using FileTray.ViewModels;
using FileTray.Views;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Serilog;
using System.IO;
using System.Windows;

namespace FileTray;

public partial class App : System.Windows.Application
{
    private IHost? _host;

    protected override async void OnStartup(StartupEventArgs e)
    {
        try
        {
            var logPath = Path.Combine(
                Environment.ExpandEnvironmentVariables("%LOCALAPPDATA%\\FileTray\\logs\\"),
                "filetray-.log");
            Directory.CreateDirectory(Path.GetDirectoryName(logPath)!);
            Log.Logger = new LoggerConfiguration()
                .MinimumLevel.Debug()
                .WriteTo.File(logPath, rollingInterval: RollingInterval.Day, retainedFileCountLimit: 7)
                .CreateLogger();

            Log.Debug("App.OnStartup started");

            _host = Host.CreateDefaultBuilder(e.Args)
                .ConfigureAppConfiguration((context, config) =>
                {
                    config.SetBasePath(AppContext.BaseDirectory);
                    config.AddJsonFile("appsettings.json", optional: false, reloadOnChange: true);
                })
                .ConfigureServices((context, services) =>
                {
                    services.AddOptions<AppSettings>()
                            .Bind(context.Configuration)
                            .ValidateDataAnnotations();

                    services.AddLogging(loggingBuilder =>
                    {
                        loggingBuilder.AddSerilog(Log.Logger);
                    });

                    RegisterServices(services);
                })
                .Build();

            Log.Debug("Host built");

            _host.Start();

            Log.Debug("Host started");

            var settings = _host.Services.GetRequiredService<IOptions<AppSettings>>().Value;

            // 初始化 TrayManager（加载持久化数据）
            var trayManager = _host.Services.GetRequiredService<ITrayManager>();
            await trayManager.InitializeAsync();

            // 初始化虚拟文件夹
            var virtualFolderInitializer = _host.Services.GetRequiredService<IVirtualFolderInitializer>();
            await virtualFolderInitializer.InitializeAsync();

            // 启动虚拟文件夹监视
            var watcherService = _host.Services.GetRequiredService<IVirtualFolderWatcherService>();
            var shellSyncPath = Environment.ExpandEnvironmentVariables(settings.ShellSyncPath);
            watcherService.StartWatching(shellSyncPath);

            var autoStartService = _host.Services.GetRequiredService<IAutoStartService>();
            if (settings.AutoStart && !autoStartService.IsAutoStartEnabled())
            {
                autoStartService.EnableAutoStart(true);
                Log.Debug("Auto-start enabled");
            }
            else if (!settings.AutoStart && autoStartService.IsAutoStartEnabled())
            {
                autoStartService.EnableAutoStart(false);
                Log.Debug("Auto-start disabled");
            }

            var fileDialogRedirector = _host.Services.GetRequiredService<IFileDialogRedirectorService>();
            fileDialogRedirector.Start();
            Log.Debug("FileDialogRedirector started by default");

            Log.Debug("Getting MainWindow from DI");
            var mainWindow = _host.Services.GetRequiredService<MainWindow>();
            Log.Debug("MainWindow created");

            mainWindow.Show();
            Log.Debug("MainWindow shown");
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application startup failed");
            System.Windows.MessageBox.Show($"应用启动失败:\n{ex.Message}\n\n{ex.StackTrace}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            Current.Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            Log.Information($"Application exiting with code: {e.ApplicationExitCode}");
            _host?.StopAsync().Wait();
            _host?.Dispose();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Error during application exit");
        }
        base.OnExit(e);
    }

    private void RegisterServices(IServiceCollection services)
    {
        services.AddSingleton<IPersistenceService, PersistenceService>();
        services.AddSingleton<WindowStateService>();
        services.AddSingleton<ITrayIconService, TrayIconService>();
        services.AddSingleton<IIntakeService, IntakeService>();
        services.AddSingleton<IUndoService, UndoService>();
        services.AddSingleton<ITrayManager, TrayManager>();
        services.AddSingleton<FileSystemWatcherService>();
        services.AddSingleton<IKnownFolderService, KnownFolderService>();
        services.AddSingleton<ISymbolicLinkService, SymbolicLinkService>();
        services.AddSingleton<IVirtualFolderInitializer, VirtualFolderInitializer>();
        services.AddSingleton<IVirtualFolderWatcherService, VirtualFolderWatcherService>();
        services.AddSingleton<IAutoStartService, AutoStartService>();
        services.AddSingleton<IFileDialogRedirectorService, FileDialogRedirectorService>();
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();
    }
}
