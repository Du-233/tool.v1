# Checklist

- [x] IVirtualFolderWatcherService 接口定义了 FileCreated/FileDeleted/FileRenamed 事件
- [x] VirtualFolderWatcherService 使用 FileSystemWatcher 正确监视虚拟文件夹
- [x] 监视服务在 App.xaml.cs 中注册并在启动时启动监视
- [x] TrayItemViewModel 新增 FileSize、FileTypeDescription、ModifiedDate 属性
- [x] MainViewModel 注入了 IVirtualFolderWatcherService
- [x] MainViewModel 新增 ViewMode 属性和 ToggleViewCommand
- [x] FileCreated 事件正确处理：解析符号链接、避免重复、添加到窗口
- [x] FileDeleted 事件正确处理：通过 SymlinkPath 匹配并移除
- [x] FileRenamed 事件正确处理：更新 SymlinkPath 和 DisplayName
- [x] 自身操作不触发循环（通过 SymlinkPath 匹配检测已有项）
- [x] MainWindow.xaml 有视图切换按钮
- [x] 列表视图模板正确显示图标、名称、大小、修改日期列
- [x] DataTrigger 根据 ViewMode 正确切换视图
- [x] dotnet build 编译通过
- [x] dotnet publish 更新 exe 成功
