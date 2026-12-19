# rhino.inside-easyBIM

在 EasyBIM 宿主内通过 Rhino.Inside 启动 Rhino，并逐步打通 Rhino 与 BIM 工作流。

当前阶段：**M0 已在真实 EasyBIM 宿主内验证通过（2026-12-18，EasyBIM 2025-3.73 + Rhino 8.37，正式 Ribbon 入口完成 Brep→Mesh：6 Mesh / 24 顶点 / 6 面，RhinoCore 冷启动约 13.5 s 且二次点击复用同一会话）；GH Player、20 个 EasyBIM GH 组件与「GH 工作流」入口代码完成，四腿编译通过，Windows 运行时未验证。**

已完成：

- **M0**：在 EasyBIM 插件命令中启动 Rhino.Inside 并完成一次 Brep→Mesh。
- **GH Player**：在插件进程内加载 Rhino 自带的 Grasshopper，headless 运行 `.ghx`，把输出几何 Bake 到 Rhino 文档，并提供无宿主 harness 做 20 次重复验证。
- **GH EasyBIM 组件（第一批只读）**：8 个只读组件（Document / Layers / Query Elements / Element Identity / Element Parameters / Element Geometry / Selection / Brep→Mesh），通过 `IEasyBimGateway` 与 EasyBIM 解耦。
- **GH EasyBIM 组件（第二批写回）**：6 个写回组件（Transaction / Element By UniqueId / Add Element / Set Parameter / Delete Element / Transform Element），支持自动短事务、外层事务、失败回滚。
- **GH EasyBIM 组件（第三批 RIR 上下文）**：6 个上下文组件（Views / Levels / Grids / Categories / Types / Selection Set），补齐 RIR 风格的视图、标高、轴网、类别、类型与选择集入口。
- **GH 工作流**：Ribbon「GH 工作流」→ 工作流列表 → 填写 metadata 输入 → headless 运行 → 结果日志，可选 Bake；工作流目录与 `workflow.json` 格式见文档。

## M0 目标

在 EasyBIM 的插件命令中执行：

```csharp
RhinoInside.Resolver.Initialize();
new RhinoCore(args, WindowStyle.Hidden, hostWindowHandle);
```

随后创建一个 Box Brep 并转换为 Mesh，校验 Brep 有效性、Mesh 顶点/面数与包围盒。

## GH Player 目标

在 EasyBIM 插件进程内加载 Rhino 自带的 Grasshopper（`Grasshopper.dll` / `GH_IO.dll` 从 Rhino 安装目录加载，不复制），用 `GH_DocumentIO` 读取 `.ghx`，构造 headless `GH_Document`，设置输入参数、`NewSolution` 求解，读取输出参数并转换为 Rhino 几何，最后按需 Bake 到当前文档。该阶段不依赖 easybim-api。

## 目录结构

```text
src/
  EasyBim.RhinoInside.Core/         Rhino.Inside 启动、M0 Brep→Mesh、日志、宿主窗口
  EasyBim.RhinoInside.Contracts/    GH 组件与宿主之间的不可变 DTO、IEasyBimGateway、错误码
  EasyBim.RhinoInside.Interop/      EasyBIM 网关实现（Stub 内存网关 + EbapiEasyBimGateway 骨架）
  EasyBim.RhinoInside.Grasshopper/  GH 宿主层：加载 GH、headless 求解、输出几何、UI 线程调度
  EasyBim.RhinoInside.Grasshopper.EasyBim/  20 个 EasyBIM GH 组件（.gha：8 只读 + 6 写回 + 6 上下文）
  EasyBim.RhinoInside.Commands/     EasyBIM IExternalCommand 命令
  EasyBim.RhinoInside.Viewport/    WPF Rhino 视口面板（HwndHost + RhinoView.Handle，spike）
  EasyBim.RhinoInside.Addin/        EasyBIM IExternalApplication 入口 + Ribbon
  EasyBim.RhinoInside.RhinoPlugin/  独立 .rhp 插件与验证命令
tools/
  EasyBim.RhinoInside.GhHarness/    无 EasyBIM 宿主的 net48 控制台验证 harness
build/
  RhinoApi.targets                  Rhino 7/8 API 版本矩阵
  GrasshopperSdk.targets            Grasshopper 7/8 编译引用（不复制到输出）
  EasyBim.Api.Stub/                 无 EasyBIM 环境的编译占位程序集（禁止部署）
config/
  RhinoInsideEasyBIM.config        EasyBIM 插件注册模板
scripts/
  build.ps1 / deploy.ps1            Windows 构建与部署
samples/
  gh/generate-sample.ps1            生成最小示例 .ghx（Number Slider → Construct Box）
docs/
  M0-手动验证.md                     Windows 验证结论、判定标准、调试启动方式、排障与真机踩坑记录
  GH-Player-验证.md                  GH 加载顺序、线程约束、示例与 harness 验证
  GH-EasyBIM-Components.md           EasyBIM GH 组件清单、典型连线、Windows 验证与 [待确认] 项
  GH-Workflow.md                     GH 工作流目录、workflow.json、运行入口、Stub/真实网关与排错
  视口面板-spike.md                 Rhino 视口嵌入调研、代码结构、Windows 验证步骤与风险
```

## 构建

```powershell
$env:EasyBimHome = "C:\Users\<你>\AppData\Local\CSWADI EasyBIM"
.\scripts\build.ps1 -Configuration Debug -RhinoVersion 8
```

要求：

- Windows x64；
- .NET Framework 4.8；
- Rhino 8（预留 `-p:RhinoVersion=7` 的 Rhino 7 单腿）；
- EasyBIM 安装目录含 `EBAPI.dll` / `Fluent.dll` 与 `PluginsConfig\`。

产物位于 `bin\<Configuration>\R8\`（Rhino 7 为 `R7`）。Linux/CI 无 EasyBIM 时会自动使用 `build/EasyBim.Api.Stub` 占位程序集，只证明代码可编译，产物不可部署。

## 部署

```powershell
.\scripts\deploy.ps1 -EasyBimHome "$env:EasyBimHome" -Apply
```

## 验证

M0：见 [M0 手动验证](docs/M0-手动验证.md)。关键入口：

- EasyBIM：`Rhino.Inside` 选项卡 → `Brep 转 Mesh`。
- EasyBIM：`Rhino.Inside` 选项卡 → `Rhino 视口面板`（视口 spike，见 [视口面板 spike](docs/视口面板-spike.md)）。
- 独立 Rhino 8：以 `/netfx` 模式启动后加载 `EasyBim.RhinoInside.RhinoPlugin.rhp` → 命令 `EasyBimM0BrepToMesh`。

GH Player：见 [GH Player 验证](docs/GH-Player-验证.md)。关键入口：

- EasyBIM：`Rhino.Inside` 选项卡 → `运行 GH 定义`（选择 `.ghx`，报告输出并 Bake 到当前文档）。
- 无宿主 harness（不启动 EasyBIM）：

```powershell
# 1) 生成示例定义（必须由 GH 自身序列化，Windows）
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe --make-sample .\samples\gh\minimal-box.ghx
# 2) 重复 20 次验证加载、求解、输出
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe .\samples\gh\minimal-box.ghx --iterations 20
```

- 独立 Rhino 8：`EasyBimRunGhDefinition`（输入 `.ghx` 路径）。

GH EasyBIM 组件：见 [GH EasyBIM 组件](docs/GH-EasyBIM-Components.md)。关键入口：

- 构建产物：`bin\<Configuration>\R<7|8>\EasyBim.RhinoInside.Grasshopper.EasyBim.gha`；
- 把 `.gha` 与同目录的 `EasyBim.RhinoInside.*.dll` 放入 Grasshopper `Libraries` 目录；
- 在 GH 中搜索 `EasyBIM` 分类，使用 `EasyBIM Document` / `EasyBIM Query Elements` / `EasyBIM Selection` 取数；
- 典型连线：`Query Elements → Element Identity → Element Parameters`、`Query Elements → Element Geometry → Brep → Mesh`；
- 写回连线：`EasyBIM Transaction → Add / Set Parameter / Delete / Transform`；事务组件实验性，不可靠时断开 Transaction 输入，使用每个写组件的自动短事务；
- 上下文连线：`EasyBIM Document → Views / Levels / Grids / Categories`，`Categories → Types`，`Query Elements / Selection → Selection Set`；
- 无 EasyBIM 验证：设置 `EASYBIM_USE_STUB=1` 启用 Stub 内存网关，或运行 `EasyBim.RhinoInside.GhHarness.exe --write-smoke` / `--context-smoke`；
- 当前 `EbapiEasyBimGateway` 为骨架，未实现真实 EasyBIM 读写；API 不可用或写失败时会给出可操作 RuntimeError + 结构化 Report，不静默返回空。

GH 工作流：见 [GH 工作流](docs/GH-Workflow.md)。关键入口：

- Ribbon → `Rhino.Inside` →「GH 工作流」；
- 工作流目录：`%LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows`，可用 `EASYBIM_WORKFLOW_DIR` 覆盖；
- 每个工作流 = `.ghx` + 可选 `workflow.json`（name/description/author/inputs/outputs）；
- 示例：`samples/gh/workflows/wall-area-parameter/`，Windows 上运行 `build-workflow.ps1` 生成 `.ghx`；
- 运行结果复用 `GhPlayer` 报告；Bake 可选；失败给可操作原因，不崩溃。

GH 约束摘要：`Grasshopper.dll` / `GH_IO.dll` 从 Rhino 安装目录加载，**不复制**到输出；所有 Rhino/GH 调用必须在 Rhino UI 线程（STA）；Rhino 8 的标准几何组件位于外部 `.gha`，headless 初始化会加载组件库。

## 许可与参考

本项目使用 MIT。启动方式参考 `mcneel/rhino.inside-revit`（MIT）与 `gitee.com/glodon/rhinoinside-gna`（MIT）；EasyBIM 接口参考 `gitee.com/eb-worker/easybim-api`（MIT）。`easybim2rhino` 无 LICENSE，未复制其代码。
