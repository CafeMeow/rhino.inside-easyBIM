# GH Batch 4：查询增强、批量写回与导入导出

> 分支：`feat/gh-batch4`（从 `feat/rir-mvp` 切出）。
> 基线：20 个 EasyBIM 电池保持不变；本批新增 8 个电池 → 共 **28 个**。
> 目标：把「查询 → 过滤 → 批量写回 → 工程量/导出」串成可复用的 GH 工作流，并给工作流模板加版本与打包。

## 1. 新增电池（8 个）

| 电池 | 输入 | 输出 | 说明 |
| --- | --- | --- | --- |
| `EasyBIM Query Elements Advanced` | Document、Category、Layer、Type、Parameters、Level、View、Selection、Limit | Elements、Count、Report | 在基础查询上增加 Level / View / Selection / Parameter 过滤 |
| `EasyBIM Parameter Schema` | Document、Category、Type、Limit | Keys、Types、ReadOnly、Defaults、Count、Report | 按类别/类型聚合参数键、推断类型与默认值 |
| `EasyBIM Batch Set Parameter` | Document、Transaction（可选）、Elements、Keys、Values | SuccessCount、Failures、Report | 一次事务内批量写参数，逐元素结果 |
| `EasyBIM Element BoundingBox` | Document、Element、Geometry、Tolerance | Min、Max、Center、Dimensions、Report | 构件几何或 Rhino 几何的轴对齐包围盒 |
| `EasyBIM Element Quantity` | Document、Element、Geometry、Units | Area、Volume、Length、Report | 面积/体积/长度，mm 或 m |
| `EasyBIM Filter Elements` | Document、Elements、Category、Layer、Type、ParameterKey、Operator、Value | Elements、Count、Report | equals / contains / exists / not-exists / > / < |
| `EasyBIM Export` | Path、Format、Headers、Rows | Path、Count、Report | 写 CSV / JSON；失败给可操作错误 |
| `EasyBIM Copy Element` | Document、Transaction（可选）、Element、Offset、Rotation、Count | Elements、Count、Report | 复用 Add + Transform 复制构件 |

已有 20 个电池的输入输出**未改动**，旧 `.ghx` 仍可直接打开。

### 1.1 Query Elements Advanced 的 Level / View 过滤

EasyBIM 公开查询 API 只确认「视图 + 二维/三维」过滤，构件本身不保证带标高/视图字段，因此：

- Level / View 过滤通过构件参数里的字段实现，候选键：
  - Level：`标高` / `楼层` / `level` / `storey`
  - View：`视图` / `视图名` / `view` / `viewname`
- 若所有构件都找不到对应字段：**该维度不筛选**，同时给 Warning + `[待确认]`，并在 Report 写明「已跳过」——不静默当作命中。
- `Selection=true` 时用当前 EasyBIM 选择集与查询结果取交集；选择集为空会给 Warning。

### 1.2 Parameter Schema 的 ReadOnly

EasyBIM 公开属性 API 没有暴露「只读」标记，`ReadOnly` 输出当前恒为 `false`，组件固定给 `[待确认]` 警告；真实只读判定需要在 Windows 真机确认属性元数据后回填。

### 1.3 Batch Set Parameter 的事务语义

- 不连 Transaction：自动短事务，全部成功才提交；
- 连 Transaction：复用外层事务，不主动提交；
- **原子**：任一构件写失败 → 整批回滚，`SuccessCount=0`，`Failures` 列逐元素原因（含 UniqueId / Key / 错误码）。
- Values 只给 1 个值时广播到所有 Key；否则数量必须与 Keys 一致。

### 1.4 Element Quantity 的计算口径

- 面积：网格三角形面积之和；
- 体积：闭合网格的有向四面体求和后取绝对值（未闭合网格是近似值）；
- 长度：折线各段之和；
- 单位换算：`mm` 原值 / `m` 时面积 ×1e-6、体积 ×1e-9、长度 ×1e-3；
- `[待确认]`：与 Rhino `AreaMassProperties` / `VolumeMassProperties` 的偏差需真机对比（当前实现放在 Contracts，可在 Linux 上用 stub 验证）。

### 1.5 Export 的格式与容错

- CSV：UTF-8 with BOM（Excel 直接打开中文不乱码），字段含逗号/引号/换行时自动加引号；
- JSON：对象数组，键为 Headers；
- 行字段用逗号或制表符分隔，字段数不足按空补齐、超出截断，Report 会写明补齐/截断行数；
- `Path` 为空 → 跳过导出（Warning），不当作失败（工作流里是可选支路）；
- 写失败（无权限/被占用/目录不可建）→ Error + Report 给出可操作建议。

### 1.6 Copy Element 的复制语义

对每个源构件、每份副本 `i = 1..Count`：

1. 读取源几何与参数（参数读失败时副本不带参数，Report 说明）；
2. 几何平移 `Offset × i`；
3. `CreateElement` 创建副本（复用 Add 语义）；
4. `Rotation ≠ 0` 时绕**副本自身包围盒中心**、Z 轴旋转 `Rotation` 度（复用 Transform 语义）；
5. 一个事务内完成，任一失败整批回滚。

## 2. 工作流模板（3 个新增）

工作流目录（`samples/gh/workflows/`），每个都带 `workflow.json` + `build-workflow.ps1` + `README.md`：

| 模板 | 用途 | 关键电池 |
| --- | --- | --- |
| `selection-batch-parameter` | 选择集批量写同一个参数 | Selection → Batch Set Parameter → Panel |
| `layer-quantity` | 按图层统计工程量并可导出 | Layers → Query Elements → Element Quantity → Mass Addition → Panel；Format → Export（可选） |
| `missing-parameter-check` | 找出缺参构件并补默认值 | Query Elements → Filter Elements(not-exists) → Element Parameters / Batch Set Parameter → Panel |
| `wall-area-parameter` | 第一批示例（保留） | Document → Query → Geometry → Area → Format → Set Parameter |

生成 `.ghx`（Windows + Rhino 8，`.gha` 已装、`.rhp` 已加载）：

```powershell
powershell -ExecutionPolicy Bypass -File .\samples\gh\workflows\layer-quantity\build-workflow.ps1
```

脚本调用 Rhino 命令：

```text
Rhino.exe /nosplash /netfx /runscript=_-EasyBimBuildGhWorkflowTemplate "layer-quantity" "D:\...\layer-quantity.ghx" _Enter
```

模板名可用：`wall-area-parameter` / `selection-batch-parameter` / `layer-quantity` / `missing-parameter-check`。

> Linux 环境不能启动 Rhino，仓库中不含预生成的 `.ghx`；在 Windows 上跑一次脚本即可。

## 3. 版本化与打包

- `workflow.json` 新增 `version`（推荐语义化版本，例如 `1.0.0`）；
- `GhWorkflowCatalog` 暴露 `GhWorkflowInfo.Version`，列表显示为 `名称 v1.0.0`，窗口描述里显示「版本」；
- 版本缺失不影响列出，只是显示名不带版本；
- `workflow.json` 解析改用内置 `WorkflowJson`（不再依赖 `System.Web.Extensions`），因此 catalog 逻辑可在 harness / net8 驱动中直接验证。

打包：

```powershell
# 默认输出 dist\easybim-workflows.zip
powershell -ExecutionPolicy Bypass -File .\scripts\package-workflows.ps1

# 发布前：要求每个模板都已有 .ghx，并自定义输出名
powershell -ExecutionPolicy Bypass -File .\scripts\package-workflows.ps1 -RequireGhx -Output .\dist\easybim-workflows-1.0.0.zip
```

脚本会逐个检查 `workflow.json` 的 `name` / `version` / `inputs`，提示缺失 `.ghx`，最后输出 zip 与 SHA256。

## 4. 典型连线

```text
# 批量写参数
EasyBIM Document → EasyBIM Query Elements → EasyBIM Filter Elements → EasyBIM Batch Set Parameter → Panel SuccessCount

# 工程量
EasyBIM Layers.LayerNames → EasyBIM Query Elements.Layer
EasyBIM Query Elements.Elements → EasyBIM Element Quantity.Element
EasyBIM Element Quantity.Area → Mass Addition.Values → Panel

# 缺参检查
EasyBIM Query Elements.Elements → EasyBIM Filter Elements（Operator=not-exists, Value 留空）
EasyBIM Filter Elements.Elements → EasyBIM Element Parameters（列出已有键）
EasyBIM Filter Elements.Elements → EasyBIM Batch Set Parameter（Keys=参数键, Values=默认值）
```

## 5. Stub 测试（`--batch4-smoke`）

```powershell
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe --batch4-smoke "samples/gh/workflows"
```

不启动 Rhino，覆盖：

1. `EasyBimFilter` 六种操作符、类别/图层/类型匹配、缺失参数与未知操作符报错；
2. `EasyBimParameterSchema` 的键、类型推断（number/text/boolean/empty）、出现次数、默认值；
3. `EasyBimGeometryMeasure` 的包围盒与工程量（1 m 立方体：面积 6e6 mm²、体积 1e9 mm³、折线长度 7000 mm）；
4. `EasyBimUnits` 的 mm/m 换算与未知单位报错；
5. `EasyBimTableExport` 的 CSV/JSON 写入、补齐/截断、空 Path、空 Headers、引号字段解析；
6. Stub 网关：无事务创建被拒、事务内创建、批量写参数、失败回滚后读回旧值、复制（平移 + 旋转 90°）后构件数与包围盒；
7. 工作流清单：4 个模板的 `workflow.json`（version/name/inputs/outputs）与 `build-workflow.ps1` 存在性；临时目录扫描出 6 个 `.ghx`（含无元数据与坏 JSON），验证版本暴露与降级行为。

Linux 上用 net8 驱动链接同一份 `Contracts` / `StubEasyBimGateway` / `Workflows` 源码执行，结果：**121/121 通过**。

## 6. 构建

```text
Debug R8 / Debug R7 / Release R8 / Release R7：0 error（各 2 个预期警告：无 EasyBIM 时使用 EBAPI 占位程序集）
.gha：28 个组件（四腿一致）
产物根目录：不含 Grasshopper.dll / GH_IO.dll / RhinoCommon.dll / EBAPI.dll
```

## 7. Windows 待验证

1. 8 个新电池在 GH 里加载、图标/分类正常，旧 20 个电池行为不变；
2. `Query Elements Advanced` 的 Level / View 字段名是否与真实 EasyBIM 参数键一致（当前是候选键匹配 + `[待确认]` 警告）；
3. `Parameter Schema` 的 ReadOnly 在真实属性 API 下能否判断（当前恒 false）；
4. `Batch Set Parameter` 的原子回滚在真实事务栈上的表现（尤其外层 Transaction）；
5. `Element Quantity` 与 Rhino 质量属性的数值差异（网格近似 vs Brep 精确）；
6. `Element BoundingBox` 对平面/曲线构件的包围盒（Z 方向可能为 0）；
7. `Export` 在中文路径、Excel 占用文件、网络盘下的行为；
8. `Copy Element` 的 Rotation 语义（绕副本自身中心、Z 轴）是否符合业务预期；
9. 3 个模板脚本生成 `.ghx`，并在 EasyBIM「GH 工作流」里跑通；
10. `scripts/package-workflows.ps1` 在 Windows PowerShell 5.1 下的 `Compress-Archive` 行为（zip 内目录结构）。

## 8. `[待确认]` 汇总（本批新增）

| # | 项 | 影响 |
| --- | --- | --- |
| 1 | 构件标高/视图参数键名 | Level / View 过滤能否真正生效 |
| 2 | 属性只读标记 | Parameter Schema 的 ReadOnly |
| 3 | 批量写在真实事务中的原子性 | 失败回滚范围 |
| 4 | 网格体积 vs Brep 体积 | 工程量精度 |
| 5 | 复制时的参数/类型继承规则 | 副本的业务正确性 |
| 6 | 导出 CSV 的编码/分隔符偏好 | 下游 Excel/GIS 兼容 |
