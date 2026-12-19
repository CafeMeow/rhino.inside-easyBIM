# 图层工程量统计（layer-quantity）

按图层取构件 → 计算工程量 → 汇总面积 → Panel 输出；另带一条可选导出支路。

## 连线

```text
EasyBIM Document ──Document──┬──► EasyBIM Layers ──LayerNames──► EasyBIM Query Elements ──Elements──► EasyBIM Element Quantity
                             │                                                                              │ Area
                             │                                                                              ├──► Mass Addition ──Result──► Panel TotalArea
                             │                                                                              │
                             │                                                                              └──► Format({0:F2}) ──Result──► EasyBIM Export.Rows
                             │                                                                                                              ▲
                             ├──Units (文本，默认 m) ──► Element Quantity.Units                                                     Headers ← AreaHeader
                             └─────────────────────────────────────────────────────────────────────────────────────────  Path ← ExportPath
```

- `Units`：`m` 输出 m²/m³/m，`mm` 输出 mm²/mm³/mm。
- 导出为可选支路：`ExportPath` 在 EasyBIM 窗口里留空 = 不导出（组件只给 Warning）；填完整路径即写 CSV。
- 面积来自 `Element Quantity`：网格三角形面积求和；体积为闭合网格有向四面体求和，未闭合网格为近似值（`[待确认]` 与 Rhino 质量属性对比）。
- `Mass Addition` 是 GH 标准组件，汇总该次查询到的全部构件面积。

## 生成 .ghx（Windows 上跑一次）

```powershell
powershell -ExecutionPolicy Bypass -File .\build-workflow.ps1
```

前置条件：`.gha` + 依赖 DLL 在 `%APPDATA%\Grasshopper\Libraries`；`.rhp` 已安装并提供 `EasyBimBuildGhWorkflowTemplate`；Rhino 8 以 `/netfx` 启动。

## 放进 EasyBIM

```text
%LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows\layer-quantity\
```

Ribbon →「GH 工作流」→ 选择「图层工程量统计 v1.0.0」→ 填 `Units` / `ExportPath` → 运行。

## 验证要点

- 结果日志里 `TotalArea` 的几何数应为 0（纯数值输出），数值在 Panel 摘要中；
- 图层名不存在时 Query 返回 0 个构件并给 Warning，`Mass Addition` 汇总为 0；
- 导出路径不可写时报“写文件失败：…权限/占用”的可操作错误。
