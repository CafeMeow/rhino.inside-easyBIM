# GH Player 验证（在 EasyBIM 进程内无界面运行 Grasshopper）

本文对应 GH Player 可行性验证：在 EasyBIM 插件进程里加载 Rhino 8 自带的 Grasshopper，后台运行一个最小 `.ghx`，把输出几何生成到 Rhino 文档。**不依赖 easybim-api**。

当前状态：代码在 Linux 上完成 **net48 + Rhino 8 / Rhino 7 双腿编译校验**；GH 的运行时行为（加载、求解、输出、Bake）**必须在 Windows + Rhino 8 上验证**，清单见第 11 节。

## 1. 范围与非目标

范围：

- 从 Rhino 安装目录加载 `Grasshopper.dll` / `GH_IO.dll`（不复制到输出目录）。
- 创建 headless `GH_Document`，用 `GH_DocumentIO` 读取 `.ghx`。
- 设置输入参数（数字滑杆优先），`NewSolution` 求解，读取顶层输出参数并转换为 Rhino 几何。
- EasyBIM 命令「运行 GH 定义」：选文件 → 运行 → 报告 → Bake。
- 无宿主（不启动 EasyBIM）的 net48 控制台 harness，重复 20 次验证。

非目标：

- 不显示 Grasshopper 编辑器 / Canvas，不做 GH 界面内嵌。
- 不做 Cluster / 用户对象 (.ghuser) 的参数编辑界面。
- 不修改 easybim-api 相关代码。

## 2. GH 程序集来源、版本与复制策略

| 程序集 | 运行期来源 | 编译引用版本（Rhino 8 腿） | 编译引用版本（Rhino 7 腿） | 是否复制到输出 |
| --- | --- | --- | --- | --- |
| `Grasshopper.dll` | `<Rhino>\System` | 8.0.23304.9001 | 7.0.20314.3001 | 否 |
| `GH_IO.dll` | `<Rhino>\System` | 8.0.23304.9001 | 7.0.20314.3001 | 否 |
| `RhinoCommon.dll` | `<Rhino>\System` | 8.0.23304.9001 | 7.0.20314.3001 | 否 |
| `Rhino.Inside.dll`（Rhino 7 为 `RhinoInside.dll`） | NuGet `Rhino.Inside` | 8.0.7-beta | 7.0.0 | 是（resolver 需要） |

说明：

- 上表版本是 **SDK / 编译版本**，来自 `build/GrasshopperSdk.targets` 与 `build/RhinoApi.targets`；运行期以本机 Rhino 安装目录的实际版本为准，报告里打印的是实际加载版本。
- 编译引用使用 `IncludeAssets="compile"` + `PrivateAssets="all"`，`Directory.Build.targets` 的 `RemoveRhinoRuntimeAssemblies` 再兜底删除 `Grasshopper.dll` / `GH_IO.dll` / `RhinoCommon.dll` / `Eto*.dll` / `EBAPI.dll`。
- Rhino 8 把标准几何组件（`Construct Box`、`Mesh` 等）放在外部 `.gha`，不在 `Grasshopper.dll` 内。因此 headless 必须让 `GH_ComponentServer` 加载外部组件库，否则定义里的组件会变成 proxy。

## 3. 加载顺序与线程要求

顺序（每一步都依赖前一步）：

1. `RhinoHost.Start()` → `RhinoInside.Resolver.Initialize()` + `new RhinoCore(...)`，RhinoCommon 从 Rhino 安装目录解析。
2. `GrasshopperLoader.EnsureLoaded()`：注册 `AppDomain.AssemblyResolve` → 先 `GH_IO.dll`，再 `Grasshopper.dll`（`Assembly.LoadFrom`，已加载则复用）。
3. `GH_RhinoScriptInterface.RunHeadless()`（`Instances.RunHeadless()` 为 internal，公开入口在 `Grasshopper.Plugin.GH_RhinoScriptInterface`）。
4. 访问 `Instances.ComponentServer` 触发内核组件注册 → `GH_ComponentServer.ExternalFiles(false, false)` 扫描 → `LoadExternalFiles(false)` 加载外部 `.gha`。
5. `GH_DocumentIO.Open(.ghx)` → `document.Enabled = false`。
6. 注入输入 → `NewSolution(true, GH_SolutionMode.Silent)`。
7. 读取顶层参数 `VolatileData` → `IGH_Goo.ScriptVariable()` → Rhino 几何 → 可选 Bake。

线程要求：

- 上述 2～7 步**必须**在 Rhino UI 线程（STA）执行；`GhThreadGuard.AssertRhinoUiThread()` 使用 `RhinoApp.InvokeRequired` 检查，不满足时直接抛出可操作异常。
- EasyBIM 命令与 Rhino 命令都在宿主 UI 线程，天然满足。
- 自建线程必须先 `SetApartmentState(ApartmentState.STA)`，再通过 `RhinoApp.InvokeOnUiThread` 调度 GH 调用。
- GH 初始化在进程内只做一次（`GhEngine` 静态锁），后续运行复用；不要在多线程并发调用 `GhPlayer.Run`。

## 4. 代码结构

```text
src/
  EasyBim.RhinoInside.Grasshopper/         GH 宿主层（新增）
    GrasshopperLoader.cs                   从 Rhino 安装目录加载 GH_IO / Grasshopper
    GrasshopperLoadInfo.cs                 来源、版本、加载顺序、耗时
    GhPlayer.cs                            公共入口 + STA/UI 线程守卫
    GhEngine.cs                            headless 文档、输入、NewSolution、输出
    GhRunRequest.cs / GhRunResult.cs       请求与报告模型
    GhGeometryConverter.cs                 IGH_Goo 值 → Rhino 几何 → Bake
    GhSampleBuilder.cs                     由 GH 自身序列化最小示例 .ghx
  EasyBim.RhinoInside.Commands/
    RunGhDefinitionCommand.cs              EasyBIM 命令「运行 GH 定义」
  EasyBim.RhinoInside.RhinoPlugin/
    RunGhDefinitionRhinoCommand.cs         .rhp 命令 EasyBimRunGhDefinition
  EasyBim.RhinoInside.Core/
    HostWindow.cs                          宿主窗口句柄（M0 / GH 命令共用）
tools/
  EasyBim.RhinoInside.GhHarness/           无 EasyBIM 宿主的 net48 控制台 harness
build/
  GrasshopperSdk.targets                   Grasshopper 7/8 编译版本矩阵
samples/
  gh/generate-sample.ps1                   生成 samples/gh/minimal-box.ghx
```

## 5. 构建（Linux 编译校验 / Windows 实际构建）

Linux/CI（只证明可编译，不能运行）：

```bash
dotnet build RhinoInsideEasyBim.sln -c Debug -p:Platform=x64 -p:RhinoVersion=8
dotnet build RhinoInsideEasyBim.sln -c Debug -p:Platform=x64 -p:RhinoVersion=7
```

Windows：

```powershell
$env:EasyBimHome = "C:\Users\<你>\AppData\Local\CSWADI EasyBIM"
.\scripts\build.ps1 -Configuration Debug -RhinoVersion 8
```

判定标准：

- 构建成功，无 CS 警告（`EasyBimHome` 未设置时会有 EBAPI stub 警告，属预期）。
- `bin\Debug\R8\` 下应存在 `EasyBim.RhinoInside.Grasshopper.dll` 与 `EasyBim.RhinoInside.GhHarness.exe`。
- 输出目录**不应**出现 `Grasshopper.dll`、`GH_IO.dll`、`RhinoCommon.dll`、`Eto*.dll`、`EBAPI.dll`。

自检命令：

```powershell
Get-ChildItem .\bin\Debug\R8 | Where-Object { $_.Name -match "Grasshopper|GH_IO|RhinoCommon" }
# 只应看到 EasyBim.RhinoInside.Grasshopper.dll
```

## 6. 最小示例 `.ghx`

示例内容：`Number Slider (Size, 1..100, 默认 20)` → `Construct Box` 的 X / Y / Z，`Plane` 输入注入 `World XY`，输出接到 `Geometry` 参数（NickName `OUT`）。

> `Construct Box` 的 `Plane` 输入没有上游时会报 “failed to collect data”，所以生成器会把 `World XY` 平面写入该输入的持久数据；手工制作时也必须给 `Plane` 一个来源（见 6.2）。

### 6.1 自动生成（推荐）

`.ghx` 是 GH 自身序列化的 XML，手写容易与 GH 版本不兼容，因此仓库用 GH API 生成，而不是提交手写文件：

```powershell
# 方式一：直接调用 harness（构建后）
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe --make-sample .\samples\gh\minimal-box.ghx

# 方式二：脚本
.\samples\gh\generate-sample.ps1 -Configuration Debug -RhinoVersion 8
```

生成后立即自检：

```powershell
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe .\samples\gh\minimal-box.ghx --iterations 20
```

因此 `samples/gh/` 只提交生成脚本，`.ghx` 本身需在 Windows 上生成；生成后建议一并提交，方便团队共用同一份自检定义。

### 6.2 在 Windows 上手工制作（等价步骤）

1. 启动 Rhino 8，命令行执行 `Grasshopper`。
2. 画布放置 `Params > Input > Number Slider`，双击底部数值，设为 `20`，右键设置范围 `1` 到 `100`（NickName 改为 `Size`）。
3. 放置 `Surface > Primitive > Box`（Construct Box）。
4. 把滑杆输出接到 Construct Box 的 `X`、`Y`、`Z` 三个输入。
5. 给 `Plane` 输入提供 World XY：从 `Vector > Plane > XY Plane`（或 `Params > Geometry > Plane`）放入 `XY Plane` 组件并接到 `Plane` 输入；直接让 `Plane` 空着会在求解时报 “failed to collect data”。
6. 放置 `Params > Geometry`，NickName 改为 `OUT`，把 Construct Box 的 `Box` 输出接到 `OUT`。
7. 确认画布只有这 1 个滑杆、1 个平面来源、1 个组件、1 个参数。
8. `File > Save As` → `samples\gh\minimal-box.ghx`（必须是 `.ghx`，不要 `.gh` 二进制）。

注意：自定义输出参数名时，可在命令/代码里用 `GhRunRequest.OutputNickNames` 过滤；为空时读取所有顶层参数输出。

## 7. 无宿主 harness（net48）

harness 不启动 EasyBIM，只启动 RhinoCore + Grasshopper，用于隔离宿主因素。

```powershell
# 20 次迭代（默认），不 Bake
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe .\samples\gh\minimal-box.ghx

# 20 次迭代并 Bake 到无头文档，同时验证 Bake 路径
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe .\samples\gh\minimal-box.ghx --iterations 20 --bake

# 验证输入注入：把 Size 滑杆从默认 20 改为 30
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe .\samples\gh\minimal-box.ghx --iterations 5 --input Size=30

# 生成示例
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe --make-sample .\samples\gh\minimal-box.ghx

# 不加载外部 .gha（用于确认 proxy 检测是否生效，预期失败）
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe .\samples\gh\minimal-box.ghx --no-external-libraries
```

参数：

| 参数 | 说明 |
| --- | --- |
| 位置参数 | `.ghx` 路径，默认 `samples\gh\minimal-box.ghx` |
| `--iterations N` | 迭代次数，默认 20 |
| `--bake` | 创建无头 Rhino 文档并 Bake 输出 |
| `--input Name=Value` | 按输入端 NickName 注入数据（可重复），例如 `--input Size=30` |
| `--make-sample [path]` | 生成最小示例并退出 |
| `--no-external-libraries` | 不加载外部 `.gha`（排查用） |

判定标准（20 次）：

- 每次 `Success = true`，无 `RuntimeErrors`。
- 每次 `GeometryCount` 与第一次一致（>> 0），输出参数 `OUT` 至少 1 个几何。
- 最终输出 `20/20 通过，失败 0`，退出码 0。
- 第一次迭代包含 GH 组件库加载，耗时会明显高于后续迭代，属正常。
- `--bake` 时报告 `Bake 到当前文档: N 个对象`。

退出码：`0` 全部通过；`1` 有迭代失败；`2` RhinoCore/GH 启动或文件缺失；`3` 未处理异常。

harness 输出示例（数值以实际为准）：

```text
== EasyBIM GH Player Harness (net48, 无 EasyBIM 宿主) ==
Rhino: 8.xx.xxxxx.xxxxx
日志目录: C:\Users\<你>\AppData\Local\RhinoInsideEasyBIM\logs
定义文件: ...\samples\gh\minimal-box.ghx
迭代次数: 20

[1/20] 通过：几何 1，OUT=1，求解 842 ms
[2/20] 通过：几何 1，OUT=1，求解 35 ms
...
== 结果: 20/20 通过，失败 0 ==
求解耗时: 最小 30 ms / 平均 42 ms / 最大 842 ms
```

## 8. EasyBIM 内命令

1. 启动 EasyBIM，切到含 Rhino.Inside 选项卡的专业。
2. 点击 **运行 GH 定义**。
3. 首次点击会启动 RhinoCore（与 M0 共用同一进程实例），然后弹出文件选择框。
4. 选择 `.ghx` 后：
   - 成功：对话框显示 GH / GH_IO 版本、组件库数量、求解状态与耗时、输出参数与几何统计、Bake 数量。
   - 失败：对话框给出可操作原因（proxy 组件、没有输出参数、求解错误、GH 未找到等）。
5. 输出几何会写入当前 Rhino 文档：对象名称 = 输出参数 NickName，并置于 Undo 记录 `Rhino.Inside easyBIM: 运行 GH 定义` 下。

日志：`%LOCALAPPDATA%\RhinoInsideEasyBIM\logs\m0-yyyyMMdd.log`（GH 与 M0 共用按日文件，类别为 `GH` / `Grasshopper.Load`）。

## 9. 独立 .rhp 验证（可选）

1. 以 .NET Framework 模式启动 Rhino 8：`"C:\Program Files\Rhino 8\System\Rhino.exe" /netfx`。
2. 加载 `bin\Debug\R8\EasyBim.RhinoInside.RhinoPlugin.rhp`。
3. 执行命令 `EasyBimRunGhDefinition`，输入 `.ghx` 完整路径。
4. 命令行输出报告，视口出现构造的 Box（默认 20×20×20）。

## 10. 失败排查

| 现象 | 优先检查 |
| --- | --- |
| `未能定位 Rhino 安装目录` | RhinoCore 是否已启动；`RhinoCommon.dll` 是否从 Rhino 安装目录加载；设置 `EASYBIM_RHINO_SYSTEM_DIR` 指向 `<Rhino>\System` 后重试 |
| `缺少 GH_IO.dll 或 Grasshopper.dll` | Rhino 安装是否完整（GH 随 Rhino 安装）；是否误把 GH 目录指向 `Plugins` 子目录 |
| `未注册组件（proxy）` | 该定义依赖第三方 `.gha` 或未加载外部组件库；检查 harness 的 `--no-external-libraries` 是否被误用；在 Rhino 中安装对应插件后重试 |
| `没有可读取的输出` | 定义里没有顶层 Geometry 参数；按第 6 节在 GH 中把结果接到参数并保存 |
| 求解错误 | 报告中的“求解错误”会带组件 NickName 与 GH 原始消息；常见为输入缺失/类型不匹配 |
| 输出为空但状态 PostProcess | 检查输入滑杆范围是否把值夹到无效区间；检查组件是否被禁用（Disabled） |
| `必须在 Rhino UI 线程（STA）执行` | 从命令调用；自建线程需 STA + `RhinoApp.InvokeOnUiThread` |
| `当前没有活动 Rhino 文档，跳过 Bake` | EasyBIM 场景下应先有打开的 Rhino 文档；harness 需加 `--bake` 才会创建无头文档 |
| 组件库加载失败（警告） | 报告里的 `组件库加载失败` 行会带异常；第三方插件可能要求许可证或 UI，可临时改用不依赖它的定义 |
| 第二次运行异常 | GH 单例只初始化一次；确认没有并发调用 `GhPlayer.Run`，也没有在 Rhino 关闭过程中调用 |

## 11. 本环境已做 / Windows 待验证

Linux 已完成：

- net48 下 Rhino 8、Rhino 7 双腿编译通过。
- 输出目录不含 `Grasshopper.dll` / `GH_IO.dll` / `RhinoCommon.dll` / `EBAPI.dll` / `Eto*.dll`。
- API 使用与 Grasshopper 8.0.23304.9001 / 7.0.20314.3001 SDK 签名一致（编译期校验）。

Windows 必须验证：

- `GH_RhinoScriptInterface.RunHeadless()` 在 Rhino.Inside 进程内的实际行为（是否有隐藏窗口、是否需要消息泵）。
- `ComponentServer.ExternalFiles` / `LoadExternalFiles` 对本机安装的扫描结果与耗时，以及 Rhino 8 标准组件是否全部注册。
- `GH_DocumentIO.Open` 对目标 `.ghx` 的兼容性（GH 版本、升级器）。
- `NewSolution(true, Silent)` 在无 Canvas 下是否稳定；`SolutionState` 是否恒为 `PostProcess`。
- 顶层参数 `VolatileData` 的读取与 `ScriptVariable()` 的实际类型（Box/Brep/Mesh/Curve）。
- Bake 的对象数、Undo 记录、视图刷新。
- 20 次重复运行的稳定性与耗时分布（含首次组件库加载）。
- 运行期 GH / GH_IO / RhinoCommon 实际版本快照（报告会打印，请记录到验证记录中）。
- Rhino 7 腿的同样验证（GH 7 的 `.ghx` 与组件布局）。

## 12. 参考与许可

- `mcneel/rhino.inside-revit`（MIT）：Rhino.Inside 启动方式、resolver 与宿主窗口模式。
- Grasshopper SDK 公开 API（`Grasshopper.xml` 随 Grasshopper NuGet 包提供）：`GH_DocumentIO`、`GH_Document`、`GH_ComponentServer`、`GH_NumberSlider`。
- `gitee.com/eb-worker/easybim-api`（MIT）：EasyBIM 命令与 Ribbon 契约（本阶段未新增 easybim-api 代码）。
- `foolin123/easybim2rhino` 无 LICENSE，本项目未复制其任何代码。
