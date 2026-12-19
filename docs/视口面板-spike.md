# Rhino 视口面板 spike（feat/rhino-viewport）

目标：在 EasyBIM 的 WPF 界面里嵌入一个可停靠的 Rhino 视口面板，支持显示 / 旋转 / 缩放，关闭时安全摘挂并可重复开关。

> 状态：**Linux 上完成编译验证（Rhino 8 / Rhino 7 两条单腿 + RhinoWindows NuGet）；Windows + EasyBIM + Rhino 8 的真机交互/关闭/重复开关验证待执行**，步骤见第 5 节。

## 1. 嵌入方式调研（Rhino 8 + RhinoWindows）

| 方案 | 可用性 | 交互 | 结论 |
| --- | --- | --- | --- |
| `RhinoViewHost` | **RhinoWindows 8.36 与 8.0.23304（本项目编译版本）net48 中均不存在**（元数据扫描无该类型） | — | 排除 |
| `WindowsFormsHost` + `RhinoWindows.Forms.Controls.ViewportControl` | 存在（`System.Windows.Forms.Control`，`Viewport` 属性） | 仅预览，无完整导航/右键菜单 | 排除 |
| `Rhino.UI.Controls.ViewportControl`（Eto） | 存在，`Eto.Forms.Control`，仅 `Viewport` 属性 | 官方论坛明确为 view-only，缺少完整导航 | 排除 |
| **`RhinoView.Handle` + WPF `HwndHost` + Win32 `SetParent`** | RhinoCommon 稳定暴露 `RhinoView.Handle`（since 5.0） | **完整**：左键旋转、右键平移、滚轮缩放、选择/右键菜单 | **采用** |

补充事实：

- `mcneel/rhino.inside-revit` **没有**把 Rhino 视口嵌进 Revit 面板；它用 `RhinoCore(..., WindowStyle.Hidden, hostWnd)` 启动后显示 Rhino 自己的主窗口（RIR 风格是“Rhino 窗口浮在宿主上”）。
- 官方论坛确认 RhinoCommon 不提供“全功能视口嵌入”API，`ViewportControl` 只是只读预览；社区通过 `SetParent` 重挂 `RhinoView.Handle` 获得完整交互，但**提前 `Close()` 会造成显示管线黑屏/退出死锁**（2025-11 论坛帖复现）。
- 因此本项目采用“**只摘挂、不销毁**”的生命周期：面板关闭时把视口 HWND 挂回 Rhino 隐藏 frame 并隐藏；`RhinoView` 只在 `RhinoCore.Dispose()` 时由 Rhino 统一销毁。

参考见第 7 节。

## 2. 代码结构

新增独立项目 `src/EasyBim.RhinoInside.Viewport/`（net48 / x64，EasyBIM 无引用）：

```text
EasyBim.RhinoInside.Viewport/
  NativeMethods.cs            SetParent / SetWindowPos / SetWindowLong / 焦点等最小 Win32
  RhinoViewportSession.cs     在 Rhino UI 线程维护 RhinoDoc + RhinoView；Prepare/ZoomExtents
  RhinoViewportPreviewConduit.cs  示例 Box 的 DisplayConduit（不写入 Rhino 文档）
  RhinoViewportHost.cs        HwndHost：创建容器 HWND、挂入/摘出视口、resize、焦点
  RhinoViewportPanel.cs       可停靠 UserControl：状态栏 + 重置视图 + HwndHost 容器
  RhinoViewportWindow.cs      spike 工具窗（无任务栏、归属 EasyBIM 主窗口）
```

改动点（尽量少）：

- `src/EasyBim.RhinoInside.Core/RhinoUiThread.cs`（新增）：进程内唯一 Rhino UI 线程（STA + Dispatcher），供 `RhinoHost`、EasyBIM 命令、视口面板共用。
- `RhinoHost.Start/Stop` 编组到 `RhinoUiThread`；新增 `Stopping` / `Stopped` 事件。
- `Commands/RhinoStaInvoker` 改为委托 `RhinoUiThread`（M0 调用点不变，仍复用同一 STA）。
- `Commands/ShowRhinoViewportCommand.cs`（新增）：在 EasyBIM WPF UI 线程打开工具窗。
- `Addin/EasyBimPlugin.cs`：`Rhino.Inside` 选项卡新增“视口”分组 + “Rhino 视口面板”按钮（仅此一处 Addin 改动）。
- `build/RhinoApi.targets`：新增 `RhinoWindowsVersion`（Rhino 8 / 7 两套版本）。
- `scripts/deploy.ps1`：部署文件增加 `EasyBim.RhinoInside.Viewport.dll`。

## 3. 线程与生命周期

```text
EasyBIM 主 MTA 线程（EBDB.CmdRun）
  └─ ShowRhinoViewportCommand.Execute
       └─ Application.Current.Dispatcher.Invoke（EasyBIM 主 WPF 线程）
            └─ RhinoViewportWindow.Show（WPF 工具窗）
                 └─ RhinoViewportPanel.Loaded
                      └─ Task.Run → RhinoHost.Start
                           └─ RhinoUiThread.Invoke（专用 STA）
                                └─ Resolver.Initialize + new RhinoCore
                      └─ RhinoViewportSession.Prepare（同一 STA）
                           └─ RhinoDoc.Create(null) + Views.Add(floating:true)
                 └─ HwndHost.BuildWindowCore（主 WPF 线程）
                      └─ SetParent(RhinoView.Handle → HwndHost 容器)
```

- 面板 UI 与 HwndHost 在 EasyBIM 主 WPF 线程；RhinoCommon 调用全部在 `RhinoUiThread`。
- 视口 HWND 的 `SetParent`/`SetWindowPos` 在 WPF 线程执行（纯 Win32），避免面板销毁时跨线程等待 Rhino 线程。
- 关闭：`HwndHost.DestroyWindowCore` → `ShowWindow(SW_HIDE)` → `SetParent` 回 Rhino 隐藏 frame → 销毁容器；**不调用 `RhinoView.Close()`**。
- 重复打开：复用缓存 `RhinoView`，重新挂入新容器并 `ZoomExtents`。
- `RhinoHost.Stopping`：RhinoCore 释放前，面板在 Rhino UI 线程上同步摘挂，避免视口 HWND 被父窗口级联销毁。
- `RhinoHost.Stop()` 的编组带 30 s 超时，防止宿主退出时 RhinoCore.Dispose 反向等待消息循环导致无限阻塞。

## 4. Linux 构建结果（2026-12-18）

环境：Linux + .NET SDK 8.0.428 + NuGet 缓存（`RhinoCommon` / `RhinoWindows` / `Rhino.Inside`），EasyBIM 用 `build/EasyBim.Api.Stub` 占位。

```bash
dotnet build RhinoInsideEasyBim.sln -c Debug -p:Platform=x64 -p:RhinoVersion=8 --nologo
dotnet build RhinoInsideEasyBim.sln -c Debug -p:Platform=x64 -p:RhinoVersion=7 --nologo
```

结果：两条单腿均 **0 error**；仅有预期的 EBAPI stub 警告（Linux 无 EasyBIM）。

产物 `bin/Debug/R8/`（R7 同构）：

```text
EasyBim.RhinoInside.Addin.dll
EasyBim.RhinoInside.Commands.dll
EasyBim.RhinoInside.Core.dll
EasyBim.RhinoInside.Viewport.dll
EasyBim.RhinoInside.RhinoPlugin.rhp
Rhino.Inside.dll              （R7 为 RhinoInside.dll）
```

`RhinoWindows` 为编译引用（`IncludeAssets="compile"` + `PrivateAssets="all"`），输出目录**不会**出现 `RhinoWindows.dll` / `Eto*.dll` / `RhinoCommon.dll`，运行期由 Rhino.Inside 从本机 Rhino 安装目录解析。

## 5. Windows 验证步骤（待执行）

前置：Windows 10/11 x64、Rhino 8（实测基线 8.37.26307.15001）、EasyBIM 已安装、VS2022 或 .NET SDK 8。

### 5.1 构建与部署

```powershell
$env:EasyBimHome = "D:\Program Files\CSWADI EasyBIM"   # 按本机实际路径
.\scripts\build.ps1 -Configuration Debug -RhinoVersion 8
# 构建日志不能出现 EBAPI stub 警告
.\scripts\deploy.ps1 -EasyBimHome $env:EasyBimHome -IncludePdb -Apply
```

确认插件目录含 6 个文件：Addin / Commands / Core / **Viewport** / RhinoPlugin.rhp / Rhino.Inside.dll。

### 5.2 功能验证清单

1. 重启 EasyBIM（建筑专业），`Rhino.Inside` 选项卡下应出现“视口”分组和“Rhino 视口面板”按钮。
2. 点击按钮：工具窗立即出现，状态栏显示“正在启动 / 连接 Rhino.Inside…”。
3. 首次冷启动（参考 M0 约 13.5 s）后状态变为“Rhino 视口已连接：easyBIM 视口”，面板中出现 100×60×40 的示例 Box。
4. **显示**：Box 为着色显示，面板缩放/拉伸时视口跟随填满，无灰边、无花屏。
5. **旋转**：在视口内左键拖动，视角旋转；松开后画面稳定。
6. **平移/缩放**：右键拖动平移；滚轮缩放；右键菜单可弹出。
7. **焦点**：点击视口后滚轮/键盘直接作用于 Rhino 视口；`Tab` 离开再回来不崩溃。
8. **关闭**：点工具窗 X；窗口消失，EasyBIM 不崩溃，日志出现 `视口已摘挂并隐藏`；任务栏/桌面上不应残留 Rhino 浮动视口窗口。
9. **重复开关**：连续开关 5 次；第 2 次起状态应直接“已连接”，日志出现“RhinoCore 已启动，复用当前会话”，视口仍可旋转/缩放。
10. **与 M0 共存**：先开视口再点“Brep 转 Mesh”，M0 成功（复用同一 RhinoCore/STA）；再点“Rhino 视口面板”仍正常。
11. **真实退出**：用主窗口 X 正常关闭 EasyBIM（不要用 UIA `Close()`/强杀）；日志应出现 `RhinoCore 已释放`，进程正常结束。
12. **异常路径**：在命令窗口/日志确认无 `ViewportHost.Attach`、`ViewportPanel.Start` 异常。

日志：`%LOCALAPPDATA%\RhinoInsideEasyBIM\logs\m0-yyyyMMdd.log`，关注分类 `Viewport` / `ViewportHost` / `ViewportPanel` / `ViewportCommand` / `RhinoUiThread`。

### 5.3 判定标准

- 面板显示、旋转、缩放、resize、关闭、5 次重复开关全部通过；
- 关闭后不残留 Rhino 浮动窗口，EasyBIM 进程可正常退出；
- 与 M0 命令互不破坏；
- 日志无未处理异常。

## 6. 风险与后续

1. **跨线程 HWND 父子关系（最高风险）**：视口 HWND 属于 Rhino STA 线程，HwndHost 容器属于 EasyBIM 主 WPF 线程。Win32 允许跨线程 `SetParent`，但输入队列/焦点是社区已知的脆弱点。若真机出现焦点错乱或输入死锁，备选路径是把工具窗整体创建在 Rhino UI 线程（同线程，代价是无法停靠进 EasyBIM 主界面）。
2. **EasyBIM 没有公开停靠面板 API**：`easybim-api` 文档只暴露 Ribbon/命令；因此本 spike 用“归属主窗口的工具窗”承载，`RhinoViewportPanel` 本身是普通 `UserControl`，日后 EasyBIM 提供 DockablePane 契约时可直接作为面板内容复用。
3. **RhinoView 生命周期**：社区反馈提前 `Close()` 会导致黑屏/退出死锁。本实现不 Close，只在 `RhinoCore.Dispose` 时统一销毁；需在真机重点验证“关闭面板 → 新建/打开文档 → 再开面板”。
4. **M0 线程模型变化**：`RhinoStaInvoker` 现在委托 Core 的 `RhinoUiThread`，线程实体与名称不变，但属于对已验收 M0 路径的改动，Windows 上必须回归 M0（第 5.2 节第 10 项）。
5. **窗口样式**：对 `RhinoView.Handle` 去掉了 `WS_POPUP/WS_CAPTION/WS_THICKFRAME` 并加 `WS_CHILD`；Rhino 后续版本若调整视口窗口结构需重新验证。
6. **退出路径**：`OnShutdown → RhinoHost.Stop()` 仍在 EasyBIM 主线程调用，现改为编组到 Rhino UI 线程并带 30 s 超时；真实 X 退出路径此前在 M0 就未验证。
7. **RhinoWindows NuGet**：仅用于锁定 WPF/WinForms 互操作表面的编译版本，不部署、运行期由 Rhino.Inside 解析；若后续改用 RhinoWindows 的具体控件，需要重新评估部署清单。

## 7. 参考

- `mcneel/rhino.inside-revit`（MIT）：RhinoCore 启动、`/scheme`、`WindowStyle.Hidden`、宿主窗口句柄；其 UI 策略是显示 Rhino 自身窗口，未嵌入视口。
- RhinoCommon `RhinoView.Handle`：<https://developer.rhino3d.com/api/rhinocommon/type/rhino.display.rhinoview/>
- McNeel 论坛“Add RhinoView as a child to WPF window”：<https://discourse.mcneel.com/t/add-rhinoview-as-a-child-to-wpf-window/34478>（官方说明不提供全功能嵌入 API）
- McNeel 论坛“EmbeddingRhinoView in WPF Problem”（2025-11）：<https://discourse.mcneel.com/t/embeddingrhinoview-in-wpf-problem/212636>（SetParent 可交互，但 Close 后黑屏/死锁）
- McNeel 论坛“hidden viewport using the window handle”：<https://discourse.mcneel.com/t/hidden-viewport-using-the-window-handle/183462>（`GetParent` 取 frame HWND）
- `WindowsFormsHost` / `ViewportControl`：<https://discourse.mcneel.com/t/embedding-a-rhino-ui-controls-viewportcontrol-into-a-xaml-form/101311>
- `gitee.com/eb-worker/easybim-api`（MIT）：EasyBIM 插件/命令/Ribbon 契约；未发现 DockablePane API。
