# RIR 功能对照（feat/rir-mvp 当前状态）

本文把 `rhino.inside-easyBIM` 当前分支 `feat/rir-mvp` 的能力与 **RIR（`mcneel/rhino.inside-revit`）** 的典型能力逐项对照，给出「已完成 / 部分完成 / 未开始」三种状态，并注明证据位置与差距。

- 状态判定口径：
  - **已完成**：代码合入 + 四腿（Debug/Release × Rhino 8/7）编译通过，且关键路径已在真实 Windows 环境验证过（或本身是纯静态交付物）。
  - **部分完成**：功能代码与编译已完成，但真实 EasyBIM / Rhino 运行路径未验证，或依赖的真实网关仍是骨架。
  - **未开始**：本分支没有对应实现。
- 当前分支合并顺序：`feat/gh-workflow` → `feat/rhino-viewport` → `feat/api-reflection-dump`（基线 `main` = M0 真机验证版本）。
- 运行期约束：Rhino / Revit 之外，本项目的宿主是 **EasyBIM（Windows only）**；Linux/CI 只能做编译与静态校验。

## 1. 总览

| # | 能力 | RIR 对应 | 状态 | 入口 / 证据 | 主要差距 |
| --- | --- | --- | --- | --- | --- |
| 1 | Ribbon 入口 | `Rhino.Inside` 选项卡 | 已完成 | `src/EasyBim.RhinoInside.Addin/EasyBimPlugin.cs`；M0 真机记录 `docs/M0-手动验证.md` | 合并后新增的 3 个按钮（GH 定义 / GH 工作流 / 视口）未做真机回归 |
| 2 | 可停靠视口 | RIR 的 Rhino 视口宿主 | 部分完成 | `src/EasyBim.RhinoInside.Viewport/`、`docs/视口面板-spike.md` | 当前是 spike 工具窗 + 可停靠 `UserControl`，未做成 EasyBIM 原生 dock panel；真机交互/重复开关未验证 |
| 3 | GH Player（headless 运行 `.ghx`） | RIR 的 GH 定义驱动 | 部分完成 | `src/EasyBim.RhinoInside.Grasshopper/GhPlayer.cs`、`GhEngine.cs`、`docs/GH-Player-验证.md` | 加载/求解/Bake 的 Windows 运行时未验证 |
| 4 | GH 电池（28 个 EasyBIM 组件） | RIR 的 Revit 电池集 | 部分完成 | `src/EasyBim.RhinoInside.Grasshopper.EasyBim/Components/`、`docs/GH-EasyBIM-Components.md` | 真实网关未实现，只有 Stub 内存网关；签名仍有 `[待确认]` |
| 5 | GH 工作流入口 | RIR 的工作流/脚本入口 | 部分完成 | `src/EasyBim.RhinoInside.Grasshopper/Workflows/`、`docs/GH-Workflow.md` | 目录/输入/运行链路代码完成；Windows 真机未跑通，真实写回依赖网关 |
| 6 | 元素查询 | RIR 的 Query Elements / 选择 | 部分完成 | `EasyBimQueryElementsComponent`、`IEasyBimGateway.QueryElements` | 仅 Stub 数据；真实 EasyBIM 查询待网关落地 |
| 7 | 几何 | RIR 的 Element Geometry | 部分完成 | `EasyBimElementGeometryComponent`、`EasyBimGeometryConverter` | 几何转换有 Stub 用例；真实构件几何覆盖面待验证 |
| 8 | 参数 | RIR 的 Parameter 读写 | 部分完成 | `EasyBimElementParametersComponent`、`EasyBimSetParameterComponent` | 读/写签名 `[待确认]`，真实 setter 未实现 |
| 9 | 写回 / 事务 | RIR 的 Transaction 机制 | 部分完成 | `EasyBimTransactionComponent`、`EasyBimTransactionScope`、`StubEasyBimGateway` | 自动短事务/外层事务/回滚语义在 Stub 上验证；真实事务 API 未接 |
| 10 | 选择集 | RIR 的 Select / Selection Set | 部分完成 | `EasyBimSelectionComponent`、`EasyBimSelectionSetComponent` | 依赖 `EBC.UI.SELECTION`，真实选集合集/移除语义未验证 |
| 11 | 视图 / 标高 / 轴网 / 类别 / 类型 | RIR 的 Views / Levels / Grids / Categories / Types | 部分完成 | `EasyBimViews/Levels/Grids/Categories/TypesComponent` | 标高、轴网在 EasyBIM 侧无独立条目（`[待确认]`），当前为归并/模拟 |
| 12 | 反射工具（API dump） | RIR 的 API 探测脚本 | 已完成（工具）/待真机导出 | `tools/EasyBim.ReflectionDump/`、`scripts/dump-api.ps1`、`docs/Windows-API-Dump.md` | 工具编译与四腿通过；真实 EBAPI/GuiDB 导出需在装有 EasyBIM 的 Windows 上执行 |
| 13 | CI（构建与产物校验） | RIR 的 GitHub Actions | 已完成（静态） | `.github/workflows/ci.yml`、`.github/workflows/release.yml` | 本环境无法运行 Windows runner，流水线只做静态校验；首次真实运行结果待推送后确认 |
| 14 | GH 编辑器嵌入 | RIR 内嵌 GH 编辑器 | 部分完成 | `src/EasyBim.RhinoInside.GhEditor/`、`docs/GH-Editor-Spike.md` | 代码与四腿编译完成；`WindowsFormsHost` 嵌入 / 独立窗口回退的真机结果待确认 |
| 15 | 双向同步 | RIR 的 Rhino↔Revit 双向同步 | 未开始 | — | 只有单次读/写命令与 GH 求解，无持续同步、无变更监听 |
| 16 | 材质 / 房间 / 图纸 / 族 | RIR 的 Material / Room / Sheet / Family | 未开始 | — | `IEasyBimGateway` 未定义这些能力 |
| 17 | MCP | 模型上下文协议接入 | 未开始 | — | 无 MCP server / 工具暴露 |
| 18 | yak 发布 | RIR 的 `.yak` 打包发布 | 未开始 | — | 只有 zip 打包（`release.yml`），无 `.yak`/`.rhi`，无 Yak 账号与 feed 配置 |

## 2. 分层与现状

```text
src/EasyBim.RhinoInside.Core/              Rhino.Inside 启动、RhinoUiThread、HostWindow、M0 校验、日志
src/EasyBim.RhinoInside.Contracts/         不可变 DTO + IEasyBimGateway（无宿主引用）
src/EasyBim.RhinoInside.Interop/           StubEasyBimGateway（内存）+ EbapiEasyBimGateway（骨架）
src/EasyBim.RhinoInside.Grasshopper/       GH 加载、headless 求解、工作流目录/运行、UI 线程守卫
src/EasyBim.RhinoInside.Grasshopper.EasyBim/  28 个 GH 电池（.gha）
src/EasyBim.RhinoInside.Viewport/          RhinoView.Handle + HwndHost 视口面板
src/EasyBim.RhinoInside.GhEditor/          GH 编辑器宿主（WindowsFormsHost + GH_DocumentEditor，spike）
src/EasyBim.RhinoInside.Commands/          EasyBIM IExternalCommand（M0 / GH 定义 / GH 工作流 / 视口）
src/EasyBim.RhinoInside.Addin/             Ribbon + 命令程序集加载
src/EasyBim.RhinoInside.RhinoPlugin/       独立 .rhp（Rhino 直接加载的验证命令）
tools/EasyBim.RhinoInside.GhHarness/       无宿主 harness（--write-smoke / --context-smoke）
tools/EasyBim.ReflectionDump/              EBAPI / GuiDB 反射导出
```

关键事实：

- **网关是唯一分界线**：GH 电池与工作流只依赖 `IEasyBimGateway`；`EbapiEasyBimGateway` 仍是骨架，因此真实项目数据、真实写回、真实事务都停在「部分完成」。
- **Stub 只证明链路**：`EASYBIM_USE_STUB=1` 可跑通查询/写回/上下文组件的内存语义，产物不可部署到 EasyBIM。
- **反射工具是补齐 `[待确认]` 的前置**：API dump 之后才能把 `EbapiEasyBimGateway` 从骨架补成实现。

## 3. 达到「已完成」的最短路径

| 目标 | 前置 | 验收 |
| --- | --- | --- |
| 真实网关（把 6–11 从部分推到已完成） | 在装有 EasyBIM 的 Windows 上跑 `scripts/dump-api.ps1`，回填 API 清单 | 真实项目里 Query/Geometry/Parameters/Write 全链路成功，失败可回滚 |
| GH Player / GH 工作流真机化 | 上述网关 + Rhino 8 真机 | `docs/GH-Player-验证.md` 第 11 节、`docs/GH-Workflow.md` 第 8 节清单逐项通过 |
| 可停靠视口落地 | 视口 spike 真机验证通过 + EasyBIM dock 机制确认 | 面板在 EasyBIM 内可停靠、可重复开关、退出不黑屏/不死锁 |
| GH 编辑器嵌入 / 双向同步 | 视口 + GH 文档宿主稳定 | 编辑器可嵌入并响应宿主文档变更 |
| 材质/房间/图纸/族、MCP | 真实网关 + Contracts 扩展 | 新能力走 `IEasyBimGateway` 扩展，先改 Contracts 再改实现 |
| yak 发布 | 稳定 Release 产物 + Yak 账号 | `yak build` 生成 `.yak`，`yak push` 到 feed |

## 4. 已知限制

1. **Windows only**：Rhino 7/8、EasyBIM、WPF、net48；Linux 只能编译（Stub 网关）与做静态校验。
2. **CI 不代表真机**：本分支的 CI 只保证 restore/四腿构建/产物清单/stub smoke；运行期行为必须在 Windows 真机验证。
3. **禁止复制的程序集**：`RhinoCommon.dll`、`Grasshopper.dll`、`GH_IO.dll`、`EBAPI.dll` 由 Rhino / EasyBIM 在运行期提供，产物中不出现（CI 与 release 均校验）。
4. **单腿 Rhino 8 发布**：`release.yml` 只做 Release R8；Rhino 7 仅参与编译矩阵。
5. **EasyBIM 版本不锁定**：以 API 能力覆盖为准，版本差异只记录与降级，不阻断准出。
6. **GH 命令的线程编组待真机确认**：`RunGhDefinitionCommand` / `GhWorkflowCommand` 来自 `feat/gh-workflow`，其基线早于 M0 的「EasyBIM 在 MTA 线程调用 `Execute`」修复，当前直接在 `Execute` 内创建 WPF 窗口并调用 `GhPlayer`。按 M0 结论真机运行时可能需要像 `M0BrepToMeshCommand` 一样先经 `RhinoStaInvoker` 编组到 STA（本次合并未改业务代码，留待 Rhino 插件线确认）。
