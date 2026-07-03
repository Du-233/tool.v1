# Master Prompt: 桌面悬浮文件暂存箱 (FileTray)

## 1. 项目背景

**项目名称：** FileTray —— 桌面悬浮文件暂存箱

**产品定位：** 一个始终悬浮在 Windows 桌面最前方的文件暂存箱，用户可从任意位置把文件收入其中，再通过拖拽、快捷键或文件夹识别三种方式送入其他软件，省去频繁返回桌面找文件的往返操作。

**目标用户：** 重度多任务办公者、内容创作者、普通桌面用户——核心诉求是减少在多个软件间切换时反复返回桌面找文件的时间。

**业务目标：**
- 用户能在不离开当前软件的情况下，把暂存箱中的文件送入目标软件。
- 暂存箱始终可见、可随时操作，不需要额外切换窗口。
- 支持任意格式文件的收入与分发，不改变原件在电脑中的位置。

---

## 2. MVP 范围

### 必须实现（V1.0）

| 模块 ID | 模块名称 | 核心能力 |
| --- | --- | --- |
| MOD-001 | 悬浮窗与收纳管理 | 始终置顶、可拖动缩放、可收纳到系统托盘、位置记忆 |
| MOD-002 | 文件收入 | 拖拽、Ctrl+V 粘贴、导入按钮三种方式收入文件/文件夹 |
| MOD-003 | 暂存区展示与查看 | 网格/列表展示图标+名称+类型，双击打开原件，失效标识 |
| MOD-004 | 选择与箱内操作 | 单击/Ctrl多选/Ctrl+A全选，右键菜单，复制/粘贴/删除/撤销 |
| MOD-005 | 文件输出到外部 | 拖拽到外部软件、Ctrl+C 复制到外部，复制语义原件保留 |
| MOD-006 | 文件夹识别对接 | 暂存箱作为 Windows 文件对话框中的"位置"出现（P0 最高风险） |
| MOD-007 | 持久化与会话管理 | 重启后内容保留、失效检测、一键清空（可撤销）、数量上限 |

### 暂不实现

- 文件内容编辑（暂存箱只中转不编辑）
- 在线云存储（V1.0 纯本地）
- 账号体系（单机工具无需账号）
- 文件格式转换
- 跨平台支持（macOS 等，V2.0 再考虑）
- 搜索/筛选/排序、缩略图预览、多分组标签页（V1.1 增强）
- 内置文件预览器（V1.0 依赖系统默认程序）

---

## 3. 技术栈

- **框架：** WPF (.NET 8, C# 12)
- **UI 架构：** MVVM（CommunityToolkit.Mvvm 源生成器）
- **DI 容器：** Microsoft.Extensions.DependencyInjection
- **系统托盘：** H.NotifyIcon.Wpf
- **持久化：** 本地 JSON 文件（System.Text.Json）
- **文件监听：** System.IO.FileSystemWatcher
- **Shell 集成：** COM Interop（Known Folder 注册 + Symbolic Link）
- **拖拽：** Win32 DoDragDrop + IDataObject（P/Invoke）
- **日志：** Serilog
- **测试：** xUnit + FluentAssertions
- **部署：** MSIX 或 WiX Installer
- **目标系统：** Windows 10 1809+ (build 17763+)

**选择理由：**
- WPF 的 COM 互操作是所有桌面框架中最成熟的，Shell Namespace Extension 资料最丰富，这是 MOD-006 的关键。
- `DoDragDrop` + `IDataObject` 可自定义拖拽数据格式，拖拽到外部软件是原生能力，无需额外封装。
- H.NotifyIcon.Wpf 是 WPF 系统托盘的成熟方案，支持 .NET 6+。
- C#/XAML 训练语料丰富，AI 编程助手生成质量高，MVP 迭代快。
- 相比 Tauri（拖拽源到外部软件是已知痛点）和 Electron（Shell COM 需 native addon，维护成本高），WPF 在系统集成维度风险最低。

**不选择其他框架的情况：**
- Tauri：拖拽源到外部软件需在 Rust 侧自实现 OLE 拖拽，社区成熟方案少；Shell NSE 在 Tauri 架构下注册复杂。
- Electron：`startDrag` 仅支持文件路径，无法自定义数据格式；Shell COM 需 native addon，ABI 随版本易碎。
- C++/Qt：系统集成最强但开发成本高，AI 生成质量中等，不适合 MVP 快速开发。

---

## 4. 架构原则

- 模块边界清晰，按 PRD 的 MOD-001 ~ MOD-007 划分服务职责，不盲目增加层级。
- 相关业务逻辑放在同一服务内，避免跨文件跳转。例如文件收入的所有逻辑（拖拽接收、剪贴板解析、导入对话框）统一在 `IntakeService` 中。
- 公共能力只有在被两个以上模块稳定复用时才抽离为独立服务。
- 类型定义集中放在 `Models/` 目录，服务接口定义集中放在 `Services/` 目录，避免重复定义。
- UI 层（Views/ViewModels）不直接访问文件系统或注册表，必须通过服务层。
- 服务层不包含 UI 逻辑，不引用 WPF 控件。
- 复杂规则（如撤销栈、失效检测、Shell 同步）需短注释说明原因；普通代码依靠命名表达意图。
- 暂存箱只管理文件路径引用，任何操作都不复制、不移动、不修改、不删除用户电脑中的原始文件。

---

## 5. 目录结构

```text
FileTray/
├── src/
│   └── FileTray/
│       ├── App.xaml                  # 应用资源字典
│       ├── App.xaml.cs               # 入口：DI 注册、生命周期、开机自启
│       ├── Models/
│       │   ├── TrayItem.cs           # 暂存条目数据模型
│       │   ├── OperationRecord.cs    # 撤销栈操作记录
│       │   └── AppSettings.cs        # 配置模型（上限、置顶、自启等）
│       ├── Services/
│       │   ├── ITrayManager.cs       # 核心：增删查清空、撤销协调
│       │   ├── TrayManager.cs
│       │   ├── IIntakeService.cs     # 文件收入（拖拽接收、剪贴板、导入对话框）
│       │   ├── IntakeService.cs
│       │   ├── IOutputService.cs     # 文件输出（拖拽源、剪贴板复制）
│       │   ├── OutputService.cs
│       │   ├── IPersistenceService.cs # JSON 持久化 + 启动恢复
│       │   ├── PersistenceService.cs
│       │   ├── IFileWatchService.cs  # 文件系统监听 + 有效性检测
│       │   ├── FileWatchService.cs
│       │   ├── IUndoService.cs       # 撤销栈管理
│       │   ├── UndoService.cs
│       │   ├── IClipboardService.cs  # 系统剪贴板读写（文件路径格式）
│       │   ├── ClipboardService.cs
│       │   ├── IShellSyncService.cs  # MOD-006：Known Folder 注册 + 符号链接同步
│       │   ├── ShellSyncService.cs
│       │   ├── ITrayIconService.cs   # 系统托盘管理
│       │   ├── TrayIconService.cs
│       │   └── WindowStateService.cs # 窗口位置/大小持久化
│       ├── ViewModels/
│       │   ├── MainViewModel.cs      # 主窗口 VM：绑定列表、命令协调
│       │   └── TrayItemViewModel.cs  # 单个条目 VM：图标、名称、选中态、失效态
│       ├── Views/
│       │   ├── MainWindow.xaml       # 悬浮窗 UI：标题栏、网格列表、工具栏
│       │   ├── MainWindow.xaml.cs    # 拖拽事件处理、窗口尺寸约束
│       │   └── TrayItemTemplate.xaml # 条目数据模板
│       ├── Native/
│       │   ├── Win32Api.cs           # P/Invoke：CreateSymbolicLink、RegisterHotKey 等
│       │   ├── ShellComInterop.cs    # COM：Known Folder 注册、IKnownFolderManager
│       │   └── DragDropInterop.cs    # COM：DoDragDrop、IDataObject、CF_HDROP
│       ├── Helpers/
│       │   ├── FileIconHelper.cs     # 获取系统文件类型图标
│       │   └── PathHelper.cs         # 路径规范化、短路径处理
│       ├── assets/
│       │   └── tray-icon.ico         # 托盘图标
│       ├── appsettings.json          # 默认配置
│       └── FileTray.csproj
├── tests/
│   └── FileTray.Tests/
│       ├── TrayManagerTests.cs
│       ├── UndoServiceTests.cs
│       ├── PersistenceServiceTests.cs
│       └── FileTray.Tests.csproj
├── installer/
│   └── FileTray.wixproj              # WiX 安装包项目
└── FileTray.sln
```

---

## 6. 模块职责

| 路径 | 职责 | 修改时机 |
| --- | --- | --- |
| `Models/TrayItem.cs` | 暂存条目的数据结构定义 | 新增字段或状态时改 |
| `Services/TrayManager.cs` | 核心协调器：管理条目集合、调用持久化、触发 Shell 同步、记录撤销操作 | 增删查逻辑变更时改 |
| `Services/IntakeService.cs` | 三种收入方式的实现：拖拽接收、剪贴板解析、文件对话框导入 | 收入逻辑或校验规则变更时改 |
| `Services/OutputService.cs` | 两种输出方式的实现：DoDragDrop 拖拽源、剪贴板复制文件路径 | 输出格式或行为变更时改 |
| `Services/PersistenceService.cs` | JSON 序列化/反序列化、启动时恢复、变更时自动保存 | 持久化格式或策略变更时改 |
| `Services/FileWatchService.cs` | FileSystemWatcher 监听原件路径、启动时全量有效性检测 | 监听策略或失效检测逻辑变更时改 |
| `Services/UndoService.cs` | 操作历史栈管理：记录操作、撤销恢复 | 撤销策略变更时改 |
| `Services/ClipboardService.cs` | 系统剪贴板文件路径格式读写 | 剪贴板格式变更时改 |
| `Services/ShellSyncService.cs` | MOD-006：注册 Known Folder、创建/删除符号链接、同步条目 | Shell 集成机制变更时改 |
| `Services/TrayIconService.cs` | 系统托盘图标、右键菜单、最小化/恢复 | 托盘行为变更时改 |
| `Services/WindowStateService.cs` | 窗口位置/大小/显示器信息的持久化与恢复 | 窗口记忆逻辑变更时改 |
| `ViewModels/MainViewModel.cs` | 主窗口数据绑定：条目列表、选中集合、命令定义 | UI 交互逻辑变更时改 |
| `Views/MainWindow.xaml` | 悬浮窗布局、网格视图、工具栏、空状态 | UI 布局变更时改 |
| `Native/Win32Api.cs` | Win32 API 的 P/Invoke 声明 | 新增系统 API 调用时改 |
| `Native/ShellComInterop.cs` | Shell COM 接口互操作定义 | Shell 集成接口变更时改 |
| `Native/DragDropInterop.cs` | 拖拽 COM 接口定义 | 拖拽数据格式变更时改 |

---

## 7. 数据模型

### TrayItem（暂存条目）

```csharp
public class TrayItem
{
    /// <summary>条目唯一 ID（GUID）</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary>原件绝对路径</summary>
    public string OriginalPath { get; set; } = string.Empty;

    /// <summary>显示名称（默认取文件名，可自定义）</summary>
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>条目类型：File 或 Directory</summary>
    public TrayItemType ItemType { get; set; } = TrayItemType.File;

    /// <summary>收入时间（UTC，用于排序）</summary>
    public DateTime AddedAt { get; set; } = DateTime.UtcNow;

    /// <summary>引用是否有效（原件是否存在）</summary>
    public bool IsValid { get; set; } = true;

    /// <summary>在 Shell 同步目录中对应的符号链接路径（MOD-006）</summary>
    public string? SymlinkPath { get; set; }
}

public enum TrayItemType
{
    File,
    Directory
}
```

说明：
- `OriginalPath`：暂存箱只记录路径引用，不复制/移动原件。双击打开时使用此路径。
- `IsValid`：启动时由 `FileWatchService` 全量检测，运行中由 `FileSystemWatcher` 增量更新。失效时设为 `false`，UI 层显示半透明+删除线。
- `SymlinkPath`：MOD-006 在 Shell 同步目录中创建的符号链接路径。不支持 MOD-006 时为 null。

### OperationRecord（撤销栈记录）

```csharp
public class OperationRecord
{
    /// <summary>操作类型</summary>
    public OperationType Type { get; set; }

    /// <summary>受影响的条目快照（深拷贝）</summary>
    public List<TrayItem> AffectedItems { get; set; } = new();

    /// <summary>操作时间</summary>
    public DateTime Timestamp { get; set; } = DateTime.UtcNow;
}

public enum OperationType
{
    Intake,    // 收入
    Delete,    // 删除
    Clear      // 清空
}
```

说明：
- 撤销栈仅保留本次会话内的操作，退出程序后清空。
- `Intake` 撤销 = 移除刚收入的条目；`Delete` 撤销 = 恢复被删条目；`Clear` 撤销 = 恢复全部条目。
- V1.0 撤销步数上限默认 50 步（可在 appsettings.json 配置）。

### AppSettings（配置模型）

```csharp
public class AppSettings
{
    /// <summary>暂存箱条目数量上限（默认 200）</summary>
    public int MaxItems { get; set; } = 200;

    /// <summary>撤销栈最大步数（默认 50）</summary>
    public int MaxUndoSteps { get; set; } = 50;

    /// <summary>是否开机自启（默认 true）</summary>
    public bool AutoStart { get; set; } = true;

    /// <summary>窗口是否始终置顶（默认 true）</summary>
    public bool AlwaysOnTop { get; set; } = true;

    /// <summary>Shell 同步目录路径（默认 %LOCALAPPDATA%\FileTray\Shell）</summary>
    public string ShellSyncPath { get; set; } = string.Empty;
}
```

---

## 8. API 与服务契约

### ITrayManager（核心管理器）

职责：管理暂存条目集合，协调持久化、Shell 同步和撤销记录。

| 方法 | 输入 | 输出 | 说明 |
| --- | --- | --- | --- |
| `AddItemsAsync` | `IEnumerable<string> paths` | `Result<List<TrayItem>>` | 收入文件路径列表，返回成功添加的条目和失败原因 |
| `RemoveItemsAsync` | `IEnumerable<string> itemIds` | `Result` | 移除指定条目（仅引用），记录撤销 |
| `ClearAllAsync` | 无 | `Result` | 清空所有条目，记录撤销 |
| `UndoAsync` | 无 | `Result<OperationType?>` | 撤销最近一步操作，返回操作类型 |
| `GetAllItems` | 无 | `IReadOnlyList<TrayItem>` | 获取当前所有条目（只读） |
| `GetSelectedItems` | 无 | `IReadOnlyList<TrayItem>` | 获取当前选中的条目 |
| `SetSelection` | `IEnumerable<string> itemIds` | void | 设置选中集合 |

**失败情况：**
- `AddItemsAsync`：路径无效/无权限 → 跳过并返回失败列表；已达上限 → 返回 `MaxItemsReached` 错误。
- `RemoveItemsAsync`：条目 ID 不存在 → 忽略，不报错。
- `UndoAsync`：撤销栈为空 → 返回 `null`，不报错。

### IIntakeService（文件收入）

职责：处理三种收入来源，提取文件路径并校验。

| 方法 | 输入 | 输出 | 说明 |
| --- | --- | --- | --- |
| `ParseDroppedPaths` | `IDataObject data` | `List<string>` | 从拖拽数据中提取文件路径列表 |
| `ParseClipboardFiles` | 无 | `List<string>` | 从系统剪贴板读取文件路径列表 |
| `ShowImportDialog` | 无 | `List<string>?` | 弹出系统文件选择对话框，返回选中路径（取消返回 null） |
| `ValidatePath` | `string path` | `bool` | 校验路径是否存在、是否有访问权限 |

### IOutputService（文件输出）

职责：将暂存条目以文件路径形式输出到外部软件。

| 方法 | 输入 | 输出 | 说明 |
| --- | --- | --- | --- |
| `StartDragExport` | `IEnumerable<TrayItem> items, UIElement source` | `DragDropEffects` | 启动 OLE 拖拽，将选中条目的原件路径作为 CF_HDROP 数据 |
| `CopyToClipboard` | `IEnumerable<TrayItem> items` | `Result` | 将选中条目的原件路径以文件格式写入系统剪贴板 |

**失败情况：**
- `StartDragExport`：条目含失效项 → 跳过失效项，仅拖出有效项，返回实际拖出数量。
- `CopyToClipboard`：条目全部失效 → 返回 `AllItemsInvalid` 错误。

### IFileWatchService（文件监听）

职责：监听原件路径变化，更新条目有效性状态。

| 方法 | 输入 | 输出 | 说明 |
| --- | --- | --- | --- |
| `CheckAllValidityAsync` | `IList<TrayItem> items` | `Task<int>` | 全量检测所有条目有效性，返回失效数量 |
| `StartWatching` | `IList<TrayItem> items` | void | 启动 FileSystemWatcher 监听原件路径 |
| `StopWatching` | 无 | void | 停止监听 |
| 事件 `ItemValidityChanged` | `string itemId, bool isValid` | 事件 | 条目有效性变化时触发 |

### IShellSyncService（MOD-006 Shell 同步）

职责：将暂存条目同步到 Shell 文件对话框可见的目录中。

| 方法 | 输入 | 输出 | 说明 |
| --- | --- | --- | --- |
| `RegisterKnownFolderAsync` | 无 | `Result` | 注册暂存箱目录为用户级 Known Folder（写入 HKCU） |
| `UnregisterKnownFolderAsync` | 无 | `Result` | 反注册 Known Folder（卸载时调用） |
| `CreateSymlinkAsync` | `TrayItem item` | `Result<string>` | 为条目创建符号链接，返回链接路径 |
| `RemoveSymlinkAsync` | `string symlinkPath` | `Result` | 删除符号链接 |
| `SyncAllAsync` | `IList<TrayItem> items` | `Task<int>` | 全量同步：创建缺失链接、删除多余链接，返回同步数 |

**失败情况：**
- `CreateSymlinkAsync`：无符号链接权限（SeCreateSymbolicLinkPrivilege）→ 返回 `SymlinkPermissionDenied`，触发降级提示。
- `RegisterKnownFolderAsync`：COM 注册失败 → 返回错误详情，MOD-006 功能标记为不可用。

### IUndoService（撤销栈）

职责：记录操作历史，支持撤销。

| 方法 | 输入 | 输出 | 说明 |
| --- | --- | --- | --- |
| `Record` | `OperationRecord record` | void | 压入操作记录，超过上限时移除最旧 |
| `Undo` | 无 | `OperationRecord?` | 弹出并返回最近一条记录（栈空返回 null） |
| `CanUndo` | 无 | `bool` | 是否可撤销 |
| `Clear` | 无 | void | 清空撤销栈（退出会话时调用） |

---

## 9. 状态管理规则

- **条目列表状态：** 由 `TrayManager` 内部的 `ObservableCollection<TrayItemViewModel>` 持有，通过 INotifyPropertyChanged 通知 UI。这是唯一的全局状态源。
- **选中状态：** 由 `MainViewModel.SelectedIds`（`HashSet<string>`）管理，绑定到 UI 的 `IsSelected` 属性。
- **窗口状态：** 位置、大小、是否置顶由 `WindowStateService` 持有并持久化。窗口关闭时保存，启动时恢复。
- **撤销栈状态：** 由 `UndoService` 内部 `Stack<OperationRecord>` 管理，会话内有效，退出清空。
- **条目有效性状态：** `TrayItem.IsValid` 字段，由 `FileWatchService` 更新，通过事件通知 `TrayManager` 刷新 UI。
- **UI 临时状态：** 拖拽中、右键菜单弹出等临时状态放在 View 的 code-behind 中，不进入 ViewModel。
- 不允许为了方便把所有状态塞进单个全局 store。

---

## 10. UI 与交互规范

### 主悬浮窗（MainWindow）

- 窗口始终置顶（`Topmost=true`），无边框（`WindowStyle=None`），半透明背景。
- 标题栏可拖动移动窗口位置；窗口边缘可拖动缩放。
- 最小尺寸：宽 280px，高 200px（确保至少显示 4 个文件图标）。
- 内容区采用网格视图（WrapPanel 或 UniformGrid），每个条目显示系统图标 + 文件名。
- 底部工具栏：导入文件按钮、清空按钮、条目计数显示。
- 空状态：居中显示"拖入文件或点击导入按钮"引导文字 + 虚线放置区域。

### 文件条目（TrayItemTemplate）

- 正常态：系统文件类型图标 + 文件名（过长截断，悬停 tooltip 显示完整路径）。
- 选中态：蓝色边框高亮。
- 失效态：半透明 + 图标删除线 + 文件名灰色。
- 交互：单击选中、Ctrl+点击多选、Ctrl+A全选、双击打开原件、右键弹出菜单。

### 右键菜单

```
打开
复制                    Ctrl+C
粘贴                    Ctrl+V
在资源管理器中定位
─────────────
删除                    Del
```

右键空白区域时弹出简化菜单：粘贴、清空、全选。

### 系统托盘

- 托盘图标常驻，左键单击恢复/隐藏悬浮窗。
- 右键菜单：显示/隐藏、退出。

### 交互约束

- 每个异步操作（收入、清空、检测）必须有 loading 反馈。
- 破坏性操作（清空）必须二次确认。
- 失效文件不可双击打开、不可拖出/复制，尝试时提示"文件已被移动或删除"。
- 达到上限时新增操作被阻止，提示"暂存箱已满（N/上限），请先清理"。

---

## 11. 错误处理与边界状态

必须覆盖以下场景：

| 场景 | 系统处理 | 用户看到 |
| --- | --- | --- |
| 拖入的文件已被删除/移动 | 跳过该文件，继续处理其余 | 提示"N 个文件无法添加，可能已被移动" |
| 拖入无权限的系统文件 | 跳过并记录 | 提示"N 个文件因权限不足无法添加" |
| 暂存箱已达上限 | 阻止新增 | 提示"暂存箱已满（N/上限），请先清理" |
| 粘贴时剪贴板无文件 | 忽略操作 | 轻提示"剪贴板中无文件" |
| 双击失效文件 | 阻止打开 | 提示"文件已被移动或删除，建议从暂存箱移除" |
| 目标软件不支持拖拽接收 | 拖拽无效 | 提示"该软件可能不支持拖拽，请用 Ctrl+C/V 粘贴" |
| 拖出失效文件 | 阻止操作 | 提示"文件已被移动或删除" |
| 多选拖出时部分失效 | 仅输出有效文件 | 提示"N 个文件因不存在被跳过" |
| 撤销栈为空时按 Ctrl+Z | 忽略操作 | 无反应 |
| 持久化文件损坏/丢失 | 以空状态启动，不崩溃 | 暂存箱为空，无报错弹窗 |
| 启动时检测到大量失效文件 | 逐个标记失效，不自动删除 | 失效文件半透明显示，可批量移除 |
| 多显示器窗口拖到已断开的显示器 | 检测显示器变化，移回主显示器 | 窗口出现在主显示器上 |
| 分辨率变化导致窗口超出屏幕 | 按比例调整窗口位置至可视区域 | 窗口完整可见 |
| 冷门软件对话框不识别暂存箱 | 不强制显示 | 用户走拖拽或 Ctrl+C/V 兜底 |
| 符号链接创建失败（无权限） | MOD-006 降级，仅拖拽/粘贴可用 | 设置页提示"文件夹识别需开启开发者模式或以管理员运行" |

---

## 12. 环境变量与配置

```json
// appsettings.json
{
  "MaxItems": 200,
  "MaxUndoSteps": 50,
  "AutoStart": true,
  "AlwaysOnTop": true,
  "ShellSyncPath": "",
  "Persistence": {
    "FilePath": "%LOCALAPPDATA%\\FileTray\\tray-data.json"
  },
  "Logging": {
    "Path": "%LOCALAPPDATA%\\FileTray\\logs\\",
    "MinimumLevel": "Information"
  }
}
```

规则：
- 不要把密钥写入代码（本项目无密钥需求，纯本地工具）。
- `ShellSyncPath` 为空时默认使用 `%LOCALAPPDATA%\FileTray\Shell`。
- 持久化文件路径默认在 `%LOCALAPPDATA%\FileTray\` 下，确保用户级权限可写。
- 配置项通过 `IOptions<AppSettings>` 注入，运行时只读。如需修改配置，编辑 appsettings.json 后重启。

---

## 13. 开发步骤

### Step 1: 项目脚手架与基础设施

**目标：**
创建可运行的 WPF .NET 8 项目，搭建 DI 容器、配置系统、日志基础设施。

**涉及文件：**
- `FileTray.sln`
- `src/FileTray/FileTray.csproj`
- `src/FileTray/App.xaml`
- `src/FileTray/App.xaml.cs`
- `src/FileTray/appsettings.json`
- `src/FileTray/Models/AppSettings.cs`

**实现内容：**
- 创建 .NET 8 WPF 项目，添加 NuGet 依赖：CommunityToolkit.Mvvm、Microsoft.Extensions.DependencyInjection、Microsoft.Extensions.Hosting、Serilog、H.NotifyIcon.Wpf。
- 在 `App.xaml.cs` 中配置 Generic Host，注册 DI 容器和配置系统。
- 配置 Serilog 日志输出到 `%LOCALAPPDATA%\FileTray\logs\`。
- 定义 `AppSettings` 模型，从 appsettings.json 加载配置。
- 创建空的 `MainWindow`，验证应用能启动并显示窗口。

**完成标准：**
- `dotnet build` 成功。
- 应用启动后显示一个空白窗口，无异常。
- 日志文件在 `%LOCALAPPDATA%\FileTray\logs\` 下生成。

**验证方式：**
```bash
dotnet build src/FileTray/FileTray.csproj
dotnet run --project src/FileTray/FileTray.csproj
```

---

### Step 2: 数据模型与持久化基础

**目标：**
实现 `TrayItem`、`OperationRecord` 数据模型和 JSON 持久化服务。

**涉及文件：**
- `src/FileTray/Models/TrayItem.cs`
- `src/FileTray/Models/OperationRecord.cs`
- `src/FileTray/Services/IPersistenceService.cs`
- `src/FileTray/Services/PersistenceService.cs`

**实现内容：**
- 实现 `TrayItem` 模型（含 Id、OriginalPath、DisplayName、ItemType、AddedAt、IsValid、SymlinkPath）。
- 实现 `OperationRecord` 模型和 `OperationType` 枚举。
- 实现 `PersistenceService`：使用 System.Text.Json 序列化/反序列化条目列表到 `%LOCALAPPDATA%\FileTray\tray-data.json`。
- 支持保存、加载、文件损坏时返回空列表（不抛异常）。
- 持久化文件不存在时自动创建空列表。

**完成标准：**
- 持久化服务能正确保存和加载 TrayItem 列表。
- 持久化文件损坏时不崩溃，返回空列表。
- 单元测试覆盖：空列表保存/加载、有数据保存/加载、损坏文件处理。

**验证方式：**
```bash
dotnet test tests/FileTray.Tests/FileTray.Tests.csproj --filter "PersistenceService"
```

---

### Step 3: MOD-001 悬浮窗与系统托盘

**目标：**
实现始终置顶的悬浮窗，支持拖动、缩放、最小化到托盘、窗口位置记忆。

**涉及文件：**
- `src/FileTray/Views/MainWindow.xaml`
- `src/FileTray/Views/MainWindow.xaml.cs`
- `src/FileTray/Services/WindowStateService.cs`
- `src/FileTray/Services/ITrayIconService.cs`
- `src/FileTray/Services/TrayIconService.cs`
- `src/FileTray/Native/Win32Api.cs`

**实现内容：**
- 主窗口设置 `WindowStyle=None`、`Topmost=true`、`AllowsTransparency=true`（或使用 `ResizeMode=CanResizeWithGrip`）。
- 自定义标题栏，鼠标拖动标题栏移动窗口（处理 `MouseLeftButtonDown` + `DragMove`）。
- 窗口边缘缩放：使用 Win32 `WM_NCHITTEST` 或自定义 resize grips。
- 最小尺寸约束：MinWidth=280, MinHeight=200。
- 最小化按钮：隐藏窗口（`Hide()`），不最小化到任务栏。
- 使用 H.NotifyIcon.Wpf 创建系统托盘图标，左键单击恢复窗口。
- 托盘右键菜单：显示/隐藏、退出。
- `WindowStateService`：窗口位置/大小变化时保存到持久化文件，启动时恢复。
- 多显示器处理：启动时检测窗口是否在可见屏幕范围内，超出则移回主显示器。
- 分辨率变化处理：监听 `SystemEvents.DisplaySettingsChanged`，窗口超出屏幕时调整。

**完成标准：**
- 窗口始终显示在最前方，不被遮挡（AC-001-01）。
- 可拖动到桌面任意位置，松手后停留（AC-001-02）。
- 可拖动边缘缩放，内容自适应（AC-001-03）。
- 点击最小化后窗口隐藏，托盘出现图标；点击托盘图标恢复（AC-001-04）。
- 关闭后重新打开，窗口位置和大小与上次一致（AC-001-05）。
- 多显示器/分辨率变化时窗口自动回到可见区域。

**验证方式：**
手动测试：启动应用 → 拖动窗口 → 缩放 → 最小化 → 托盘恢复 → 重启验证位置记忆 → 改变分辨率验证窗口可见性。

---

### Step 4: MOD-002 + MOD-003 文件收入与展示

**目标：**
实现三种文件收入方式和网格展示视图。

**涉及文件：**
- `src/FileTray/Services/ITrayManager.cs`
- `src/FileTray/Services/TrayManager.cs`
- `src/FileTray/Services/IIntakeService.cs`
- `src/FileTray/Services/IntakeService.cs`
- `src/FileTray/ViewModels/MainViewModel.cs`
- `src/FileTray/ViewModels/TrayItemViewModel.cs`
- `src/FileTray/Views/MainWindow.xaml`（更新）
- `src/FileTray/Views/TrayItemTemplate.xaml`
- `src/FileTray/Helpers/FileIconHelper.cs`

**实现内容：**
- `TrayManager`：管理 `ObservableCollection<TrayItemViewModel>`，实现 `AddItemsAsync`（调用 IntakeService 校验路径 → 创建 TrayItem → 加入集合 → 持久化 → 返回结果）。
- `IntakeService`：
  - `ParseDroppedPaths`：从 DragEventArgs 的 DataObject 中提取 `DataFormats.FileDrop` 格式的文件路径数组。
  - `ParseClipboardFiles`：从 `Clipboard.GetFileDropList()` 读取文件路径。剪贴板无文件时返回空列表。
  - `ShowImportDialog`：使用 `Microsoft.Win32.OpenFileDialog`（Multiselect=true，支持选择文件夹需用 `OpenFileDialog` + `ITemporaryFolderDialog` 或 Windows API Code Pack 的 `CommonOpenFileDialog`）。
  - `ValidatePath`：使用 `File.Exists` / `Directory.Exists` 校验路径存在性，try-catch 检测权限。
- `FileIconHelper`：使用 `System.Drawing.Icon.ExtractAssociatedIcon` 或 `Shell SHGetFileInfo` 获取系统文件类型图标，转为 `ImageSource`。
- `MainViewModel`：绑定 `Items`（ObservableCollection）、`HasItems`（计算属性）、`ItemCount`（计算属性）。实现 `ImportCommand`（调用 ShowImportDialog → AddItemsAsync）。
- `TrayItemViewModel`：包装 TrayItem，暴露 `Icon`（ImageSource）、`DisplayName`、`ItemType`、`IsValid`、`IsSelected` 属性。双击命令调用系统默认程序打开原件（`Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })`）。
- MainWindow XAML：
  - 顶部：标题栏（拖动区域 + 最小化/关闭按钮 + 条目计数）。
  - 中部：`ItemsControl` + `WrapPanel` 或 `UniformGrid`，使用 `TrayItemTemplate` 渲染每个条目。
  - 底部：工具栏（导入文件按钮、清空按钮）。
  - 空状态：当 `HasItems=false` 时显示引导文字 + 虚线拖放区域。
- 窗口级拖放：`AllowDrop=true`，处理 `DragOver`（设置 DragDropEffects.Copy）和 `Drop` 事件（调用 IntakeService.ParseDroppedPaths → TrayManager.AddItemsAsync）。
- Ctrl+V 粘贴：窗口 `KeyDown` 处理，调用 IntakeService.ParseClipboardFiles → TrayManager.AddItemsAsync。
- 条目右键菜单和选中逻辑在 Step 5 实现，本步骤先预留事件处理。

**完成标准：**
- 从桌面拖拽文件到暂存箱，文件出现在箱内，桌面原文件位置不变（AC-002-01）。
- 外部 Ctrl+C 文件后，暂存箱 Ctrl+V，文件出现在箱内（AC-002-02）。
- 点击导入按钮，弹出文件选择对话框，选中文件后确认，文件出现在箱内（AC-002-03）。
- 音频、视频、图片、文档、压缩包、文件夹均可成功收入（AC-002-04）。
- 收入操作完成后，原件位置和内容完全不变（AC-002-05）。
- 多文件同时拖入时，全部出现在箱内（AC-002-06）。
- 暂存箱内有文件时，列表正确显示图标和名称（AC-003-01）。
- 暂存箱为空时显示引导（AC-003-02）。
- 双击文件系统默认程序打开原件（AC-003-03）。
- 文件数量多时可滚动浏览（AC-003-05）。
- 文件名过长截断，悬停显示完整路径。

**验证方式：**
手动测试：拖拽各种格式文件 → 检查原件位置不变 → 粘贴收入 → 导入对话框 → 双击打开 → 空状态引导。

---

### Step 5: MOD-004 选择与箱内操作

**目标：**
实现文件选择、右键菜单、复制/粘贴/删除/撤销操作。

**涉及文件：**
- `src/FileTray/Services/IClipboardService.cs`
- `src/FileTray/Services/ClipboardService.cs`
- `src/FileTray/Services/IUndoService.cs`
- `src/FileTray/Services/UndoService.cs`
- `src/FileTray/ViewModels/MainViewModel.cs`（更新）
- `src/FileTray/Views/MainWindow.xaml`（更新）
- `src/FileTray/Views/TrayItemTemplate.xaml`（更新）

**实现内容：**
- `ClipboardService`：
  - `CopyToClipboard(items)`：使用 `Clipboard.SetFileDropList(StringCollection)` 将选中条目的原件路径写入系统剪贴板。
  - `HasFiles()`：检查剪贴板是否包含文件格式数据。
- `UndoService`：`Stack<OperationRecord>` 实现，`Record` 压栈（超限时 deque 底部），`Undo` 弹栈返回记录，`CanUndo` 检查栈非空。
- `TrayManager` 更新：
  - `RemoveItemsAsync`：移除条目 → 记录 `OperationRecord(Type=Delete, AffectedItems=深拷贝)` → 持久化。
  - `ClearAllAsync`：清空集合 → 记录 `OperationRecord(Type=Clear, AffectedItems=全部深拷贝)` → 持久化。
  - `AddItemsAsync` 更新：收入成功后记录 `OperationRecord(Type=Intake, AffectedItems=新增条目深拷贝)`。
  - `UndoAsync`：调用 `UndoService.Undo()` → 根据 Type 执行逆操作：
    - Intake → 从集合移除对应条目。
    - Delete → 恢复被删条目到集合。
    - Clear → 恢复全部条目到集合。
- `MainViewModel` 更新：
  - `SelectedIds`（HashSet<string>）管理选中状态。
  - `SelectItemCommand`：单击选中（清空其他选中，选中当前）。
  - `ToggleSelectCommand`：Ctrl+点击切换多选。
  - `SelectAllCommand`：Ctrl+A 全选。
  - `CopyCommand`（Ctrl+C）：调用 ClipboardService.CopyToClipboard(选中条目)。
  - `PasteCommand`（Ctrl+V）：调用 IntakeService.ParseClipboardFiles → TrayManager.AddItemsAsync。
  - `DeleteCommand`（Delete键）：调用 TrayManager.RemoveItemsAsync(选中IDs)。
  - `UndoCommand`（Ctrl+Z）：调用 TrayManager.UndoAsync。
  - `OpenCommand`（双击/右键打开）：Process.Start 打开原件。
  - `LocateInExplorerCommand`（右键）：使用 `Explorer.exe /select,"path"` 在资源管理器中定位原件。
- MainWindow XAML 更新：
  - 条目模板添加 `MouseLeftButtonDown` 处理（单击/Ctrl+点击）。
  - 条目添加 `ContextMenu`（右键菜单）：打开、复制、粘贴、在资源管理器中定位、删除。
  - 空白区域 `ContextMenu`：粘贴、清空、全选。
  - 窗口 `KeyDown` 处理 Ctrl+C/V/Z/A/Delete。
- 失效文件处理：失效条目不可双击打开，右键菜单中"打开"和"在资源管理器中定位"禁用或提示。

**完成标准：**
- 单击选中文件，Ctrl+点击多选，Ctrl+A全选，选中态视觉清晰（AC-004-01）。
- 右键弹出菜单，包含打开、复制、粘贴、删除、在资源管理器中定位（AC-004-02）。
- Ctrl+C 后在外部软件 Ctrl+V，文件正确粘贴到外部（AC-004-03）。
- Delete 从箱内移除条目，原件不受影响（AC-004-04）。
- Ctrl+Z 能撤销最近一步箱内操作：删除/收入/清空（AC-004-05）。
- "在资源管理器中定位"打开资源管理器并选中原件（AC-004-06）。
- 撤销栈为空时按 Ctrl+Z 无反应。
- 对失效文件执行"在资源管理器中定位"提示文件不存在。

**验证方式：**
手动测试：选中/多选/全选 → 右键菜单各功能 → 复制到外部软件粘贴 → 删除 → 撤销删除 → 收入后撤销收入 → 清空后撤销清空 → 失效文件操作。

---

### Step 6: MOD-005 文件输出到外部

**目标：**
实现从暂存箱拖拽文件到外部软件和 Ctrl+C 复制到外部。

**涉及文件：**
- `src/FileTray/Services/IOutputService.cs`
- `src/FileTray/Services/OutputService.cs`
- `src/FileTray/Native/DragDropInterop.cs`
- `src/FileTray/ViewModels/TrayItemViewModel.cs`（更新）
- `src/FileTray/Views/MainWindow.xaml.cs`（更新）

**实现内容：**
- `DragDropInterop.cs`：P/Invoke 声明 `DoDragDrop`、`RegisterClipboardFormat("Preferred DropEffect")`、`SHCreateFileDescriptor` 等。定义 `IDataObject` COM 接口和 `FORMATETC`/`STGMEDIUM` 结构。
- `OutputService.StartDragExport`：
  - 构建文件路径数组（选中条目的 OriginalPath，跳过失效项）。
  - 创建 `DataObject`，设置 `DataFormats.FileDrop` 格式为路径数组。
  - 设置 `PreferredDropEffect` 为 `DragDropEffects.Copy`（复制语义）。
  - 调用 `DragDrop.DoDragDrop(dragSource, dataObject, DragDropEffects.Copy)`。
  - 返回实际拖出的有效条目数量。
- `OutputService.CopyToClipboard`：调用 `ClipboardService.CopyToClipboard`（Step 5 已实现），此处负责过滤失效项。
- `TrayItemViewModel` 更新：添加 `MouseMove` 事件处理，当鼠标左键按住并移动时触发拖拽（检测 `e.LeftButton == MouseButtonState.Pressed` && 鼠标移动距离超过阈值）。
- MainWindow.xaml.cs 更新：处理条目的 `PreviewMouseLeftButtonDown` 和 `MouseMove` 事件，实现拖拽启动逻辑。如果当前有选中集合并从选中条目上开始拖拽，则拖出所有选中条目。
- 失效文件防护：拖拽启动前检查选中条目有效性，仅拖出有效项。如果全部失效，提示"文件已被移动或删除"。
- 拖拽完成后原件保留不移除（DataObject 使用 Copy 语义，不改变源）。

**完成标准：**
- 从暂存箱拖拽文件到微信聊天窗口，文件作为可发送附件出现（AC-005-01）。
- 从暂存箱拖拽文件到浏览器上传区域，文件被选中待上传（AC-005-02）。
- 暂存箱 Ctrl+C 后在目标软件 Ctrl+V，文件正确进入（AC-005-03）。
- 输出后暂存箱内文件条目仍然存在，状态不变（AC-005-04）。
- 多选文件可同时拖出或复制到目标软件（AC-005-05）。
- 拖出失效文件时提示"文件已被移动或删除"。
- 多选拖出时部分失效，仅输出有效文件并提示跳过数量。

**验证方式：**
手动测试：拖拽文件到微信 → 拖拽到浏览器上传 → Ctrl+C/V 到目标软件 → 多选拖出 → 拖出失效文件 → 验证箱内原件保留。

---

### Step 7: MOD-007 持久化与会话管理

**目标：**
实现重启后内容恢复、文件有效性检测、一键清空、数量上限。

**涉及文件：**
- `src/FileTray/Services/IFileWatchService.cs`
- `src/FileTray/Services/FileWatchService.cs`
- `src/FileTray/Services/TrayManager.cs`（更新）
- `src/FileTray/App.xaml.cs`（更新）

**实现内容：**
- `FileWatchService`：
  - `CheckAllValidityAsync`：遍历所有 TrayItem，用 `File.Exists`/`Directory.Exists` 检测 OriginalPath，更新 IsValid 字段。后台线程执行，不阻塞 UI。
  - `StartWatching`：为每个条目的父目录创建 `FileSystemWatcher`（监听 Renamed、Deleted、Created 事件）。当检测到原件路径变化时，更新对应条目的 IsValid 并触发 `ItemValidityChanged` 事件。
  - 合并多个条目在同一目录的 Watcher，避免创建过多 FileSystemWatcher 实例（按父目录分组）。
  - `StopWatching`：释放所有 FileSystemWatcher。
- `TrayManager` 更新：
  - `AddItemsAsync`：检查 `Items.Count + newItems.Count > MaxItems`，超限时返回错误，阻止新增。
  - 订阅 `FileWatchService.ItemValidityChanged` 事件，更新对应 TrayItemViewModel 的 IsValid 属性（Dispatcher 切换到 UI 线程）。
- `App.xaml.cs` 更新：
  - 启动时：加载持久化数据 → 创建 TrayManager → 启动 FileWatchService.CheckAllValidityAsync（后台，不阻塞窗口显示）→ 启动 FileWatchService.StartWatching。
  - 关闭时：保存持久化数据 → 停止 FileWatchService → 清空 UndoService。
  - 条目变更时自动触发持久化（防抖：500ms 内多次变更只保存一次）。
- 清空逻辑：`ClearAllAsync` 弹出确认对话框（`MessageBox.Show` with `MessageBoxButton.OKCancel`），确认后清空并记录撤销。
- 上限提示：`AddItemsAsync` 返回 `MaxItemsReached` 时，MainViewModel 弹出提示"暂存箱已满（N/上限），请先清理"。

**完成标准：**
- 添加文件后重启电脑，暂存箱内容恢复（AC-007-01）。
- 原件被删除后重启暂存箱，对应条目标记为失效状态（AC-007-02）。
- 点击清空并确认，所有条目移除，显示空状态（AC-007-03）。
- 清空后按 Ctrl+Z，条目恢复（AC-007-04）。
- 达到上限时新增文件被阻止，有明确提示（AC-007-05）。
- 持久化文件损坏时，暂存箱以空状态正常启动，不崩溃（AC-007-06）。
- 启动时有效性检测不阻塞界面，后台逐步标记失效。

**验证方式：**
手动测试：添加文件 → 重启验证恢复 → 删除原件验证失效标记 → 清空验证 → 撤销清空 → 达到上限验证提示 → 手动损坏 JSON 文件验证降级启动。

```bash
dotnet test tests/FileTray.Tests/FileTray.Tests.csproj --filter "TrayManager|UndoService|PersistenceService"
```

---

### Step 8: MOD-006 文件夹识别对接（POC 验证 + 实现）

**目标：**
让暂存箱作为 Windows 文件对话框中的"位置"出现，外部软件的上传/打开对话框能看到并进入暂存箱选文件。

> **这是 V1.0 最高风险步骤。** 必须先做 POC 验证可行性，再完整实现。

**涉及文件：**
- `src/FileTray/Native/ShellComInterop.cs`
- `src/FileTray/Native/Win32Api.cs`（更新）
- `src/FileTray/Services/IShellSyncService.cs`
- `src/FileTray/Services/ShellSyncService.cs`
- `src/FileTray/Services/TrayManager.cs`（更新）

**实现内容：**

**阶段 8a：POC 验证（单独执行，验证通过后再进入 8b）**

POC 目标：验证以下三个关键点是否可行：
1. 能否在 HKCU 下注册一个用户级 Known Folder，使其出现在文件对话框的导航窗格中。
2. 能否为暂存条目创建 NTFS 符号链接（Symbolic Link）指向原件，且文件对话框能透明地通过符号链接访问原件。
3. 符号链接权限问题：检测当前进程是否有 `SeCreateSymbolicLinkPrivilege`。如果没有，验证是否可以通过 app.manifest 请求 `requireAdministrator` 或引导用户开启开发者模式。

POC 实现：
- 在 `ShellComInterop.cs` 中定义 `IKnownFolderManager`、`IKnownFolder`、`KNOWNFOLDERID` 等 COM 接口。
- 在 `Win32Api.cs` 中 P/Invoke `CreateSymbolicLink`、`DeleteFile`、`RemoveDirectory`。
- 编写测试代码：创建 `%LOCALAPPDATA%\FileTray\Shell\` 目录 → 注册为 Known Folder → 创建一个测试符号链接 → 打开浏览器文件对话框验证可见性和可选取性。

POC 验证标准：
- Chrome/Edge 浏览器的"选择文件"对话框中，位置列表可见"FileTray"（AC-006-01）。
- 微信"发送文件"对话框中，位置列表可见"FileTray"（AC-006-02）。
- 进入 FileTray 后对话框显示符号链接文件（AC-006-03）。
- 选中文件并确认，文件正确传递给外部软件（AC-006-04）。
- 符号链接权限验证通过或找到可接受的降级方案。

> 如果 POC 验证符号链接方案因权限问题不可行，降级方案：
> - 方案 B：使用 Cloud Files API（CfApi）注册 Sync Root，创建占位文件。占位文件有真实路径，所有对话框兼容。实现复杂度更高，但无权限问题。
> - 方案 C：MOD-006 标记为 V1.1 功能，V1.0 仅保留 MOD-005 拖拽/粘贴兜底。

**阶段 8b：完整实现**

- `ShellSyncService`：
  - `RegisterKnownFolderAsync`：调用 `IKnownFolderManager.RegisterFolder` 注册 `%LOCALAPPDATA%\FileTray\Shell\` 为用户级 Known Folder（写 HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Desktop\NameSpace 和 HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\FolderDescriptions）。设置文件夹名称为"FileTray 暂存箱"和自定义图标。
  - `CreateSymlinkAsync(item)`：在 Shell 目录中创建符号链接，链接名使用 `item.Id`（避免同名冲突），指向 `item.OriginalPath`。文件条目用 `CreateSymbolicLink(linkPath, targetPath, 0)`，文件夹条目用 `CreateSymbolicLink(linkPath, targetPath, SYMBOLIC_LINK_FLAG_DIRECTORY)`。返回链接路径。
  - `RemoveSymlinkAsync(symlinkPath)`：文件链接用 `DeleteFile`，目录链接用 `RemoveDirectory`。
  - `SyncAllAsync(items)`：遍历 Shell 目录，删除不在 items 中的链接；遍历 items，为缺少链接的条目创建链接。返回同步操作数。
- `TrayManager` 更新：
  - `AddItemsAsync`：收入成功后调用 `ShellSyncService.CreateSymlinkAsync`，将 SymlinkPath 存入 TrayItem。
  - `RemoveItemsAsync`：移除条目前调用 `ShellSyncService.RemoveSymlinkAsync`。
  - `ClearAllAsync`：清空后调用 `ShellSyncService.SyncAllAsync(空列表)` 清理所有链接。
  - `UndoAsync`：撤销 Intake 时移除对应链接；撤销 Delete/Clear 时重新创建链接。
  - 启动时调用 `ShellSyncService.SyncAllAsync` 确保链接与条目一致。
- 失效文件在 Shell 目录中的处理：失效条目的符号链接仍然存在但指向不存在的目标。文件对话框中这些链接可能显示为不可选或选择后报错。考虑在条目标记失效时删除其符号链接，恢复有效性时重建。

**完成标准：**
- POC 验证通过（符号链接 + Known Folder 方案在 Chrome、微信中可用）。
- 在 Chrome/Edge 浏览器的"选择文件"对话框中，位置列表可见暂存箱（AC-006-01）。
- 在微信"发送文件"对话框中，位置列表可见暂存箱（AC-006-02）。
- 进入暂存箱后，对话框显示箱内真实文件列表（AC-006-03）。
- 选中文件并确认，文件正确传递给外部软件（AC-006-04）。
- 对于不识别暂存箱的软件，拖拽和 Ctrl+C/V 仍可完成文件输出（AC-006-05）。
- 在对话框中操作不会修改暂存箱内容（AC-006-06）。
- 收入/删除/清空条目时，Shell 目录中的符号链接同步更新。

**验证方式：**
手动测试：注册 Known Folder → 浏览器上传对话框选文件 → 微信发送文件对话框选文件 → 暂存箱增删条目后对话框内容同步 → 冷门软件走拖拽兜底。

---

### Step 9: 开机自启、集成测试与收尾

**目标：**
实现开机自启，进行端到端集成测试，完善错误处理和 README。

**涉及文件：**
- `src/FileTray/App.xaml.cs`（更新）
- `src/FileTray/Native/Win32Api.cs`（更新）
- `installer/FileTray.wixproj`
- `README.md`

**实现内容：**
- 开机自启：在 `App.xaml.cs` 启动时检查 `AppSettings.AutoStart`，通过写入注册表 `HKCU\SOFTWARE\Microsoft\Windows\CurrentVersion\Run` 注册自启项。
- 提供取消自启的能力（删除注册表项）。
- 集成测试：从空状态开始，完成完整主流程：收入文件（三种方式）→ 展示 → 选中 → 复制到外部 → 拖拽到外部 → 删除 → 撤销 → 清空 → 撤销 → 重启验证恢复 → 失效检测 → 文件夹识别验证。
- 错误处理审查：逐项检查第 11 节列出的所有边界场景，确保每个都有处理逻辑和用户提示。
- 日志审查：确保关键操作（收入、删除、清空、Shell 注册、错误）都有日志记录，便于问题排查。
- README.md：包含项目简介、技术栈、开发环境要求、启动方式、配置说明、测试命令、打包方式。
- WiX 安装包：配置安装路径、创建 `%LOCALAPPDATA%\FileTray\` 目录、注册 Known Folder（安装时以管理员权限执行）、设置开机自启注册表项。

**完成标准：**
- 开机自启功能正常，可在设置中开关。
- 所有关键路径可以从空数据状态跑通。
- 第 11 节列出的所有边界场景都有处理。
- 没有明显的控制台错误或未捕获异常。
- 日志文件记录关键操作和错误。
- README 包含启动、配置、测试和部署说明。
- 安装包能正确安装、注册 Known Folder、卸载时清理注册表和目录。

**验证方式：**
```bash
# 构建
dotnet build FileTray.sln -c Release

# 运行所有测试
dotnet test FileTray.sln

# 打包安装程序（需 WiX Toolset）
dotnet build installer/FileTray.wixproj -c Release
```
手动验证：安装 → 开机自启 → 完整主流程 → 卸载验证清理。

---

## 14. 测试策略

必须包含：

- **核心业务逻辑单元测试：**
  - `TrayManagerTests`：添加/删除/清空/撤销的完整流程，上限检查，并发安全。
  - `UndoServiceTests`：压栈/弹栈/超限丢弃/栈空处理。
  - `PersistenceServiceTests`：保存/加载/损坏文件/空文件/文件不存在。
  - `IntakeServiceTests`：路径校验、拖拽数据解析、剪贴板解析。
- **关键用户路径集成测试：**
  - 完整主流程：空状态 → 收入 → 展示 → 选中 → 输出 → 删除 → 撤销 → 清空 → 撤销 → 持久化恢复。
- **边界条件测试：**
  - 达到上限时新增被阻止。
  - 失效文件不可操作。
  - 持久化损坏降级启动。
  - 撤销栈为空时无副作用。
- **构建检查：**
  - `dotnet build` 无警告无错误。
  - `dotnet test` 全部通过。

建议命令：

```bash
# 构建
dotnet build FileTray.sln

# 运行测试
dotnet test FileTray.sln

# 类型检查（C# 编译时类型检查）
dotnet build FileTray.sln -warnaserror

# 打包
dotnet build installer/FileTray.wixproj -c Release
```

---

## 15. 验收标准

项目完成时必须满足：

- 暂存箱窗口始终显示在所有其他窗口最前方，不被遮挡（AC-001-01）。
- 用户可拖动窗口到桌面任意位置，可缩放大小（AC-001-02, AC-001-03）。
- 最小化到托盘后可从托盘恢复（AC-001-04）。
- 窗口位置和大小重启后恢复（AC-001-05）。
- 三种文件收入方式（拖拽、Ctrl+V、导入按钮）均可用（AC-002-01 ~ AC-002-03）。
- 任意格式文件可收入，原件位置和内容不变（AC-002-04, AC-002-05）。
- 多文件可同时收入（AC-002-06）。
- 文件列表正确展示图标和名称，空状态有引导（AC-003-01, AC-003-02）。
- 双击打开原件，失效文件有特殊标识和提示（AC-003-03, AC-003-04）。
- 选择操作（单击/Ctrl多选/Ctrl+A）和右键菜单完整（AC-004-01, AC-004-02）。
- Ctrl+C 复制到外部、Delete 删除、Ctrl+Z 撤销均可用（AC-004-03 ~ AC-004-05）。
- "在资源管理器中定位"功能正常（AC-004-06）。
- 拖拽和 Ctrl+C 两种输出方式均可将文件送入外部软件（AC-005-01 ~ AC-005-03）。
- 输出后箱内原件保留（AC-005-04），多选可同时输出（AC-005-05）。
- 重启后内容恢复，失效文件标记正确（AC-007-01, AC-007-02）。
- 清空可撤销，上限提示明确，持久化损坏不崩溃（AC-007-03 ~ AC-007-06）。
- MOD-006：常用软件（浏览器、微信）的文件对话框中暂存箱可见、可进入、可选取文件（AC-006-01 ~ AC-006-04）。
- 冷门软件可走拖拽/粘贴兜底（AC-006-05），对话框操作不影响箱内内容（AC-006-06）。
- 所有关键路径可以从空数据状态跑通。
- 没有明显的控制台错误或未捕获异常。
- README 包含启动、配置、测试和部署说明。

---

## 16. AI 编程助手执行规则

执行开发时必须遵守：

1. **每次只实现一个步骤。** 严格按照 Step 1 → Step 9 的顺序执行，不跳步、不合并步骤。每个步骤完成并验证通过后再进入下一步。
2. **开始编码前先阅读本步骤涉及文件。** 确保了解现有代码结构，不破坏已有逻辑。
3. **不要重构无关文件。** 只修改当前步骤涉及文件中列出的文件。如果发现其他文件有问题，记录在变更摘要中，不擅自修改。
4. **不要引入未说明的新框架或大型依赖。** 技术栈已在第 3 节明确，如需引入新 NuGet 包必须先说明理由。
5. **修改数据模型或服务接口时，必须同步更新相关调用方。** 接口变更需全链路更新，不留编译错误。
6. **每完成一步，运行对应验证命令。** 验证不通过不进入下一步。验证通过后在变更摘要中记录结果。
7. **如果发现需求与现有架构冲突，先说明冲突和建议方案，再继续。** 不要在不理解的情况下硬编码绕过。
8. **代码注释只解释复杂规则、边界条件和非显然取舍。** 不写重复代码含义的注释，不写"这是一个 XXX 方法"这类无信息量注释。
9. **保持 README 与实际启动方式一致。** 每次修改启动方式、配置项或依赖时同步更新 README。
10. **最终输出变更摘要、验证结果和剩余风险。** 每步结束时提供：修改了哪些文件、实现了什么功能、验证结果（通过/失败）、已知风险或待确认项。
11. **暂存箱只管理引用，绝不操作原件。** 任何代码不得复制、移动、修改、删除用户电脑中的原始文件。符号链接是指向原件的引用，不是原件副本。
12. **MOD-006 必须先做 POC（Step 8a）。** POC 验证通过后再进入完整实现（Step 8b）。POC 失败时按降级方案处理，不强行实现。
13. **所有 UI 操作切换到 UI 线程。** 后台线程更新 UI 必须通过 `Application.Current.Dispatcher.Invoke` 或 `Dispatcher.InvokeAsync`。
14. **服务层不引用 WPF UI 类型。** ViewModel 层是 UI 和服务层的边界，服务层只依赖 Models 和 .NET BCL。
```
