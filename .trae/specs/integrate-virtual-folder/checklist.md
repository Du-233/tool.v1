# Checklist

- [x] appsettings.json 中 ShellSyncPath 配置为 `%LOCALAPPDATA%\FileTray\VirtualFolder`
- [x] AppSettings.cs 中 ShellSyncPath 默认值与配置一致
- [x] ISymbolicLinkService 新增 CreateSymbolicLinkWithConflict 方法声明
- [x] SymbolicLinkService 实现 CreateSymbolicLinkWithConflict，正确处理同名冲突（数字后缀）
- [x] TrayManager 构造函数注入 ISymbolicLinkService 并读取 ShellSyncPath
- [x] TrayManager.AddItemsAsync 为新增项创建符号链接并写入 SymlinkPath
- [x] TrayManager.RemoveItemsAsync 删除对应符号链接
- [x] TrayManager.ClearAllAsync 清空虚拟文件夹中所有符号链接
- [x] TrayManager.UndoAsync 根据撤销类型同步符号链接
- [x] 应用启动时初始化虚拟文件夹（创建目录、清理孤立链接、重建缺失链接）
- [x] App.xaml.cs 在启动流程中调用虚拟文件夹初始化
- [x] 新服务在 DI 容器正确注册
- [x] SymlinkPath 字段被正确持久化和加载
- [x] 符号链接创建/删除失败不阻断主流程，仅记录日志
- [x] dotnet build 编译通过
- [x] 现有单元测试全部通过
