# GH 工作流（EasyBIM 入口）

> 分支：`feat/gh-workflow`（从 `feat/gh-rir-batch3` 切出）；`feat/gh-batch4` 增加了版本、3 个模板与打包脚本。
> 目标：在 EasyBIM Ribbon 点「GH 工作流」→ 看工作流列表 → 选一个 → 填输入 → 运行 → 看结果，可选 Bake。
> 工作流是带 EasyBIM 电池的 `.ghx`；运行复用现有 `GhPlayer` / `GhEngine`。Batch 4 明细见 [GH Batch 4](GH-Batch4.md)。

## 1. 工作流放在哪

默认目录：

```text
%LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows
```

可用环境变量覆盖：

```text
EASYBIM_WORKFLOW_DIR=D:\EasyBIM\Workflows
```

目录结构（推荐一个工作流一个子目录）：

```text
Workflows\
  wall-area-parameter\
    wall-area-parameter.ghx
    workflow.json
  其他工作流\
    other.ghx
```

`GhWorkflowCatalog` 递归扫描 `*.ghx`；没有 `workflow.json` 也会按文件名列出。

## 2. workflow.json 格式

主文件名固定为 `workflow.json`（同目录）；也兼容 `<ghx文件名>.workflow.json` 与 `<ghx文件名>.json`。

```json
{
  "name": "墙面面积写参数",
  "version": "1.0.0",
  "description": "查询 Category=墙 的构件，计算面积并写入参数 GH_Area。",
  "author": "rhino.inside-easyBIM",
  "inputs": [
    {
      "name": "WallCategory",
      "description": "墙体类别名",
      "default": "墙"
    }
  ],
  "outputs": ["Count"]
}
```

字段：

| 字段 | 必填 | 说明 |
| --- | --- | --- |
| `name` | 否 | 列表显示名；缺省用 `.ghx` 文件名 |
| `version` | 否 | 版本（推荐语义化 `1.0.0`）；列表显示为 `名称 v1.0.0`，窗口描述里有「版本」一行 |
| `description` | 否 | 窗口描述 |
| `author` | 否 | 作者 |
| `inputs` | 否 | 输入数组；每项 `name` / `description` / `default`，也支持字符串数组 |
| `outputs` | 否 | 输出参数名数组；非空时只读取这些顶层输出 |

`inputs[].name` 必须与 `.ghx` 中顶层输入参数（GH Param）的 `Name` 或 `NickName` 一致；`GhEngine` 按这两个名字注入持久数据。数字滑杆会自动转成数值，文本参数保持原字符串（避免 `001` 被数值化）。

JSON 解析使用仓库内置的 `WorkflowJson`（不再依赖 `System.Web.Extensions`）：语法错误会给出「第 N 行第 M 列」的警告，并按无元数据列出 `.ghx`。

## 3. 示例工作流 wall-area-parameter

文件：

```text
samples/gh/workflows/wall-area-parameter/workflow.json
samples/gh/workflows/wall-area-parameter/build-workflow.ps1
```

目标连线：

```text
EasyBIM Document ──Document──┬──► EasyBIM Query Elements
                             │        Category ← WallCategory (文本参数)
                             │        │ Elements            │ Count
                             │        ├──► EasyBIM Element Geometry ──Brep──► Area
                             │        │                                      │ Area
                             │        │                                      ▼
                             │        │                                   Format ({0:F2})
                             │        │                                      │ Result
                             │        └──► EasyBIM Set Parameter ◄────────────┘
                             │                  Key = GH_Area
                             │                  Element ← Query.Elements
                             └──────────────────► 各组件 Document
                                                        Count ──► Panel
```

说明：

- `WallCategory` 是顶层文本参数，metadata 的输入名与它一致；
- `Set Parameter` 的 `Key` 用持久数据固定为 `GH_Area`；
- `Set Parameter` 不接 Transaction，使用每个写组件的自动短事务；
- `Query Elements` 输出的是列表，`Area` / `Set Parameter` 的输入是 item 访问；GH 会按列表长度逐项迭代，因此每面墙都会各算一次面积、各写一次 `GH_Area`（`Element` 与 `Value` 一一对应）；
- `Area` 读取 Geometry 的 Brep；`Format` 把面积格式化为 `{0:F2}`；面积单位是 Rhino 模型单位的平方（EasyBIM 几何为 mm 时为 mm²；需要 m² 时可在 GH 中除以 1,000,000）；
- `Panel` 输出查询到的构件数量。

### 3.1 生成 .ghx

方式 A：脚本（推荐，Windows 上跑一次）

```powershell
powershell -ExecutionPolicy Bypass -File .\samples\gh\workflows\wall-area-parameter\build-workflow.ps1 `
  -RhinoExe "C:\Program Files\Rhino 8\System\Rhino.exe"
```

前置条件：

1. `EasyBim.RhinoInside.Grasshopper.EasyBim.gha` 与依赖 DLL 已放入 `%APPDATA%\Grasshopper\Libraries`；
2. `EasyBim.RhinoInside.RhinoPlugin.rhp` 已安装（`scripts/deploy.ps1`）并由 Rhino 加载（提供 `EasyBimBuildWallAreaWorkflow` 命令）；
3. Rhino 8 已安装；插件是 net48，脚本以 `/netfx` 启动 Rhino。

脚本通过 `/runscript` 调用：

```text
Rhino.exe /nosplash /netfx /runscript=_-EasyBimBuildWallAreaWorkflow "D:\...\wall-area-parameter.ghx" _Enter
```

方式 B：在 Grasshopper 里手工搭

1. 安装 `.gha` 与依赖 DLL，重启 Rhino；
2. 打开 Grasshopper，按第 3 节连线；
3. 顶层文本参数命名为 `WallCategory`，默认值 `墙`；
4. `Set Parameter` 的 `Key` 输入右键设置持久数据 `GH_Area`；
5. 保存为 `wall-area-parameter.ghx`；
6. 把 `.ghx` 与 `workflow.json` 放入工作流目录。

> 当前 Linux 环境无法启动 Rhino，仓库里没有预生成 `.ghx`；Windows 上跑一次脚本或手工保存即可。

### 3.2 Batch 4 新增的 3 个模板

每个模板目录都包含 `workflow.json`（含 `version`）+ `build-workflow.ps1` + `README.md`：

| 模板 | 输入 | 输出 | 说明 |
| --- | --- | --- | --- |
| `selection-batch-parameter` | `Key`、`Value` | `SuccessCount` | Selection → Batch Set Parameter → Panel |
| `layer-quantity` | `Units`、`ExportPath` | `TotalArea` | Layers → Query(Layer) → Quantity → Mass Addition → Panel；Format → Export 为可选支路 |
| `missing-parameter-check` | `Category`、`ParameterKey`、`DefaultValue` | `MissingCount`、`FilledCount` | Query → Filter(not-exists) → Element Parameters / Batch Set Parameter → Panel |

生成脚本调用通用 Rhino 命令（模板名见括号）：

```powershell
powershell -ExecutionPolicy Bypass -File .\samples\gh\workflows\layer-quantity\build-workflow.ps1
```

```text
Rhino.exe /nosplash /netfx /runscript=_-EasyBimBuildGhWorkflowTemplate "layer-quantity" "D:\...\layer-quantity.ghx" _Enter
```

`layer-quantity` 的 `ExportPath` 在 EasyBIM 窗口里留空 = 不导出（`EasyBIM Export` 只给 Warning）；填完整路径（例如 `D:\out\walls.csv`）即写 CSV。

### 3.3 打包工作流

```powershell
# 默认输出 dist\easybim-workflows.zip
powershell -ExecutionPolicy Bypass -File .\scripts\package-workflows.ps1

# 发布前：要求每个模板都已生成 .ghx
powershell -ExecutionPolicy Bypass -File .\scripts\package-workflows.ps1 -RequireGhx -Output .\dist\easybim-workflows-1.0.0.zip
```

脚本逐个检查 `workflow.json` 的 `name` / `version` / `inputs`，提示缺失 `.ghx`，最后输出 zip 与 SHA256。

## 4. 在 EasyBIM 里运行

1. 打开 EasyBIM 项目；
2. Ribbon → `Rhino.Inside` → 「GH 工作流」；
3. 窗口左侧选择工作流；
4. 右侧查看 description/author/文件路径；
5. 按 `workflow.json` 的 inputs 填写输入；
6. 勾选 `运行后 Bake 输出几何到当前 Rhino 文档`（可选，默认不勾）；
7. 点「运行」；
8. 下方「运行结果」显示 `GhRunResult` 报告：求解状态、组件数、输出参数、几何数、Bake 数、RuntimeErrors、Warnings、耗时；
9. 失败时状态栏与日志给出可操作原因；窗口不崩溃。

按钮：

| 按钮 | 行为 |
| --- | --- |
| 刷新 | 重新扫描工作流目录 |
| 打开目录 | 创建并打开工作流目录（资源管理器） |
| 运行 | 当前工作流 + 当前输入 + Bake 选项 |
| 关闭 | 关闭窗口 |

## 5. 代码结构

| 文件 | 职责 |
| --- | --- |
| `src/EasyBim.RhinoInside.Grasshopper/Workflows/GhWorkflowInfo.cs` | 工作流/输入/扫描结果模型（含 `Version`） |
| `.../GhWorkflowCatalog.cs` | 目录解析、递归扫描、workflow.json 解析 |
| `.../WorkflowJson.cs` | 最小 JSON 解析器（无 System.Web 依赖，可在 harness/net8 驱动中验证） |
| `.../GhWorkflowRunner.cs` | 输入打包为 `GhRunRequest`，复用 `GhPlayer.Run`，输出报告 |
| `.../GhWorkflowSampleBuilder.cs` | 用 GH API 生成 4 个模板的 `.ghx`（`BuildTemplate`） |
| `src/EasyBim.RhinoInside.Commands/GhWorkflowCommand.cs` | EasyBIM 命令入口（启动 RhinoHost → 打开窗口） |
| `.../GhWorkflowWindow.cs` | 纯代码 WPF 窗口 |
| `src/EasyBim.RhinoInside.RhinoPlugin/BuildWallAreaWorkflowRhinoCommand.cs` | `EasyBimBuildWallAreaWorkflow` 命令 |
| `src/EasyBim.RhinoInside.RhinoPlugin/BuildGhWorkflowTemplateRhinoCommand.cs` | `EasyBimBuildGhWorkflowTemplate` 命令（按模板名生成） |
| `scripts/package-workflows.ps1` | 校验清单并打包 `samples/gh/workflows/*` 为 zip |

线程：窗口与 `GhWorkflowRunner.Run` 都在 Rhino UI 线程（STA）；`GhPlayer` 内部通过 `GhThreadGuard` 断言，禁止在 GH 求解线程直接调。

## 6. Stub / 真实网关切换

工作流里的 EasyBIM 电池通过 `IEasyBimGateway` 取数/写回：

| 环境 | 网关 | 说明 |
| --- | --- | --- |
| EasyBIM 宿主 + 已实现 `EbapiEasyBimGateway` | EBAPI | 真实项目数据 |
| 无 EasyBIM，设置 `EASYBIM_USE_STUB=1` | Stub 内存 | 视图/标高/轴网/类别/类型/构件/选择集均为模拟数据 |
| 无 EasyBIM，未设置 | 未启用 Stub | 组件报可操作错误，不返回假数据 |

当前 `EbapiEasyBimGateway` 仍是骨架（`[待确认]`），所以在真实 EasyBIM 里运行工作流会得到 `NotImplemented` 错误；需要先按 `docs/GH-EasyBIM-Components.md` 落地真实网关。Stub 可用来验证工作流结构、输入注入、GH 求解与报告链路，但写回只写内存。

## 7. 排错

| 现象 | 原因/处理 |
| --- | --- |
| 工作流列表为空 | 目录不存在或无 `.ghx`；点「打开目录」创建，放入 `.ghx` |
| 有 `.ghx` 但名称是文件名 | 没有 `workflow.json`，或 JSON 解析失败；看结果区警告 |
| 输入框为空 | `workflow.json` 没有 `inputs`；补 metadata，或运行后看 `MissingInputs` |
| 输入填了但没生效 | 名称与 GH 顶层参数 `Name/NickName` 不一致；报告里 `MissingInputs` 会列出未命中的输入 |
| 组件是 proxy / 未找到 EasyBIM 组件 | `.gha` 与依赖 DLL 未放入 GH Libraries；重启 Rhino |
| 运行报“找不到 .ghx” | 文件被移动/删除；点「刷新」 |
| 运行报“没有 EasyBIM 文档” | 先打开 EasyBIM 项目；或使用 `EASYBIM_USE_STUB=1` 验证 |
| Bake 没有效果 | Bake 只处理 Rhino 几何输出；EasyBIM 写回由 Set Parameter 等组件完成 |
| 生成示例 .ghx 失败 | 未安装 `.gha`、未加载 `.rhp`，或 Rhino 路径不对；看 Rhino 命令行输出 |

日志：`EasyBimLog` 目录由 Core 提供；GH 运行结果同时写入 `GH` 日志。

## 8. Windows 验证步骤

1. 安装 `.gha` + 依赖 DLL 到 GH Libraries，安装 `.rhp`；
2. 运行 `build-workflow.ps1`，确认生成 `.ghx`；
3. 把 `.ghx` + `workflow.json` 放入 `%LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows\wall-area-parameter`；
4. 打开 EasyBIM 项目（或设置 `EASYBIM_USE_STUB=1`）；
5. Ribbon →「GH 工作流」→ 列表出现「墙面面积写参数」；
6. 输入 `WallCategory=墙`，不勾 Bake，运行；
7. 成功时报告应显示 Query/Geometry/Area/Format/Set Parameter 求解完成、输出 Count；
8. 在 EasyBIM 中检查墙体参数的 `GH_Area` 已写入（真实网关落地后）；
9. 勾选 Bake，用输出几何的工作流验证 Rhino 文档中新增对象；
10. 故意把 `WallCategory` 改成不存在的类别，确认报告 0 构件/可操作错误，窗口不崩溃；
11. 修改 `workflow.json` 为非法 JSON，确认列表仍显示文件并给解析警告；
12. 关闭 EasyBIM 项目后运行，确认「无文档」错误可操作；
13. 连续运行 20 次，确认无 GH 文档/句柄泄漏；
14. 3 个 Batch 4 模板：分别跑 `selection-batch-parameter`（先在 EasyBIM 里选中构件）、`layer-quantity`（填 `Units=m`，`ExportPath` 留空与填路径各一次）、`missing-parameter-check`（`ParameterKey=GH_Area`）；
15. `scripts/package-workflows.ps1`（在 Windows PowerShell 5.1 下）打包并检查 zip 内容与 SHA256。

## 9. `[待确认]` 项

| # | 项 | 影响 |
| --- | --- | --- |
| 1 | `Area` / `Format` / `Mass Addition` 组件的实际输入输出 NickName 在不同 GH 版本是否一致 | `GhWorkflowSampleBuilder` 的自动连线 |
| 2 | EasyBIM 电池在 headless GH 中的 UI 线程/网关可用性 | 工作流实际运行 |
| 3 | `GetViews/Levels/...` 与写回 API 的真实签名 | 真实网关（见 GH-EasyBIM-Components.md） |
| 4 | `workflow.json` 是否需要更多字段（标签、Bake 默认值、依赖声明） | catalog/窗口扩展 |
| 5 | `%LOCALAPPDATA%` 重定向/多用户场景 | 目录解析 |
| 6 | Bake 与 EasyBIM 写回的先后顺序 | 工作流语义 |
| 7 | 工作流运行失败时是否需要自动回滚 EasyBIM 事务 | 原子性 |
| 8 | 大工作流的超时/取消 | UI 响应性 |
| 9 | `version` 是否需要参与升级/覆盖提示 | 模板分发 |

## 10. 构建与测试

- 四腿 `Debug/Release × R8/R7` 构建 0 error；
- `.gha` 为 **28 个组件**（Batch 4 新增 8 个；旧 20 个输入输出未改）；
- 产物根目录不含 `Grasshopper.dll`、`GH_IO.dll`、`RhinoCommon.dll`、`EBAPI.dll`；
- Stub 回归：`--write-smoke` 32/32、`--context-smoke` 31/31、`--batch4-smoke` 121/121（Linux net8 驱动实测）；
- 工作流目录/manifest 的运行时验证需 Windows（Linux 仅编译 + 清单/逻辑 stub 验证）。
