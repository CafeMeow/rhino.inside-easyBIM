# EasyBIM ↔ Rhino Batch 5/6 契约设计

> 定位：Batch 5（创建/文档）与 Batch 6（事件/同步）的**契约级**设计——把 M0.5 的能力清单落成可编码的接口、入口与验收边界。
> 只写文档，不改代码、不建分支。配套：`docs/api-inventory.md`（能力清单）、`docs/api-integration-matrix.md`（对接矩阵），均在团队仓库工作区。

## 0. 事实基线与证据等级

| 项 | 值 |
| --- | --- |
| 数据源 | `https://gitee.com/eb-worker/easybim-api`（MIT），`master@3d524c7404fccad2f05f697ad2ff4b26d4731017` |
| 可用证据 | 11 个 IntelliSense XML（3272 类型 / 46067 成员）+ CHM 反编译（1703 个成员页，含真实 C# 声明） |
| 不可用证据 | 运行期 DLL（数据源不含 DLL；本机为 Linux，`tools/EasyBim.ReflectionDump` 需 Windows 真机执行，`artifacts/` 未入库） |
| 域词表 | `HOST / DOC / ELEM / GEOM / PROP / TXN / UI / IO / MCP`（与 M0.5 一致，不新增） |

证据等级（本文所有入口都带标记）：

| 等级 | 含义 | 允许的后续动作 |
| --- | --- | --- |
| `[已知]` | 公开文档给出真实 C# 签名或明确成员条目 | 可直接编码、可直接写单测 |
| `[推断]` | 类型存在 + 命名/继承/语义可合理推定，但签名或装配路径未确认 | 只允许写在 `#if EBC_EXPERIMENTAL` 或特性开关后面，必须先过 probe 用例 |
| `[待确认]` | 公开资料无法确认（缺类型、缺构造、缺事件） | 不得编码；只能写 stub；进第 7 节 dump 清单 |

**本批最重要的一条事实**：宿主公开的“创建”原语只有两组——`Document.CreateXxx(...)`（几何/文字/标注等**绘图图元**）与 `Document.CreateElementType` + `Document.AddElement`（**构件**）。**没有** `CreateWall/CreateDoor/CreateSheet/CreateRoom` 这类高层业务命令 API。因此 Batch 5 的构件类能力必须走“类型装配 + 图元写入”，而门/窗/图纸连元素类都没有（详见下）。

## 1. 结论速览

| EBC ID | 能力 | 入口等级 | 优先级 | 结论 |
| --- | --- | --- | --- | --- |
| `EBC.ELEM.CREATE_WALL` | 创建墙 | `[已知]` 原语 + `[待确认]` 装配 | Required | 可做，需专业类型+参数装配确认 |
| `EBC.ELEM.CREATE_COLUMN` | 创建柱 | 同上（`GuiDB.ConcreteColumn` 有 ctor） | Required | 可做，装配确认 |
| `EBC.ELEM.CREATE_BEAM` | 创建梁 | 同上（`GuiDB.ConcreteBeam` 有 ctor） | Required | 可做，装配确认 |
| `EBC.ELEM.CREATE_ROOM` | 创建房间 | `[已知]` 类型存在 `DBARC.ArchRoom`，装配 `[待确认]` | Required | 可做，边界/面积语义需确认 |
| `EBC.ELEM.CREATE_DOOR` | 创建门 | `[待确认]` 无门元素类 | Optional | **只出 stub**，实装需专业页面/命令 |
| `EBC.ELEM.CREATE_WINDOW` | 创建窗 | `[待确认]` 无窗元素类 | Optional | **只出 stub** |
| `EBC.DOC.CREATE_VIEW` | 创建视图 | `[已知]` | Required | 立即可做（2 个重载） |
| `EBC.DOC.CREATE_SHEET` | 创建图纸 | `[已知]` 映射到 `PrintMapInfo` | Required | 立即可做，但“图纸”是打印对象不是模型实体 |
| `EBC.DOC.PLACE_VIEW` | 视图上图 | `[推断]` | Required | 依赖 `PrintMapInfo`/导出列表语义确认 |
| `EBC.DOC.CREATE_DIMENSION` | 创建标注 | `[已知]` | Required | 立即可做（仅 2D） |
| `EBC.DOC.CREATE_ANNOTATION` | 创建注释 | `[已知]` | Required | 立即可做（文字/多行文字/云线） |
| `EBC.ELEM.DELETE_BY_FILTER` | 按过滤器删除 | `[已知]` 组合式 | Required | 立即可做，需先冻结过滤器 DSL |
| `EBC.HOST.DOC_CHANGED` | 文档变更 | `[待确认]` 无宿主事件 | Required | 以“命令边界 + 轮询”实现 |
| `EBC.UI.SELECTION_CHANGED` | 选择变更 | `[待确认]` 无事件，仅查询 | Optional | 轮询实现，需节流 |
| `EBC.ELEM.ELEMENT_CHANGED` | 图元变更 | `[待确认]` 无事件 | Required | 快照 diff 实现 |
| `EBC.TXN.MONITOR` | 事务监视 | `[已知]` 部分（栈事件） | Required | 我方写入全程可控 + 栈事件作旁证 |
| `EBC.ELEM.CHANGE_SET` | 增量变更集 | `[推断]`（组合） | Required | 由 diff + 写日志合成 |
| `EBC.ELEM.REVERSE_UPDATE` | Rhino→EB 反向更新 | `[推断]`（Rhino 事件 + Add/Remove/Replace） | Optional | M3 才开，且必须显式命令触发 |

## 2. Batch 5：创建 / 文档

> 通用前置：`RhinoCore` 已启动、项目已打开、`EBC.UI.THREAD_MAIN` 调度点在 UI 线程、所有写操作包在 `EBC.TXN.SCOPE` 内。
> 通用副作用：除 `query` 外均“写库 + 入撤销栈 + 触发重算”，且**必须在 2D 视图中**（3D 实体走 `EBC.GEOM.SOLID_MESH`）。

### 2.1 `EBC.ELEM.CREATE_WALL` — 创建墙

| 项 | 内容 |
| --- | --- |
| API 入口 | `Document.CreateElementType(DbElementType)` `[已知]`；`Document.AddElement(DbElement, View)` `[已知]`；元素类 `GuiDB.ConcreteWall`（文档化 43 个成员，**文档中无 `#ctor` 条目** → 构造可用性待反射确认）`[已知存在]` / `DBARC.ArchWall` `[已知存在]`；`DbElementType` 构造与墙参数（厚度/高度/定位线/材质/专业类型）装配 `[待确认]` |
| 前置数据 | ①`View`（楼层视图，2D）；②`DbElementType`（已 `CreateElementType` 落库）；③定位线 `List<DbPt>`（mm）+ 厚度/高度；④图层 `Layer`；⑤目标类型 UniqueId |
| 副作用 | 写库 + 撤销栈 + 2D 重算（`ActivateType.Act2D`）+ 可能联动相邻构件（墙柱连接，属专业规则，需实测） |
| 探测 | `TC-EBC.ELEM.CREATE_WALL-probe`：反射 `ConcreteWall` 全部构造与 `DbElementType` 必需字段；`TC-…-consume`：写入后 `GetElements(view, All2D).Count` +1，且 `GetElementProperties` 含厚度键 |
| 降级 | 装配失败（无 ctor / 必需字段未知）→ 落 `RhinoWallProxy : ApiElement`（自有类型，`[已知]` 序列化可用），几何保留为多段线 + UserText 标记 `pending=wall`；不伪装成专业墙 |
| 优先级 | Required |
| stub | `StubCreationGateway.CreateWall` 写 proxy 图元并返回 `CreationResult.Degraded(reason: "no-public-ctor")`；UI 明确提示“已按自定义图元保存，未生成专业墙” |
| dump 核对 | `GuiDB.ConcreteWall` 全部 `GetConstructors()`；`GuiDB.DbElementType` 的 ctor/字段/`GetSecName`；`DBARC.ArchWall` ctor；`Document.CreateElementType` 对“专业类型”是否要求先注册专业模块 |

### 2.2 `EBC.ELEM.CREATE_COLUMN` — 创建柱

| 项 | 内容 |
| --- | --- |
| API 入口 | 同上原语 `[已知]`；`GuiDB.ConcreteColumn`（45 成员，**有 `#ctor`**）`[已知]`；截面（`AccGeo`/`GetOutDb`）与配筋开关 `[待确认]` |
| 前置数据 | ①2D 视图；②`DbElementType`（柱类型）；③截面轮廓点列（mm，闭合）+ 高度/标高；④图层；⑤插入点 |
| 副作用 | 写库 + 撤销栈 + 2D/3D 重算（柱通常需 `Act2D3D`） |
| 探测 | `probe`：确认 `ConcreteColumn` 公开 ctor 参数表；`consume`：写入后 3D 查询 `GetElements(view, All3D)` 出现对应 `Solid` |
| 降级 | 截面非法（非闭合/自交）→ 拒绝创建并返回 `InvalidProfile`；构造不可用 → proxy 图元（同 2.1） |
| 优先级 | Required |
| stub | 与 2.1 同一 proxy 通道，`pending=column` |
| dump 核对 | `ConcreteColumn` ctor 与 `AccGeo`/`GetOutDb` 语义；`IfGeoShort`/`IfCalShort` 默认值；`Solid` 生成时机 |

### 2.3 `EBC.ELEM.CREATE_BEAM` — 创建梁

| 项 | 内容 |
| --- | --- |
| API 入口 | 同上原语 `[已知]`；`GuiDB.ConcreteBeam`（80 成员，**有 `#ctor`**）`[已知]`；梁高/梁宽/偏心/端部连接 `[待确认]` |
| 前置数据 | ①2D 视图；②梁类型；③轴线两点（mm）+ 截面宽高；④标高/层高；⑤图层 |
| 副作用 | 写库 + 撤销栈 + 2D/3D 重算；可能与墙/柱做**自动断开**（`IfNotBreakBeam` 类开关）`[待确认]` |
| 探测 | `probe`：ctor 参数 + `IfNotBreakBeam` 默认值；`consume`：几何长度/截面与输入一致（容差 1e-6） |
| 降级 | 装配失败 → proxy；端部连接失败 → 允许“直梁”降级（截断到轴线，不自动连接） |
| 优先级 | Required |
| stub | proxy 通道，`pending=beam` |
| dump 核对 | `ConcreteBeam` ctor；`BeamLines`/`GetOutPts`；`CalSolid` 调用时机 |

### 2.4 `EBC.ELEM.CREATE_ROOM` — 创建房间

| 项 | 内容 |
| --- | --- |
| API 入口 | `DBARC.ArchRoom`（类型存在）`[已知]`；`DBARC.RoomArea`、`DBARC.RoomBoundaryType`、`DBARC.ArchRoom_Filter` `[已知]`；房间构造/边界识别/面积计算 `[待确认]`；无 `Document.CreateRoom` |
| 前置数据 | ①2D 视图；②闭合边界（`List<DbPt>` 或既有墙/线图元）；③房间类型/编号/名称；④图层 |
| 副作用 | 写库 + 撤销栈；面积自动计算与标注联动（`RoomArea`）`[推断]` |
| 探测 | `probe`：`ArchRoom` ctor 与 `RoomBoundaryType` 枚举值；`consume`：`GetElementProperties` 中面积 ≈ 解析面积（±0.01 m²） |
| 降级 | 边界不闭合 → 自动闭合后创建并在结果中标注 `AutoClosed`；构造不可用 → 只写闭合多段线 + `pending=room` |
| 优先级 | Required |
| stub | proxy 图元承载边界 + 面积字段；不生成房间编号序号 |
| dump 核对 | `ArchRoom` ctor/必需字段；`ArchRoom_Filter` 的过滤条件；房间与墙的关联数据结构 |

### 2.5 `EBC.ELEM.CREATE_DOOR` / `EBC.ELEM.CREATE_WINDOW` — 创建门 / 窗

| 项 | 内容 |
| --- | --- |
| API 入口 | **无元素类**：全库检索 `ArchDoor$`/`ArchWindow$`/`GuiDB.Door$` **均为 0 命中**；同名 `GuiDB.Window` **不存在**（`GuiDB` 下只有 `EbOwnerWindow`/`WindowWrapper` 等宿主窗口类，注意别把界面类当构件）；仅有 `DBARC.DoorItem`/`WindowItem`（`PropertyChanged` 事件、`[推断]` 为类型/UI 项）与 `DBARC.ArchDoorType` 等类型定义 `[已知]`；`Document` 无 `CreateDoor/CreateWindow` `[已知]` |
| 前置数据 | ①宿主墙/洞口（`[待确认]` 是否为门的必需宿主）；②门窗类型 `[待确认]`；③插入点/开启方向；④2D 视图 |
| 副作用 | `[待确认]`：可能触发墙洞口剪切（`EleCut`/`FindCutReleEle` 系列） |
| 探测 | `probe`：`asm.GetTypes()` 搜 `ArchDoor|ArchWindow|DoorItem|WindowItem` 的基类与 ctor；`consume`：无法定义（缺入口） |
| 降级 | **契约层面直接标为不可实装**：`CreateDoor/Window` 返回 `NotSupported(requires: "professional-command")`，UI 提供“用宿主命令绘制”的引导；Rhino 侧门窗仅作**只读镜像**（导入方向） |
| 优先级 | Optional（Batch 5 名义范围包含，但公开面不支撑；不阻断准出） |
| stub | `StubCreationGateway.CreateDoor/Window` → 写 `RhinoOpeningProxy : ApiElement`（洞口占位，带宿主墙 UniqueId 引用 + 尺寸），永不置为专业门 |
| dump 核对 | 是否存在未文档化 `DBARC.ArchDoor/ArchWindow`；`DoorItem/WindowItem` 的基类链；专业命令（`DrawArcDoorLinkWindow*`）是否暴露可调用的 `IExternalCommand`；洞口剪切方法签名 |

> 结论：门/窗是**本批唯一明确“公开面不支撑”**的创建能力。建议以“只读镜像 + 宿主命令引导”交付，并在 Batch 5 验收中显式记为 `Out-of-scope（实现）/ Degraded（交互）`，避免在计划里虚报进度。

### 2.6 `EBC.DOC.CREATE_VIEW` — 创建视图

| 项 | 内容 |
| --- | --- |
| API 入口 | `public View CreateFloorView(int topLevel, int bottomLevel, string viewName = "楼层视图", string floorTag = "Floor")` `[已知]`；`public View CreateDrawingView(string viewName = "绘图视图", string viewType = "通用绘图")` `[已知]`（复用清单中的 `EBC.DOC.VIEW_CREATE_FLOOR` / `EBC.DOC.VIEW_CREATE_DRAWING`） |
| 前置数据 | ①标高上下限（int，**单位 mm**）；②名称（需唯一）；③`floorTag`；④绘图视图需 `viewType` 合法值 `[待确认]` |
| 副作用 | 写库 + 新增视图页；重名时行为 `[待确认]`（覆盖/报错/自动改名） |
| 探测 | `probe`：两方法反射存在性；`consume`：`GetViewByName(name)` 回查成功且 `TopLevel/BotLevel` 等于入参 |
| 降级 | 重名 → 复用同视图并返回 `Reused`；创建失败 → 使用活动视图并标注 |
| 优先级 | Required |
| stub | 不需要（API 可用）；若宿主未启动则以 `NullViewService` 返回空引用 |
| dump 核对 | `View.TopLevel/BotLevel` 单位与类型；`CreateDrawingView` 的 `viewType` 合法枚举；重名策略；返回 `View` 是否已入项目 |

### 2.7 `EBC.DOC.CREATE_SHEET` — 创建图纸

| 项 | 内容 |
| --- | --- |
| API 入口 | `public PrintMapInfo CreatePrintMapInfo(View view = null, string mapName = "xxxx")` `[已知]`；`EB3D.PrintMapInfo`（“图纸打印管理”）`[已知]`；**全库无 `Sheet` 类型**（0 命中）`[已知]`；图幅/图框/标题栏字段 `[待确认]` |
| 前置数据 | ①来源 `View`（可为空 → 用活动视图）；②图纸名；③图幅（A0–A4）与比例——`[待确认]` 是否在 `PrintMapInfo` 上设置；④打印样式 `PrintData`（可空） |
| 副作用 | 写库（图纸信息对象）；不产生模型几何 |
| 探测 | `probe`：`PrintMapInfo` 全部属性/字段（图幅、比例、视图列表）；`consume`：创建后 `ExportToPdf` 成功且页数=1 |
| 降级 | `PrintMapInfo` 无图幅字段 → 用 `ExportToPdf` 的 `isLandscape/margin` 参数近似，并在结果中标注“图幅由导出参数决定” |
| 优先级 | Required |
| stub | `StubSheetService` 记录 `(sheetName, viewId, paperSize)` 到本地 JSON，导出时再调用 `ExportToPdf`，避免契约层依赖未确认字段 |
| dump 核对 | `EB3D.PrintMapInfo` 的 ctor 与全部字段；是否存在“图幅/标题栏/视图容器”成员；`CreatePrintMapInfo` 是否落库到 `Document` |

### 2.8 `EBC.DOC.PLACE_VIEW` — 视图上图/放置

| 项 | 内容 |
| --- | --- |
| API 入口 | `ExportToDwg(string dwgFilePath, List<View> views, …)` `[已知]`；`ExportToPdf(PrintMapInfo, DbPt ptLU, DbPt ptRD, string outputPath, PrintData, …)` `[已知]`；`[推断]`：`PrintMapInfo` 内维护视图列表；**无** `PlaceViewOnSheet` `[已知]` |
| 前置数据 | ①图纸/图幅矩形（`ptLU`/`ptRD`，mm）；②待放置 `View` 列表；③比例；④是否横向 |
| 副作用 | 写库（若 `PrintMapInfo` 可持久化视图）；导出时写文件 |
| 探测 | `probe`：`PrintMapInfo` 是否有 `Views/AddView/Scale` 成员；`consume`：导出 PDF 中目标视图出现（用 MCP/`GetBitMap` 或 PDF 页数+文本断言） |
| 降级 | 无放置 API → **“图纸=导出配置”** 降级：一次导出即一张图纸，不支持多视图排版；结果标注 `SingleViewPerSheet` |
| 优先级 | Required |
| stub | `StubSheetService.PlaceView` 仅维护内存映射；导出时按视图逐个生成独立 PDF/DWG |
| dump 核对 | `PrintMapInfo` 视图容器成员；`ExportToPdf` 的 `ptLU/ptRD` 与图幅关系；是否支持多视图同图 |

### 2.9 `EBC.DOC.CREATE_DIMENSION` — 创建标注

| 项 | 内容 |
| --- | --- |
| API 入口 | `public DbElement CreateDimension(DbPt pt1, DbPt pt2, DbPt dimLinePt, double? directionAngle = null, string overrideText = null)` `[已知]`（**仅 2D**）；样式复用 `EBC.DOC.STYLE_DIM`（`CreateDimStyle` / `CreateDimStyleByScale`）`[已知]` |
| 前置数据 | ①两个标注点 + 标注线位置点（mm）；②方向角（可空，度）；③覆盖文本（可空）；④目标 2D 视图；⑤标注样式索引 `[待确认]` 是否由当前样式决定 |
| 副作用 | 写库 + 撤销栈 + 2D 重绘 |
| 探测 | `consume`：返回 `DbElement` 非空，`GetElements(view, All2D)` +1；文本/尺寸值可通过 `GetElementProperties` 校验 |
| 降级 | 3D 视图请求 → 明确拒绝（`Requires2DView`）；方向角非法 → 传 `null` 由宿主自算 |
| 优先级 | Required |
| stub | `StubAnnotationService` 在 Rhino 侧建 `LinearDimension` 并存 UserText `pending=dimension`，不同步到宿主 |
| dump 核对 | 返回 `DbElement` 的真实子类型（`GuiDB.Dimension`?）；样式绑定方式；`overrideText` 空串与 null 的差异 |

### 2.10 `EBC.DOC.CREATE_ANNOTATION` — 创建注释（文字/云线）

| 项 | 内容 |
| --- | --- |
| API 入口 | `public DbElement CreateText(string content, DbPt position, float height, double rotation = 0, bool is3D = false, DbPt xDir = null, DbPt yDir = null)` `[已知]`；`public DbElement CreateMText(DbPt position1, DbPt position2, double height, string content = "")` `[已知]`（仅 2D）；`public DbElement CreateCloudLine(Object source, int width = 800)` `[已知]`（仅 2D）；文字样式 `CreateTextStyle` `[已知]` |
| 前置数据 | ①内容/位置/字高（mm，`float`）；②旋转（度）；③xDir/yDir（3D 文字方向，可空）；④`CloudLine` 的 `source` 类型 `[待确认]`（`Object`：点列或图元） |
| 副作用 | 写库 + 撤销栈 + 2D 重绘 |
| 探测 | `consume`：`GetElementProperties` 或 `GetElements` 命中；`source` 传 `List<DbPt>` 与传 `DbElement` 各试一次 |
| 降级 | 多行文字在 3D 视图 → 拒绝；`CloudLine` 的 `source` 不被接受 → 用 `CreatePolyline` 近似并标注 |
| 优先级 | Required |
| stub | Rhino `TextEntity` / `PolylineCurve` 侧承载，UserText `pending=text` |
| dump 核对 | `CreateCloudLine` 的 `source` 实际接受类型；`CreateText` 的 `xDir/yDir` 语义；字高与样式缩放关系 |

### 2.11 `EBC.ELEM.DELETE_BY_FILTER` — 按过滤器删除

| 项 | 内容 |
| --- | --- |
| API 入口 | 组合式 `[已知]`：`GetElements(View, DimensionFilter, bool)` → 我方谓词 → `Document.RemoveElements(List<DbElement>)` / `RemoveElement`；图层级 `DeleteLayer(Layer, bool forceDelete)` `[已知]`；`ApiElementFilter`/`ISeleFilter` 的文档定位是**交互选择过滤器**，未见批量删除语义 `[推断]`；**无** `DeleteByFilter` 单一 API `[已知]` |
| 前置数据 | ①目标视图或全部视图；②过滤器 DSL（返回布尔谓词）：类型名白名单/黑名单、图层集合、属性键值、包围盒、`UniqueId` 排除集；③`dryRun` 标志（必须先跑） |
| 副作用 | 写库 + 撤销栈；**级联删除**（墙-洞、标注-图元）`[待确认]`；`ApiElements` 与专业图元需分别处理（`ApiElements` 只含自有图元） |
| 探测 | `consume`：`dryRun` 报告条数与实际删除条数一致；删除后 `GetElements` 数量减少 N；`TC-…-degrade`：注入“删除中抛异常” → 已完成项保留、失败项逐条登记 |
| 降级 | 任一图元删除失败 → 不整体回滚，输出 `DeleteReport{Failed:[uniqueId…]}`；级联风险高时默认 `dryRun=true` |
| 优先级 | Required |
| stub | `StubDeletionService` 只删除 `Rhino*Proxy`（自有 `ApiElement`），绝不触碰专业图元；UI 上“包含专业图元”的过滤器默认禁用 |
| dump 核对 | `RemoveElements` 是否触发级联；对未加载类型的 `ProxyElement` 是否可删；`DeleteLayer(forceDelete:true)` 的非空图层行为 |

## 3. Batch 6：事件 / 同步

> 总前提（**已实测的公开面结论**）：宿主**没有** `DocumentChanged` / `SelectionChanged` / `ElementChanged` 这类文档级事件。
> 全库 `E:` 事件仅 78 个，全部是 WPF `PropertyChanged`、专业面板刷新、以及两个撤销栈状态事件：`TransManager.UndoStackStatusChanged` / `RedoStackStatusChanged` `[已知]`。
> 因此 Batch 6 的契约必须建立在 **①我方写日志（可控）＋②撤销栈信号（弱）＋③快照 diff（兜底）＋④Rhino 侧事件（单向）** 四者之上，而不是“订阅宿主事件”。

### 3.1 `EBC.HOST.DOC_CHANGED` — 文档变更通知

| 项 | 内容 |
| --- | --- |
| API 入口 | 宿主**无**事件 `[已知]`；可用信号：`TransManager.UndoStackStatusChanged`/`RedoStackStatusChanged` `[已知]`、`Document.UniqueId`/`Title` 轮询 `[已知]`、命令边界（我方 `IExternalCommand.Execute` 前后）`[已知]` |
| 前置数据 | 轮询周期（默认 1000 ms）、去抖窗口（200 ms）、订阅者列表、当前 `Document` 快照（`UniqueId`、`View` 列表版本、图元计数） |
| 副作用 | 无（只读）；轮询本身有 CPU 成本（大项目需按视图分片） |
| 探测 | `probe`：确认两个栈事件是否真实触发（在宿主内改一个图层可见性观察）；`consume`：外部改文件→重载项目→事件触发且 `DocumentId` 变化 |
| 降级 | 栈事件不可用 → 纯轮询；轮询超时/异常 → 退化为“命令边界触发”（Rhino 每次同步命令结束时主动 poll） |
| 优先级 | Required |
| stub | `PollingEventSource`：定时器在 UI 线程 tick，比较轻量指纹（项目 UniqueId + 视图数 + 图元数），变化即发事件；不解析图元内容 |
| dump 核对 | `TransManager` 事件定义与触发时机（是否在事务提交后同步触发、是否在 UI 线程）；是否存在未文档化的 `Document` 事件 |

### 3.2 `EBC.UI.SELECTION_CHANGED` — 选择变更

| 项 | 内容 |
| --- | --- |
| API 入口 | 仅查询：`UserInterface.GetSelectedElements()` `[已知]`、`ClearSelection`、`AddToSelection` `[已知]`；无选择事件 `[已知]` |
| 前置数据 | 轮询周期（默认 300 ms）、上次选择集（`UniqueId` 集合）、`SuppressEcho` 标志（防我方写选择时回环） |
| 副作用 | 无（只读）；高频轮询会拖慢宿主拾取，需节流 |
| 探测 | `consume`：宿主内点选 1 个图元 ≤ 1 个周期内触发；`TC-…-degrade`：宿主拾取进行中（有模态）→ 暂停轮询 |
| 降级 | 轮询被禁用 → 仅在“同步命令”触发时读取一次选择集 |
| 优先级 | Optional |
| stub | `PollingEventSource` 中的 selection 子轮询；`SuppressEcho` 用 `[ThreadStatic]` 计数器实现 |
| dump 核对 | `GetSelectedElements` 是否含跨视图图元；返回值是否活引用（删除后是否失效）；是否有 `SelectionChanged` 隐藏事件 |

### 3.3 `EBC.ELEM.ELEMENT_CHANGED` — 图元变更

| 项 | 内容 |
| --- | --- |
| API 入口 | 无事件 `[已知]`；以 `GetElements` + `GetElementProperties` 快照 diff 实现 `[已知]`；单图元读取 `GetElementProperties(DbElement)` `[已知]`；几何读取 `DbElement.ConPts/Lines/_solid` `[已知]` |
| 前置数据 | 快照结构：`UniqueId → (TypeName, LayerId, Hash(props), Hash(geometry bbox))`；基线快照持久化（便于跨会话） |
| 副作用 | 无；全量 diff 在 10 万图元项目上 O(n) 且需分批（建议按视图） |
| 探测 | `consume`：手工改一个图元属性 → diff 报告 `Modified` 命中该 `UniqueId`；`probe`：确认 `UniqueId` 复制/粘贴后是否变化（关键） |
| 降级 | 属性字典键不稳定 → diff 退化为“类型+图层+包围盒”三元组，只报 `GeometryChanged` |
| 优先级 | Required |
| stub | `SnapshotDiffer`：纯内存实现，可离线单测；先只做 `Added/Removed`，`Modified` 在属性哈希验证后开启 |
| dump 核对 | `UniqueId` 稳定性；`GetElementProperties` 键集合是否随专业变化；`_solid` 可访问性（是否 public） |

### 3.4 `EBC.TXN.MONITOR` — 事务监视

| 项 | 内容 |
| --- | --- |
| API 入口 | `Transaction`（`IDisposable`，`using` 提交）`[已知]`；`TransManager.Instance()`、`Push<T>(TransOperation<T>, T, string)`、`StartTransaction/EndTransaction`、`Undo/Redo`、`IfUndoRedoGoingOn`、`GetUndoStackInformation` `[已知]`；事件 `UndoStackStatusChanged`/`RedoStackStatusChanged` `[已知]` |
| 前置数据 | 事务名（`EBC.*` 能力 ID）、事务序号、提交前后快照指针、外部写标记（是否我方发起） |
| 副作用 | 无（监视）；但**必须与 `PLT.TXN.UNDO_RECORD` 成对**，否则两侧撤销不同步 |
| 探测 | `probe`：反射 `TransManager` 事件与 `Push` 泛型签名；`consume`：一次同步命令 → 恰好 1 条 EasyBIM 撤销记录 + 1 条 Rhino 撤销记录 |
| 降级 | 事件不可用 → 由我方 `TransactionScope` 在 `Dispose` 后主动发 `TransactionCommitted`；外部写（用户手动改）无法捕获 → 归入 `EBC.HOST.DOC_CHANGED` 的 diff 通道 |
| 优先级 | Required |
| stub | `TransactionScope` 包装器 + 进程内事件总线；`ITransactionMonitor` 只暴露“我方事务”与“栈深度”，不承诺外部事务 |
| dump 核对 | `UndoStackStatusChanged` 的事件类型与线程；`Push` 的泛型约束；事务嵌套规则（`StartTransaction` 是否可重入）；`IfUndoRedoGoingOn` 语义 |

### 3.5 `EBC.ELEM.CHANGE_SET` — 增量变更集

| 项 | 内容 |
| --- | --- |
| API 入口 | 组合式：`EBC.TXN.MONITOR` 的写日志（`Added/Removed/Modified` + 能力 ID） ∪ `EBC.ELEM.ELEMENT_CHANGED` 的 diff 结果；**无宿主原生 change set** `[已知]` |
| 前置数据 | `ChangeSet{ Sequence, DocumentId, BaseVersion, Operations[] }`；每条 `Operation{ Kind, ElementRef, Before?, After?, SourceCommand, TimestampUtc }` |
| 副作用 | 无（数据对象）；持久化到磁盘时需注意大项目体积（只存增量） |
| 探测 | `consume`：连做 3 次操作 → 3 条有序 `Operation`，`Sequence` 单调；重放第 2 条后状态与当时快照一致 |
| 降级 | 事务内失败 → `ChangeSet` 标记 `Partial=true` 并附失败元素；序号断裂即丢弃尾部（宁少不脏） |
| 优先级 | Required |
| stub | `ChangeSetRecorder`：内存 + JSONL 落盘；`Replayer` 仅支持 `Added/Removed`，`Modified` 需属性白名单 |
| dump 核对 | 是否存在宿主侧的“版本号/项目修订号”；`DbElement.Version` 能否作为 before/after 判别 |

### 3.6 `EBC.ELEM.REVERSE_UPDATE` — Rhino → EasyBIM 反向更新

| 项 | 内容 |
| --- | --- |
| API 入口 | Rhino 侧：`RhinoDoc.ModifyObjectAttributes`/`Replace`/`Delete` 事件 + `Attributes.GetUserString("ebc.uid")` `[已知]`；EasyBIM 侧：`Document.MoveElements/RotateElements`（2D）、`MoveElements3D/RotateElements3D`（3D）、`SetElementText`、`RemoveElements` `[已知]`；`GuiDB.DbElement.CustomParam` 写属性 `[推断]` |
| 前置数据 | 映射表 `RhinoGuid ↔ EbUniqueId`；`SourceCommand` 标记；变更白名单（位移/旋转/文字/删除）；`SuppressEcho` 双向抑制 |
| 副作用 | 写库 + 撤销栈 + 重算；**回环风险最高**（Rhino 事件 → 写 EB → EB 变更 → 再同步回 Rhino） |
| 探测 | `consume`：Rhino 中拖动 1 个已映射对象 → EB 中对应图元位移一致（≤1e-6 mm）；`TC-…-degrade`：写 EB 失败 → Rhino 侧对象回滚到原变换并提示 |
| 降级 | 只在**显式命令**（`SyncFromRhino`）内执行；事件仅用于“标记脏对象”，不直接写库；未映射对象忽略并计数 |
| 优先级 | Optional（M3 开启） |
| stub | `ReverseUpdateQueue`：事件入队 → 命令边界批量提交；未开启时只记录“待反向更新 N 个” |
| dump 核对 | `CustomParam` 的读写方式与持久化；`MoveElements3D` 的角度单位（弧度）；文字改写是否支持多行；删除专业图元是否级联 |

## 4. 接口草案（仅文档，不落代码）

```csharp
// ===== Contracts 层：不可变入参/出参，不引用 EBAPI / GuiDB / RhinoCommon =====

public enum CreationOutcome { Created, Reused, Degraded, Unsupported, Failed }

public sealed class ElementRef
{
    public string EbUniqueId { get; }      // 宿主图元唯一标识（空 = 未落库）
    public Guid RhinoObjectId { get; }     // Rhino 侧对象标识（空 = 未创建）
    public string ViewUniqueId { get; }
    public string TypeName { get; }        // 例：GuiDB.ConcreteWall
    public ElementRef(string ebUniqueId, Guid rhinoObjectId, string viewUniqueId, string typeName);
}

public sealed class CreationResult
{
    public CreationOutcome Outcome { get; }
    public ElementRef Element { get; }         // Degraded 时为 proxy 图元
    public string CapabilityId { get; }        // EBC.*
    public string Reason { get; }              // 失败/降级原因码，如 no-public-ctor
    public IReadOnlyList<string> Warnings { get; }
}

public sealed class WallSpec      { public string ViewUniqueId; public IReadOnlyList<Point3> LocationLine; public double Thickness; public double Height; public string ElementTypeUniqueId; public int LayerId; }
public sealed class ColumnSpec    { public string ViewUniqueId; public IReadOnlyList<Point3> Profile; public double BaseLevel; public double Height; public string ElementTypeUniqueId; public int LayerId; }
public sealed class BeamSpec      { public string ViewUniqueId; public Point3 Start; public Point3 End; public double Width; public double Depth; public double Level; public string ElementTypeUniqueId; public int LayerId; }
public sealed class RoomSpec      { public string ViewUniqueId; public IReadOnlyList<Point3> Boundary; public string Name; public string Number; public int LayerId; }
public sealed class OpeningSpec   { public string HostElementUniqueId; public Point3 Position; public double Width; public double Height; public int LayerId; }
public sealed class ViewSpec      { public string Name; public int TopLevel; public int BottomLevel; public string FloorTag; public bool IsDrawing; public string DrawingType; }
public sealed class SheetSpec     { public string Name; public string SourceViewUniqueId; public string PaperSize; public double Scale; public bool Landscape; }
public sealed class DimensionSpec { public string ViewUniqueId; public Point3 P1; public Point3 P2; public Point3 DimLinePoint; public double? DirectionAngle; public string OverrideText; }
public sealed class AnnotationSpec{ public string ViewUniqueId; public AnnotationKind Kind; public string Text; public Point3 Position; public double Height; public double Rotation; }
public enum AnnotationKind { Text, MText, CloudLine }

public sealed class FilterSpec    // 删除/查询共用的过滤器 DSL
{
    public IReadOnlyList<string> ViewUniqueIds;
    public IReadOnlyList<string> TypeNameWhitelist;
    public IReadOnlyList<string> TypeNameBlacklist;
    public IReadOnlyList<int> LayerIds;
    public IReadOnlyDictionary<string, string> PropertyEquals;
    public IReadOnlyList<string> ExcludeUniqueIds;
    public bool IncludeApiElements;   // 默认 false：绝不动自有 ApiElement
    public bool DryRun;               // 默认 true
}

/// <summary>Batch 5 唯一写入入口。所有方法必须在宿主 UI 线程调用（见 IEbThreadDispatcher）。</summary>
public interface IEasyBimCreationGateway
{
    // —— 文档 ——
    CreationResult CreateView(ViewSpec spec);                       // EBC.DOC.CREATE_VIEW
    CreationResult CreateSheet(SheetSpec spec);                     // EBC.DOC.CREATE_SHEET
    CreationResult PlaceViewOnSheet(SheetSpec sheet, string viewUniqueId, Point3 upperLeft, Point3 lowerRight); // EBC.DOC.PLACE_VIEW
    CreationResult CreateDimension(DimensionSpec spec);             // EBC.DOC.CREATE_DIMENSION
    CreationResult CreateAnnotation(AnnotationSpec spec);           // EBC.DOC.CREATE_ANNOTATION

    // —— 构件 ——
    CreationResult CreateWall(WallSpec spec);                       // EBC.ELEM.CREATE_WALL
    CreationResult CreateColumn(ColumnSpec spec);                   // EBC.ELEM.CREATE_COLUMN
    CreationResult CreateBeam(BeamSpec spec);                       // EBC.ELEM.CREATE_BEAM
    CreationResult CreateRoom(RoomSpec spec);                       // EBC.ELEM.CREATE_ROOM
    CreationResult CreateDoor(OpeningSpec spec);                    // EBC.ELEM.CREATE_DOOR   → 预期 Unsupported
    CreationResult CreateWindow(OpeningSpec spec);                  // EBC.ELEM.CREATE_WINDOW → 预期 Unsupported

    // —— 删除 ——
    DeleteReport DeleteByFilter(FilterSpec filter);                 // EBC.ELEM.DELETE_BY_FILTER

    // —— 能力自述 ——
    CreationCapabilities Capabilities { get; }                      // 每条能力的真实可用性（不由 UI 猜测）
}

public sealed class DeleteReport
{
    public int Matched { get; } public int Deleted { get; }
    public IReadOnlyList<string> FailedUniqueIds { get; }
    public IReadOnlyList<string> SkippedReasons { get; }
    public bool DryRun { get; }
}

[Flags] public enum CreationCapabilities
{
    None = 0,
    GeometryPrimitives = 1 << 0,   // 线/弧/多段线/圆/椭圆/填充/云线（已知可用）
    Dimension = 1 << 1,
    Annotation = 1 << 2,
    View = 1 << 3,
    SheetAsPrintMap = 1 << 4,
    ElementTypeAndAdd = 1 << 5,    // CreateElementType + AddElement 原语
    Wall = 1 << 6, Column = 1 << 7, Beam = 1 << 8, Room = 1 << 9,
    Door = 1 << 10, Window = 1 << 11,   // 预期恒为 0，直到 dump 推翻
}
```

```csharp
// ===== Batch 6 契约：事件 + 变更集 =====

public enum ChangeKind { Added, Removed, Modified, SelectionChanged, DocumentSwitched }

public sealed class EasyBimChange
{
    public ChangeKind Kind { get; }
    public ElementRef Element { get; }
    public string SourceCommand { get; }        // EBC.* 或 "external"
    public IReadOnlyDictionary<string, string> Before { get; }
    public IReadOnlyDictionary<string, string> After { get; }
}

public sealed class ChangeSet
{
    public long Sequence { get; }
    public string DocumentUniqueId { get; }
    public DateTime TimestampUtc { get; }
    public IReadOnlyList<EasyBimChange> Operations { get; }
    public bool Partial { get; }                // 事务内失败 → true，尾部不可信
}

[Flags] public enum EventSourceCapabilities
{
    None = 0,
    TransactionSignal = 1 << 0,      // UndoStackStatusChanged 可用
    PollingDocument = 1 << 1,        // 命令边界/定时轮询
    PollingSelection = 1 << 2,
    SnapshotDiff = 1 << 3,           // 图元快照 diff
    RhinoDocumentEvents = 1 << 4,    // Rhino 侧 Add/Delete/Modify 事件
}

/// <summary>
/// 宿主变更来源。实现必须保证：回调只在宿主 UI 线程触发；回调期间不得开新事务（只读通知）。
/// </summary>
public interface IEasyBimEventSource : IDisposable
{
    EventSourceCapabilities Capabilities { get; }

    event EventHandler<ChangeSet> ChangeSetReady;        // EBC.ELEM.CHANGE_SET（批量、去抖后）
    event EventHandler<ElementRef> SelectionChanged;     // EBC.UI.SELECTION_CHANGED
    event EventHandler<string> DocumentSwitched;         // 项目切换（Document.UniqueId 变化）

    void Start(ChangeTrackingOptions options);
    void Stop();

    /// <summary>同步采集一次（命令边界调用，保证“操作后立即可见”）。</summary>
    ChangeSet CollectNow(string sourceCommand);

    /// <summary>回环抑制：本实现内部写库/写选择时调用，避免自己的改动被当成外部变更。</summary>
    IDisposable SuppressEcho(string reason);
}

public sealed class ChangeTrackingOptions
{
    public int DocumentPollMs { get; set; } = 1000;
    public int SelectionPollMs { get; set; } = 300;
    public int DebounceMs { get; set; } = 200;
    public bool TrackSelection { get; set; } = true;
    public bool TrackGeometry { get; set; } = false;     // 默认关闭：几何哈希成本高
    public IReadOnlyList<string> ViewFilter { get; set; }
}
```

线程/生命周期契约（草案即约定）：

1. 两个接口的实现**都只在宿主 UI 线程被调用**；`IEbThreadDispatcher` 是唯一跨线程入口。
2. `ChangeSetReady` 可能在轮询 tick 中触发 → 订阅方不得在回调里做重活（必须 `Post` 到自己的队列）。
3. `Start` 之前 `Capabilities` 必须已可读；`Start` 幂等；`Dispose` 后不得再触发事件。
4. 事务打开期间**不触发** `ChangeSetReady`，统一在事务关闭 + 去抖后合并为一条。
5. 所有降级路径必须体现在 `Capabilities` 上，UI 不得自行假设能力存在。

## 5. 实施顺序（依赖优先，未完成前置不得进下一步）

| 阶段 | 内容 | 依赖 | 出口 |
| --- | --- | --- | --- |
| **B5-0** | 契约冻结 + Windows dump（第 7 节清单） | 无 | `api-dump.json` 回填，第 7 节全部有结论 |
| **B5-1** | `CreateLine/Arc/Polyline/Circle/Ellipse/Text/MText/Hatch/CloudLine/Dimension`（全是 `[已知]`） | B5-0 只需确认返回子类型 | 10 类图元写入 + 撤销成对 |
| **B5-2** | `CreateView` / `CreateSheet`(PrintMapInfo) / `PlaceView` / `DeleteByFilter`(dryRun 先行) | B5-1 的写入通道 | 视图-D 图纸-删除三链路通 |
| **B5-3** | `CreateWall/Column/Beam`（`CreateElementType` + `AddElement`） | dump 确认 ctor/参数/类型注册 | 3 类构件落库 + 属性回读一致 |
| **B5-4** | `CreateRoom` | B5-3（需要墙做边界） | 面积误差 ≤ 0.01 m² |
| **B5-5** | `CreateDoor/Window` → `Unsupported` + 引导 | B5-3 | 契约返回稳定，UI 有引导 |
| **B6-1** | `TransactionScope` + 写日志 + `EBC.TXN.MONITOR` | B5-1 | 一次操作 = 一条撤销 + 一条 `ChangeSet` |
| **B6-2** | `PollingEventSource`（文档指纹）+ 去抖 | B6-1 | 外部变更 ≤ 1.5 s 内可见 |
| **B6-3** | `SnapshotDiffer`（Added/Removed → Modified） | B6-2 + `UniqueId` 稳定性结论 | diff 精度达标（误报 ≤ 1%） |
| **B6-4** | `SelectionChanged` 轮询 + 回环抑制 | B6-2 | 选择同步无抖动、无回环 |
| **B6-5** | `REVERSE_UPDATE`（显式命令 + Rhino 事件入队） | B6-3 + 映射表 | 位移/文字/删除三类反向更新通过 |

顺序理由：先做**已知 API**（B5-1/B5-2）拿到可验证的写入与撤销闭环，再碰需要 dump 的构件（B5-3+）；Batch 6 必须建在**我方写入可控**的基础上（B6-1），否则 diff 无法区分“我方写”与“外部改”，回环必炸。

## 6. 风险

| # | 风险 | 触发条件 | 影响 | 缓解 |
| --- | --- | --- | --- | --- |
| R1 | 门/窗**无元素类**，公开面无创建入口 | 需求要求“Rhino 里画门→EB 生成门” | Batch 5 交付缺口，需人工用宿主命令 | 契约层返回 `Unsupported` + UI 引导；只做只读镜像；提前对齐需求方 |
| R2 | 图纸（Sheet）不是模型实体 | 需求要求“多视图排版到一张图” | 只能“一视图一图纸” | 用 `PrintMapInfo` + `ExportToPdf(views)` 表达；在验收里明确“排版”不在范围 |
| R3 | 构件创建需专业类型 + 参数装配，公开面无 ctor | `ConcreteWall` 无文档构造 | B5-3 阻塞 | B5-0 必须做 dump；未确认前只走 proxy |
| R4 | 专业规则联动（墙柱断开、洞口剪切、标注联动） | 批量写入 | 几何被宿主自动改写，与我方期望不一致 | 写入后回读校验；差异记为 `HostAdjusted` 而非失败 |
| R5 | 宿主无文档级事件 | Batch 6 全部 | 只能轮询/快照，实时性与成本受限 | 命令边界强制 `CollectNow`；轮询按视图分片 |
| R6 | `UniqueId` 稳定性未确认 | 复制/粘贴、另存、参照、协同 | 映射表错乱、重复导入 | B5-0 专项探针（4 组对照）；未确认前以 `(视图, 类型, 几何哈希)` 做二级键 |
| R7 | 两侧撤销不成对 | 任一写入失败/异常路径 | 用户撤销后两侧不一致 | 统一 `TransactionScope` + `BeginUndoRecord` 成对封装；异常路径 `EndUndoRecord(false)` |
| R8 | 图元必须在 2D 视图；3D 走 `Solid` | 跨视图/三维写入 | 写入被拒或落在错误视图 | 写入前解析 `GetElementView`/`GetUnifiedView`；3D 单独通道 |
| R9 | dump 只能在 Windows 真机执行 | 本机 Linux | 第 7 节无法本地闭环 | 用 `tools/EasyBim.ReflectionDump` + `scripts/dump-api.ps1` 在真机跑，回填 JSON |
| R10 | 轮询与大项目成本 | 10 万级图元 | UI 卡顿 | 只 diff 当前视图；几何哈希默认关闭；提供 `ManualOnly` 模式 |

## 7. 需要 API dump 确认的清单（B5-0 出口条件）

> 全部用 `tools/EasyBim.ReflectionDump`（Windows 真机）导出后逐条判定；每条都要给出“结论 + 证据（类型/成员全名）”。
> 判定标志：✅ 确认存在且可用 / ❌ 确认不存在 / ⚠️ 存在但语义不足。

| # | 问什么 | 目标类型/成员 | 影响 | 判定 |
| --- | --- | --- | --- | --- |
| D01 | 墙能否从公开构造创建 | `GuiDB.ConcreteWall` 全部 ctor（当前 0 个文档化） | `CREATE_WALL` | ⬜ |
| D02 | 柱/梁构造参数顺序与单位 | `GuiDB.ConcreteColumn` / `ConcreteBeam` ctor | `CREATE_COLUMN/BEAM` | ⬜ |
| D03 | `DbElementType` 必需字段与注册顺序 | `DbElementType` ctor/`UniqueId`/`GetSecName`/`DataSave` | 构件创建全程 | ⬜ |
| D04 | 专业图元类型是否需先注册专业模块 | `Document.CreateElementType` 对 `DBARC.*` 的行为 | 构件创建 | ⬜ |
| D05 | 门/窗是否真无元素类 | `asm.GetTypes()` 匹配 `ArchDoor|ArchWindow|Door|Window` 且基类为 `DbElement` | `CREATE_DOOR/WINDOW` | ⬜ |
| D06 | 房间构造与边界要求 | `DBARC.ArchRoom` ctor/`RoomBoundaryType`/`RoomArea` | `CREATE_ROOM` | ⬜ |
| D07 | `PrintMapInfo` 是否有图幅/视图容器 | `EB3D.PrintMapInfo` 全成员 | `CREATE_SHEET`/`PLACE_VIEW` | ⬜ |
| D08 | `CreateDimension` 返回的真实子类型 | `Document.CreateDimension` → `ReturnType` | `CREATE_DIMENSION` | ⬜ |
| D09 | `CreateCloudLine(source)` 接受什么 | 参数 `Object` 的实际分支 | `CREATE_ANNOTATION` | ⬜ |
| D10 | `RemoveElements` 是否级联 | 反编译方法体 / 实测墙+洞 | `DELETE_BY_FILTER` | ⬜ |
| D11 | `RemoveElements` 对 `ProxyElement` 是否可用 | 实测 | `DELETE_BY_FILTER` | ⬜ |
| D12 | 是否存在文档级变更事件 | `Document`/`EBDB`/`GuiDB.Db` 全 `EventInfo` | Batch 6 全部 | ⬜ |
| D13 | `TransManager` 两个栈事件的线程与时机 | `UndoStackStatusChanged`/`RedoStackStatusChanged` | `EBC.TXN.MONITOR` | ⬜ |
| D14 | `Push<T>` 泛型约束与嵌套事务 | `TransManager.Push``1` / `StartTransaction` | 事务封装 | ⬜ |
| D15 | `UniqueId` 复制/另存/参照后是否稳定 | `DbElement.UniqueId` + 4 组对照实验 | 映射表、diff | ⬜ |
| D16 | `GetElementProperties` 键集合是否稳定 | 跨专业取样 3 类图元 | diff 精度 | ⬜ |
| D17 | `CustomParam` 读写后是否持久化 | `DbElement.CustomParam` + Save/Reload | 反向更新元数据 | ⬜ |
| D18 | `GetSelectedElements` 返回值语义 | 删除后是否失效、是否跨视图 | `SELECTION_CHANGED` | ⬜ |
| D19 | 2D/3D 变换角度单位与原点 | `RotateElements` / `RotateElements3D` / `MoveElements3D` | 反向更新 | ⬜ |
| D20 | `MoveElements` 对已映射专业图元是否保留 `UniqueId` | 实测 | 反向更新 | ⬜ |
| D21 | 是否存在 `Sheet` / 图框 / 标题栏类型 | 全库类型检索 | `CREATE_SHEET` | ⬜ |
| D22 | `Document` 是否有 `IsModified`/修订号 | `Document` 全属性 | `DOC_CHANGED` 指纹 | ⬜ |

## 8. 与 M0.5 清单的衔接

| 本批 ID | 复用/依赖的既有 ID | 说明 |
| --- | --- | --- |
| `EBC.DOC.CREATE_VIEW` | `EBC.DOC.VIEW_CREATE_FLOOR`、`EBC.DOC.VIEW_CREATE_DRAWING` | 本 ID 是批级伞形入口，落实现有两个 |
| `EBC.DOC.CREATE_SHEET` | `EBC.IO.PRINT_STYLE`、`EBC.IO.EXPORT_PDF` | 图纸=打印对象，实际落在 IO 域执行 |
| `EBC.DOC.CREATE_DIMENSION` | `EBC.DOC.STYLE_DIM` | 标注样式由 STYLE_DIM 提供 |
| 全部写入类 | `EBC.TXN.SCOPE`、`EBC.UI.THREAD_MAIN`、`EBC.ELEM.ELE_RECALC` | 写入三件套（事务、线程、重算） |
| 全部构件类 | `EBC.ELEM.CUSTOM_ELEMENT`、`EBC.DOC.ELEMENT_TYPES`、`EBC.DOC.ELEMENT_ADD` | 自定义图元与类型注册原语 |
| Batch 6 | `EBC.ELEM.ELE_IDENTITY`、`EBC.TXN.STACK_QUERY`、`PLT.TXN.UNDO_RECORD`、`PLT.TXN.DOC_EVENT`、`EBC.PROP.USER_TEXT_MAP` | 身份、栈、Rhino 撤销与事件、UserText 映射 |

新增 ID 共 18 条，全部满足 `EBC.<域>.<动作>`（恰好两点、全大写、域取自既有 9 域词表）；域分布：ELEM 8、DOC 5、HOST 1、UI 1、TXN 1。若要并入 `docs/api-inventory.md`，按现有第十节之后的“Batch 5/6”小节追加即可，优先级列直接取本文第 2/3 节。

## 9. 验收用例命名

沿用 M0.5 约定：`TC-<EBC ID>-{probe|degrade|consume}`。本批共 18 项 × 3 = **54** 条；其中 `CREATE_DOOR`/`CREATE_WINDOW` 的 `consume` 用例定义为“返回 `Unsupported` 且 UI 出现引导”（而非“创建成功”），避免把不可实现项伪装成通过。
