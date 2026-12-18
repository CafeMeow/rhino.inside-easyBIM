# GH EasyBIM 组件（第一批，只读）

> 分支：`feat/gh-easybim-components`（从 `feat/gh-player` 切出，未改 `main`）。
> 范围：8 个只读 Grasshopper 组件 + 构件/文档 Goo + `IEasyBimGateway` 抽象 + Stub 网关 + `EbapiEasyBimGateway` 骨架。
> 不包含：任何写入 EasyBIM 的操作、EasyBIM API 实现代码改动、`easybim2rhino` 代码复制。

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

## 2. 分层

```text
src/
  EasyBim.RhinoInside.Contracts/            不可变 DTO + IEasyBimGateway + 错误码（无宿主引用）
  EasyBim.RhinoInside.Interop/              StubEasyBimGateway + EbapiEasyBimGateway 骨架 + Provider
  EasyBim.RhinoInside.Grasshopper/          GhUiThread（复用 GhThreadGuard / 宿主 dispatcher）
  EasyBim.RhinoInside.Grasshopper.EasyBim/  .gha：Goo、Param、8 个组件
```

约束：

- GH 组件只引用 `EasyBim.RhinoInside.Contracts` 的 `IEasyBimGateway` 与 DTO，**不引用 EBAPI / GuiDB / EB3D 类型**；
- `EasyBim.RhinoInside.Interop` 是未来唯一允许 `using EBAPI / GuiDB / EB3D` 的位置；
- 当前 `EbapiEasyBimGateway` 只是骨架，所有取数方法抛 `NotImplemented`，并给出 `[待确认]` 说明；
- `EasyBimGatewayProvider` 默认策略：进程已加载 `EBAPI` → 骨架；否则 → Stub。宿主可在 `OnProLoad` 时用 `Register(...)` 注入真实网关。

## 3. 组件清单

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

- **真实网关未实现**：`EbapiEasyBimGateway` 只提供骨架与签名备注，Windows 上 EasyBIM 组件的功能验收被第 8 节第 1 项阻塞；
- **只读**：本批次没有写入、事务、撤销、图层修改等能力；
- **圆弧有损**：曲线暂以离散折线表达，精度依赖 `[待确认]` 第 7 项；
- **几何有损**：Solid 三角网格 → Brep 为有损转换，Report 会标注失败项；
- **Stub 不可部署**：`obj/EasyBim.Api.Stub/EBAPI.dll` 只用于 Linux 编译，不能复制到 EasyBIM 插件目录。

## 10. 参考出处

- EasyBIM API 能力清单与对接矩阵：M0.5 交付物 `api-inventory.md` / `api-integration-matrix.md`；
- Rhino.Inside 宿主加载方式参考 `mcneel/rhino.inside-revit`（MIT）与 `mcneel/rhino.inside-autocad`（MIT）；
- GH Player 阶段：`docs/GH-Player-验证.md`；
- `easybim2rhino` 无 LICENSE，本批次未复制其代码。
