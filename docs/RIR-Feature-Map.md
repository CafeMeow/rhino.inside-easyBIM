# RIR 功能对照（feat/rir-mvp 当前状态）

本文把 `rhino.inside-easyBIM` 当前分支 `feat/rir-mvp` 的能力与 **RIR（`mcneel/rhino.inside-revit`）** 的典型能力逐项对照，给出「已完成 / 部分完成 / 未开始」三种状态，并注明证据位置与差距。

- 状态判定口径：
  - **已完成**：代码合入 + 四腿（Debug/Release × Rhino 8/7）编译通过，且关键路径已验证（真实 Windows 真机，或该能力本身是纯静态交付物 / 可在 Stub 上完整验证的逻辑）。
  - **部分完成**：功能代码与编译已完成，但真实 EasyBIM / Rhino 运行路径未验证，或依赖的真实网关仍是骨架。
  - **未开始**：本分支没有对应实现。
- 当前分支合并顺序（`feat/rir-mvp`）：`feat/gh-workflow` → `feat/rhino-viewport` → `feat/api-reflection-dump` → `feat/gh-batch4` → `feat/gh-editor-spike`（基线 `main` = M0 真机验证版本）。
- 运行期约束：Rhino / Revit 之外，本项目的宿主是 **EasyBIM（Windows only）**；Linux/CI 只能做编译与静态校验。

## 1. 总览

| # | 能力 | RIR 对应 | 状态 | 入口 / 证据 | 主要差距 |
| --- | --- | --- | --- | --- | --- |
| 1 | Ribbon 入口 | `Rhino.Inside` 选项卡 | 已完成 | `src/EasyBim.RhinoInside.Addin/EasyBimPlugin.cs`；M0 真机记录 `docs/M0-手动验证.md` | 合并后新增的 4 个按钮（GH 定义 / GH 工作流 / 视口 / GH 编辑器）未做真机回归 |
| 2 | 可停靠视口 | RIR 的 Rhino 视口宿主 | 部分完成 | `src/EasyBim.RhinoInside.Viewport/`、`docs/视口面板-spike.md` | 当前是 spike 工具窗 + 可停靠 `UserControl`，未做成 EasyBIM 原生 dock panel；真机交互/重复开关未验证 |
| 3 | GH Player（headless 运行 `.ghx`） | RIR 的 GH 定义驱动 | 部分完成 | `src/EasyBim.RhinoInside.Grasshopper/GhPlayer.cs`、`GhEngine.cs`、`docs/GH-Player-验证.md` | 加载/求解/Bake 的 Windows 运行时未验证 |
| 4 | GH 电池：基础 20 个（8 只读 + 6 写回 + 6 上下文） | RIR 的 Revit 电池集 | 部分完成 | `src/EasyBim.RhinoInside.Grasshopper.EasyBim/Components/`、`docs/GH-EasyBIM-Components.md` | 真实网关未实现，只有 Stub 内存网关；签名仍有 `[待确认]` |
| 5 | GH 电池：Batch 4 新增 8 个 | RIR 的查询/过滤/工程量电池 | 已完成 | `EasyBimQueryElementsAdvanced` / `ParameterSchema` / `BatchSetParameter` / `ElementBoundingBox` / `ElementQuantity` / `FilterElements` / `Export` / `CopyElement`；`docs/GH-Batch4.md`；`--batch4-smoke` | 逻辑在 Stub 上验证；真实网关未接，工程量口径需真机对比 Rhino `AreaMassProperties` |
| 6 | GH 工作流入口（目录 + 版本 + 输入 + 运行 + 报告） | RIR 的工作流/脚本入口 | 部分完成 | `src/EasyBim.RhinoInside.Grasshopper/Workflows/`、`docs/GH-Workflow.md` | 目录/输入/运行链路代码完成；Windows 真机未跑通，真实写回依赖网关 |
| 7 | GH 工作流模板（3 个新增 + 1 个基础） | RIR 的示例工作流 | 已完成 | `samples/gh/workflows/{selection-batch-parameter,layer-quantity,missing-parameter-check,wall-area-parameter}/`、`scripts/package-workflows.ps1` | `.ghx` 需在 Windows 上用 `build-workflow.ps1` 生成；模板只验证结构与输入注入 |
| 8 | 元素查询 | RIR 的 Query Elements / 选择 | 部分完成 | `EasyBimQueryElementsComponent`、`EasyBimQueryElementsAdvancedComponent`、`IEasyBimGateway.QueryElements` | 仅 Stub 数据；真实 EasyBIM 查询待网关落地 |
| 9 | 几何 | RIR 的 Element Geometry | 部分完成 | `EasyBimElementGeometryComponent`、`EasyBimElementBoundingBoxComponent`、`EasyBimGeometryConverter` | 几何转换有 Stub 用例；真实构件几何覆盖面待验证 |
| 10 | 参数 | RIR 的 Parameter 读写 | 部分完成 | `EasyBimElementParametersComponent`、`EasyBimParameterSchemaComponent`、`EasyBimSetParameterComponent`、`EasyBimBatchSetParameterComponent` | 读/写签名 `[待确认]`，真实 setter 未实现；只读标记恒为 false |
| 11 | 写回 / 事务 | RIR 的 Transaction 机制 | 部分完成 | `EasyBimTransactionComponent`、`EasyBimTransactionScope`、`EasyBimBatchSetParameterComponent`、`EasyBimCopyElementComponent`、`StubEasyBimGateway` | 自动短事务/外层事务/整批回滚在 Stub 上验证；真实事务 API 未接 |
| 12 | 选择集 | RIR 的 Select / Selection Set | 部分完成 | `EasyBimSelectionComponent`、`EasyBimSelectionSetComponent` | 依赖 `EBC.UI.SELECTION`，真实选集合集/移除语义未验证 |
| 13 | 视图 / 标高 / 轴网 / 类别 / 类型 | RIR 的 Views / Levels / Grids / Categories / Types | 部分完成 | `EasyBimViews/Levels/Grids/Categories/TypesComponent` | 标高、轴网在 EasyBIM 侧无独立条目（`[待确认]`），当前为归并/模拟 |
| 14 | 反射工具（API dump） | RIR 的 API 探测脚本 | 已完成（工具）/待真机导出 | `tools/EasyBim.ReflectionDump/`、`scripts/dump-api.ps1`、`docs/Windows-API-Dump.md` | 工具编译与四腿通过；真实 EBAPI/GuiDB 导出需在装有 EasyBIM 的 Windows 上执行 |
| 15 | CI（构建与产物校验） | RIR 的 GitHub Actions | 已完成（静态） | `.github/workflows/ci.yml`、`.github/workflows/release.yml` | 本环境无法运行 Windows runner，流水线只做静态校验；首次真实运行结果待推送后确认 |
| 16 | GH 编辑器嵌入 | RIR 内嵌 GH 编辑器 | 部分完成 | `src/EasyBim.RhinoInside.GhEditor/`（窗口/会话）、`src/EasyBim.RhinoInside.Commands/GhEditorCommand.cs`（命令）、`docs/GH-Editor-Spike.md` | 代码与四腿编译完成；`WindowsFormsHost` 嵌入 / 独立窗口回退的真机结果待确认 |
| 17 | Batch 5/6 契约（创建/文档、事件/同步） | RIR 的创建与同步能力 | 已完成（契约） | `docs/api-batch5-6-contract.md` | 只有接口与验收边界，无实现；`[待确认]` 项需 API dump 后回填 |
| 18 | 双向同步 | RIR 的 Rhino↔Revit 双向同步 | 未开始 | — | 只有单次读/写命令与 GH 求解，无持续同步、无变更监听（契约见 `docs/api-batch5-6-contract.md`） |
| 19 | 材质 / 房间 / 图纸 / 族 | RIR 的 Material / Room / Sheet / Family | 未开始 | — | `IEasyBimGateway` 未定义这些能力；Batch 5 契约已给入门/窗/房间/图纸的边界 |
| 20 | MCP | 模型上下文协议接入 | 未开始 | — | 无 MCP server / 工具暴露 |
| 21 | yak 发布 | RIR 的 `.yak` 打包发布 | 未开始 | — | 只有 zip 打包（`release.yml`），无 `.yak`/`.rhi`，无 Yak 账号与 feed 配置 |

## 2. 分层与现状

```text
src/EasyBim.RhinoInside.Core/              Rhino.Inside 启动、RhinoUiThread、HostWindow、M0 校验、日志
src/EasyBim.RhinoInside.Contracts/         不可变 DTO + IEasyBimGateway + 过滤器/参数模式/工程量/表格导出（无宿主引用）
src/EasyBim.RhinoInside.Interop/           StubEasyBimGateway（内存）+ EbapiEasyBimGateway（骨架）
src/EasyBim.RhinoInside.Grasshopper/       GH 加载、headless 求解、工作流目录/版本/运行、UI 线程守卫
src/EasyBim.RhinoInside.Grasshopper.EasyBim/  28 个 GH 电池（.gha：20 基础 + Batch 4 的 8 个）
src/EasyBim.RhinoInside.Viewport/          RhinoView.Handle + HwndHost 视口面板
src/EasyBim.RhinoInside.GhEditor/          GH 编辑器宿主：窗口 / 会话 / 状态（不含 EasyBIM 命令）
src/EasyBim.RhinoInside.Commands/          EasyBIM IExternalCommand（M0 / GH 定义 / GH 工作流 / 视口 / GH 编辑器）
src/EasyBim.RhinoInside.Addin/             Ribbon + 命令程序集加载（只索引 EasyBim.RhinoInside.Commands.dll）
src/EasyBim.RhinoInside.RhinoPlugin/       独立 .rhp（Rhino 直接加载的验证命令）
tools/EasyBim.RhinoInside.GhHarness/       无宿主 harness（--write-smoke / --context-smoke / --batch4-smoke）
tools/EasyBim.ReflectionDump/              EBAPI / GuiDB 反射导出
```

关键事实：

- **网关是唯一分界线**：GH 电池与工作流只依赖 `IEasyBimGateway`；`EbapiEasyBimGateway` 仍是骨架，因此真实项目数据、真实写回、真实事务都停在「部分完成」。
- **Stub 只证明链路**：`EASYBIM_USE_STUB=1` 可跑通查询/写回/上下文组件的内存语义，产物不可部署到 EasyBIM。
- **反射工具是补齐 `[待确认]` 的前置**：API dump 之后才能把 `EbapiEasyBimGateway` 从骨架补成实现。
- **命令只注册一个程序集**：EasyBIM 通过 PluginsConfig 只索引 `EasyBim.RhinoInside.Commands.dll`；因此 `GhEditorCommand` 放在 Commands 工程，`EasyBim.RhinoInside.GhEditor.dll` 只提供窗口/会话，由 Commands 引用并随部署复制。

## 3. 达到「已完成」的最短路径

| 目标 | 前置 | 验收 |
| --- | --- | --- |
| 真实网关（把 4、8–13 从部分推到已完成） | 在装有 EasyBIM 的 Windows 上跑 `scripts/dump-api.ps1`，回填 API 清单 | 真实项目里 Query/Geometry/Parameters/Write 全链路成功，失败可回滚 |
| GH Player / GH 工作流真机化 | 上述网关 + Rhino 8 真机 | `docs/GH-Player-验证.md` 第 11 节、`docs/GH-Workflow.md` 第 8 节清单逐项通过 |
| 可停靠视口落地 | 视口 spike 真机验证通过 + EasyBIM dock 机制确认 | 面板在 EasyBIM 内可停靠、可重复开关、退出不黑屏/不死锁 |
| GH 编辑器嵌入 | Rhino 8 真机验证 `GH_DocumentEditor` 嵌入/回退 | 画布可交互、`.ghx` 打开保存往返、5 次开关不崩溃 |
| Batch 5/6 实施 | `docs/api-batch5-6-contract.md` + API dump | 按契约的 `[已知]` 项先实现，`[待确认]` 项先 probe |
| 材质/房间/图纸/族、MCP | 真实网关 + Contracts 扩展 | 新能力走 `IEasyBimGateway` 扩展，先改 Contracts 再改实现 |
| yak 发布 | 稳定 Release 产物 + Yak 账号 | `yak build` 生成 `.yak`，`yak push` 到 feed |

## 4. 已知限制

1. **Windows only**：Rhino 7/8、EasyBIM、WPF、net48；Linux 只能编译（Stub 网关）与做静态校验。
2. **CI 不代表真机**：本分支的 CI 只保证 restore/四腿构建/产物清单/stub smoke（含 `--batch4-smoke`）；运行期行为必须在 Windows 真机验证。
3. **禁止复制的程序集**：`RhinoCommon.dll`、`Grasshopper.dll`、`GH_IO.dll`、`EBAPI.dll` 由 Rhino / EasyBIM 在运行期提供，产物中不出现（CI 与 release 均校验）。
4. **单腿 Rhino 8 发布**：`release.yml` 只做 Release R8；Rhino 7 仅参与编译矩阵。
5. **EasyBIM 版本不锁定**：以 API 能力覆盖为准，版本差异只记录与降级，不阻断准出。
6. **GH 命令的线程编组待真机确认**：`RunGhDefinitionCommand` / `GhWorkflowCommand` 来自 `feat/gh-workflow`，其基线早于 M0 的「EasyBIM 在 MTA 线程调用 `Execute`」修复，当前直接在 `Execute` 内创建 WPF 窗口并调用 `GhPlayer`。按 M0 结论真机运行时可能需要像 `M0BrepToMeshCommand` 一样先经 `RhinoStaInvoker` 编组到 STA（本次合并未改业务代码，留待 Rhino 插件线确认）。`GhEditorCommand` 已按 STA 编组。
7. **GH 编辑器与 headless 互斥**：同一进程先跑 headless 工作流再开编辑器可能不完整（`RunHeadless()` 会关闭 GH UI 初始化）；约定先开编辑器再跑 headless，详见 `docs/GH-Editor-Spike.md` 第 6 节。
8. **Batch 4 的 `[待确认]` 项**：参数只读标记、Level/View 过滤字段、工程量与 Rhino 属性偏差、导出字段截断规则，均以 Stub 语义为准，真机需复核。
