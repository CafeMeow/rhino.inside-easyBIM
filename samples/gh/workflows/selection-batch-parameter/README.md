# 选择集批量写参数（selection-batch-parameter）

在 EasyBIM 里把当前选择集的所有构件一次性写入同一个参数。

## 连线

```text
EasyBIM Document ──Document──┬──► EasyBIM Selection ──Elements──► EasyBIM Batch Set Parameter
                             └──Document──────────────────────────────▲
Key   (文本参数，默认 GH_Area) ─────────────────────────────────────► Keys
Value (文本参数，默认 0)      ─────────────────────────────────────► Values
Batch.SuccessCount ──► Panel SuccessCount
```

- `Batch Set Parameter` 不接 Transaction，使用自动短事务；任一构件失败整批回滚，`SuccessCount` 为 0。
- 想一次写多个键：把 `Key` / `Value` 换成列表（或在 GH 里接 Merge），Keys 与 Values 数量必须一致。

## 生成 .ghx（Windows 上跑一次）

```powershell
powershell -ExecutionPolicy Bypass -File .\build-workflow.ps1
```

前置条件：

1. `.gha` 与依赖 DLL 在 `%APPDATA%\Grasshopper\Libraries`；
2. `.rhp` 已安装（`scripts/deploy.ps1`），提供 `EasyBimBuildGhWorkflowTemplate`；
3. Rhino 8 以 `/netfx` 启动（插件是 net48）。

也可以手工在 GH 里按上面的连线搭好后保存为 `selection-batch-parameter.ghx`。

## 放进 EasyBIM

把 `workflow.json` + `.ghx` 放到：

```text
%LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows\selection-batch-parameter\
```

打开 EasyBIM 项目、在 EasyBIM 里选中构件，然后 Ribbon →「GH 工作流」→ 选择「选择集批量写参数 v1.0.0」→ 运行。

## 验证要点

- 未选择构件时 `Selection` 输出为空，`Batch Set Parameter` 会报“Elements 为空”的可操作错误（不会静默成功）；
- 成功时 Panel 显示成功构件数，报告里能看到自动事务 Id；
- 用 `EASYBIM_USE_STUB=1` 只能在内存网关上验证链路，无法验证真实项目写回。
