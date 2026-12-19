# GH 编辑器嵌入 spike（feat/gh-editor-spike）

目标：在 EasyBIM 内做一个最小可行入口——Ribbon 按钮「GH 编辑器」打开一个窗口，优先把
`Grasshopper.GUI.GH_DocumentEditor` 以 `TopLevel = false` 嵌进 `WindowsFormsHost`，能打开/保存
`.ghx`、能触发 `NewSolution`，并用状态栏给出模式与求解信息。**只验证可行性，不追求完整编辑体验。**

> 状态：**Linux 上完成编译验证（Debug/Release × Rhino 8/7 四腿，0 error）；Windows + EasyBIM + Rhino 8
> 的真机嵌入/交互验证待执行**，步骤见第 5 节。若真机嵌入失败，代码会自动回退到独立 Grasshopper 窗口，
> 并把失败原因写进状态栏与日志（第 3 节）。

## 1. 调研：三条候选路径

调研依据：Grasshopper NuGet 包（`Grasshopper 7.0.20314.3001` / `8.0.23304.9001`）的程序集元数据、
随包 XML 文档（`Grasshopper.xml`）与 Grasshopper 1 SDK 官方文档。

| 类型 / 入口 | 事实 | 对嵌入的影响 |
| --- | --- | --- |
| `Grasshopper.GUI.GH_DocumentEditor` | `public class GH_DocumentEditor : System.Windows.Forms.Form`；只有 `public GH_DocumentEditor()` 无参构造（R7/R8 一致）；**没有公开的 `Document` 属性或带 `GH_Document` 的构造** | 是 WinForms `Form`，理论上可作为 `WindowsFormsHost` 的子控件；但文档绑定必须走 `ScriptAccess_*` 方法 |
| `GH_DocumentEditor.ScriptAccess_*` | `IsDocument()`、`NewDocument()`、`OpenDocument(string)`、`SaveDocumentAs(string)`、`IsDocumentModified()` 均为 public | 打开/保存 `.ghx`、判断是否有文档都可直接复用 GH 自己的脚本接口，不必碰内部字段 |
| `GH_DocumentEditor.Canvas` | 属性访问器是 **nonpublic**（设计器私有字段） | 拿文档要走 `Instances.ActiveCanvas.Document` 或 `Instances.DocumentServer` |
| `Grasshopper.GUI.Canvas.GH_Canvas` | `public class GH_Canvas : System.Windows.Forms.Control`；`Document` 只读属性 public | Canvas 也是 WinForms 控件，但单独构造 Canvas 不包含菜单/状态栏，不如直接用 `GH_DocumentEditor` |
| `Grasshopper.Instances` | `DocumentEditor`、`ActiveCanvas`、`DocumentServer`、`RunningHeadless` 均为 public；**`ActiveDocument` 只在 Rhino 8 的 Grasshopper 中存在** | 代码必须同时兼容 R7/R8：用 `ActiveCanvas.Document` + `DocumentServer` 兜底 |
| `Grasshopper.Plugin.GH_RhinoScriptInterface` | `LoadEditor()`（只加载）、`ShowEditor()`、`HideEditor()`、`OpenDocument(string)`、`SaveDocumentAs(string)`、`RunHeadless()` | 官方文档路径是“先 LoadEditor 再 ShowEditor”；`RunHeadless()` 会关闭 UI 相关初始化，编辑器路线不能调用 |
| `WindowsFormsHost` + `TopLevel = false` | `Form.TopLevel` 必须在窗口句柄创建前设置了才生效；`WindowsFormsHost.Child` 不接受顶层窗口 | 嵌入可行的前提是“编辑器实例创建后、显示前”完成 `TopLevel = false` |

结论：

- **首选**：`WindowsFormsHost` + 自建 `GH_DocumentEditor`（`TopLevel = false`、`FormBorderStyle = None`、`Dock = Fill`），
  再用 `ScriptAccess_NewDocument()` 装一个空文档。
- **次选**：走官方 `GH_RhinoScriptInterface.LoadEditor()` 初始化，再把 `Instances.DocumentEditor` 单例重挂为子控件
  （只有在该实例尚未创建句柄时才成立）。
- **兜底**：保留 Grasshopper 自己的顶层窗口（`ShowEditor()`），EasyBIM 窗口退化为“控制面板 + 状态栏”。

## 2. 代码结构

新增独立项目 `src/EasyBim.RhinoInside.GhEditor/`（net48 / x64，Grasshopper 仅 compile-only）：

```text
EasyBim.RhinoInside.GhEditor/
  EasyBim.RhinoInside.GhEditor.csproj   net48；引用 Core / Grasshopper（加载器）；导入 RhinoApi.targets + GrasshopperSdk.targets
  GhEditorCommand.cs                    EasyBIM IExternalCommand，命令字符串 EasyBim.RhinoInside.GhEditor.GhEditorCommand
  GhEditorWindow.cs                     纯代码 WPF：工具栏 + WindowsFormsHost + 状态栏
  GhEditorSession.cs                    GH 程序集加载、编辑器创建/挂接、打开保存、NewSolution、状态快照
  GhEditorStatus.cs                     状态 DTO（不含 Grasshopper 类型）
```

改动点（尽量少，避免和 Batch 4 冲突）：

- `src/EasyBim.RhinoInside.Addin/EasyBimPlugin.cs`：`M0 验证` 分组新增 **1 个按钮**「GH 编辑器」；
  `OnProLoad` 额外加载 `EasyBim.RhinoInside.GhEditor.dll`（命令程序集注册，缺失只记日志）。
- `RhinoInsideEasyBim.sln`：新增 **1 个项目**。
- `scripts/deploy.ps1`：部署清单加 **1 个文件** `EasyBim.RhinoInside.GhEditor.dll`。
- **未改** `EasyBim.RhinoInside.Grasshopper/`（GH 加载器、GhPlayer、GhEngine、工作流）与 GH 电池项目。

### 2.1 三种挂接策略（按顺序尝试，失败即记录）

`GhEditorSession.AttachCore()`：

1. **策略 1**：`new GH_DocumentEditor()` → `TopLevel = false` → `FormBorderStyle = None` → `Dock = Fill`
   → 加入宿主 `Panel` → `Show()` → `ScriptAccess_NewDocument()`（无文档时）。
   在此之前会先触发 `Instances.ComponentServer` 初始化，并补一次 `LoadExternalFiles(false)`，
   避免 Rhino 8 的外部 `.gha` 组件（Construct Box 等）变成 proxy。
2. **策略 2**：`GH_RhinoScriptInterface.LoadEditor()` → 取 `Instances.DocumentEditor` → 隐藏后尝试重挂为子控件。
3. **策略 3**：`LoadEditor()` + `ShowEditor()`，保留 GH 顶层窗口；EasyBIM 窗口显示回退原因。

每一次失败都会写入日志分类 `GhEditor` / `GhEditor.EmbedNew` / `GhEditor.EmbedLoaded` / `GhEditor.Standalone`，
状态栏第 1 行显示最终模式，回退时第 2 行给出策略 1/2 的失败原因。

### 2.2 线程模型

```text
EasyBIM EBDB.CmdRun（MTA）
  └─ GhEditorCommand.Execute
       └─ RhinoUiThread.Invoke（进程内唯一专用 STA，RhinoCore 所在线程）
            ├─ RhinoHost.Start(hostHandle)        复用/启动 RhinoCore（同一线程）
            ├─ new GhEditorWindow(...)             WPF 窗口 + WindowsFormsHost（同一 STA）
            └─ GhEditorSession.Create/Attach       Grasshopper 程序集加载 + GH_DocumentEditor
```

- Grasshopper 与 `GH_DocumentEditor` 必须在其宿主 RhinoCore 的线程上创建，因此窗口不放在 EasyBIM 主 WPF 线程，
  而是放在 `RhinoUiThread`（与视口 spike 的“Rhino 侧对象只在 Rhino 线程”结论一致）。
- 窗口非模态显示，命令立即返回；重复点击只 `Activate()` 已有窗口。
- JIT 边界：所有直接出现 Grasshopper 类型的方法都标注 `[MethodImpl(MethodImplOptions.NoInlining)]`，
  只在 `GrasshopperLoader.EnsureLoaded()` 成功后调用，避免程序集未就绪时提前解析类型。

### 2.3 生命周期

- 窗口关闭：`Detach()` 把编辑器从 `Panel.Controls` 移除并 `Hide()`，**不销毁** GH 单例；
  再次打开复用同一实例。
- `RhinoHost.Stopping`（RhinoCore 释放前，Rhino UI 线程）：先关闭 GH 编辑器窗口，再让 Rhino 正常退出。

### 2.4 功能与状态栏

| 控件 | 行为 |
| --- | --- |
| 打开 .ghx | `OpenFileDialog`（`*.ghx;*.gh`）→ `ScriptAccess_OpenDocument(path)` |
| 保存 / 另存为 | 无路径时弹 `SaveFileDialog` → `ScriptAccess_SaveDocumentAs(path)` |
| 新建定义 | `ScriptAccess_NewDocument()` |
| NewSolution | `ActiveCanvas.Document.NewSolution(true)`，记录耗时与 `SolutionState` |
| 状态栏 | 模式（嵌入/独立窗口）、GH 版本、当前文件、组件/参数数量、求解状态、是否修改、上次求解耗时、最后一条消息 |

## 3. 回退判定（真机怎么确认走了哪条路）

日志：`%LOCALAPPDATA%\RhinoInsideEasyBIM\logs\m0-yyyyMMdd.log`，分类 `GhEditor*`。

- 嵌入成功：`GH 编辑器已嵌入 WindowsFormsHost（TopLevel=false）。` 或
  `GH 编辑器已嵌入（复用 LoadEditor 创建的单例）。`
- 回退：`已退回 Grasshopper 独立窗口；嵌入失败原因见状态栏。` + 两条 `策略 N ...失败：...` 记录。
- 常见失败原因（代码里逐条记录异常类型与消息）：
  - `TopLevel` 在句柄创建后不可修改 → `InvalidOperationException`；
  - `WindowsFormsHost.Child` 拒绝顶层窗口 → `ArgumentException`；
  - `GH_DocumentEditor` 构造时 GH 内核未初始化 → `NullReferenceException` / `TypeInitializationException`。

## 4. Linux 构建结果（2026-12-19）

环境：Linux + .NET SDK 8.0.428 + 本地 NuGet 缓存（`Grasshopper` / `RhinoCommon` / `Rhino.Inside`），
EasyBIM 用 `build/EasyBim.Api.Stub` 占位。

```bash
for cfg in Debug Release; do
  for rv in 8 7; do
    dotnet build RhinoInsideEasyBim.sln -c $cfg -p:Platform=x64 -p:RhinoVersion=$rv --nologo
  done
done
```

结果：**四腿均 0 error**；仅剩 2 条预期警告（`Addin` / `Commands` 未找到真实 `EBAPI.dll`，使用 stub）。

产物（`bin/<cfg>/R<rv>/`，四腿同构）：

```text
EasyBim.RhinoInside.GhEditor.dll   （新增）
EasyBim.RhinoInside.Addin.dll
EasyBim.RhinoInside.Commands.dll
EasyBim.RhinoInside.Core.dll
EasyBim.RhinoInside.Grasshopper.dll
EasyBim.RhinoInside.Viewport.dll
EasyBim.RhinoInside.RhinoPlugin.rhp
Rhino.Inside.dll（R7 为 RhinoInside.dll）
```

校验：`bin/` 全树没有 `Grasshopper.dll`、`GH_IO.dll`、`RhinoCommon.dll`、`EBAPI.dll`、`Rhino.UI.dll`、`Eto*.dll`
（Grasshopper 以 `IncludeAssets="compile"` + `PrivateAssets="all"` 引用，`Directory.Build.targets`
的 `RemoveRhinoRuntimeAssemblies` 再兜底清理）。

## 5. Windows 验证步骤（待执行）

前置：Windows 10/11 x64、Rhino 8（基线 8.37.26307.15001）、EasyBIM 已安装、VS2022 或 .NET SDK 8。

### 5.1 构建与部署

```powershell
$env:EasyBimHome = "D:\Program Files\CSWADI EasyBIM"   # 按本机实际路径
.\scripts\build.ps1 -Configuration Debug -RhinoVersion 8
# 构建日志不能出现 EBAPI stub 警告
.\scripts\deploy.ps1 -EasyBimHome $env:EasyBimHome -IncludePdb -Apply
```

确认插件目录 `%EasyBimHome%\Plugins\RhinoInsideEasyBIM` 含 `EasyBim.RhinoInside.GhEditor.dll`。

### 5.2 功能验证清单

1. 重启 EasyBIM（建筑专业），`Rhino.Inside` 选项卡 → `M0 验证` 组出现「GH 编辑器」按钮。
2. 点击按钮：窗口出现，状态栏先显示“正在加载 Grasshopper 程序集并创建编辑器 …”。
3. 首次冷启动后状态栏第 1 行应为 `模式：嵌入 WindowsFormsHost（GH_DocumentEditor, TopLevel=false）`。
   - 若显示 `模式：独立窗口（fallback）`，记录第 2 行回退原因与日志，**判为 fallback 通过、嵌入失败**。
4. 嵌入成功时：窗口中间出现 GH 画布与 GH 自带菜单/状态栏；拖拽窗口边缘时画布跟随缩放，无严重闪烁/错位。
5. 拖一个 `Number Slider` + `Construct Point` 到画布，点「NewSolution」：状态变 `Completed`，状态栏显示耗时，
   Rhino 视口中出现 GH 预览（若预览被禁用则至少状态为 Completed）。
6. 「保存」→ 选路径存成 `.ghx`；关闭窗口；重启 EasyBIM 或重开窗口 → 「打开 .ghx」能载入同一文件并显示组件。
7. 中文路径 / 含空格路径各存一次、开一次。
8. 连续开关窗口 5 次：第 2 次起应复用编辑器（日志 `复用已创建的 GH 编辑器`），不出现第二个 GH 窗口、不崩溃。
9. 与既有功能共存：先开「GH 编辑器」再点「Brep 转 Mesh」→ M0 成功；再点「运行 GH 定义」→ 观察是否报
   headless/线程错误（见风险 2）。
10. 正常关闭 EasyBIM 主窗口：日志出现 `GH 编辑器` 摘挂与 `RhinoCore 已释放`，进程正常退出，无残留窗口。
11. 异常路径：日志中不应出现未处理异常；`GhEditor.LoadExternalFiles` 若报错，记录但不影响编辑器可用性。

### 5.3 判定标准

- 嵌入模式：画布可见可交互（拖拽组件、连线、`NewSolution` 生效），窗口缩放正常；
- 打开/保存 `.ghx` 往返一致，状态栏文件路径/对象数正确；
- 关闭与 5 次重复开关不崩溃、不重复创建窗口；
- 若嵌入不可行：fallback 独立窗口可用，且状态栏 + 日志完整记录原因（本 spike 允许）。

## 6. 限制与风险

1. **嵌入未经真机验证（最高风险）**：`GH_DocumentEditor` 只有无参构造、`Document` 绑定走 `ScriptAccess_*`，
   且 `TopLevel = false` 必须在句柄创建前生效。若策略 1/2 都失败，只能用独立窗口；这是 spike 的已知边界。
2. **headless 与编辑器互斥**：`RunHeadless()` 会关闭 GH 的 UI 初始化。若本进程先跑过「运行 GH 定义」/「GH 工作流」，
   再打开编辑器，可能不完整或失败（代码会记录警告）。约定：**先开编辑器，再跑 headless 工作流**；反之需重启 EasyBIM。
   同理，编辑器会话存在时再跑 headless 工作流也需要真机确认。
3. **EasyBIM 命令程序集注册是假设**：按钮命令字符串指向 `EasyBim.RhinoInside.GhEditor.GhEditorCommand`，
   由 `OnProLoad` 通过 `APIAssemblyManager.LoadCommandAssembly` 注册。若 EasyBIM 只索引首个命令程序集，
   fallback 是把 `GhEditorCommand`（约 30 行）挪到 `EasyBim.RhinoInside.Commands` 项目，其余代码不动。
4. **WinForms / WPF 空域（airspace）**：GH 编辑器是 WinForms 子窗口，WPF 的下拉/对话框可能被它遮挡；
   GH 自己的浮动窗口（组件搜索、帮助、颜色选择器等）是顶层窗口，可能落到 EasyBIM 主窗口后面。
   本 spike 只用 `OpenFileDialog`/`SaveFileDialog`（模态）规避。
5. **GH 单例生命周期**：`Instances.DocumentEditor` 是进程单例，关闭窗口只摘挂不销毁；
   若在别的路径里调用 `CloseForReal()`，后续重开会拿到已释放实例（本实现不调用）。
6. **R7/R8 API 差异**：`Instances.ActiveDocument` 仅 Rhino 8 存在，代码改用 `ActiveCanvas.Document` +
   `DocumentServer` 枚举，四腿编译通过，但 R7 真机仍未验证。
7. **net48 + Rhino 8 的 GH_Canvas 已知问题**：社区报告过 .NET Framework 宿主里 GH 画布异常
   （见参考 4），若真机复现，需要评估改 net8-windows 或改用独立窗口。
8. **范围外**：GH 文档与当前 Rhino 文档的关联、Bake 策略、GH 电池面板/参数联动、多文档标签页、
   `.gh` 二进制格式兼容、停靠面板（EasyBIM 尚无 dock 契约）均不在本 spike 内。
9. **发布打包未改**：`.github/workflows/release.yml` 的打包清单尚未加入 `EasyBim.RhinoInside.GhEditor.dll`
   （构建发布线负责，避免本 spike 与 Batch 4 冲突）；合并前需由构建发布角色补一行，否则 Release 包里没有该按钮的实现。

## 7. 参考

- Grasshopper 1 SDK `GH_DocumentEditor`：<https://developer.rhino3d.com/api/gh1/type/grasshopper.gui.gh-documenteditor/>
- Grasshopper 1 SDK `GH_RhinoScriptInterface`：<https://developer.rhino3d.com/api/grasshopper/html/T_Grasshopper_Plugin_GH_RhinoScriptInterface.htm>
- `GH_RhinoScriptInterface.OpenDocument`：<https://developer.rhino3d.com/api/grasshopper/html/M_Grasshopper_Plugin_GH_RhinoScriptInterface_OpenDocument.htm>
- 社区：GH under .NET Framework not loading in Rhino 8（GH_Canvas exception）：<https://discourse.mcneel.com/t/gh-under-net-framework-not-loading-in-rhino8-gh-canvas-exception/188397>
- 社区：Rhino.Inside 中打开 GH 文档与 `DocumentServer` 的关系：<https://discourse.mcneel.com/t/grashopper-document-open-inside-wpf-application/212254>
- `WindowsFormsHost`（WPF ↔ WinForms 互操作）：<https://learn.microsoft.com/dotnet/api/system.windows.forms.integration.windowsformshost>
- 本仓库既有结论：`docs/视口面板-spike.md`（Rhino 对象只在 Rhino UI 线程创建/使用）、`docs/GH-Player-验证.md`（GH 程序集加载顺序与线程约束）。
