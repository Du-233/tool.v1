# Tasks

- [x] Task 1: 创建虚拟文件夹监视服务
  - [x] SubTask 1.1: 创建 `IVirtualFolderWatcherService` 接口，定义 FileCreated/FileDeleted/FileRenamed 事件
  - [x] SubTask 1.2: 创建 `VirtualFolderWatcherService` 实现，使用 FileSystemWatcher 监视虚拟文件夹
  - [x] SubTask 1.3: 在 [App.xaml.cs](file:///d:/tool.v1/FileTray/src/FileTray/App.xaml.cs) 注册服务并在启动时调用 StartWatching

- [x] Task 2: TrayItemViewModel 增加详细信息属性
  - [x] SubTask 2.1: 在 [TrayItemViewModel.cs](file:///d:/tool.v1/FileTray/src/FileTray/ViewModels/TrayItemViewModel.cs) 添加 FileSize、FileTypeDescription、ModifiedDate 计算属性
  - [x] SubTask 2.2: 添加 RefreshFileInfo() 方法用于刷新这些属性

- [x] Task 3: MainViewModel 集成监视服务和视图切换
  - [x] SubTask 3.1: 在 [MainViewModel.cs](file:///d:/tool.v1/FileTray/src/FileTray/ViewModels/MainViewModel.cs) 注入 IVirtualFolderWatcherService
  - [x] SubTask 3.2: 添加 ViewMode 属性（枚举 Grid/List）和 ToggleViewCommand
  - [x] SubTask 3.3: 订阅监视事件，处理 FileCreated（添加文件到窗口）、FileDeleted（移除文件）、FileRenamed（更新名称）
  - [x] SubTask 3.4: FileCreated 处理：解析符号链接、避免重复添加、调用 AddItems
  - [x] SubTask 3.5: FileDeleted 处理：通过 SymlinkPath 匹配、调用 RemoveItemAsync
  - [x] SubTask 3.6: FileRenamed 处理：通过旧 SymlinkPath 匹配、更新 SymlinkPath 和 DisplayName

- [x] Task 4: MainWindow.xaml 添加视图切换和列表模板
  - [x] SubTask 4.1: 在标题栏添加视图切换按钮（图标式）
  - [x] SubTask 4.2: 创建列表视图 DataTemplate（列：图标、名称、大小、修改日期）
  - [x] SubTask 4.3: 使用 DataTrigger 根据 ViewMode 切换 ItemsControl 可见性

- [x] Task 5: 构建验证与更新 exe
  - [x] SubTask 5.1: dotnet build 确保编译通过
  - [x] SubTask 5.2: dotnet publish 更新 exe 文件

# Task Dependencies
- Task 2 可与 Task 1 并行
- Task 3 依赖 Task 1 和 Task 2
- Task 4 依赖 Task 3
- Task 5 依赖所有前置任务
