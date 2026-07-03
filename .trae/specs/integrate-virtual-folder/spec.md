# 虚拟文件夹同步功能 Spec

## Why
用户希望 FileTray 窗口中的文件能被外部软件（如文件选择对话框、资源管理器、其他应用）直接识别和选择使用。当前项目已预留符号链接服务（`SymbolicLinkService`）、配置项（`ShellSyncPath`）和模型字段（`TrayItem.SymlinkPath`），但 `TrayManager` 未集成调用，功能未生效。需要完成集成，让用户添加/删除/清空文件时，虚拟文件夹中的符号链接同步增删，确保外部可访问且不冗余占用。

## What Changes
- **集成符号链接同步到 TrayManager 的增删清空流程**：添加文件时创建符号链接，删除/清空时移除符号链接
- **应用启动时初始化虚拟文件夹**：创建目录、清理孤立链接、同步现有 TrayItem 状态
- **配置 ShellSyncPath 默认值**：指向 `%LOCALAPPDATA%\FileTray\VirtualFolder`
- **处理文件名冲突**：同名文件在虚拟文件夹中自动添加数字后缀
- **处理符号链接权限失败**：优雅降级并提示用户（需开发者模式或管理员权限）
- **撤销操作同步**：Undo 时同步恢复或移除对应符号链接
- **SymlinkPath 持久化**：将实际符号链接路径写入 TrayItem 持久化

## Impact
- Affected specs: 文件导入显示、选择与暂存箱内操作、持久化与会话管理
- Affected code:
  - [TrayManager.cs](file:///d:/tool.v1/FileTray/src/FileTray/Services/TrayManager.cs) - 集成符号链接同步逻辑
  - [App.xaml.cs](file:///d:/tool.v1/FileTray/src/FileTray/App.xaml.cs) - 启动时初始化虚拟文件夹
  - [appsettings.json](file:///d:/tool.v1/FileTray/src/FileTray/appsettings.json) - 配置默认 ShellSyncPath
  - [AppSettings.cs](file:///d:/tool.v1/FileTray/src/FileTray/Models/AppSettings.cs) - 默认值调整
  - [SymbolicLinkService.cs](file:///d:/tool.v1/FileTray/src/FileTray/Services/SymbolicLinkService.cs) - 可能扩展冲突处理

## ADDED Requirements

### Requirement: 虚拟文件夹同步
系统 SHALL 在固定路径维护一个虚拟文件夹，其中包含指向 TrayItem 原始文件的符号链接，供外部软件直接访问。

#### Scenario: 添加文件时创建符号链接
- **WHEN** 用户通过拖拽、粘贴或导入对话框向 FileTray 添加文件
- **THEN** 系统在虚拟文件夹中为该文件创建符号链接（指向原始路径）
- **AND** 将创建的符号链接路径写入 TrayItem.SymlinkPath 并持久化

#### Scenario: 删除文件时移除符号链接
- **WHEN** 用户从 FileTray 移除单个或多个文件
- **THEN** 系统删除虚拟文件夹中对应的符号链接
- **AND** 不影响原始文件

#### Scenario: 清空时清空虚拟文件夹
- **WHEN** 用户执行清空操作
- **THEN** 系统删除虚拟文件夹中所有符号链接
- **AND** 不删除虚拟文件夹本身

#### Scenario: 撤销操作同步
- **WHEN** 用户执行撤销（Undo）
- **THEN** 系统根据撤销类型同步恢复或移除对应符号链接
  - 撤销"添加"时：移除对应符号链接
  - 撤销"删除"时：重新创建对应符号链接
  - 撤销"清空"时：重新创建所有对应符号链接

### Requirement: 文件名冲突处理
系统 SHALL 处理虚拟文件夹中的同名文件冲突，确保每个符号链接有唯一名称。

#### Scenario: 同名文件冲突
- **WHEN** 用户添加一个与虚拟文件夹中已有符号链接同名的文件
- **THEN** 系统为新符号链接添加数字后缀（如 `file (1).txt`、`file (2).txt`）
- **AND** 将实际使用的名称写入 SymlinkPath

### Requirement: 应用启动初始化
系统 SHALL 在应用启动时初始化虚拟文件夹，确保与持久化数据一致。

#### Scenario: 首次启动
- **WHEN** 应用首次启动且虚拟文件夹不存在
- **THEN** 系统创建虚拟文件夹目录

#### Scenario: 启动时同步
- **WHEN** 应用启动并加载持久化的 TrayItem
- **THEN** 系统清理虚拟文件夹中的孤立链接（无对应 TrayItem 或原始文件已失效）
- **AND** 为缺失符号链接的有效 TrayItem 重新创建链接

### Requirement: 符号链接权限降级处理
系统 SHALL 优雅处理因权限不足导致无法创建符号链接的情况。

#### Scenario: 权限不足
- **WHEN** 系统尝试创建符号链接但用户无权限（未开启开发者模式且非管理员）
- **THEN** 系统记录错误日志
- **AND** 不阻断文件添加到 TrayItem（文件仍加入窗口，仅虚拟文件夹同步失败）
- **AND** 可在托盘或状态栏提示用户开启开发者模式以启用完整功能

## MODIFIED Requirements

### Requirement: TrayManager 文件管理
TrayManager 在执行增删清空和撤销操作时，SHALL 同步维护虚拟文件夹中的符号链接。所有操作失败不应阻断主流程，仅记录日志。
