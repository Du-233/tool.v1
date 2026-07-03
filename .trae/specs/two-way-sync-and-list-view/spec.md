# 虚拟文件夹双向同步与列表视图 Spec

## Why
当前虚拟文件夹同步是单向的（窗口→文件夹）。用户希望双向同步：在虚拟文件夹中添加/删除/重命名文件时，窗口也同步显示。同时用户希望切换到详细列表视图查看文件的完整信息。

## What Changes
- **新增虚拟文件夹监视服务**：使用 FileSystemWatcher 监视虚拟文件夹的 Created/Deleted/Renamed 事件，反向同步到窗口
- **TrayItemViewModel 增加详细信息属性**：FileSize、FileTypeDescription、ModifiedDate，供列表视图显示
- **新增视图切换功能**：添加按钮在网格视图和详细列表视图之间切换
- **新增列表视图 DataTemplate**：每行显示一个文件，包含图标、名称、大小、类型、修改日期列

## Impact
- Affected code:
  - 新增 `IVirtualFolderWatcherService.cs` / `VirtualFolderWatcherService.cs`
  - [TrayItemViewModel.cs](file:///d:/tool.v1/FileTray/src/FileTray/ViewModels/TrayItemViewModel.cs) - 增加详细信息属性
  - [MainViewModel.cs](file:///d:/tool.v1/FileTray/src/FileTray/ViewModels/MainViewModel.cs) - 增加视图切换、监视事件处理
  - [MainWindow.xaml](file:///d:/tool.v1/FileTray/src/FileTray/Views/MainWindow.xaml) - 增加切换按钮、列表视图模板
  - [App.xaml.cs](file:///d:/tool.v1/FileTray/src/FileTray/App.xaml.cs) - 注册监视服务、启动监视

## ADDED Requirements

### Requirement: 虚拟文件夹反向同步
系统 SHALL 监视虚拟文件夹的变化，当用户在外部添加/删除/重命名文件时，窗口同步更新。

#### Scenario: 虚拟文件夹中添加文件
- **WHEN** 用户在虚拟文件夹中添加文件或符号链接
- **THEN** 系统检测到该文件不在现有 TrayItem 中（通过 SymlinkPath 匹配）
- **AND** 解析符号链接获取原始路径（若为真实文件则直接使用）
- **AND** 创建 TrayItem 添加到窗口和暂存箱

#### Scenario: 虚拟文件夹中删除文件
- **WHEN** 用户在虚拟文件夹中删除文件
- **THEN** 系统找到 SymlinkPath 匹配的 TrayItem
- **AND** 从暂存箱和窗口移除该项

#### Scenario: 虚拟文件夹中重命名文件
- **WHEN** 用户在虚拟文件夹中重命名文件
- **THEN** 系统找到旧 SymlinkPath 匹配的 TrayItem
- **AND** 更新 SymlinkPath 为新路径，更新 DisplayName 为新文件名

#### Scenario: 避免自身操作触发循环
- **WHEN** 系统自身通过 TrayManager 创建/删除符号链接时
- **THEN** 监视服务检测到该路径已存在于 TrayItems 中
- **AND** 跳过处理，避免重复添加

### Requirement: 视图切换
系统 SHALL 提供按钮在网格视图和详细列表视图之间切换。

#### Scenario: 切换到列表视图
- **WHEN** 用户点击视图切换按钮
- **THEN** 文件以详细列表形式显示，每行一个文件
- **AND** 列包含：图标、名称、大小、类型、修改日期

#### Scenario: 切换回网格视图
- **WHEN** 用户再次点击切换按钮
- **THEN** 恢复为原始网格图标视图

### Requirement: 文件详细信息
TrayItemViewModel SHALL 提供文件大小、类型描述和修改日期属性，供列表视图显示。

#### Scenario: 显示文件信息
- **WHEN** 文件有效且可访问
- **THEN** FileSize 显示人类可读的大小（如 "1.5 MB"）
- **AND** FileTypeDescription 显示类型描述（如 "文本文件"、"文件夹"）
- **AND** ModifiedDate 显示最后修改日期
