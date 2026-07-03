# Tasks

- [x] Task 1: 配置默认 ShellSyncPath
  - [x] SubTask 1.1: 修改 [appsettings.json](file:///d:/tool.v1/FileTray/src/FileTray/appsettings.json) 设置 ShellSyncPath 默认值为 `%LOCALAPPDATA%\FileTray\VirtualFolder`
  - [x] SubTask 1.2: 修改 [AppSettings.cs](file:///d:/tool.v1/FileTray/src/FileTray/Models/AppSettings.cs) 中 ShellSyncPath 默认值与配置一致

- [x] Task 2: 扩展 SymbolicLinkService 支持冲突处理
  - [x] SubTask 2.1: 在 [ISymbolicLinkService.cs](file:///d:/tool.v1/FileTray/src/FileTray/Services/ISymbolicLinkService.cs) 新增方法 `string? CreateSymbolicLinkWithConflict(string sourcePath, string targetDir)` 返回实际创建的链接路径（处理同名冲突）
  - [x] SubTask 2.2: 在 [SymbolicLinkService.cs](file:///d:/tool.v1/FileTray/src/FileTray/Services/SymbolicLinkService.cs) 实现该方法，遇到同名文件添加 `(1)`、`(2)` 数字后缀

- [x] Task 3: 集成符号链接同步到 TrayManager
  - [x] SubTask 3.1: 在 [TrayManager.cs](file:///d:/tool.v1/FileTray/src/FileTray/Services/TrayManager.cs) 构造函数注入 `ISymbolicLinkService` 和读取 `ShellSyncPath`（通过 IOptions<AppSettings>）
  - [x] SubTask 3.2: 在 `AddItemsAsync` 中，为每个新增 TrayItem 调用 `CreateSymbolicLinkWithConflict`，将返回路径写入 `item.SymlinkPath`
  - [x] SubTask 3.3: 在 `RemoveItemsAsync` 中，对每个被移除项调用 `DeleteSymbolicLink(item.SymlinkPath)`
  - [x] SubTask 3.4: 在 `ClearAllAsync` 中，遍历所有项删除符号链接（或清空虚拟文件夹内容）
  - [x] SubTask 3.5: 在 `UndoAsync` 中根据撤销类型同步符号链接：撤销"添加"删除链接，撤销"删除/清空"重建链接

- [x] Task 4: 应用启动时初始化虚拟文件夹
  - [x] SubTask 4.1: 新建 `IVirtualFolderInitializer` 接口和 `VirtualFolderInitializer` 实现（或在现有服务中添加方法）
  - [x] SubTask 4.2: 启动逻辑：展开 ShellSyncPath 环境变量 → 创建目录（若不存在）→ 调用 `CleanupOrphanedLinksAsync` 清理孤立链接 → 为持久化的有效 TrayItem 重建缺失的符号链接
  - [x] SubTask 4.3: 在 [App.xaml.cs](file:///d:/tool.v1/FileTray/src/FileTray/App.xaml.cs) `OnStartup` 中 host 启动后调用初始化
  - [x] SubTask 4.4: 在 DI 容器注册新服务

- [x] Task 5: 持久化 SymlinkPath 字段
  - [x] SubTask 5.1: 确认 [PersistenceService.cs](file:///d:/tool.v1/FileTray/src/FileTray/Services/PersistenceService.cs) 序列化包含 SymlinkPath（TrayItem 已有该属性，需验证序列化未忽略）
  - [x] SubTask 5.2: 验证 [TrayManager.cs](file:///d:/tool.v1/FileTray/src/FileTray/Services/TrayManager.cs) `CloneItem` 已复制 SymlinkPath（已存在，验证即可）

- [x] Task 6: 错误处理与降级
  - [x] SubTask 6.1: 符号链接创建失败时不阻断文件添加主流程，仅记录日志
  - [x] SubTask 6.2: 符号链接删除失败时仅记录日志，不阻断删除流程

- [x] Task 7: 构建验证与测试
  - [x] SubTask 7.1: 执行 `dotnet build` 确保编译通过
  - [x] SubTask 7.2: 运行现有单元测试确保无回归

# Task Dependencies
- Task 2 依赖 Task 1（需要配置路径）
- Task 3 依赖 Task 2（需要冲突处理方法）
- Task 4 依赖 Task 1、Task 3（需要配置和集成逻辑）
- Task 5 可与 Task 3 并行
- Task 6 依赖 Task 3
- Task 7 依赖所有前置任务
