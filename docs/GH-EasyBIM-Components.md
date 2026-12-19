# GH EasyBIM 组件（第一批只读 + 第二批写回 + 第三批 RIR 上下文 + 第四批查询/批量/导出）

> 分支：`feat/gh-easybim-components`（第一批，只读）、`feat/gh-write-components`（第二批，写回）、`feat/gh-rir-batch3`（第三批，RIR 风格上下文）、`feat/gh-batch4`（第四批，8 个查询增强/批量/导出电池）。
> 范围：28 个 Grasshopper 组件（8 只读 + 6 写回 + 6 上下文 + 8 第四批）+ 构件/文档/事务 Goo + `IEasyBimGateway` 抽象 + Stub 内存网关 + `EbapiEasyBimGateway` 骨架。
> 不包含：`easybim2rhino` 代码复制；`easybim-api` 实现代码改动；真实网关仍需 Windows 真机按 `[待确认]` 项落地。

## 1. 签名来源与边界

| 资料 | 用途 |
| --- | --- |
| `api-inventory.md`（M0.5） | 组件依赖能力的真实签名、可用性、副作用与探测方式 |
| `api-integration-matrix.md`（M0.5） | 承载层、方向、降级行为、里程碑 |
| `docs/api-surface.csv` | 类型级普查；**共享目录未提供该文件**，bundle 也缺少前置提交，未能读取。本批次未依赖它，未凭记忆补签名 |

签名只采用两类来源：

- CHM 反编译出的真实 C# 声明（`public …` 开头），可直接照抄；
- IntelliSense XML 的成员 ID（只有参数类型，没有返回类型/参数名）。

公开资料无法确认的项一律标 `[待确认]`，并在第 8 节给出真机探针，不做推测性实现。

本批次实际使用的公开能力：

| 组件 | EasyBIM 能力 |
| --- | --- |
| EasyBIM Document | `EBC.DOC.PROJECT_INFO` |
| EasyBIM Layers | `EBC.DOC.LAYER_LIST` |
| EasyBIM Query Elements | `EBC.DOC.ELEMENT_QUERY` + `EBC.ELEM.ELE_IDENTITY` |
| EasyBIM Element Identity | `EBC.ELEM.ELE_IDENTITY` |
| EasyBIM Element Parameters | `EBC.DOC.ELEMENT_PROPS`（签名 `[待确认]`） |
| EasyBIM Element Geometry | `EBC.ELEM.ELE_GEOM_REFS` + `EBC.GEOM.SOLID_MESH` |
| EasyBIM Selection | `EBC.UI.SELECTION` |
| Brep → Mesh | `PLT.GEOM.BREP_MESH`（M0 已用过） |
| EasyBIM Transaction | `EBC.TXN.SCOPE` / `EBC.TXN.PUSH`（Commit/Rollback 映射 `[待确认]`） |
| EasyBIM Element By UniqueId | `EBC.ELEM.ELE_IDENTITY` |
| EasyBIM Add Element | `EBC.DOC.ELEMENT_ADD` / `EBC.ELEM.CUSTOM_ELEMENT` |
| EasyBIM Set Parameter | `EBC.DOC.ELEMENT_PROPS`（setter `[待确认]`） |
| EasyBIM Delete Element | `EBC.DOC.ELEMENT_REMOVE` |
| EasyBIM Transform Element | `EBC.DOC.ELEMENT_TRANSFORM2D` / `ELEMENT_TRANSFORM3D` |
| EasyBIM Views | `EBC.DOC.VIEW_LIST` / `VIEW_LOOKUP` |
| EasyBIM Levels | `[待确认]`（无独立 Level 条目） |
| EasyBIM Grids | `[待确认]`（无独立轴网条目） |
| EasyBIM Categories | `EBC.DOC.ELEMENT_TYPES`（归并） |
| EasyBIM Types | `EBC.DOC.ELEMENT_TYPES` |
| EasyBIM Selection Set | `EBC.UI.SELECTION`（Remove 需模拟） |

## 2. 分层

```text
src/
  EasyBim.RhinoInside.Contracts/            不可变 DTO + IEasyBimGateway + 错误码（无宿主引用）
  EasyBim.RhinoInside.Interop/              Stub 内存网关 + EbapiEasyBimGateway 骨架 + Provider
  EasyBim.RhinoInside.Grasshopper/          GhUiThread（复用 GhThreadGuard / 宿主 dispatcher）
  EasyBim.RhinoInside.Grasshopper.EasyBim/  .gha：Goo、Param、8 个组件
```

约束：

- GH 组件只引用 `EasyBim.RhinoInside.Contracts` 的 `IEasyBimGateway` 与 DTO，**不引用 EBAPI / GuiDB / EB3D 类型**；
- `EasyBim.RhinoInside.Interop` 是未来唯一允许 `using EBAPI / GuiDB / EB3D` 的位置；
- 当前 `EbapiEasyBimGateway` 只是骨架，所有取数/写数方法抛 `NotImplemented`，并给出 `[待确认]` 说明；
- `StubEasyBimGateway` 维护进程内构件表、视图/标高/轴网/类别/类型固定数据，支持创建/改参数/删除/变换/按 UniqueId 查找、选择集写入与事务快照，用于无 EasyBIM 的验证；必须显式启用（`EASYBIM_USE_STUB=1` 或 `Register`），避免把模拟数据当成真实项目数据；
- `EasyBimGatewayProvider` 默认策略：进程已加载 `EBAPI` → 骨架；否则 → 未启用的 Stub（组件报可操作错误）。宿主可在 `OnProLoad` 时用 `Register(...)` 注入真实网关或启用的 Stub。

## 3. 组件清单（第一批：只读）

分类统一为 `EasyBIM`；子分类为 `EasyBIM`（`Brep → Mesh` 为 `Geometry`）。

| # | 组件名 | NickName | 输入 | 输出 | 空/错误行为 |
| --- | --- | --- | --- | --- | --- |
| 1 | EasyBIM Document | `EB Doc` | 无 | Document(Goo)、DocumentId、Title、ProjectPath、HostVersion | 无项目文档 → RuntimeError，提示先打开项目 |
| 2 | EasyBIM Layers | `EB Layers` | Document(可选) | LayerNames、LayerIds、Disciplines、Count、Report | 0 图层 → Warning，不静默成功 |
| 3 | EasyBIM Query Elements | `EB Query` | Document(可选)、Category、Layer、Type、Parameters、Limit | Elements(Goo)、Count、Report | 0 匹配 → Warning；参数格式错 → RuntimeError `key=value` |
| 4 | EasyBIM Element Identity | `EB Identity` | Element(Goo 列表) | UniqueId、DocumentId、Category、TypeName、Layer、Report | 未接构件 → RuntimeError；无效引用 → Warning |
| 5 | EasyBIM Element Parameters | `EB Params` | Document(可选)、Element(Goo 列表) | Keys、Values、Count、Report | 未接构件 → RuntimeError；某构件 0 参数 → Warning |
| 6 | EasyBIM Element Geometry | `EB Geom` | Document(可选)、Element(Goo 列表)、Tolerance | Brep、Mesh、Curves、Points、Count、Report | 未接构件 → RuntimeError；无几何/降级 → Warning + Report |
| 7 | EasyBIM Selection | `EB Select` | Document(可选) | Elements(Goo)、Count、Report | 空选择 → **RuntimeError**，提示先在 EasyBIM 中选择 |
| 8 | Brep → Mesh | `Brep→Mesh` | Brep、Tolerance、SimplePlanes | Mesh、Count、Report | 空输入 → Warning；无 Mesh → Warning |

补充说明：

- `EasyBimElementGoo` 携带 `UniqueId + DocumentId + Category + TypeName + LayerId + LayerName`，实现 `Read/Write`，可随 `.ghx` 保存；
- `EasyBimDocumentGoo` 同样可序列化；未连接 Document 输入的组件回退到宿主当前文档；
- `Element Identity` 直接读取 Goo 中的身份字段，不重复访问宿主；身份字段的刷新在 Query/Selection 读取时完成；
- 参数筛选 `Parameters` 的格式为 `key=value`，键忽略大小写，值区分大小写；
- `Limit=0` 表示不限制；负数按 0 处理；
- 几何转换：三角网格同时输出 `Mesh` 与有损 `Brep`（`Brep.CreateFromMesh`）；闭合折线输出平面 `Brep`；圆弧暂按离散点表达（`[待确认]`）。

## 4. 典型连线

### 4.1 Query → Identity → Parameters

```text
EasyBIM Document ──Document──┐
                             ▼
                    EasyBIM Query Elements
                    Category = "DbWall"
                    Layer    = "墙体"
                    Parameters = "编号=A-01"
                             │ Elements
                             ├──────────────► EasyBIM Element Identity
                             │                  │ UniqueId / Category / Layer
                             │                  └──────────────► Panel / 文本
                             └──────────────► EasyBIM Element Parameters
                                                │ Keys / Values
                                                └──────────────► Panel / 键值表
```

### 4.2 Query → Geometry → Brep → Mesh

```text
EasyBIM Query Elements ──Elements──► EasyBIM Element Geometry
                                      │ Brep ──► Brep → Mesh ──► Mesh
                                      │ Mesh ──► 直接预览 / Bake
                                      │ Report ──► Panel
```

### 4.3 Selection → Parameters / Geometry

```text
EasyBIM Selection ──Elements──┬──► EasyBIM Element Identity
                              ├──► EasyBIM Element Parameters
                              └──► EasyBIM Element Geometry
```

选择集为空时 `EasyBIM Selection` 会报红色 RuntimeError，不会输出空列表让下游误判。

## 5. 线程约束

| 场景 | 要求 |
| --- | --- |
| GH 标准求解 | `SolveInstance` 在 Rhino UI 线程（STA）执行，`GhUiThread` 直接调用 |
| GH 求解器切到工作线程 / 从 Rhino 事件回调进入 | 必须经 `GhUiThread.Invoke(...)` 调度回 Rhino UI 线程 |
| EasyBIM `RunInMainThread` | 真实网关内部如需再切线程，只允许以它为准；GH 侧不重复切线程 |
| 禁止 | 在 UI 线程正等待工作线程结果时反向 `Invoke`，会死锁 |

实现位置：

- `src/EasyBim.RhinoInside.Grasshopper/GhUiThread.cs`
- 复用 `GhThreadGuard.AssertRhinoUiThread()`；
- 所有 EasyBIM 调用统一经过 `EasyBimGatewayAccess.Call(...)`，组件本身不直接拼线程代码。

## 6. 构建

```bash
export DOTNET_ROOT=$HOME/.dotnet
export PATH=$HOME/.dotnet:$PATH

# 四条腿
dotnet build RhinoInsideEasyBim.sln -c Debug   -p:Platform=x64 -p:RhinoVersion=8
dotnet build RhinoInsideEasyBim.sln -c Release -p:Platform=x64 -p:RhinoVersion=8
dotnet build RhinoInsideEasyBim.sln -c Debug   -p:Platform=x64 -p:RhinoVersion=7
dotnet build RhinoInsideEasyBim.sln -c Release -p:Platform=x64 -p:RhinoVersion=7
```

产物：

```text
bin/<Configuration>/R<7|8>/
  EasyBim.RhinoInside.Grasshopper.EasyBim.gha
  EasyBim.RhinoInside.Contracts.dll
  EasyBim.RhinoInside.Interop.dll
  EasyBim.RhinoInside.Grasshopper.dll
  EasyBim.RhinoInside.Core.dll
```

产物纯净性：

- `Grasshopper.dll` / `GH_IO.dll` / `RhinoCommon.dll` 只作编译引用（`IncludeAssets=compile`），运行期从 Rhino 安装目录解析；
- 输出根目录不得出现上述 DLL 与 `EBAPI.dll`；Stub 程序集输出到仓库 `obj/EasyBim.Api.Stub/`，只用于 Linux 编译，**禁止部署**；
- 核查命令：

```bash
for d in bin/Debug/R8 bin/Release/R8 bin/Debug/R7 bin/Release/R7; do
  for f in Grasshopper.dll GH_IO.dll RhinoCommon.dll EBAPI.dll; do
    test -f "$d/$f" && echo "FORBIDDEN $d/$f"
  done
done
```

## 7. Windows 验证步骤

### 7.1 组件加载（不依赖 EasyBIM API）

1. 在 Windows 上使用 `scripts\build.ps1 -Configuration Debug -RhinoVersion 8` 构建；
2. 把 `bin\Debug\R8\EasyBim.RhinoInside.Grasshopper.EasyBim.gha` 与同目录的 `EasyBim.RhinoInside.*.dll` 放入：
   - Grasshopper `Libraries` 目录，或
   - Rhino 8 的插件搜索目录；
   注意保持这些 DLL 与 `.gha` 同目录，避免依赖解析失败；
3. 启动 Rhino 8 → 打开 Grasshopper → 搜索 `EasyBIM`；
4. 预期：`EasyBIM` 分类下出现 8 个组件，无加载错误；
5. 不接任何 EasyBIM 输入，直接验证 `Brep → Mesh`：`Box` / `Brep` → `Brep → Mesh`，输出 Mesh 面数 > 0；
6. 把 `.ghx` 保存后重开，确认 Element/Document Goo 的 `Read/Write` 不丢字段（可先用构件组件手动放置持久数据）。

### 7.2 EasyBIM 集成（需先实现真实网关）

当前 `EbapiEasyBimGateway` 是骨架，Windows 上直接运行 EasyBIM 组件会得到明确的 NotImplemented RuntimeError。实现真实网关后按以下顺序验证：

1. **当前文档**：`EasyBIM Document` 输出非空 DocumentId；与 EasyBIM 项目属性中的 UniqueId 一致；
2. **图层**：`EasyBIM Layers` 的 LayerIds 与 EasyBIM 图层面板数量一致；`Disciplines` 若为空，记录 `[待确认]`；
3. **查询**：分别只用类别、只用图层、只用类型、只用参数筛选；与 EasyBIM 中手工统计数量一致（容差 0）；
4. **身份**：Query 输出的 UniqueId 与 EasyBIM 属性中的 UniqueId 一致；复制构件后 UniqueId 变化；
5. **参数**：`Keys/Values` 与 EasyBIM 属性栏一致；键集合与顺序记录到验证日志；
6. **几何**：
   - 2D 构件：`Curves` 点数/闭合状态与 EasyBIM 控制点一致；
   - 3D 构件：`Mesh` 顶点/面数非 0，`Brep` 可选中；
   - 记录 Brep 有损转换的误差（`[待确认]` 容差）；
7. **选择集**：在 EasyBIM 中选择 N 个构件，`EasyBIM Selection` 输出 N 个；清空选择后必须报红色 RuntimeError；
8. **线程**：在 GH 求解线程与 Rhino 事件回调两种入口各跑一次，确认无跨线程异常；日志中记录 `RhinoApp.InvokeRequired` 与调度次数；
9. **重复求解**：同一 `.ghx` 连续 Recompute 20 次，无异常、无句柄泄漏、输出数量稳定；
10. **空项目/无项目**：关闭 EasyBIM 项目后重新求解，Document/Layers/Query 必须给出可操作 RuntimeError，不能返回空列表冒充成功。

## 8. `[待确认]` 清单

| # | 项 | 影响 | 探针/处理 |
| --- | --- | --- | --- |
| 1 | GH 组件内如何取得当前 EasyBIM `Document` | **阻塞真实网关**：`ExternalCommandData` 只在命令回调内有效 | 在 `OnProLoad` 缓存 Document 并通过 `EasyBimGatewayProvider.Register(...)` 注入；或反射查找宿主静态入口 |
| 2 | `GuiDB.Layer` 是否提供“专业”字段 | Layers 的 `Disciplines` 可能为空 | 反射 `Layer` 属性；无字段时保持空字符串并记录版本 |
| 3 | `DbElement.ClassName` / `ClassCName` 与“类别/类型”的映射 | Query 的 Category/Type 语义 | 取一个墙/门构件，对照 EasyBIM 属性栏与 `GetElementProperties` |
| 4 | `GetElementProperties` 的真实签名与返回类型 | Parameters 组件 | 反射 `Document` 同名方法，记录参数与返回类型 |
| 5 | `GetElements(View, DimensionFilter, bool)` 的默认视图与 `includeInvisible` | Query 结果范围 | 对同一项目比较 `GetElements(null, All, false/true)` 数量 |
| 6 | 类别/图层/类型/参数的二次过滤性能 | 大项目查询 | 1k/1w/10w 构件下计时；必要时改为分页/宿主侧过滤 |
| 7 | `GuiDB.DbLine` 的圆弧/圆编码 | Geometry 曲线精度 | 用一段圆弧对照 `ConPts`/`Lines` 与控制点，确认是否带 bulge/三点 |
| 8 | `EB3DDB.Solid.verticesF/indexF` 的三角化规则与坐标单位 | Geometry 的 Mesh/Brep | 固定立方体对照 M0：6 Mesh / 24 顶点 / 6 面；确认 mm |
| 9 | `UserInterface.GetSelectedElements()` 在 GH 求解线程的可调用性 | Selection | 从 UI 线程与工作线程各调用一次，记录异常 |
| 10 | `EbapiEasyBimGateway` 的 EBAPI 加载检测 | Provider 默认选择 | 在 EasyBIM 进程内打印已加载程序集列表，确认简单名是否为 `EBAPI` |
| 11 | `.gha` 与依赖 DLL 的部署目录 | 组件加载 | 在 Grasshopper `Libraries` 与 Rhino 插件目录各试一次，记录解析失败日志 |
| 12 | `api-surface.csv` 缺失 | 类型级普查 | 共享目录与 bundle 均不可用；本批次未依赖，后续如需请补齐 |

## 9. 已知限制与阻塞项

- **真实网关未实现**：`EbapiEasyBimGateway` 只提供骨架与签名备注；第一、二批的 Windows 功能验收都被第 8 节第 1 项（当前 Document 获取）阻塞；
- **第一批只读、第二批写回、第三批上下文**：写回能力只到网关接口与 Stub 层，真实 EasyBIM 写入需按第 10.5 节落地；
- **上下文数据源未确认**：Views 依赖 View 字段；Levels/Grids 在公开能力清单中没有独立枚举条目；Categories 为归并结果，均需按第 11.6 节真机核对；
- **Selection Set Remove 为模拟**：公开 API 只有 Clear/Add，Remove 需读取当前选择后重建，存在闪烁/回环风险；
- **事务组件实验性**：GH 求解顺序不保证；不可靠时断开 Transaction 输入，使用每个写组件的自动短事务；
- **跨组件非原子**：自动事务以单个写组件为边界，多个写组件各自提交，不是整批原子操作；
- **圆弧有损**：曲线暂以离散折线表达，精度依赖 `[待确认]` 第 7 项；
- **几何有损**：Solid 三角网格 → Brep 为有损转换，Report 会标注失败项；
- **Stub 必须显式启用**：`EASYBIM_USE_STUB=1` 或 `Register`；默认未启用，避免把内存模拟数据当成真实项目数据；
- **Stub 不可部署**：`obj/EasyBim.Api.Stub/EBAPI.dll` 只用于 Linux 编译，不能复制到 EasyBIM 插件目录。

## 10. 第二批：写回组件

### 10.1 组件清单

| # | 组件名 | NickName | 输入 | 输出 | 事务行为 |
| --- | --- | --- | --- | --- | --- |
| 9 | EasyBIM Transaction | `EB Tx` | Document(可选) | Transaction(Goo)、TransactionId、State、Report | 右键 Commit / Rollback / Restart；组件移除或求解异常自动 Rollback |
| 10 | EasyBIM Element By UniqueId | `EB ById` | Document(可选)、UniqueId | Element(Goo)、Found、Report | 只读查找；未找到给 RuntimeError，不抛裸异常 |
| 11 | EasyBIM Add Element | `EB Add` | Document(可选)、Transaction(可选)、Category、Type、LayerId、Geometry、Parameters | Element(Goo)、Report | 无事务自动短事务；有事务由外层提交；失败回滚 |
| 12 | EasyBIM Set Parameter | `EB SetParam` | Document(可选)、Transaction(可选)、Element、Key、Value | Success、Report | 同上 |
| 13 | EasyBIM Delete Element | `EB Delete` | Document(可选)、Transaction(可选)、Element | Success、Report | 同上 |
| 14 | EasyBIM Transform Element | `EB Move` | Document(可选)、Transaction(可选)、Element、Transform | Element(Goo)、Success、Report | 同上 |

组件分类仍为 `EasyBIM`（子分类 `EasyBIM`）。第三批完成后 `.gha` 总计 20 个组件。

写组件的结构化失败约定：

- 网关写方法返回 `EasyBimWriteResult` / `EasyBimElementResult`，包含 `Success`、`Code`、`Message`；
- GH 组件把失败写成 `Success=false` + Report，并追加红色 RuntimeError，不把裸异常抛给 GH；
- 失败时回滚当前事务（外层事务也会被回滚），避免部分提交；
- 组件在 `EasyBimGatewayAccess.Call(...)` 内统一经 `GhUiThread` 调度到 Rhino UI 线程。

### 10.2 事务连线与 GH 求解顺序

推荐连线（事务组件在上游）：

```text
EasyBIM Document ──Doc──┐
                        ▼
              EasyBIM Transaction ──Transaction──┐
                                                ▼
EasyBIM Query Elements ──Element──► EasyBIM Set Parameter / Delete Element / Transform Element
                                                ▲
EasyBIM Add Element ──Element───────────────────┘
```

约束：

- **GH 求解顺序不保证**。`EasyBIM Transaction` 必须放在写组件的上游或同一分支；若事务组件在写组件之后求解，写组件拿到的可能是上一轮的事务，甚至为空。
- 如果连线不可靠，**断开 Transaction 输入**：每个写组件自动开一个短事务，成功提交、失败回滚。这是当前最可靠的模式。
- `EasyBIM Transaction` 标记为**实验性**；它依赖 GH 数据流顺序，不能保证在所有画布结构下正确。
- 事务不能随 `.ghx` 保存；重新打开后 Transaction Goo 无效，必须重新求解事务组件。
- 一个事务内任一写失败即回滚整个事务；事务被回滚后，后续写组件会收到“事务已结束”的结构化错误。若由写失败触发回滚，重新求解事务组件会自动开始新事务；若用户右键 Commit/Rollback，则需右键 Restart 才会开始新事务。

回滚行为：

| 场景 | 行为 |
| --- | --- |
| 未接 Transaction，写成功 | 自动事务 Commit |
| 未接 Transaction，写失败 | 自动事务 Rollback，Success=false + Report |
| 接 Transaction，写成功 | 不提交，由外层 Commit |
| 接 Transaction，写失败 | 回滚外层事务，Success=false + Report |
| 事务组件右键 Commit | 提交当前事务；不再自动开始，需右键 Restart 开始新事务 |
| 事务组件右键 Rollback | 回滚当前事务；不再自动开始，需右键 Restart 开始新事务 |
| 事务组件被移除 / 求解异常 | 自动 Rollback |

自动事务的边界是“单个写组件”。多个写组件都不接事务时，**每个组件各自提交**，跨组件不是原子操作；需要整批原子性时必须使用事务组件（并接受其实验性限制）。

### 10.3 Stub 内存网关与 `--write-smoke`

`StubEasyBimGateway` 维护进程内构件表，支持：

- 创建构件（`CreateElement`）；
- 改参数（`SetParameter`）与参数读回；
- 删除（`DeleteElement`）；
- 4×4 变换（`TransformElement`）；
- 按 UniqueId 查找（`FindElementByUniqueId`）；
- 事务快照：`BeginTransaction` 时保存快照，`Rollback` 恢复，`Commit` 丢弃快照；
- 选择集与图层的固定模拟数据；
- `ResetForTesting` / `SetSelectionForTesting` 测试辅助。

启用方式：

- 显式注册：`EasyBimGatewayProvider.Register(new StubEasyBimGateway())`；
- 或环境变量 `EASYBIM_USE_STUB=1`（Provider 默认创建启用状态的 Stub）；
- 默认（未设置、未注册）Stub 为**未启用**，组件会报可操作错误，避免模拟数据被误认为真实项目数据。

`Stub` 的文档标题固定为 `Stub 内存项目（非 EasyBIM 数据）`，EasyBIM Document 组件会直接显示该标记。

Harness：

```powershell
# net48 Windows：不启动 Rhino / Grasshopper，只验证写回与事务
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe --write-smoke
```

Linux 上无法执行 net48，但可以用同一份 `WriteSmoke.cs` + Contracts/Interop 源码编译 net8 驱动运行，结果见第 10.5 节。

### 10.4 Windows 验证步骤（写回）

1. **组件加载**：`.gha` 与依赖 DLL 放入 Grasshopper `Libraries`，搜索 `EasyBIM`，确认 20 个组件全部出现。
2. **按 UniqueId 查找**：先用 `EasyBIM Query Elements` 拿一个真实 UniqueId，再用 `EasyBIM Element By UniqueId` 回查；不存在时确认红色 RuntimeError。
3. **自动事务创建**：`EasyBIM Add Element` 不接 Transaction，Category/Type/Geometry/Parameters 填好；确认 Success 且 EasyBIM 项目中出现新构件。
4. **外层事务创建**：`EasyBIM Transaction` → `EasyBIM Add Element` 的 Transaction 输入；右键 Commit 前确认 EasyBIM 项目**没有**新构件，Commit 后出现；Rollback 后不出现。
5. **改参数**：`EasyBIM Set Parameter` 写 `编号`；用 EasyBIM 属性栏与 `EasyBIM Element Parameters` 读回，值一致。
6. **失败回滚**：在事务内先 Add 一个构件，再对不存在的 UniqueId 执行 Set Parameter（可用 `EasyBIM Element By UniqueId` 先拿到已删除构件）；确认失败后 Add 的构件也不存在。
7. **删除**：`EasyBIM Delete Element` 不接事务，确认构件从 EasyBIM 消失；再次删除同一构件应返回结构化 NotFound，不是静默成功。
8. **变换**：`EasyBIM Transform Element` 接 `Move`（例如 X+1000），确认 EasyBIM 中构件位置变化、UniqueId 不变。
9. **几何创建**：分别用 Brep、Mesh、Curve、Point 作为 Geometry；确认 Report 中的几何降级项与 EasyBIM 实际对象一致。
10. **求解顺序**：故意把 `EasyBIM Transaction` 放到写组件下游，或断开事务输入，确认写组件自动短事务仍可工作；记录该行为符合 10.2 的约束。
11. **重复求解**：同一 `.ghx` 连续 Recompute 20 次，确认无事务泄漏（Commit/Rollback 次数成对）、无句柄增长、结果稳定。
12. **Undo/Redo**：一次写操作后，EasyBIM 撤销一次应回到初值；若与 Rhino Undo 记录不匹配，记录 `[待确认]` 第 13 项。

### 10.5 `[待确认]` 清单（写回新增）

| # | 项 | 影响 | 探针/处理 |
| --- | --- | --- | --- |
| 13 | `GuiDB.Transaction` 的 Commit/Rollback 对应关系 | 事务组件与写组件回滚 | 公开签名只有 `#ctor(string)` / `Dispose`（Dispose 提交）与 `TransManager.StartTransaction/EndTransaction`；真机确认“回滚”是不 Dispose 还是 `ClearCurTran` |
| 14 | `Document.AddElement(DbElement, View)` 的 DbElement 子类构造 | Add Element | 用自定义 `ApiElement` 子类 + 最小字段试写；确认视图解析、图层、参数写入顺序 |
| 15 | `GetElementProperties` setter / CustomParam 写入 | Set Parameter | 反射 `DbElement.CustomParam` 与 `GetElementProperties`；确认键名大小写与持久化 |
| 16 | `RemoveElement(DbElement)` 的实例获取 | Delete Element | 按 UniqueId 查找到 DbElement 后删除；确认事务与撤销行为 |
| 17 | 4×4 矩阵 → `MoveElements` / `RotateElements` / `MirrorElements` / 3D 变换 | Transform Element | 2D 角度为度、3D 为弧度；确认非平移矩阵的拆分与 `ActivateType` 重算范围 |
| 18 | 创建几何的落点 | Add Element | `Document.AddElement` 需要 DbElement；确认是写 `ConPts/Lines` 还是 `_solid`，以及 Mesh 索引格式 |
| 19 | Rhino UndoRecord 与 EasyBIM Transaction 配对 | 撤销一致性 | 一次写操作 = 一条 Rhino Undo + 一条 EasyBIM 事务；验证失败时两者都丢弃 |
| 20 | GH 求解顺序与事务生命周期 | 事务组件 | 在三种画布结构（事务上游/下游/断开）下重复求解，记录 Transaction Goo 的有效性 |
| 21 | Stub 与真实 UniqueId 的形态 | 迁移测试 | Stub 使用 `stub-el-0001`；真实 UniqueId 可能含分隔符/大小写差异，按字符串精确匹配 |

### 10.6 本批次构建与 Stub 测试结果

- 四腿 `Debug/Release × R8/R7` 构建 0 error；
- `.gha` 包含 20 个组件（第二批完成时为 14 个，第三批新增 6 个）；
- `--write-smoke` 的 Linux net8 驱动结果：**32/32 通过**，覆盖创建、查询、改参数、读回、变换、删除、失败路径、事务回滚、部分失败无残留、重复提交与已结束事务写入；
- 产物根目录不含 `Grasshopper.dll`、`GH_IO.dll`、`RhinoCommon.dll`、`EBAPI.dll`。

## 11. 第三批：RIR 风格上下文组件

### 11.1 组件清单

| # | 组件名 | NickName | 输入 | 输出 | 数据来源 |
| --- | --- | --- | --- | --- | --- |
| 15 | EasyBIM Views | `EB Views` | Document(可选) | ViewNames、ViewIds、ActiveView、ViewType、Count | `EBC.DOC.VIEW_LIST` / `VIEW_LOOKUP` |
| 16 | EasyBIM Levels | `EB Levels` | Document(可选) | LevelNames、Elevations、LevelIds、Count | `[待确认]` |
| 17 | EasyBIM Grids | `EB Grids` | Document(可选) | GridNames、Curves、Count | `[待确认]` |
| 18 | EasyBIM Categories | `EB Cats` | Document(可选) | CategoryNames、Disciplines、TypeCounts、Count | `EBC.DOC.ELEMENT_TYPES` 归并 |
| 19 | EasyBIM Types | `EB Types` | Document(可选)、Category | TypeNames、TypeIds、Parameters、Count | `EBC.DOC.ELEMENT_TYPES` |
| 20 | EasyBIM Selection Set | `EB Sel Set` | Document(可选)、Elements、Mode | Success、Count | `EBC.UI.SELECTION` |

补充：

- `EasyBIM Views` 的 `ViewType` 是与 `ViewNames` 平行的列表；`ActiveView` 是活动视图名。
- `EasyBIM Types` 的 `Parameters` 每个类型一行，格式 `key=value; key=value`，与 `TypeNames` 平行。
- `EasyBIM Selection Set` 的 `Mode` 为整数：0=Replace、1=Add、2=Remove；`Count` 是操作后的选择数量。

约束：

- 分类仍为 `EasyBIM`；`.gha` 总计 20 个组件。
- 所有读取/写入经 `EasyBimGatewayAccess` → `GhUiThread` 调度到 Rhino UI 线程。
- 无项目/API 不可用给可操作 RuntimeError；空列表给 Warning，不静默成功。

### 11.2 RIR 风格连线

```text
EasyBIM Document ──Doc──┬──► EasyBIM Views
                        ├──► EasyBIM Levels
                        ├──► EasyBIM Grids
                        └──► EasyBIM Categories ──Category──► EasyBIM Types
                                                                    │ TypeNames / TypeIds / Parameters
                                                                    └──► Panel / 后续写回

EasyBIM Selection / Query Elements ──Elements──► EasyBIM Selection Set
                                                   Mode = 0/1/2
                                                   │ Success / Count
                                                   └──► Panel
```

RIR 语义对照：

| 组件 | RIR 对应 | 说明 |
| --- | --- | --- |
| EasyBIM Views | Revit Views | 视图名/Id/活动视图/类型 |
| EasyBIM Levels | Revit Levels | 标高名/标高值/Id |
| EasyBIM Grids | Revit Grids | 轴网名/轴线 |
| EasyBIM Categories | Revit Categories | 类别/专业/类型数 |
| EasyBIM Types | Revit Element Types | 类型名/Id/默认参数 |
| EasyBIM Selection Set | Revit Selection | 写入 EasyBIM 选择集 |

### 11.3 Selection Set 语义

- `Mode=0` Replace：`ClearSelection()` 后逐个 `AddToSelection(...)`；Elements 为空表示清空选择。
- `Mode=1` Add：逐个 `AddToSelection(...)`；重复项由宿主选择集去重。
- `Mode=2` Remove：公开 API **没有** `RemoveFromSelection`；真实适配器需读取当前选择，`ClearSelection()` 后重新 Add 剩余项（`[待确认]` 防回环与闪烁）。
- 选择集是 UI 状态，不是项目数据，因此**不需要 Transaction**。
- 无效/不存在的 UniqueId 会被跳过，返回结构化结果与跳过数量说明；Stub 会体现在 Result.Message。
- 组件输出 `Success` + 操作后的 `Count`；失败时 `Success=false` 并给红色 RuntimeError。

### 11.4 Stub 数据与 `--context-smoke`

Stub 固定数据：

| 类型 | 内容 |
| --- | --- |
| 视图 | 1F 平面（活动）、三维视图、南立面 |
| 标高 | 1F=0、2F=3600、3F=7200（mm） |
| 轴网 | 1、2、A、B（XY 平面线段，单位 mm） |
| 类别 | 墙体/门窗（建筑）、梁/柱（结构） |
| 类型 | 6 个：基本墙、剪力墙、单开门、推拉窗、混凝土梁、混凝土柱 |

Harness：

```powershell
.\bin\Debug\R8\EasyBim.RhinoInside.GhHarness.exe --context-smoke
```

Linux 上用同一份 `ContextSmoke.cs` + Contracts/Interop 源码的 net8 驱动运行，结果 **31/31 通过**：

- 视图数量/Id/活动视图/类型；
- 标高数量/标高值/LevelId；
- 轴网数量/名称/轴线有效性；
- 类别数量/类型数合计/专业；
- 类型总数/按类别筛选/TypeId/参数；
- 选择集 Replace/Add/Remove/去重/清空/跳过不存在/非法模式结构化失败。

### 11.5 Windows 验证步骤（上下文组件）

1. `.gha` + 依赖 DLL 放入 Grasshopper `Libraries`，确认 20 个组件加载。
2. `EasyBIM Views` 的 ViewNames/ViewIds 与 EasyBIM 视图列表一致；ActiveView 与当前活动页一致。
3. `EasyBIM Levels` 的 Elevations 与 EasyBIM 标高一致（确认单位 mm）；LevelIds 稳定。
4. `EasyBIM Grids` 的轴线与 EasyBIM 轴网重合；名称与编号一致。
5. `EasyBIM Categories` 的 TypeCounts 与 `EasyBIM Types` 分类后数量一致。
6. `EasyBIM Types` 按 Category 过滤后，TypeNames/TypeIds/Parameters 与 EasyBIM 类型属性一致。
7. `EasyBIM Selection Set`：
   - Replace 后 EasyBIM 选择集只剩目标构件；
   - Add 后并集正确，重复项不增加；
   - Remove 后目标构件从选择集移除，其余保留；
   - Elements 为空 + Replace 清空选择。
8. Remove 模拟过程中观察是否有闪烁/选择事件回环；记录 `[待确认]` 第 27 项。
9. 在 Rhino UI 线程与工作线程两种入口各调用一次选择集写入，确认无跨线程异常。
10. 关闭 EasyBIM 项目后重新求解，6 个组件必须给出可操作 RuntimeError，不能返回空列表冒充成功。

### 11.6 `[待确认]` 清单（第三批新增）

| # | 项 | 影响 | 探针/处理 |
| --- | --- | --- | --- |
| 22 | `View` 的 ViewType / 活动状态字段 | Views 的 ActiveView、ViewType | 反射 `GuiDB.View` 属性；确认 `GetViews(ViewFilter)` 的枚举值 |
| 23 | 标高数据来源 | Levels | 确认 `GuiDB.Level` 是否存在，或从楼层视图 TopLevel/BotLevel 推导；单位 mm |
| 24 | 轴网数据来源与几何编码 | Grids | 确认轴网类型、名称、轴线起终点；圆弧轴网是否支持 |
| 25 | 类别归并规则 | Categories | 确认 `DbElementType` 类别字段，或按 ClassName/ClassCName 归并 |
| 26 | `DbElementType` 的显示名/默认参数 | Types | 反射 UniqueId、名称、类别、默认参数集合 |
| 27 | 选择集 Remove 模拟与防回环 | Selection Set | 读取当前选择 → Clear → 重新 Add；确认选择事件不会反向触发 GH |
| 28 | 选择集写入的 UI 线程/重绘要求 | Selection Set | 从 UI 线程与工作线程各调用一次；确认是否需要 `Redraw` |
| 29 | 标高/轴网单位 | Levels/Grids | 用已知 3600 mm 层高与 6000 mm 柱距对照 |
| 30 | `ViewFilter` 枚举取值 | Views | 反射枚举；确认 All/2D/3D/活动视图过滤 |

### 11.7 本批次构建与测试结果

- 四腿 `Debug/Release × R8/R7` 构建 0 error；
- `.gha` 包含 20 个组件；
- `--context-smoke` 的 Linux net8 驱动结果：**31/31 通过**；
- 产物根目录不含 `Grasshopper.dll`、`GH_IO.dll`、`RhinoCommon.dll`、`EBAPI.dll`。

## 12. 第四批：查询增强、批量写回与导入导出

> 分支：`feat/gh-batch4`（从 `feat/rir-mvp` 切出）。新增 8 个电池，`.gha` 共 **28 个**；旧 20 个电池的输入输出未改。
> 详细说明（工作流模板、打包、Stub 测试、Windows 待验证）见 [GH Batch 4](GH-Batch4.md)。

### 12.1 组件清单

| 电池 | 输入 | 输出 | 宿主 API |
| --- | --- | --- | --- |
| EasyBIM Query Elements Advanced | Document、Category、Layer、Type、Parameters、Level、View、Selection、Limit | Elements、Count、Report | `ELEMENT_QUERY` + `ELEMENT_PROPS`（Level/View 依赖参数，`[待确认]`） |
| EasyBIM Parameter Schema | Document、Category、Type、Limit | Keys、Types、ReadOnly、Defaults、Count、Report | `ELEMENT_QUERY` + `ELEMENT_PROPS`（ReadOnly `[待确认]`） |
| EasyBIM Batch Set Parameter | Document、Transaction、Elements、Keys、Values | SuccessCount、Failures、Report | `ELEMENT_PROPS` setter + `TXN.SCOPE` |
| EasyBIM Element BoundingBox | Document、Element、Geometry、Tolerance | Min、Max、Center、Dimensions、Report | `ELE_GEOM_REFS`（或直接用 Rhino 几何） |
| EasyBIM Element Quantity | Document、Element、Geometry、Units | Area、Volume、Length、Report | `ELE_GEOM_REFS` + 网格质量属性计算 |
| EasyBIM Filter Elements | Document、Elements、Category、Layer、Type、ParameterKey、Operator、Value | Elements、Count、Report | `ELEMENT_PROPS`（参数过滤） |
| EasyBIM Export | Path、Format、Headers、Rows | Path、Count、Report | 纯本地文件（无 EasyBIM API） |
| EasyBIM Copy Element | Document、Transaction、Element、Offset、Rotation、Count | Elements、Count、Report | `ELEMENT_ADD` + `ELEMENT_TRANSFORM*` |

### 12.2 分层与可测试性

新增的纯逻辑放在 `src/EasyBim.RhinoInside.Contracts/`（无 Rhino / Grasshopper 引用），GH 电池只做输入收集与报告：

| 文件 | 职责 |
| --- | --- |
| `EasyBimFilter.cs` | 操作符解析与构件过滤匹配（equals / contains / exists / not-exists / > / <） |
| `EasyBimParameterSchema.cs` | 参数键聚合、类型推断、默认值、出现次数 |
| `EasyBimGeometryMeasure.cs` | 包围盒、面积/体积/长度（网格三角面与有向四面体） |
| `EasyBimTableExport.cs` | CSV/JSON 序列化、行拆分、补齐/截断、可操作错误 |

这样 `--batch4-smoke` 可以在 Linux（net8 驱动链接同一份源码）上验证这些逻辑，不需要启动 Rhino。

### 12.3 典型连线

```text
# 过滤 + 批量写
Query Elements → Filter Elements（Key=GH_Area, Operator=not-exists）
                → Batch Set Parameter（Keys=GH_Area, Values=0）→ Panel SuccessCount

# 工程量 + 导出
Element Quantity.Area → Mass Addition → Panel
Element Quantity.Area → Format("{0:F2}") → Export.Rows（Headers=AreaHeader, Path=ExportPath）

# 复制
Query Elements.Elements → Copy Element（Offset=4000, Rotation=90, Count=3）→ Elements/Count
```

### 12.4 Stub 测试与构建

- `--write-smoke` 32/32、`--context-smoke` 31/31、`--batch4-smoke` **121/121**（Linux net8 驱动）；
- 四腿 `Debug/Release × R8/R7` 构建 0 error；`.gha` 28 个组件；
- 产物根目录不含 `Grasshopper.dll`、`GH_IO.dll`、`RhinoCommon.dll`、`EBAPI.dll`。

### 12.5 `[待确认]`（第四批新增）

| # | 项 | 影响 |
| --- | --- | --- |
| 31 | 构件标高/视图参数键名 | Query Elements Advanced 的 Level / View 过滤 |
| 32 | 属性只读标记 | Parameter Schema 的 ReadOnly |
| 33 | 批量写在真实事务中的原子性 | Batch Set Parameter 回滚范围 |
| 34 | 网格体积 vs Brep 质量属性 | Element Quantity 精度 |
| 35 | 复制时参数/类型继承规则 | Copy Element 业务语义 |
| 36 | CSV 编码/分隔符偏好 | Export 下游兼容 |

## 13. 参考出处

- EasyBIM API 能力清单与对接矩阵：M0.5 交付物 `api-inventory.md` / `api-integration-matrix.md`；
- Rhino.Inside 宿主加载方式参考 `mcneel/rhino.inside-revit`（MIT）与 `mcneel/rhino.inside-autocad`（MIT）；
- GH Player 阶段：`docs/GH-Player-验证.md`；
- GH 工作流入口：`docs/GH-Workflow.md`；
- `easybim2rhino` 无 LICENSE，本批次未复制其代码。
