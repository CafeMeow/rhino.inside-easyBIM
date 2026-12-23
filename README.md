# rhino.inside-easyBIM

在 EasyBIM 宿主内通过 Rhino.Inside 启动 Rhino，并把 Rhino / Grasshopper 与 BIM 工作流衔接起来。

当前分支：`feat/rir-mvp`（由 `main` 切出，依次合并 `feat/gh-workflow`、`feat/rhino-viewport`、`feat/api-reflection-dump`、`feat/gh-batch4`、`feat/gh-editor-spike`）。逐项能力对照见 [RIR 功能对照](docs/RIR-Feature-Map.md)。

## 当前能力

| 能力 | 状态 | 入口 |
| --- | --- | --- |
| M0：Rhino.Inside 启动 + Brep→Mesh | 真机已验证（2026-12-18，EasyBIM 2025-3.73 + Rhino 8.37，6 Mesh / 24 顶点 / 6 面） | Ribbon「Rhino.Inside」→「Brep 转 Mesh」；独立 Rhino 命令 `EasyBimM0BrepToMesh` |
| GH Player：headless 运行 `.ghx` 并 Bake | 代码完成，四腿编译通过，Windows 运行时待验证 | Ribbon →「运行 GH 定义」；Rhino 命令 `EasyBimRunGhDefinition` |
| GH 电池：28 个 EasyBIM 组件 | 基础 20 个（真实网关未接）+ Batch 4 新增 8 个（逻辑与 `--batch4-smoke` 完成） | `.gha` 放入 GH `Libraries`，分类 `EasyBIM` |
| GH 工作流：目录 + 版本 + 输入 + 运行 + 报告 | 代码完成，4 个模板（3 个为 Batch 4 新增）；Windows 真机待验证 | Ribbon →「GH 工作流」 |
| 可停靠视口面板 | spike 完成（`RhinoView.Handle` + `HwndHost`），真机交互待验证 | Ribbon →「视口」→「Rhino 视口面板」 |
| GH 编辑器嵌入 | spike 完成（`WindowsFormsHost` + `GH_DocumentEditor`，含独立窗口回退），四腿编译通过，真机嵌入待验证 | Ribbon →「GH 编辑器」 |
| Batch 5/6 契约（创建/文档、事件/同步） | 契约完成，无实现 | [Batch 5/6 契约](docs/api-batch5-6-contract.md) |
| EasyBIM API 反射导出 | 工具完成，四腿编译通过；真实导出需真机执行 | `scripts/dump-api.ps1`、`bin\<cfg>\tools\EasyBim.ReflectionDump.exe` |
| CI：四腿构建 + 产物校验 + stub smoke | 已配置（仅静态校验） | `.github/workflows/ci.yml` |
| Release：Release R8 打包 `.rhp` + `.gha` + 依赖 | 已配置 | `.github/workflows/release.yml` |

GH 电池清单（8 只读 + 6 写回 + 6 RIR 上下文 + 8 第四批）：

- 只读：`Document`、`Layers`、`Query Elements`、`Element Identity`、`Element Parameters`、`Element Geometry`、`Selection`、`Brep → Mesh`
- 写回：`Transaction`、`Element By UniqueId`、`Add Element`、`Set Parameter`、`Delete Element`、`Transform Element`
- 上下文：`Views`、`Levels`、`Grids`、`Categories`、`Types`、`Selection Set`
- 第四批：`Query Elements Advanced`、`Parameter Schema`、`Batch Set Parameter`、`Element BoundingBox`、`Element Quantity`、`Filter Elements`、`Export`、`Copy Element`

## 目录结构

```text
src/
  EasyBim.RhinoInside.Core/                  Rhino.Inside 启动、Rhino UI 线程、宿主窗口、M0 校验、日志
  EasyBim.RhinoInside.Contracts/             不可变 DTO、IEasyBimGateway、过滤器/参数模式/工程量/表格导出（无宿主引用）
  EasyBim.RhinoInside.Interop/               Stub 内存网关 + EbapiEasyBimGateway 骨架
  EasyBim.RhinoInside.Grasshopper/           GH 加载、headless 求解、工作流目录/运行、UI 线程守卫
  EasyBim.RhinoInside.Grasshopper.EasyBim/   28 个 EasyBIM GH 组件（.gha）
  EasyBim.RhinoInside.Viewport/              Rhino 视口面板（HwndHost + SetParent）
  EasyBim.RhinoInside.GhEditor/              GH 编辑器宿主：窗口 / 会话 / 状态（命令入口在 Commands）
  EasyBim.RhinoInside.Commands/              EasyBIM IExternalCommand 命令（M0 / GH 定义 / GH 工作流 / 视口 / GH 编辑器）
  EasyBim.RhinoInside.Addin/                 EasyBIM IExternalApplication 入口 + Ribbon
  EasyBim.RhinoInside.RhinoPlugin/           独立 .rhp 插件与验证命令
tools/
  EasyBim.RhinoInside.GhHarness/             无宿主 harness（--write-smoke / --context-smoke / --batch4-smoke）
  EasyBim.ReflectionDump/                    EBAPI / GuiDB 反射导出工具
build/
  RhinoApi.targets                           Rhino 7/8 API 版本矩阵
  GrasshopperSdk.targets                     Grasshopper 7/8 编译引用（不复制到输出）
  EasyBim.Api.Stub/                          无 EasyBIM 环境的编译占位程序集（禁止部署）
config/
  RhinoInsideEasyBIM.config                  EasyBIM 插件注册模板
scripts/
  build.ps1 / deploy.ps1 / dump-api.ps1      Windows 构建、部署、API 导出
  package-workflows.ps1                      校验并打包 samples/gh/workflows 为 zip
samples/
  gh/                                        最小 .ghx 生成脚本 + 4 个工作流模板
docs/
  M0-手动验证.md                              M0 真机结论、判定标准、调试启动、排障
  GH-Player-验证.md                           GH 加载顺序、线程约束、harness 验证
  GH-EasyBIM-Components.md                    28 个组件清单、典型连线、Windows 验证清单
  GH-Workflow.md                              工作流目录、workflow.json、运行入口、排错
  GH-Batch4.md                                第四批 8 个电池、3 个模板、版本/打包与 Stub 测试
  GH-Editor-Spike.md                          GH 编辑器嵌入调研、三种挂接策略、真机验证清单与风险
  api-batch5-6-contract.md                    Batch 5（创建/文档）与 Batch 6（事件/同步）契约
  视口面板-spike.md                           视口嵌入调研、代码结构、真机验证步骤与风险
  Windows-API-Dump.md                         反射导出工具用法与回填流程
  RIR-Feature-Map.md                          RIR 功能对照与差距
  api-inventory.md                            M0.5 EasyBIM API 能力清单（EBC/PLT 条目、公开面普查、文档缺口）
  api-integration-matrix.md                   M0.5 对接矩阵（方向/承载层/适配器/降级/里程碑/用例 + 待对齐项）
  api-surface.csv                             3272 个 public 类型的逐条分诊结论（机读）
```

## 构建

要求：Windows x64、.NET Framework 4.8、Rhino 8（Rhino 7 参与编译矩阵）、EasyBIM 安装目录含 `EBAPI.dll` / `Fluent.dll` 与 `PluginsConfig\`。

```powershell
$env:EasyBimHome = "C:\Users\<你>\AppData\Local\CSWADI EasyBIM"

# 单腿
.\scripts\build.ps1 -Configuration Debug -RhinoVersion 8

# 四腿：Debug/Release × Rhino 8/7
foreach ($cfg in "Debug", "Release") {
  foreach ($rv in "8", "7") {
    dotnet build RhinoInsideEasyBim.sln -c $cfg -p:Platform=x64 -p:RhinoVersion=$rv
  }
}
```

产物（`<cfg>` = Debug/Release，`R<rv>` = R8/R7）：

```text
bin\<cfg>\R<rv>\
  EasyBim.RhinoInside.RhinoPlugin.rhp      独立 Rhino 插件
  EasyBim.RhinoInside.Grasshopper.EasyBim.gha   28 个 GH 电池
  EasyBim.RhinoInside.Viewport.dll         视口面板
  EasyBim.RhinoInside.GhEditor.dll         GH 编辑器窗口/会话（命令入口在 Commands.dll）
  EasyBim.RhinoInside.Addin.dll / Commands.dll / Core.dll / Contracts.dll / Interop.dll
  EasyBim.RhinoInside.GhHarness.exe        无宿主 harness
  Rhino.Inside.dll（R8）/ RhinoInside.dll（R7）
bin\<cfg>\tools\
  EasyBim.ReflectionDump.exe               API 反射导出工具
```

- 产物**不包含** `RhinoCommon.dll`、`Grasshopper.dll`、`GH_IO.dll`、`EBAPI.dll`：这些由 Rhino / EasyBIM 在运行期提供，CI 与 release 都会校验。
- Linux/CI 无 EasyBIM 时自动退回 `build/EasyBim.Api.Stub` 占位程序集，只证明代码可编译，**产物不可部署**。

## 部署

```powershell
# 演练（只检查文件是否齐全）
.\scripts\deploy.ps1 -EasyBimHome "$env:EasyBimHome"
# 实际复制到 %EasyBimHome%\Plugins\RhinoInsideEasyBIM 并注册 PluginsConfig
.\scripts\deploy.ps1 -EasyBimHome "$env:EasyBimHome" -Apply
```

GH 电池部署：把 `EasyBim.RhinoInside.Grasshopper.EasyBim.gha` 与同目录的 `EasyBim.RhinoInside.*.dll` 一起放入 Grasshopper 的 `Libraries` 目录，重启 Rhino 后在 `EasyBIM` 分类下使用。

GH 编辑器：「GH 编辑器」按钮的命令注册在 `EasyBim.RhinoInside.Commands.dll`（EasyBIM 只索引这一个命令程序集），`EasyBim.RhinoInside.GhEditor.dll` 提供窗口与会话，`deploy.ps1` 会一并复制，两者缺一按钮都不可用。

## 验证

M0：见 [M0 手动验证](docs/M0-手动验证.md)。Ribbon「Brep 转 Mesh」或独立 Rhino 命令 `EasyBimM0BrepToMesh`。

GH Player：见 [GH Player 验证](docs/GH-Player-验证.md)。

```powershell
# 生成示例定义（Windows + 已装 Rhino 8）
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe --make-sample .\samples\gh\minimal-box.ghx
# 重复 20 次验证加载、求解、输出
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe .\samples\gh\minimal-box.ghx --iterations 20
```

GH 电池：见 [GH EasyBIM 组件](docs/GH-EasyBIM-Components.md)。典型连线 `Query Elements → Element Identity → Element Parameters`、`Query Elements → Element Geometry → Brep → Mesh`、`Query Elements → Batch Set Parameter`；无 EasyBIM 时用 `EASYBIM_USE_STUB=1` 或 harness 的 `--write-smoke` / `--context-smoke` / `--batch4-smoke` 验证内存语义。

```powershell
# Batch 4：过滤 / Schema / 工程量 / 导出 / 批量写回 / 工作流清单（不启动 Rhino）
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe --batch4-smoke "samples/gh/workflows"
```

GH 编辑器：见 [GH 编辑器 spike](docs/GH-Editor-Spike.md)。Ribbon「GH 编辑器」；真机按第 5 节清单验证 `WindowsFormsHost` 嵌入或独立窗口回退、`.ghx` 打开/保存与重复开关。

## GH 工作流入口

- Ribbon → `Rhino.Inside` →「GH 工作流」：选择工作流 → 填 `workflow.json` 声明的输入 → 运行 → 查看结果日志，可选 Bake。
- 工作流目录：`%LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows`，可用 `EASYBIM_WORKFLOW_DIR` 覆盖。
- 一个工作流 = 一个 `.ghx` + 可选 `workflow.json`（`name` / `version` / `description` / `author` / `inputs` / `outputs`）；版本会显示成 `名称 v1.0.0`。
- 模板：`samples/gh/workflows/` 下 4 个（`wall-area-parameter`、`selection-batch-parameter`、`layer-quantity`、`missing-parameter-check`），每个带 `workflow.json` + `build-workflow.ps1` + `README.md`。
- 打包：`scripts/package-workflows.ps1`（默认 `dist/easybim-workflows.zip`，输出 SHA256）。
- 详细格式、Stub/真实网关切换与排错见 [GH 工作流](docs/GH-Workflow.md)；第四批细节见 [GH Batch 4](docs/GH-Batch4.md)。

## CI / 发布

- `.github/workflows/ci.yml`：Windows runner，restore + 四腿构建（Debug/Release × R8/R7），校验 `.rhp` / `.gha` / Viewport DLL / GhEditor DLL / ReflectionDump 工具存在且未混入宿主程序集，跑 `--write-smoke` / `--context-smoke` / `--batch4-smoke`，按腿上传构建产物。
- `.github/workflows/release.yml`：手动触发或 `v*` tag，Release R8 构建，打包 `.rhp` + `.gha` + 依赖（含 `EasyBim.RhinoInside.GhEditor.dll`）+ 反射工具为 zip 并上传 artifact（含 SHA256）。
- 注意：**CI 只做静态校验**，本仓库开发环境无法运行 Windows runner；真机行为必须在 Windows + EasyBIM + Rhino 上验证。

## 已知限制

1. **真实网关未接**：`EbapiEasyBimGateway` 仍是骨架，真实查询/几何/参数/写回/事务会返回可操作的 `NotImplemented`；当前只能用 `StubEasyBimGateway`（内存）验证链路。
2. **必须先做 API dump**：EBAPI/GuiDB 无 SDK 源码，需在装有 EasyBIM 的 Windows 上跑 `scripts/dump-api.ps1`，用导出的签名回填 API 清单与网关实现，详见 [Windows API 反射导出](docs/Windows-API-Dump.md)。
3. **Windows only**：Rhino 7/8 + EasyBIM + WPF + net48；Linux 仅编译与静态校验。
4. **运行时未全面回归**：GH Player、GH 工作流、视口面板、合并后新增的 Ribbon 按钮均未在真机跑过完整清单。
5. **GH 命令线程编组待确认**：「运行 GH 定义」「GH 工作流」两个命令沿用了合并前的写法，直接在 `Execute` 里创建 WPF 窗口/调用 GhPlayer；按 M0 真机结论 EasyBIM 在 MTA 线程调用命令，真机若报 STA/线程错误，需要像 M0 命令一样先经 `RhinoStaInvoker` 编组。`GhEditorCommand` 已按 STA 编组。
6. **Batch 4 的 `[待确认]` 项**：参数只读标记（当前恒 false）、Level/View 过滤字段匹配、工程量与 Rhino 属性口径偏差、导出字段补齐/截断规则，均以 Stub 语义为准，需真机复核。
7. **GH 编辑器与 headless 互斥**：同一进程先跑 headless 工作流再开编辑器可能不完整；约定先开编辑器再跑 headless，详见 [GH 编辑器 spike](docs/GH-Editor-Spike.md) 第 6 节。
8. **Batch 5/6 只有契约**：创建/文档、事件/同步未实现，`docs/api-batch5-6-contract.md` 的 `[待确认]` 项需 API dump 后回填。
9. **未开始**：双向同步、材质/房间/图纸/族、MCP、`.yak`/`.rhi` 发布。

EasyBIM API 的能力边界、优先级与对接方式见 M0.5 交付物：[API 能力清单](docs/api-inventory.md) 与 [对接矩阵](docs/api-integration-matrix.md)。

## 许可与参考

本项目使用 MIT。启动方式参考 `mcneel/rhino.inside-revit`（MIT）与 `gitee.com/glodon/rhinoinside-gna`（MIT）；EasyBIM 接口参考 `gitee.com/eb-worker/easybim-api`（MIT）。`easybim2rhino` 无 LICENSE，未复制其代码。
