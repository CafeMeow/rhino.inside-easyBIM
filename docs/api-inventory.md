# EasyBIM API 能力清单（M0.5）

> 状态：**公开面清点完成，全部条目已有结论**。本文是 M0.5 的交付物之一，与 [API 对接矩阵](api-integration-matrix.md) 配套使用。
> 结论以公开资料为界：任何公开资料无法确认的签名、线程模型、格式与基准，全部集中在矩阵文档「与私有 SDK 的待对齐项」一节，并标注 `[待确认]`，不做推测性填充。

## 1. 数据源与取证方法

| 项 | 值 |
| --- | --- |
| 数据源仓库 | `https://gitee.com/eb-worker/easybim-api`（MIT） |
| 分支 | `master`（该仓库**没有** `main` 分支，已核对 `git branch -a`） |
| 提交 | `3d524c7404fccad2f05f697ad2ff4b26d4731017`（2026-10-15，`MCP 配置指南`） |
| 历史规模 | 94 个提交；无 tag、无 release；以下结论对应该提交 |
| 文档程序集版本 | `EBAPI 1.0.0.0`、`GuiDB 4.0.0.0`（取自 CHM 每页 `Assembly: … Version:` 头） |
| 宿主版本基线 | 仓库 `AGENTS.md` 声明已验证 `5-3.69`（公开发布版）/ `5-3.75`（研发版）；本仓库 M0 实测宿主为 `2025-3.73`、Rhino `8.37.26307.15001`（版本号命名不同，映射关系见待对齐 08） |
| 目标框架 | 数据源示例工程为 .NET Framework 4.7.2 / x64 / VS2022；本仓库为 net48，兼容 |

清点没有使用 Roslyn/反射直接遍历 DLL——**数据源仓库不含任何 DLL**，只有两套文档产物。因此采用“文档等价面”清点，并明确其边界：

| 来源 | 规模 | 能给出什么 | 不能给出什么 |
| --- | --- | --- | --- |
| `Docs/xml/*.xml`（11 个 IntelliSense 注释文件） | **3272 个唯一 public 类型**、**46067 个有注释成员**（M 23205 / P 7895 / F 14889 / E 78） | 类型全名、成员全名与参数类型、摘要 | 返回类型、参数名、访问修饰符、特性（`[Obsolete]`/条件编译） |
| `Docs/api/html/*.htm`（CHM 反编译） | 1763 页，其中 **1703 个成员页**（EBAPI 208、`GuiDB.DbElement` 186、`GMath` 1308 等） | **真实 C# 声明**（含返回类型、默认值、部分特性）、命名空间、程序集与版本 | 仅覆盖 EBAPI / DbElement / GMath 三个面；其余 10 个程序集无逐成员页 |

注：11 个 XML 合计 3273 条 `T:` 记录，去重后 3272（`XamlGeneratedNamespace.GeneratedInternalTypeHelper` 同时出现在 EBCore 与 EB3DCore，属编译器生成）。

两套文档**互补且都不完整**（实测差异见第 6 节）。所以本文的约定是：

- 签名以 `public …` 开头的，来自 CHM 反编译的**真实 C# 声明**，可直接照抄编译；
- 签名形如 `GuiDB.DbElement.UniqueId` 的，来自 IntelliSense XML 的**成员 ID**：参数类型确定，返回类型/参数名公开资料未给出；
- 凡影响对接实现的未知项，一律进入待对齐清单，**不猜**。

> 真机复现命令（Windows，有 EasyBIM 安装时）见第 7 节；届时以反射结果覆盖本文的“推定”列。

## 2. 域划分与 ID 规则

域集合**封闭**，共 9 个，不新增：

| 域 | 含义 | 边界示例 |
| --- | --- | --- |
| `HOST` | 宿主生命周期、插件注册、程序集加载、版本与异常模型 | `IExternalApplication`、`PluginsConfig`、`RhinoCore` 启动 |
| `DOC` | 项目/文档、视图、视图样板、图层、样式、参照（项目内） | `Document.GetViews`、`Layer`、`ViewTemplate` |
| `ELEM` | 图元与图元类型、自定义图元、占位符、选择过滤器 | `ApiElement`、`DbElement`、`ProxyElement` |
| `GEOM` | 点/线/弧/矩形/圆/文字/填充、三维实体与面、几何算法、矩阵 | `DbPt`、`DbLine`、`Solid`、`TDFace`、`GMath` |
| `PROP` | 属性读写、自定义参数、UserText 映射、单位与坐标基准、权限 | `CustomParam`、`GetElementProperties` |
| `TXN` | 事务、撤销/重做、重算范围 | `Transaction`、`TransManager`、`ActivateType` |
| `UI` | Ribbon、对话框、命令行、页面、捕捉、拾取、选择集、线程调度 | `Ribbon`、`UserInterface`、`RunInMainThread` |
| `IO` | 文件级导入导出、打印、族文件、3dm/DWG | `ExportToPdf`、`ExportToDwg`、`LoadFamily` |
| `MCP` | 宿主内置 MCP 服务（协议、工具、技能、配置） | `list_tools`、`http://localhost:9876/mcp` |

ID 规则：`EBC.<域>.<动作>`（EasyBIM 侧）/ `PLT.<域>.<动作>`（Rhino 平台侧）。全文由脚本校验：**恰好两个点、全大写、域取自上面 9 个、动作仅 `[A-Z0-9_]`、全局唯一**。校验不通过则本文不生成。

优先级定义：

- **Required**：M1–M3 任一里程碑的必需路径，缺失即阻塞对应验收；每条都给出“对接建议”。
- **Optional**：已确认可用但不在当前里程碑关键路径；实现顺序可后移，失败可降级。
- **Out-of-scope**：明确不接入，且写明理由（第 5 节 + 附录 CSV）。

## 3. 统计

| 维度 | 数量 |
| --- | --- |
| 能力条目总数 | **156**（EBC 126 + PLT 30） |
| Required | 92（EBC 73 / PLT 19） |
| Optional | 63（EBC 52 / PLT 11） |
| Out-of-scope | 1（EBC 1 / PLT 0） |

按域分布：

| 域 | 条目 | Required | Optional | Out-of-scope |
| --- | --- | --- | --- | --- |
| HOST | 14 | 13 | 1 | 0 |
| DOC | 36 | 20 | 16 | 0 |
| ELEM | 19 | 13 | 5 | 1 |
| GEOM | 28 | 16 | 12 | 0 |
| PROP | 6 | 3 | 3 | 0 |
| TXN | 9 | 5 | 4 | 0 |
| UI | 29 | 15 | 14 | 0 |
| IO | 9 | 3 | 6 | 0 |
| MCP | 6 | 4 | 2 | 0 |

公开面普查（类型级，100% 覆盖）：**3272 个 public 类型**，其中 Required 67、Optional 27、Out-of-scope 3178；逐类型结论见 `docs/api-surface.csv`。

> 类型数与能力条目数不同源：能力条目是“对接动作”，一个动作可涵盖多个类型/成员；类型普查保证**没有一个 public 类型被遗漏**（每个类型都有域、优先级与理由）。

## 4. 能力清单

字段说明（为控制表格宽度使用受控词表，含义如下）：

| 字段 | 取值 |
| --- | --- |
| 类别 | `entry` 生命周期入口 / `query` 只读 / `mutate` 写库 / `model` 数据类型 / `enum` 枚举 / `service` 服务性调用 / `serialization` 序列化 / `protocol` 协议 |
| 可用性 | 前置条件（项目已打开、2D/3D 视图、授权账户、RhinoCore 就绪、MCP 已开启等） |
| 副作用 | `无` / `写库+撤销栈` / `视图显示` / `重算2D` / `重算3D` / `重算2D3D` / `写文件` / `阻塞UI` / `临时图元` / `切线程` / `修改文档` |
| 探测 | `静态核对`（查 XML/CHM）/ `反射`（真机 `GetMethod`）/ `调用断言`（在命令内调用并断言）/ `MCP调用` / `构建` / `人工` |

每条包含：签名、域/类别、可用性、副作用、探测方式、优先级；Required 另附**对接建议**。

### 4.1 HOST（14 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.HOST.APP_STARTUP` | Required | 插件 UI 入口启动 |
| `EBC.HOST.PRO_LOAD` | Required | 项目加载回调 |
| `EBC.HOST.PRO_CLOSED` | Required | 项目关闭回调 |
| `EBC.HOST.SHUTDOWN` | Required | 宿主退出回调 |
| `EBC.HOST.CMD_EXECUTE` | Required | 命令执行入口 |
| `EBC.HOST.CMD_DATA` | Required | 命令上下文数据 |
| `EBC.HOST.ASM_LOAD` | Required | 程序集加载 |
| `EBC.HOST.VERSION_PROBE` | Required | 宿主版本探针 |
| `EBC.HOST.ERROR_MODEL` | Optional | API 异常模型 |
| `EBC.HOST.PLUGIN_MANIFEST` | Required | 插件注册清单 |
| `PLT.HOST.RESOLVER_INIT` | Required | Rhino 解析器初始化 |
| `PLT.HOST.CORE_START` | Required | RhinoCore 启动 |
| `PLT.HOST.CORE_DISPOSE` | Required | RhinoCore 释放 |
| `PLT.HOST.DOC_BIND` | Required | Rhino 文档绑定 |

#### `EBC.HOST.APP_STARTUP` — 插件 UI 入口启动

- **域 / 类别**：HOST / entry
- **优先级**：Required
- **签名**：`Result OnStartup( ExternalCommandData commandData )`
- **可用性条件**：宿主启动阶段；两参（ExternalCommandData）
- **副作用**：注册 Ribbon、加载命令/图元程序集
- **探测方式**：运行期：EasyBIM 启动后检查选项卡是否出现 + Plugins_Debug.log
- **对接建议**：Addin 层唯一入口：只做 Ribbon 构建与程序集加载，禁止在此启动 RhinoCore（M0 遗留项：冷启动 13.5 s 会卡住启动）。

#### `EBC.HOST.PRO_LOAD` — 项目加载回调

- **域 / 类别**：HOST / entry
- **优先级**：Required
- **签名**：`Result OnProLoad( ExternalCommandData commandData )`
- **可用性条件**：项目加载完成后；ExternalCommandData.Document 可用
- **副作用**：加载图元程序集、写预设图层
- **探测方式**：运行期：打开任意 .eb 项目，日志记录 Document.UniqueId
- **对接建议**：项目上下文初始化点：在此缓存 Document 快照并同步 Rhino 文档容器，禁止做几何遍历（大项目阻塞）。

#### `EBC.HOST.PRO_CLOSED` — 项目关闭回调

- **域 / 类别**：HOST / entry
- **优先级**：Required
- **签名**：`Result OnProClosed(ExternalCommandData commandData)  ※ XML 文档缺项，签名取自 AGENTS.md 四生命周期约定`
- **可用性条件**：项目关闭时；四生命周期之一，缺实现会 TypeLoadException
- **副作用**：释放项目级缓存
- **探测方式**：静态：Docs/xml 无该成员 → 必须真机反射 typeof(IExternalApplication).GetMethods() 核对
- **备注**：公开 XML 文档只记录 OnStartup/OnProLoad，但 AGENTS.md 明确四方法必须全实现（真实事故：缺 OnProClosed 静默加载失败）。
- **对接建议**：Addin 层必须实现（即使为空）；并在 MCP/HOST 探针中反射校验四个方法齐备，作为插件加载前置门槛。

#### `EBC.HOST.SHUTDOWN` — 宿主退出回调

- **域 / 类别**：HOST / entry
- **优先级**：Required
- **签名**：`Result OnShutdown(ExternalCommandData commandData)  ※ 同 PRO_CLOSED，XML 文档缺项`
- **可用性条件**：软件关闭时
- **副作用**：释放资源、结束 RhinoCore 会话
- **探测方式**：反射核对 + 退出后检查进程残留（M0 遗留项：RhinoCore 未随宿主释放）
- **对接建议**：在此显式销毁 RhinoCore 并等待退出，配合独立看门狗；M0 已知退出未释放，必须本项闭环。

#### `EBC.HOST.CMD_EXECUTE` — 命令执行入口

- **域 / 类别**：HOST / entry
- **优先级**：Required
- **签名**：`Result Execute( ExternalCommandData commandData )`
- **可用性条件**：用户点击命令或 API 调用；需 [CommandType] 特性
- **副作用**：取决于命令体
- **探测方式**：运行期：Ribbon 按钮触发，返回 Result.Succeeded
- **对接建议**：命令体只做参数解析与调度：几何/写库工作下放到 Core，命令内不直接 new RhinoCore。

#### `EBC.HOST.CMD_DATA` — 命令上下文数据

- **域 / 类别**：HOST / model
- **优先级**：Required
- **签名**：`public UserInterface UI ｜ public Document Document ｜ public ApplicationInfo AppInfo`
- **可用性条件**：命令/生命周期回调内有效
- **副作用**：无
- **探测方式**：运行期：断言三字段非空
- **对接建议**：外部命令上下文不可跨线程保存；以 Contracts 中的不可变上下文对象快照后传递。

#### `EBC.HOST.ASM_LOAD` — 程序集加载

- **域 / 类别**：HOST / service
- **优先级**：Required
- **签名**：`public static bool LoadCommandAssembly( string dllPath ) ｜ public static bool LoadElementAssembly( string dllPath )`
- **可用性条件**：OnStartup/OnProLoad 阶段
- **副作用**：注册命令/图元程序集，影响后续反序列化
- **探测方式**：运行期：返回值 bool + 后续命令是否出现在功能区
- **对接建议**：图元程序集必须在打开项目前加载，否则自定义图元降级为 ProxyElement；本仓库只加载自身程序集并记录返回 bool。

#### `EBC.HOST.VERSION_PROBE` — 宿主版本探针

- **域 / 类别**：HOST / query
- **优先级**：Required
- **签名**：`public string Version { get; } ｜ public string SoftPath { get; }`
- **可用性条件**：任意时刻
- **副作用**：无
- **探测方式**：运行期：写入日志并上报 MCP/CI；与 EBAPI.dll 文件版本比对
- **对接建议**：M0.5 起把“运行期版本 + 程序集版本”写入每次会话日志，作为版本漂移回归依据（EasyBIM 不锁版本）。

#### `EBC.HOST.ERROR_MODEL` — API 异常模型

- **域 / 类别**：HOST / model
- **优先级**：Optional
- **签名**：`EBAPI.Core.ApiException.#ctor(System.String,System.Exception)`
- **可用性条件**：任意时刻
- **副作用**：无
- **探测方式**：静态核对 + 反射 IsSubclassOf(Exception)
- **对接建议**：所有适配器捕获 ApiException 后转成 Contracts 的统一错误码，禁止向外泄漏宿主异常类型。

#### `EBC.HOST.PLUGIN_MANIFEST` — 插件注册清单

- **域 / 类别**：HOST / model
- **优先级**：Required
- **签名**：`PluginsConfig\<插件名>.config：<Plugin><Name/><Major/><Version/><Assembly/><EntryClass/><Enabled/></Plugin>`
- **可用性条件**：部署阶段；EasyBIM ≥ 5-3.6x 新插件机制
- **副作用**：决定插件是否被加载；一插件一文件
- **探测方式**：静态核对文件字段 + 运行后 Plugins_Debug.log
- **对接建议**：部署脚本按该格式写配置；字段全集与 Enabled 取值仍需私有 SDK 确认（见待对齐 06）。

#### `PLT.HOST.RESOLVER_INIT` — Rhino 解析器初始化

- **域 / 类别**：HOST / entry
- **优先级**：Required
- **签名**：`RhinoInside.Resolver.Initialize()  ※ Rhino.Inside（MIT）公开 API，M0 已验证`
- **可用性条件**：EasyBIM 进程内首次调用；需能定位本机 Rhino 安装目录
- **副作用**：改写程序集解析器（进程级、不可逆）
- **探测方式**：运行期：M0 日志记录解析器初始化成功；失败时输出探测到的 Rhino 路径
- **对接建议**：只在命令内首次调用并做幂等保护；初始化失败要输出候选路径，便于多版本 Rhino 环境排障。

#### `PLT.HOST.CORE_START` — RhinoCore 启动

- **域 / 类别**：HOST / entry
- **优先级**：Required
- **签名**：`new RhinoCore(string[] args, WindowStyle windowStyle, IntPtr hostWindowHandle)  ※ M0 已验证（隐藏窗口 + 宿主句柄）`
- **可用性条件**：Resolver 已初始化；宿主 UI 线程；需有效 hostWindowHandle
- **副作用**：创建 Rhino 进程内会话；冷启动约 13.5 s（M0 实测）
- **探测方式**：运行期：RhinoDoc.ActiveDoc 非空 + 启动耗时日志
- **对接建议**：单例 + 延迟启动：首次点击才建会话；绝不在 OnStartup 创建（会拖死宿主启动）。

#### `PLT.HOST.CORE_DISPOSE` — RhinoCore 释放

- **域 / 类别**：HOST / service
- **优先级**：Required
- **签名**：`RhinoCore : IDisposable → Dispose()  ※ M0 遗留项：真实退出时未释放`
- **可用性条件**：会话结束/宿主退出
- **副作用**：销毁 Rhino 会话（不可复用于同进程再启动）
- **探测方式**：运行期：Dispose 后进程内 Rhino 线程数归零 + 无残留窗口
- **对接建议**：M0.5 必须闭环：宿主退出钩子内 Dispose，并加超时兜底；释放后同进程重启需重新 Resolver。

#### `PLT.HOST.DOC_BIND` — Rhino 文档绑定

- **域 / 类别**：HOST / query
- **优先级**：Required
- **签名**：`RhinoDoc.ActiveDoc（RhinoCommon）`
- **可用性条件**：RhinoCore 已启动；注意 ActiveDoc 可能为 null 或已切换
- **副作用**：无
- **探测方式**：运行期：断言 ActiveDoc 非空且 DocumentSerialNumber 与缓存一致
- **对接建议**：每次操作前重新取 ActiveDoc，不长期缓存；缓存仅用于比对“文档是否被用户切换”。

### 4.2 DOC（36 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.DOC.PROJECT_INFO` | Required | 项目元信息 |
| `EBC.DOC.PROJECT_LIFECYCLE` | Optional | 项目新建/打开/保存/关闭 |
| `EBC.DOC.VIEW_LIST` | Required | 视图枚举 |
| `EBC.DOC.VIEW_LOOKUP` | Required | 视图按 ID/名称检索 |
| `EBC.DOC.VIEW_CREATE_FLOOR` | Required | 创建楼层视图 |
| `EBC.DOC.VIEW_CREATE_DRAWING` | Optional | 创建绘图视图 |
| `EBC.DOC.VIEW_EDIT` | Optional | 视图改名/删除/旋转查询 |
| `EBC.DOC.VIEW_TEMPLATE` | Optional | 视图样板查询/创建 |
| `EBC.DOC.VIEW_TPL_RULE` | Optional | 图元过滤规则集 |
| `EBC.DOC.VIEW_REF` | Optional | 视图参照创建/查询 |
| `EBC.DOC.VIEW_BINDING` | Required | 图元所属视图查询 |
| `EBC.DOC.LAYER_LIST` | Required | 图层读取 |
| `EBC.DOC.LAYER_CRUD` | Required | 图层增删 |
| `EBC.DOC.LAYER_VISIBILITY` | Required | 图层可见/锁定/隔离 |
| `EBC.DOC.STYLE_TEXT` | Optional | 文字样式 |
| `EBC.DOC.STYLE_DIM` | Optional | 标注样式 |
| `EBC.DOC.STYLE_LINE` | Optional | 线型样式 |
| `EBC.DOC.CURRENT_STYLE` | Optional | 当前样式上下文 |
| `EBC.DOC.ELEMENT_TYPES` | Required | 图元类型枚举 |
| `EBC.DOC.ELEMENT_TYPE_CRUD` | Required | 图元类型增删 |
| `EBC.DOC.ELEMENT_ADD` | Required | 图元写入视图 |
| `EBC.DOC.ELEMENT_REMOVE` | Required | 图元移除 |
| `EBC.DOC.ELEMENT_QUERY` | Required | 图元查询 |
| `EBC.DOC.API_ELEMENTS` | Required | 二次开发图元集合 |
| `EBC.DOC.ELEMENT_TEXT_SET` | Optional | 图元内文字改写 |
| `EBC.DOC.ELEMENT_TRANSFORM2D` | Required | 二维几何变换 |
| `EBC.DOC.ELEMENT_TRANSFORM3D` | Required | 三维几何变换 |
| `EBC.DOC.ELEMENT_TRANSFORM_DYN` | Optional | 交互式变换 |
| `EBC.DOC.ELEMENT_PROPS` | Required | 图元属性字典 |
| `EBC.DOC.REF_EB` | Optional | 外部项目参照 |
| `EBC.DOC.REF_DWG` | Optional | DWG 外部参照 |
| `EBC.DOC.SAFE_SET` | Optional | 安全写字段 |
| `PLT.DOC.OBJECT_TABLE` | Required | Rhino 对象表 |
| `PLT.DOC.LAYER_TABLE` | Required | Rhino 图层表 |
| `PLT.DOC.USER_TEXT` | Required | 对象自定义数据 |
| `PLT.DOC.GROUP` | Optional | 分组/块结构 |

#### `EBC.DOC.PROJECT_INFO` — 项目元信息

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`public ProjectType ProjectType { get; } ｜ public MajorType MajorType { get; } ｜ public string ProPath { get; } ｜ public string Title { get; } ｜ public string UniqueId { get; } ｜ public long CreateTime { get; }`
- **可用性条件**：项目已打开
- **副作用**：无
- **探测方式**：调用断言：UniqueId 非空且跨命令一致
- **对接建议**：作为 Rhino 文档 ↔ EasyBIM 项目的绑定键：以 Project.UniqueId 建映射表，ProPath 仅作展示与日志。

#### `EBC.DOC.PROJECT_LIFECYCLE` — 项目新建/打开/保存/关闭

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public static Document CreateNewProject( string savePath, string templatePath = null ) ｜ public static Document OpenProject( string filePath, bool isReadOnly = false ) ｜ …（共 5 项）`
- **可用性条件**：静态方法；会切换宿主当前项目
- **副作用**：写文件、切换/关闭项目、清空撤销栈
- **探测方式**：调用断言：OpenProject 后 Project.UniqueId 变化
- **对接建议**：M1 不自动调用（切换项目会销毁调用方命令上下文）；只提供“用户显式确认”入口。

#### `EBC.DOC.VIEW_LIST` — 视图枚举

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`public List<ViewElement> GetViews( ViewFilter viewFilter )`
- **可用性条件**：项目已打开；按 ViewFilter 过滤
- **副作用**：无
- **探测方式**：调用断言：GetViews(All2DViews) 数量 ≥ 活动视图数
- **对接建议**：Rhino 侧以“视图=Rhino 图纸/图层分组”承载：M1 只读映射为命名分组，不做双向同步。

#### `EBC.DOC.VIEW_LOOKUP` — 视图按 ID/名称检索

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`public View GetViewByUniqueId( string viewId ) ｜ public View GetViewByName( string viewName )`
- **可用性条件**：项目已打开
- **副作用**：无
- **探测方式**：调用断言：GetViewByUniqueId(GetViews().First().UniqueId) 非空
- **对接建议**：唯一键固定用 UniqueId；名称检索仅供人机交互，不作为同步键（重名风险）。

#### `EBC.DOC.VIEW_CREATE_FLOOR` — 创建楼层视图

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`public View CreateFloorView( int topLevel, int bottomLevel, string viewName = "楼层视图", string floorTag = "Floor" )`
- **可用性条件**：项目已打开；标高参数为整数（mm）
- **副作用**：写库 + 新建视图页
- **探测方式**：调用断言：返回 View.TopLevel/BotLevel 与入参一致
- **对接建议**：Rhino 楼层/标高映射的落点：以楼层视图承载标高区间，单位按 mm 直传，禁止在适配层换算。

#### `EBC.DOC.VIEW_CREATE_DRAWING` — 创建绘图视图

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public View CreateDrawingView( string viewName = "绘图视图", string viewType = "通用绘图" )`
- **可用性条件**：项目已打开
- **副作用**：写库 + 新建视图页
- **探测方式**：调用断言：GetViewByName 可回查
- **对接建议**：为 Rhino 2D 图形提供落点；M3 再启用，避免与楼层视图语义冲突。

#### `EBC.DOC.VIEW_EDIT` — 视图改名/删除/旋转查询

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public void RenameView( View view, string newName ) ｜ public void DeleteView( View view ) ｜ public double GetViewRotation( View view )`
- **可用性条件**：项目已打开；删除不可撤销到文件级
- **副作用**：写库；删除会连带移除视图内图元显示
- **探测方式**：调用断言：改名前备份 View.UniqueId，改名后仍可检索
- **对接建议**：改名不改变 UniqueId，可安全用于 Rhino 分组名同步；删除需二次确认。

#### `EBC.DOC.VIEW_TEMPLATE` — 视图样板查询/创建

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public ViewTemplate GetViewTemplateByName( string name ) ｜ public ViewTemplate GetViewTemplateFromView( View view ) ｜ public bool CreateViewTemplate( string name, List<EleFilterAndDisplaySet> eleFilterAndDisplaySets, out ViewTemplate viewTemplate, bool ifSave = true )`
- **可用性条件**：项目已打开；CreateViewTemplate 带 out 参数
- **副作用**：写库（样板为项目级数据）
- **探测方式**：调用断言：out ViewTemplate 非空且 IfSame 成立
- **对接建议**：Rhino 显示模式 ↔ 视图样板：M3 只做“按名称选取已有样板”，不自动创建。

#### `EBC.DOC.VIEW_TPL_RULE` — 图元过滤规则集

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public EleFilterRule CreateEleFilterRule( string attributeName, string condition, string content ) ｜ public FilterRuleSet CreateFilterRuleSet( bool ifAnd, List<EleFilterRule> filterRules ) ｜ …（共 5 项）`
- **可用性条件**：项目已打开；规则按 attributeName/condition/content 三元组
- **副作用**：写库（ifSave）
- **探测方式**：调用断言：GetEleRuleFilter(name) 回查成功
- **对接建议**：作为“Rhino 图层 → EasyBIM 显示规则”的映射载体；condition/content 语法未公开，先按字符串直传（待对齐 05）。

#### `EBC.DOC.VIEW_REF` — 视图参照创建/查询

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public ViewRef CreateViewReference( View view, ViewTemplate viewTemplate = null ) ｜ public List<ViewRef> GetViewReferences( View view ) ｜ …（共 4 项）`
- **可用性条件**：项目已打开
- **副作用**：写库 + 视图引用关系
- **探测方式**：调用断言：GetViewReferences(view) 含新建项
- **对接建议**：Rhino 图块/链接可作为视图参照候选；M3 仅支持读取参照内图元，不写回。

#### `EBC.DOC.VIEW_BINDING` — 图元所属视图查询

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`EBAPI.Core.Document.GetElementView(GuiDB.DbElement) ｜ EBAPI.Core.Document.GetUnifiedView(System.Collections.Generic.List{GuiDB.DbElement})`
- **可用性条件**：项目已打开；图元需在同一视图
- **副作用**：无
- **探测方式**：调用断言：GetElementView(element) 与创建时 view 一致
- **对接建议**：几何写入前必须先解析目标视图（图元是“视图内实体”）；统一视图用于批量操作。

#### `EBC.DOC.LAYER_LIST` — 图层读取

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`public List<Layer> GetAllLayers() ｜ public Layer GetLayer( int layerId ) ｜ public Layer GetLayer( string layerName )`
- **可用性条件**：项目已打开
- **副作用**：无
- **探测方式**：调用断言：GetAllLayers() 非空；按 Id 与按名称结果一致
- **对接建议**：Rhino Layer 表 ↔ EasyBIM Layer 的一等映射；以 LayerId(int) 为稳定键，名称为显示值。

#### `EBC.DOC.LAYER_CRUD` — 图层增删

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`public int AddLayer( Layer layer ) ｜ public bool DeleteLayer( Layer layer, bool forceDelete = false ) ｜ public bool IsLayerUsed( int layerId ) ｜ public List<int> GetElementsLayer( List<DbElement> elements )`
- **可用性条件**：项目已打开；DeleteLayer 有 forceDelete
- **副作用**：写库；删除图层可能影响图元归属
- **探测方式**：调用断言：AddLayer 返回 Id，IsLayerUsed 正确
- **对接建议**：Rhino 侧新增图层按需创建，删除只允许“空图层”；非空图层不自动强删（forceDelete=false）。

#### `EBC.DOC.LAYER_VISIBILITY` — 图层可见/锁定/隔离

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`public void SetLayerVisible( List<int> layerIds = null, bool isVisible = true ) ｜ public void SetLayerLocked( List<int> layerIds = null, bool isLocked = true ) ｜ public void SetLayerIsolated( List<int> layerIds, bool isIsolate = true )`
- **可用性条件**：项目已打开；layerIds 为 null 时作用于当前图层
- **副作用**：视图显示状态（入撤销栈）
- **探测方式**：调用断言：设置后 GetAllLayers() 的 IfOn/IfLock 变化
- **对接建议**：与 Rhino 图层可见性做“只读镜像 + 显式同步按钮”，避免双向事件回环。

#### `EBC.DOC.STYLE_TEXT` — 文字样式

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public List<TextStyleNew> GetAllTextStyles( bool excludeSystem = false ) ｜ public TextStyleNew GetTextStyle( int textStyleIndex ) ｜ …（共 4 项）`
- **可用性条件**：项目已打开；字号为 float
- **副作用**：写库（项目级样式）
- **探测方式**：调用断言：CreateTextStyle 后 GetTextStyleByName 命中
- **对接建议**：Rhino 注释文字样式映射到文字样式；M3 只读映射，字体名不做语义等价判断。

#### `EBC.DOC.STYLE_DIM` — 标注样式

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public List<DimStyle> GetAllDimStyles() ｜ public DimStyle GetDimStyle( int dimStyleIndex ) ｜ …（共 4 项）`
- **可用性条件**：项目已打开；含出图比例参数
- **副作用**：写库
- **探测方式**：调用断言：GetDimStyle(index).DimRatio 与入参一致
- **对接建议**：M1 不使用（Rhino 标注无等价模型）；仅在出图链路 M4 复用样式。

#### `EBC.DOC.STYLE_LINE` — 线型样式

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public List<DocumentLineStyleInfo> GetAllLineStyles( bool excludeSystem = false ) ｜ public DocumentLineStyleInfo GetLineStyle( int styleIndex ) ｜ …（共 7 项）`
- **可用性条件**：项目已打开；返回类型 DocumentLineStyleInfo 未在文档中定义
- **副作用**：写库
- **探测方式**：静态：该返回类型在 Docs/xml 无 T: 条目 → 反射 GetReturnType() 确认
- **对接建议**：线型映射延后到 M4；注意 DocumentLineStyleInfo 为“有签名无文档”类型（见 6.10）。

#### `EBC.DOC.CURRENT_STYLE` — 当前样式上下文

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public int AcLayerId { get; set; } ｜ public int AcColorId { get; set; } ｜ public int AcStyleId { get; set; } ｜ public int AcWidthId { get; set; } ｜ public int AcTextStyleId { get; set; } ｜ public int AcDimStyleId { get; set; }`
- **可用性条件**：项目已打开；影响后续创建图元的默认样式
- **副作用**：修改文档当前样式状态
- **探测方式**：调用断言：设置后新建图元的 LayerId 跟随
- **对接建议**：属于隐式全局状态，适配层禁止依赖；每次创建显式传图层/样式，不读写 Ac*Id。

#### `EBC.DOC.ELEMENT_TYPES` — 图元类型枚举

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`public List<DbElementType> GetAllElementTypes() ｜ public List<DbElementType> GetElementTypes( Type type )`
- **可用性条件**：项目已打开
- **副作用**：无
- **探测方式**：调用断言：GetElementTypes(typeof(GuiDB.DbElement)) 子集关系成立
- **对接建议**：用于反查“哪些 EasyBIM 类型可承载 Rhino 几何”，是 GeometryTranslator 的能力发现入口。

#### `EBC.DOC.ELEMENT_TYPE_CRUD` — 图元类型增删

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`public void CreateElementType( DbElementType elementType ) ｜ public void RemoveElementType( DbElementType elementType )`
- **可用性条件**：项目已打开；DbElementType 需先构造
- **副作用**：写库
- **探测方式**：调用断言：Create 后 GetAllElementTypes 包含该 UniqueId
- **对接建议**：自定义图元类型（ApiElementType 子类）落库入口；Remove 前必须确认无实例引用。

#### `EBC.DOC.ELEMENT_ADD` — 图元写入视图

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`public void AddElement( DbElement element, View view = null ) ｜ public void AddElements( List<DbElement> elements, View view = null )`
- **可用性条件**：项目已打开；view 为空则用活动视图；需在 Transaction 内
- **副作用**：写库 + 视图显示 + 撤销栈
- **探测方式**：调用断言：写入后 GetElements(view) 数量 +N
- **对接建议**：所有 Rhino→EasyBIM 几何写入的唯一入口；必须包在 `using(new Transaction(...))` 内并批量提交。

#### `EBC.DOC.ELEMENT_REMOVE` — 图元移除

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`public void RemoveElement( DbElement element ) ｜ public void RemoveElements( List<DbElement> elements )`
- **可用性条件**：项目已打开；需 Transaction
- **副作用**：写库 + 撤销栈
- **探测方式**：调用断言：移除后 GetElements(view) 数量 -N
- **对接建议**：按 UniqueId 精确删除，禁止按类名批量删；删除前导出快照便于回滚。

#### `EBC.DOC.ELEMENT_QUERY` — 图元查询

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`public List<DbElement> GetElements( View view = null, DimensionFilter dimensionFilter = DimensionFilter.All, bool includeInvisible = false )`
- **可用性条件**：项目已打开；DimensionFilter 控制 2D/3D/全部
- **副作用**：无
- **探测方式**：调用断言：GetElements(null, All).Count ≥ ApiElements.Count
- **对接建议**：Rhino 侧建模的输入源；默认 includeInvisible=false，避免把关闭图层图元带进模型。

#### `EBC.DOC.API_ELEMENTS` — 二次开发图元集合

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`public IReadOnlyList<ProxyElement> ApiElements { get; } ｜ public IReadOnlyList<ProxyElementType> ApiElementTypes { get; } ｜ public IReadOnlyList<ProxyModParameter> ApiModParameters { get; }`
- **可用性条件**：项目已打开；只读集合
- **副作用**：无
- **探测方式**：调用断言：元素均为 ProxyElement 派生
- **对接建议**：这是“本插件自有数据”的隔离区：只读写自家 ApiElement，绝不触碰专业库图元（降低跨专业回归风险）。

#### `EBC.DOC.ELEMENT_TEXT_SET` — 图元内文字改写

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public void SetElementText( DbElement element, DbText text, string newText )`
- **可用性条件**：项目已打开；DbText 必须属于该图元
- **副作用**：写库 + 重绘
- **探测方式**：调用断言：GetElementProperties 中文字内容变化
- **对接建议**：Rhino TextEntity 双向同步的落点；M3 只支持单行文字，多行不写回。

#### `EBC.DOC.ELEMENT_TRANSFORM2D` — 二维几何变换

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`public void MoveElements( List<DbElement> elements, double x, double y ) ｜ public void RotateElements( List<DbElement> elements, DbPt rotationCenter, double angle ) ｜ public void MirrorElements( List<DbElement> elements, DbLine mirrorLine )`
- **可用性条件**：项目已打开；仅 2D 视图图元；角度为度
- **副作用**：写库 + 重算 + 撤销栈
- **探测方式**：调用断言：变换后控制点坐标符合预期矩阵
- **对接建议**：用 EasyBIM 原生变换而非先删后建，可保留 UniqueId 与属性；位移单位 mm、角度度。

#### `EBC.DOC.ELEMENT_TRANSFORM3D` — 三维几何变换

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`public void MoveElements3D( List<DbElement> elements, double x, double y, double z ) ｜ public void RotateElements3D( List<DbElement> elements, DbPt rotationCenter, double angleRadian ) ｜ public void MirrorElements3D( List<DbElement> elements, DbPt planePoint, DbPt planeDirection )`
- **可用性条件**：项目已打开；角度单位为弧度（与 2D 不同）
- **副作用**：写库 + 重算 + 撤销栈
- **探测方式**：调用断言：MoveElements3D 后 Solid 包围盒偏移一致
- **对接建议**：与 Rhino Transform 对齐时注意 2D 度/3D 弧度的差异，适配层统一用弧度入参并显式转换。

#### `EBC.DOC.ELEMENT_TRANSFORM_DYN` — 交互式变换

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public void MoveElementsDynamic( List<DbElement> elements ) ｜ public void CopyElementsDynamic( List<DbElement> elements ) ｜ public void RotateElementsDynamic( List<DbElement> elements ) ｜ public void MirrorElementsDynamic( List<DbElement> elements )`
- **可用性条件**：项目已打开；需用户交互；有 2D/3D 变体
- **副作用**：写库 + 阻塞 UI
- **探测方式**：人工验证：命令内触发拖拽
- **对接建议**：属于交互命令而非可自动化 API；M1–M3 不使用，仅在人工对照时启用。

#### `EBC.DOC.ELEMENT_PROPS` — 图元属性字典

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`public Dictionary<string, string> GetElementProperties( DbElement element )`
- **可用性条件**：项目已打开
- **副作用**：无
- **探测方式**：调用断言：返回 Dictionary 含 ClassName/Layer 等键
- **对接建议**：属性映射的输入源（键值均为字符串）；键名集合不稳定，映射表需容错（见 PROP 域）。

#### `EBC.DOC.REF_EB` — 外部项目参照

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public bool AttachProject( string projectPath ) ｜ public void DetachProject( string projectPath ) ｜ public void ReLoadEBRefData( List<string> projectPaths ) ｜ public List<EBRefData> GetEBRefData() ｜ public List<View> GetEBRefViews()`
- **可用性条件**：项目已打开；路径为工程文件路径
- **副作用**：写库 + 加载外部项目
- **探测方式**：调用断言：GetEBRefData() 含新路径
- **对接建议**：M1 只读取参照列表用于模型拼装参考，不自动附着（体积与性能风险）。

#### `EBC.DOC.REF_DWG` — DWG 外部参照

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`public bool AttachDwgRef( string dwgFilePath ) ｜ public List<RefData> GetDwgRefData() ｜ …（共 6 项）`
- **可用性条件**：项目已打开；DWG 路径需存在
- **副作用**：写库 + 文件监听
- **探测方式**：调用断言：GetDwgRefData() 路径命中
- **对接建议**：与 Rhino 的 DWG 导入职责重叠：约定 DWG 只走 EasyBIM 侧，Rhino 不重复导入。

#### `EBC.DOC.SAFE_SET` — 安全写字段

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`EBAPI.Core.Document.SafeSet(System.Action,System.String)`
- **可用性条件**：项目已打开；委托内执行赋值
- **副作用**：写库（内部处理异常/回滚）
- **探测方式**：调用断言：异常委托不破坏文档状态
- **对接建议**：M2 起写属性优先走 SafeSet，减少手工 try/catch 造成的半写状态。

#### `PLT.DOC.OBJECT_TABLE` — Rhino 对象表

- **域 / 类别**：DOC / query
- **优先级**：Required
- **签名**：`RhinoDoc.Objects（RhinoObjectTable）.FindId(Guid) / AddBrep(Brep, ObjectAttributes)`
- **可用性条件**：RhinoDoc 已就绪
- **副作用**：AddBrep 写文档
- **探测方式**：调用断言：AddBrep 返回 Guid，FindId 可回查
- **对接建议**：Guid 是本项目在 Rhino 侧的唯一键；与 EasyBIM UniqueId 的双向映射存于 UserText。

#### `PLT.DOC.LAYER_TABLE` — Rhino 图层表

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`RhinoDoc.Layers（LayerTable）.Add(string, Color) / FindName(string) / FindIndex(int)`
- **可用性条件**：RhinoDoc 已就绪；LayerTable 修改需在文档事务内
- **副作用**：写文档（图层表）
- **探测方式**：调用断言：新增图层可按名找到，索引稳定
- **对接建议**：EasyBIM LayerId ↔ Rhino 图层“名称前缀+Id”，避免仅靠名称（重名会破坏映射）。

#### `PLT.DOC.USER_TEXT` — 对象自定义数据

- **域 / 类别**：DOC / mutate
- **优先级**：Required
- **签名**：`RhinoObject.Attributes.SetUserString(string, string) / GetUserString(string)`
- **可用性条件**：对象已存在；修改属性需 CommitChanges
- **副作用**：写文档（随 3dm 持久化）
- **探测方式**：调用断言：写入后保存 3dm 再打开仍可读
- **对接建议**：同步元数据（ebc.uid/ebc.view/ebc.version）只放 UserText，不塞进几何；键名集中定义在 Contracts。

#### `PLT.DOC.GROUP` — 分组/块结构

- **域 / 类别**：DOC / mutate
- **优先级**：Optional
- **签名**：`RhinoDoc.Groups / RhinoDoc.InstanceDefinitions（RhinoCommon）`
- **可用性条件**：RhinoDoc 已就绪
- **副作用**：写文档
- **探测方式**：调用断言：创建 block 后可查询定义
- **对接建议**：M2 不使用块（与 EasyBIM 类型语义不对齐）；M3 评估“块=构件类型”的候选映射。

### 4.3 ELEM（19 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.ELEM.CUSTOM_ELEMENT` | Required | 自定义图元基类 |
| `EBC.ELEM.CUSTOM_TYPE` | Required | 自定义图元类型 |
| `EBC.ELEM.CUSTOM_PARAM` | Optional | 自定义存盘参数 |
| `EBC.ELEM.CUSTOM_VERSION` | Required | 图元版本与升降级 |
| `EBC.ELEM.CUSTOM_SERIALIZE` | Required | 图元二进制序列化 |
| `EBC.ELEM.CUSTOM_COPY` | Required | 图元深拷贝 |
| `EBC.ELEM.PROXY_STATE` | Required | 占位符图元状态 |
| `EBC.ELEM.ELE_IDENTITY` | Required | 图元身份标识 |
| `EBC.ELEM.ELE_GEOM_REFS` | Required | 图元几何集合 |
| `EBC.ELEM.ELE_RECALC` | Required | 图元重算 |
| `EBC.ELEM.ELE_VISIBILITY` | Optional | 图元显示属性 |
| `EBC.ELEM.ELE_STYLE` | Optional | 图元样式属性 |
| `EBC.ELEM.ELE_TRANSFORM_SELF` | Optional | 图元自身变换 |
| `EBC.ELEM.ELE_FILTER` | Required | 交互选择过滤器 |
| `EBC.ELEM.ELEMENT_TYPE_DEF` | Required | 构件类型定义 |
| `EBC.ELEM.DISCIPLINE_ELEM` | Out-of-scope | 专业图元库 |
| `PLT.ELEM.OBJ_REPLACE` | Required | 对象替换/更新 |
| `PLT.ELEM.OBJ_DELETE` | Required | 对象删除 |
| `PLT.ELEM.OBJ_ATTR` | Optional | 对象属性 |

#### `EBC.ELEM.CUSTOM_ELEMENT` — 自定义图元基类

- **域 / 类别**：ELEM / model
- **优先级**：Required
- **签名**：`[SerializableAttribute] public abstract class ApiElement : ProxyElement`
- **可用性条件**：图元类需 [Serializable] + 无参构造；构造内给 _if3D 赋值
- **副作用**：参与项目序列化
- **探测方式**：构建：继承编译通过；运行期：写入项目后重开不降级为占位符
- **对接建议**：Rhino 几何的承载方案：每个可同步对象派生一个 ApiElement 子类，字段最小化，几何走 ConPts/Lines 而非自建结构。

#### `EBC.ELEM.CUSTOM_TYPE` — 自定义图元类型

- **域 / 类别**：ELEM / model
- **优先级**：Required
- **签名**：`protected ApiElementType() ｜ public abstract int Version { get; }`
- **可用性条件**：需在 OnProLoad 前加载图元程序集
- **副作用**：类型注册/落库
- **探测方式**：运行期：Document.ApiElementTypes 中出现自定义类型
- **对接建议**：一套 Rhino 对象类型对应一个 ApiElementType；Version 单独维护，与程序集版本解耦。

#### `EBC.ELEM.CUSTOM_PARAM` — 自定义存盘参数

- **域 / 类别**：ELEM / model
- **优先级**：Optional
- **签名**：`[SerializableAttribute] public abstract class ApiModParameter : ProxyModParameter ｜ public abstract int Version { get; }`
- **可用性条件**：项目级/模块级参数
- **副作用**：参与项目序列化
- **探测方式**：运行期：写入后 Document.ApiModParameters 中含该项
- **对接建议**：用于存放 Rhino 侧映射元数据（如 Rhino 对象 GUID、单位、版本）；M2 暂不启用。

#### `EBC.ELEM.CUSTOM_VERSION` — 图元版本与升降级

- **域 / 类别**：ELEM / model
- **优先级**：Required
- **签名**：`ApiElement.Version / ApiElementType.Version / ApiModParameter.Version：abstract int，结构变更必须 +1`
- **可用性条件**：所有自定义图元
- **副作用**：决定能否读取旧数据（高版本数据不能被低版本程序集读取）
- **探测方式**：运行期：写入 V+1 数据后用旧程序集打开，验证降级为 ProxyElement
- **对接建议**：把 Rhino 侧 schema 版本写进 Version；每次字段变更 +1 并在 DataLoad 内按版本分支，禁止原地改语义。

#### `EBC.ELEM.CUSTOM_SERIALIZE` — 图元二进制序列化

- **域 / 类别**：ELEM / serialization
- **优先级**：Required
- **签名**：`GuiDB.ProxyElement.SaveElements(BinaryWriter) / LoadProxyElements(BinaryReader)；子类 DataSave(BinaryWriter) / DataLoad(BinaryReader) 严格配对`
- **可用性条件**：Save/Load 按写入顺序读取；必须成对
- **副作用**：写项目文件流
- **探测方式**：运行期：写入-保存-重开-读回，逐字段比对
- **对接建议**：按“先基类后子类、先固定字段后集合”的固定顺序读写；任何顺序调整都要靠 Version 分支，禁止依赖字段名。

#### `EBC.ELEM.CUSTOM_COPY` — 图元深拷贝

- **域 / 类别**：ELEM / mutate
- **优先级**：Required
- **签名**：`protected Document GetDocument()`
- **可用性条件**：拷贝控制点必须用 EleCopy() 深拷贝
- **副作用**：产生新实例（不写库）
- **探测方式**：调用断言：修改副本不影响原对象
- **对接建议**：复制语义统一走 EleCopy(bool)；禁止 MemberwiseClone 或手工 new 控制点，否则集合共享导致脏写。

#### `EBC.ELEM.PROXY_STATE` — 占位符图元状态

- **域 / 类别**：ELEM / query
- **优先级**：Required
- **签名**：`GuiDB.ProxyElement._isPlaceholder / ._originalTypeUid / ._originalName / .GetElementTypeUid()`
- **可用性条件**：程序集未加载或版本不匹配时出现
- **副作用**：只读占位（不可编辑）
- **探测方式**：运行期：故意不加载图元程序集打开项目，检查 _isPlaceholder=true
- **对接建议**：M1 只读阶段把占位符当作“不支持对象”显式上报，而不是静默跳过，避免模型静默丢件。

#### `EBC.ELEM.ELE_IDENTITY` — 图元身份标识

- **域 / 类别**：ELEM / query
- **优先级**：Required
- **签名**：`GuiDB.DbElement.UniqueId / CreatorId / ClassName / ClassCName / LayerId / LayerName`
- **可用性条件**：任意已加载图元
- **副作用**：无
- **探测方式**：调用断言：同一图元两次查询 UniqueId 一致；复制后新 UniqueId
- **对接建议**：Rhino UserText 记录 DbElement.UniqueId 作为唯一绑定键；不依赖索引/顺序，不用 LayerName 做键。

#### `EBC.ELEM.ELE_GEOM_REFS` — 图元几何集合

- **域 / 类别**：ELEM / query
- **优先级**：Required
- **签名**：`GuiDB.DbElement.ConPts / Lines / Circles / Texts / Hatchs / EleArea / _solid / _solid2D`
- **可用性条件**：图元已加载；_solid 为三维实体
- **副作用**：无（写需在事务内）
- **探测方式**：调用断言：Lines+Circles 覆盖 EleArea 边界
- **对接建议**：读几何优先用 ConPts + Lines（弧线也在 Lines 内），离开该抽象直接用 _solid 只在 3D 同步时使用。

#### `EBC.ELEM.ELE_RECALC` — 图元重算

- **域 / 类别**：ELEM / mutate
- **优先级**：Required
- **签名**：`GuiDB.DbElement.ActAndCal2D() / ActCutCal2D3D() / Activate(...) / ActivateType`
- **可用性条件**：修改几何后必须调用；AutoActivate=false 时由调用方负责
- **副作用**：重算 2D/3D 显示与实体
- **探测方式**：调用断言：重算后 Solid 包围盒随参数变化
- **对接建议**：属性 setter 模板固定为“Push 事务 → 赋值 → 形变时 ActCutCal2D3D/ActAndCal2D”；批量修改后再统一重算以减少耗时。

#### `EBC.ELEM.ELE_VISIBILITY` — 图元显示属性

- **域 / 类别**：ELEM / mutate
- **优先级**：Optional
- **签名**：`GuiDB.DbElement.If3D / IfPrint / IfShowConPt / AutoTrim / DoubleEdit / IfTemplateCutEle`
- **可用性条件**：图元已加载
- **副作用**：视图显示/打印行为
- **探测方式**：调用断言：If3D 决定是否进入 3D 查询结果
- **对接建议**：If3D 是 2D/3D 分流的关键开关，映射时必须显式设置，不能沿用默认值。

#### `EBC.ELEM.ELE_STYLE` — 图元样式属性

- **域 / 类别**：ELEM / mutate
- **优先级**：Optional
- **签名**：`GuiDB.DbElement.ColorIndex / StyleIndex / WidthIndex / LayerId（-1=ByLayer, -2=ByBlock, 0..255 索引色）`
- **可用性条件**：图元已加载
- **副作用**：显示样式
- **探测方式**：调用断言：设置后 GetElementProperties 反映索引值
- **对接建议**：Rhino 真彩色 → 索引色会丢精度：只做“最近索引色”映射并记录偏差，不承诺颜色一致。

#### `EBC.ELEM.ELE_TRANSFORM_SELF` — 图元自身变换

- **域 / 类别**：ELEM / mutate
- **优先级**：Optional
- **签名**：`GuiDB.DbElement.MirrorSelf(DbLine) / EleMove / EleMove_s / EleMove_r / EleMove_m`
- **可用性条件**：图元已加载；多用于交互拖拽
- **副作用**：修改几何
- **探测方式**：调用断言：镜像两次回到原状
- **对接建议**：批量同步用 Document 级变换（自动入事务），这些内部方法只在自绘图元内部使用。

#### `EBC.ELEM.ELE_FILTER` — 交互选择过滤器

- **域 / 类别**：ELEM / model
- **优先级**：Required
- **签名**：`public class ApiElementFilter ｜ public bool AllowEle( DbElement element ) ｜ public bool IfSame( ISeleFilter filter )`
- **可用性条件**：构造需 HashSet<Type>；用于 SingleSelect/BoxSelect
- **副作用**：无
- **探测方式**：调用断言：非允许类型 AllowEle 返回 false；IfSame 对称
- **对接建议**：把 Rhino 选择器过滤条件翻译成 ApiElementFilter；IfSame 用于复用上次过滤器。

#### `EBC.ELEM.ELEMENT_TYPE_DEF` — 构件类型定义

- **域 / 类别**：ELEM / model
- **优先级**：Required
- **签名**：`GuiDB.DbElementType.UniqueId / CreatorId / DataSave / DataLoad / GetSecName / IfSame`
- **可用性条件**：项目已打开
- **副作用**：写库（配合 CreateElementType）
- **探测方式**：调用断言：IfSame 对同一类型返回 true
- **对接建议**：Rhino Block 定义 ↔ DbElementType 的候选映射；M2 只支持只读识别，不自动建类型。

#### `EBC.ELEM.DISCIPLINE_ELEM` — 专业图元库

- **域 / 类别**：ELEM / model
- **优先级**：Out-of-scope
- **签名**：`DBARC / DBSTR / DBHVA / DBREB 命名空间下 1471 个 public 类型`
- **可用性条件**：随专业授权与专业模块加载
- **副作用**：专业建模行为，耦合专业规则
- **探测方式**：静态：Docs/xml 中按命名空间计数；反射仅做存在性快照
- **备注**：理由：专业图元带强专业语义（钢筋/管道/墙柱自动连接），M1–M4 均不需要其内部类型；接入等于重写专业规则。

#### `PLT.ELEM.OBJ_REPLACE` — 对象替换/更新

- **域 / 类别**：ELEM / mutate
- **优先级**：Required
- **签名**：`RhinoDoc.Objects.Replace(Guid, GeometryBase) / Replace(Guid, RhinoObject)`
- **可用性条件**：目标对象存在
- **副作用**：写文档（保留 Guid 与属性）
- **探测方式**：调用断言：替换后 Guid 不变、几何已更新
- **对接建议**：增量同步优先 Replace 而非删除重建，保持 Guid 稳定，从而保持与 EasyBIM UniqueId 的映射不断裂。

#### `PLT.ELEM.OBJ_DELETE` — 对象删除

- **域 / 类别**：ELEM / mutate
- **优先级**：Required
- **签名**：`RhinoDoc.Objects.Delete(RhinoObject, bool) / Delete(IEnumerable<RhinoObject>, bool)`
- **可用性条件**：对象存在
- **副作用**：写文档 + 撤销记录
- **探测方式**：调用断言：删除后 FindId 返回 null
- **对接建议**：删除同样入 Rhino 撤销栈，需与 EasyBIM 事务成对，保证两侧“一次操作一次撤销”。

#### `PLT.ELEM.OBJ_ATTR` — 对象属性

- **域 / 类别**：ELEM / mutate
- **优先级**：Optional
- **签名**：`ObjectAttributes：LayerIndex / ObjectColor / ColorSource / Name / Visible`
- **可用性条件**：对象存在
- **副作用**：写文档
- **探测方式**：调用断言：颜色来源与 EasyBIM ColorIndex 映射一致
- **对接建议**：索引色 ↔ Rhino 真彩色只在导入时映射一次；不要尝试实现双向无损（信息量不对等）。

### 4.4 GEOM（28 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.GEOM.POINT` | Required | 几何点 |
| `EBC.GEOM.POINT_META` | Optional | 点状态与类别 |
| `EBC.GEOM.VECTOR_OPS` | Optional | 向量运算 |
| `EBC.GEOM.TRANSFORM_POINT` | Optional | 点变换 |
| `EBC.GEOM.LINE` | Required | 线段/弧段 |
| `EBC.GEOM.LINE_CTOR` | Required | 线构造（含弧） |
| `EBC.GEOM.RECT` | Required | 矩形区域 |
| `EBC.GEOM.CIRCLE_TEXT_HATCH` | Optional | 圆/文字/填充图元 |
| `EBC.GEOM.GMATH_BASE` | Required | 几何基础运算 |
| `EBC.GEOM.GMATH_CROSS` | Required | 交点计算 |
| `EBC.GEOM.GMATH_OFFSET` | Optional | 偏移/等距 |
| `EBC.GEOM.GMATH_REGION` | Optional | 闭合区域/面积 |
| `EBC.GEOM.GMATH_MATRIX` | Optional | 矩阵与变换构造 |
| `EBC.GEOM.SOLID_BASE` | Required | 三维实体 |
| `EBC.GEOM.SOLID_CTOR` | Required | 实体构造（拉伸/旋转/扫掠） |
| `EBC.GEOM.SOLID_MESH` | Required | 实体网格数据 |
| `EBC.GEOM.FACE` | Required | 三维面 |
| `EBC.GEOM.PLANE` | Required | 三维平面 |
| `EBC.GEOM.MATRIX3` | Optional | 三阶矩阵 |
| `EBC.GEOM.DRAW_TEMP` | Optional | 三维临时绘制 |
| `EBC.GEOM.BOOL` | Optional | 布尔运算 |
| `PLT.GEOM.BREP_MESH` | Required | Brep→Mesh 网格化 |
| `PLT.GEOM.TRANSFORM` | Required | 几何变换 |
| `PLT.GEOM.BBOX` | Required | 包围盒 |
| `PLT.GEOM.CURVE_CONVERT` | Required | 曲线互转 |
| `PLT.GEOM.MESH_CLEAN` | Optional | 网格清理 |
| `PLT.GEOM.TOLERANCE` | Required | 模型容差 |
| `PLT.GEOM.SOLID_JOIN` | Optional | 实体合并/布尔 |

#### `EBC.GEOM.POINT` — 几何点

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`GuiDB.DbPt.X ｜ GuiDB.DbPt.Y ｜ GuiDB.DbPt.Z`
- **可用性条件**：任意；X/Y/Z 为 double，单位 mm
- **副作用**：无
- **探测方式**：调用断言：new DbPt(1,2,3).Z == 3
- **对接建议**：Rhino Point3d ↔ DbPt 一一对应（mm，Z-up、右手系）；适配层只做类型转换不做单位换算。

#### `EBC.GEOM.POINT_META` — 点状态与类别

- **域 / 类别**：GEOM / model
- **优先级**：Optional
- **签名**：`GuiDB.DbPt.Status ｜ GuiDB.DbPt.PtType ｜ GuiDB.DbPt.Pt2D ｜ GuiDB.DbPt.Pt3D ｜ GuiDB.DbPt.EleCopy`
- **可用性条件**：任意；Status 0–15，PtType -1–14
- **副作用**：无
- **探测方式**：调用断言：EleCopy 后修改副本不影响原点
- **对接建议**：Status/PtType 影响控制点语义（弧中点/贝塞尔/连接器），转换时必须原样透传，不能归零。

#### `EBC.GEOM.VECTOR_OPS` — 向量运算

- **域 / 类别**：GEOM / service
- **优先级**：Optional
- **签名**：`GuiDB.DbPt.op_Addition(GuiDB.DbPt,GuiDB.DbPt) ｜ GuiDB.DbPt.op_Subtraction(GuiDB.DbPt,GuiDB.DbPt) ｜ …（共 8 项）`
- **可用性条件**：任意
- **副作用**：无
- **探测方式**：调用断言：叉乘右手法则与 Rhino Vector3d.CrossProduct 一致
- **对接建议**：直接用 Rhino Vector3d 运算更安全；仅在必须与原生命令结果逐位对齐时使用 DbPt 运算。

#### `EBC.GEOM.TRANSFORM_POINT` — 点变换

- **域 / 类别**：GEOM / mutate
- **优先级**：Optional
- **签名**：`GuiDB.DbPt.Move(GuiDB.DbPt) ｜ GuiDB.DbPt.Rotate(GuiDB.DbPt,EB3DDB.DMatrix3@) ｜ GuiDB.DbPt.Mirror(GuiDB.DbLine) ｜ GuiDB.DbPt.RotateSelf(GuiDB.DbPt,EB3DDB.DMatrix3@) ｜ GuiDB.DbPt.MirrorSelf(EB3DDB.TDPlane) ｜ GuiDB.DbPt.TransformSelf(EB3DDB.DMatrix3@)`
- **可用性条件**：任意；Rotate 角度为度，Mirror 需对称轴
- **副作用**：修改点或返回新点（Move/Mirror 返回新对象）
- **探测方式**：调用断言：绕基点旋转 360° 回到原点
- **对接建议**：注意“返回新对象”与“Self 原地修改”混用极易产生悬挂引用；统一用 Self 版本并保证入参为新实例。

#### `EBC.GEOM.LINE` — 线段/弧段

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`GuiDB.DbLine.GetMid ｜ GuiDB.DbLine.GetLong ｜ GuiDB.DbLine.GetDir ｜ GuiDB.DbLine.GetArcCenter ｜ GuiDB.DbLine.GetArcRadius`
- **可用性条件**：任意；DbLine 同时表示直线段与弧线段
- **副作用**：无
- **探测方式**：调用断言：弧段 GetArcCenter 半径与构造一致
- **对接建议**：EasyBIM 无独立 DbArc 类型：弧段用 3 点构造的 DbLine 表达，Rhino ArcCurve 转换必须落到该构造。

#### `EBC.GEOM.LINE_CTOR` — 线构造（含弧）

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`GuiDB.DbLine(DbPt start, DbPt end, int layerId) / DbLine(DbPt start, DbPt mid, DbPt end, int layerId)`
- **可用性条件**：任意；layerId=-1 表示随图元
- **副作用**：新对象（不写库）
- **探测方式**：调用断言：三点构造后 GetArcRadius > 0
- **对接建议**：以三点弧作为 Rhino 圆弧的唯一入口；样条先离散，避免引入未文档化的 NURBS 结构。

#### `EBC.GEOM.RECT` — 矩形区域

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`GuiDB.DbRec.MinX ｜ GuiDB.DbRec.MaxX ｜ GuiDB.DbRec.LUPt ｜ GuiDB.DbRec.RDPt ｜ GuiDB.DbRec.OutRec ｜ GuiDB.DbRec.BoxOrFence`
- **可用性条件**：二维；用于框选与范围计算
- **副作用**：无
- **探测方式**：调用断言：OutRec 后范围单调扩大
- **对接建议**：用于 BoxSelect 与包围盒映射；Rhino BoundingBox 转 DbRec 时注意 Min/Max 与 LU/RD 的 Y 轴方向差异。

#### `EBC.GEOM.CIRCLE_TEXT_HATCH` — 圆/文字/填充图元

- **域 / 类别**：GEOM / model
- **优先级**：Optional
- **签名**：`GuiDB.DbCircle ｜ GuiDB.DbText ｜ GuiDB.DbHatch`
- **可用性条件**：二维为主；DbText 支持旋转与 xDir/yDir
- **副作用**：无
- **探测方式**：调用断言：DbText 旋转角与 Rhino TextEntity 一致
- **对接建议**：M3 仅映射圆与单行文字；填充图案不做几何等价，只保留边界。

#### `EBC.GEOM.GMATH_BASE` — 几何基础运算

- **域 / 类别**：GEOM / service
- **优先级**：Required
- **签名**：`public static double Distance( DbLine line1, DbLine line2 ) ｜ public static double Distance( DbLine line, DbPt pt ) ｜ public static double Distance( DbPt point, DbLine arc ) ｜ …（共 6 个重载/成员） ｜ public static double AngleOfTwoLine( this DbLine lineA, DbLine lineB ) ｜ …（共 5 项）`
- **可用性条件**：静态方法，无状态
- **副作用**：无
- **探测方式**：调用断言：与 RhinoCommon 同名几何计算对比，误差 ≤ 1e-6
- **对接建议**：只在“必须与 EasyBIM 原生结果一致”的场景调用（如复算其标注尺寸）；常规计算用 RhinoCommon。

#### `EBC.GEOM.GMATH_CROSS` — 交点计算

- **域 / 类别**：GEOM / service
- **优先级**：Required
- **签名**：`public static DbPt GetTwoLineCrossPt( DbLine line1, DbLine line2 ) ｜ public static List<DbPt> GetTwoLineDisCrossPts( DbLine line1, DbLine line2, double distanc ) ｜ …（共 5 项）`
- **可用性条件**：静态；2D 为主
- **副作用**：无
- **探测方式**：调用断言：与 Brep/BrepCurve Intersection 结果对比
- **对接建议**：用于“按 EasyBIM 规则重算交点”的校验路径；批量求交优先 RhinoCommon 以保证性能。

#### `EBC.GEOM.GMATH_OFFSET` — 偏移/等距

- **域 / 类别**：GEOM / service
- **优先级**：Optional
- **签名**：`public static List<DbPt> OffsetLine( List<DbLine> loop, double offset, bool ifLeft, bool ifClosed = true ) ｜ public static List<DbPt> OffsetLine( List<(DbLine , double )> loop, bool ifLeft, bool ifClosed = true ) ｜ public static List<DbPt> GetOffsetArcPtsNew( List<DbPt> pts, double dis, bool bl = true ) ｜ …（共 4 项）`
- **可用性条件**：静态；方向与距离语义依重载
- **副作用**：无
- **探测方式**：调用断言：偏移距离与输入一致，闭合环方向一致
- **对接建议**：Rhino Offset 与 EasyBIM 偏移在自交/闭合处理上不一致；默认用 Rhino，仅对照时用 GMath。

#### `EBC.GEOM.GMATH_REGION` — 闭合区域/面积

- **域 / 类别**：GEOM / service
- **优先级**：Optional
- **签名**：`public static double CalLoopArea( DbLoop loop ) ｜ public static List<DbRegion> GetClosedAreas( List<DbLine> lines ) ｜ public static double CalculateRegionArea( DbRegion reg ) ｜ GuiMath.GMath.InscribedCircleCalculator.IsPointInPolygon(GuiDB.DbPt,System.Collections.Generic.List{GuiDB.DbLine})`
- **可用性条件**：静态；输入为点环
- **副作用**：无
- **探测方式**：调用断言：矩形环面积 = w*h
- **对接建议**：用于填充边界与房间面积校核；点包含判断优先用 Rhino 的 PointInPlanarClosedCurve 以免边界歧义。

#### `EBC.GEOM.GMATH_MATRIX` — 矩阵与变换构造

- **域 / 类别**：GEOM / service
- **优先级**：Optional
- **签名**：`GuiMath.GMath.TransformBuilder.Move(GuiDB.DbPt) ｜ GuiMath.GMath.TransformBuilder.RotateZ(System.Double) ｜ GuiMath.GMath.TransformBuilder.Scale(System.Double,System.Double,System.Double) ｜ GuiMath.GMath.Matrix44.Transform(GuiDB.DbPt)`
- **可用性条件**：静态；Matrix44 为 4x4
- **副作用**：无
- **探测方式**：调用断言：构造矩阵作用于点与 Rhino Transform 一致
- **对接建议**：Rhino Transform 已是 4x4；优先直接转换数值，不要用 GMath 重建矩阵（易出现行/列序差异）。

#### `EBC.GEOM.SOLID_BASE` — 三维实体

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`EB3DDB.Solid.Center ｜ EB3DDB.Solid.Radius ｜ EB3DDB.Solid.minX ｜ EB3DDB.Solid.maxX ｜ EB3DDB.Solid.minY ｜ EB3DDB.Solid.maxY ｜ EB3DDB.Solid.minZ ｜ EB3DDB.Solid.maxZ ｜ EB3DDB.Solid.CalSolidRange`
- **可用性条件**：三维；坐标为 mm
- **副作用**：无
- **探测方式**：调用断言：CalSolidRange 后包围盒非退化
- **对接建议**：Solid 是“渲染实体”而非 B-rep：只有顶点/索引网格，与 Rhino Brep 之间是有损映射，必须显式记录精度损失。

#### `EBC.GEOM.SOLID_CTOR` — 实体构造（拉伸/旋转/扫掠）

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`EB3DDB.Solid(List<TDFace>, double, int, int) / Solid(List<DbPt>, double, DbPt, double, int, int) / Solid(SolidFace, TDLine, double, double, int, int, int) / Solid(SolidFace, TDPath, double, int, int, int, DbPt)`
- **可用性条件**：三维；参数含高度/方向/分段数
- **副作用**：新对象（不写库）
- **探测方式**：调用断言：拉伸体体积 ≈ 底面积 × 高度
- **对接建议**：Rhino Extrusion/Sweep 落到这些构造；分段数（平滑）需固定常量以便结果可复现。

#### `EBC.GEOM.SOLID_MESH` — 实体网格数据

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`EB3DDB.Solid.verticesF ｜ EB3DDB.Solid.indexF ｜ EB3DDB.Solid.verticesL ｜ EB3DDB.Solid.indexL ｜ EB3DDB.Solid.verticesP`
- **可用性条件**：三维；面/线/点三套顶点+索引
- **副作用**：直接可写（渲染数据）
- **探测方式**：调用断言：indexF 最大值 < verticesF.Count
- **对接建议**：Mesh 双向同步的唯一公开通道；写入后必须 CalSolidRange，否则包围盒/拾取失效。

#### `EBC.GEOM.FACE` — 三维面

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`EB3DDB.TDFace.Loops ｜ EB3DDB.TDFace.Normal ｜ EB3DDB.TDFace.CalNormal ｜ EB3DDB.TDFace.IfSelfCross(System.Double) ｜ EB3DDB.TDFace.GetCenter`
- **可用性条件**：三维；第 0 环为外环，环间不交叉
- **副作用**：无
- **探测方式**：调用断言：CalNormal 后 Normal 长度 ≈ 1
- **对接建议**：Brep Face → TDFace 需处理内环；IfSelfCross 用于拒绝非法输入，避免后续布尔失败。

#### `EBC.GEOM.PLANE` — 三维平面

- **域 / 类别**：GEOM / model
- **优先级**：Required
- **签名**：`EB3DDB.TDPlane.center ｜ EB3DDB.TDPlane.xDir ｜ EB3DDB.TDPlane.yDir ｜ EB3DDB.TDPlane.zDir ｜ EB3DDB.TDPlane.D`
- **可用性条件**：三维；用于拾取平面/工作平面
- **副作用**：无
- **探测方式**：调用断言：zDir 与 Rhino Plane.Normal 同向
- **对接建议**：Rhino Plane ↔ TDPlane 需保持右手系与法线同向；Rhino 拾取平面（PickPlane）直接返回 TDPlane。

#### `EBC.GEOM.MATRIX3` — 三阶矩阵

- **域 / 类别**：GEOM / service
- **优先级**：Optional
- **签名**：`EB3DDB.DMatrix3.Identity ｜ EB3DDB.DMatrix3.RotationZ(System.Double) ｜ EB3DDB.DMatrix3.RotationAxis(GuiDB.DbPt,System.Double) ｜ EB3DDB.DMatrix3.Invert ｜ EB3DDB.DMatrix3.Transpose ｜ EB3DDB.DMatrix3.Multiply(EB3DDB.DMatrix3@,EB3DDB.DMatrix3@)`
- **可用性条件**：三维旋转/镜像
- **副作用**：无
- **探测方式**：调用断言：RotationZ(θ) 与 Rhino 绕 Z 旋转结果一致
- **对接建议**：仅用于 Solid/TDFace 的三维旋转；与 Rhino Transform 互转时截取左上 3x3。

#### `EBC.GEOM.DRAW_TEMP` — 三维临时绘制

- **域 / 类别**：GEOM / service
- **优先级**：Optional
- **签名**：`EB3D.DrawCube ｜ EB3D.DrawSphere ｜ EB3D.DrawExtrudeV ｜ EB3D.DrawPolyP`
- **可用性条件**：三维视图；临时图元需清理
- **副作用**：临时图元（不入库）
- **探测方式**：调用断言：调用 ClearTempElements 后临时图元数量归零
- **对接建议**：用于 Rhino 预览几何在 EasyBIM 侧的“虚线预览”；必须配对 ClearTempElements，否则残留。

#### `EBC.GEOM.BOOL` — 布尔运算

- **域 / 类别**：GEOM / mutate
- **优先级**：Optional
- **签名**：`EB3D.BoolAddV ｜ EB3D.BoolSubV ｜ EB3D.BoolOverV`
- **可用性条件**：三维；输入为实体视图
- **副作用**：生成新实体
- **探测方式**：调用断言：并集体积 ≤ 两体体积之和
- **对接建议**：M4 评估：EasyBIM 布尔与 Rhino Brep 布尔结果不稳定对齐，默认在 Rhino 侧完成布尔后整体导入。

#### `PLT.GEOM.BREP_MESH` — Brep→Mesh 网格化

- **域 / 类别**：GEOM / service
- **优先级**：Required
- **签名**：`Mesh.CreateFromBrep(Brep, MeshingParameters) → Mesh[]；Brep.IsValid；mesh.Vertices/Faces  ※ M0 已验证（6 Mesh / 24 顶点 / 6 面）`
- **可用性条件**：Brep 有效；网格参数显式给定
- **副作用**：无（生成内存对象）
- **探测方式**：调用断言：M0 固定立方体 → 6 Mesh、24 顶点、6 面
- **对接建议**：网格参数固定并版本化（容差/角度/简单平面），否则同一 Brep 每次网格化结果不同，无法做回归比对。

#### `PLT.GEOM.TRANSFORM` — 几何变换

- **域 / 类别**：GEOM / service
- **优先级**：Required
- **签名**：`Rhino.Geometry.Transform：Translation / Rotation / Mirror / PlaneToPlane；GeometryBase.Transform(Transform)`
- **可用性条件**：几何有效
- **副作用**：修改几何（原地）
- **探测方式**：调用断言：变换后包围盒与解析解一致
- **对接建议**：EasyBIM 的 2D 变换角度为度、3D 为弧度，转换时统一在 Translator 内换算，调用方只传弧度。

#### `PLT.GEOM.BBOX` — 包围盒

- **域 / 类别**：GEOM / query
- **优先级**：Required
- **签名**：`GeometryBase.GetBoundingBox(bool) / BoundingBox.Empty / Union`
- **可用性条件**：几何有效
- **副作用**：无
- **探测方式**：调用断言：立方体包围盒对角线长 = √3·a
- **对接建议**：DbRec/Solid 范围与 Rhino BoundingBox 的轴序差异必须显式单测（Y 轴方向易错）。

#### `PLT.GEOM.CURVE_CONVERT` — 曲线互转

- **域 / 类别**：GEOM / service
- **优先级**：Required
- **签名**：`LineCurve / ArcCurve / PolylineCurve / NurbsCurve；Curve.TryGetArc / ToNurbsCurve / DuplicateCurve`
- **可用性条件**：曲线有效
- **副作用**：无
- **探测方式**：调用断言：Rhino 弧 → DbLine 三点 → 回 Rhino 弧，圆心/半径误差 ≤ 1e-6
- **对接建议**：圆弧必须走三点构造；NURBS 先 ToNurbsCurve 再离散（阶数/容差固定），禁止直接丢控制点。

#### `PLT.GEOM.MESH_CLEAN` — 网格清理

- **域 / 类别**：GEOM / service
- **优先级**：Optional
- **签名**：`Mesh.Vertices.CombineIdentical(bool, bool) / Mesh.Faces.CullDegenerateFaces() / Mesh.Normals.ComputeNormals()`
- **可用性条件**：网格有效
- **副作用**：修改网格
- **探测方式**：调用断言：清理后顶点数不增、退化面为 0
- **对接建议**：Mesh→Solid 前必须清理，否则索引面出现退化三角形导致宿主渲染异常。

#### `PLT.GEOM.TOLERANCE` — 模型容差

- **域 / 类别**：GEOM / query
- **优先级**：Required
- **签名**：`RhinoDoc.ModelAbsoluteTolerance / ModelAngleToleranceRadians`
- **可用性条件**：RhinoDoc 已就绪
- **副作用**：无
- **探测方式**：调用断言：读取值写入日志并与 EasyBIM 侧比对
- **对接建议**：容差属于文档属性：同步前记录双方容差；差值超过阈值时先告警再继续（不自动改用户文档设置）。

#### `PLT.GEOM.SOLID_JOIN` — 实体合并/布尔

- **域 / 类别**：GEOM / service
- **优先级**：Optional
- **签名**：`Brep.JoinBreps(IEnumerable<Brep>, double) / Brep.CreateBooleanUnion(...)`
- **可用性条件**：Brep 有效且容差匹配
- **副作用**：无
- **探测方式**：调用断言：合并后壳数符合预期
- **对接建议**：布尔统一在 Rhino 侧完成后整体导入，避免与 EasyBIM 布尔实现不一致。

### 4.5 PROP（6 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.PROP.CUSTOM_PARAM` | Required | 图元自定义参数 |
| `EBC.PROP.DYNAMIC_PROPERTIES` | Optional | 动态属性集合 |
| `EBC.PROP.USER_TEXT_MAP` | Required | Rhino UserText 映射 |
| `EBC.PROP.UNITS_BASELINE` | Required | 单位与坐标基准 |
| `EBC.PROP.EDIT_RIGHT` | Optional | 编辑权限 |
| `EBC.PROP.GRID_REFRESH` | Optional | 属性面板刷新 |

#### `EBC.PROP.CUSTOM_PARAM` — 图元自定义参数

- **域 / 类别**：PROP / model
- **优先级**：Required
- **签名**：`GuiDB.DbElement.CustomParam（自定义参数包，随图元 DataSave/DataLoad 持久化）`
- **可用性条件**：图元已加载；写入需在事务内
- **副作用**：写库（随图元保存）
- **探测方式**：调用断言：写入后保存项目再重开，键值仍存在
- **对接建议**：Rhino UserText 的落点：全部映射为 CustomParam，键名统一加 `rhino:` 前缀避免与宿主参数冲突。

#### `EBC.PROP.DYNAMIC_PROPERTIES` — 动态属性集合

- **域 / 类别**：PROP / query
- **优先级**：Optional
- **签名**：`GuiDB.DbElement.DynamicProperties（动态属性集合，供属性栏展示）`
- **可用性条件**：图元已加载；项类型未在文档中给出
- **副作用**：无
- **探测方式**：静态：该属性类型无公开 T: 文档 → 反射 GetProperty().PropertyType
- **对接建议**：M1 不依赖动态属性（类型未知）；属性读取统一走 GetElementProperties 字典。

#### `EBC.PROP.USER_TEXT_MAP` — Rhino UserText 映射

- **域 / 类别**：PROP / service
- **优先级**：Required
- **签名**：`RhinoObject.Attributes.GetUserString/SetUserString  ↔  GuiDB.DbElement.CustomParam`
- **可用性条件**：Rhino 文档已就绪 + EasyBIM 图元已绑定
- **副作用**：两侧属性写入
- **探测方式**：调用断言：写入 UserText 后重开 Rhino 文档仍可读（3dm 持久化）
- **对接建议**：键集合先冻结 6 个：`ebc.uid`、`ebc.class`、`ebc.view`、`ebc.version`、`ebc.proj`、`ebc.sync`；其余进 CustomParam。

#### `EBC.PROP.UNITS_BASELINE` — 单位与坐标基准

- **域 / 类别**：PROP / model
- **优先级**：Required
- **签名**：`公开文档：View.TopLevel/BotLevel/Height 标注单位 mm；CreateText height 为 float；2D 角度为度、3D 角度为弧度`
- **可用性条件**：全局约定
- **副作用**：无
- **探测方式**：调用断言 + 实测：同一 1000 mm 线在 Rhino/EasyBIM 的长度差
- **对接建议**：适配层唯一长度单位 mm，入口/出口各做一次校验；Rhino 文档单位若为 m，仅在网关边界换算。

#### `EBC.PROP.EDIT_RIGHT` — 编辑权限

- **域 / 类别**：PROP / query
- **优先级**：Optional
- **签名**：`GuiDB.DbElement.EditRight / GuiDB.Layer.EditRight / GuiDB.ViewTemplate.EditRight`
- **可用性条件**：协同/权限受限项目
- **副作用**：无
- **探测方式**：调用断言：只读项目中 EditRight=false
- **对接建议**：写入前统一检查 EditRight，避免在协同项目里触发宿主异常。

#### `EBC.PROP.GRID_REFRESH` — 属性面板刷新

- **域 / 类别**：PROP / service
- **优先级**：Optional
- **签名**：`EBCore.EBDB.UIRefreshPropertyGrid（宿主主窗口成员）`
- **可用性条件**：宿主 UI 已初始化；需 UI 线程
- **副作用**：刷新属性栏显示
- **探测方式**：人工：经 Rhino 改属性后切回 EasyBIM，属性栏数值是否更新
- **对接建议**：外部写入后必须请求刷新，否则用户看到旧值误判同步失败；调用需在 UI 线程。

### 4.6 TXN（9 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.TXN.SCOPE` | Required | 事务作用域 |
| `EBC.TXN.PUSH` | Required | 分项事务入栈 |
| `EBC.TXN.UNDO_REDO` | Required | 撤销/重做 |
| `EBC.TXN.STACK_QUERY` | Optional | 撤销栈信息查询 |
| `EBC.TXN.ACTIVATE_TYPE` | Required | 重算范围控制 |
| `EBC.TXN.RECORD` | Optional | 事务记录接口 |
| `EBC.TXN.CLEAR` | Optional | 事务清空 |
| `PLT.TXN.UNDO_RECORD` | Required | Rhino 撤销记录 |
| `PLT.TXN.DOC_EVENT` | Optional | 文档变更事件 |

#### `EBC.TXN.SCOPE` — 事务作用域

- **域 / 类别**：TXN / mutate
- **优先级**：Required
- **签名**：`GuiDB.Transaction.#ctor(System.String) ｜ GuiDB.Transaction.Dispose`
- **可用性条件**：任何写库操作；`using (new Transaction("名称"))`
- **副作用**：开启/关闭连续事务，Dispose 提交
- **探测方式**：调用断言：异常退出 using 后撤销栈条目数符合预期
- **对接建议**：所有写操作强制包一层事务；事务名带 EBC 能力 ID，便于在撤销栈中定位来源。

#### `EBC.TXN.PUSH` — 分项事务入栈

- **域 / 类别**：TXN / mutate
- **优先级**：Required
- **签名**：`` GuiDB.TransManager.Instance ｜ GuiDB.TransManager.Push``1(GuiDB.TransOperation{``0},``0,System.String) ｜ GuiDB.TransManager.StartTransaction(GuiDB.Transaction) ｜ GuiDB.TransManager.EndTransaction(GuiDB.Transaction) ``
- **可用性条件**：属性 setter 模板：Push(...) → 赋值 → 重算
- **副作用**：写入撤销/重做栈
- **探测方式**：调用断言：Push 后 GetUndoStackInformation 末项为事务名
- **对接建议**：禁止绕过 TransManager 直接改字段（会破坏撤销链）；批量修改用 StartTransaction/EndTransaction 合并为一条撤销记录。

#### `EBC.TXN.UNDO_REDO` — 撤销/重做

- **域 / 类别**：TXN / mutate
- **优先级**：Required
- **签名**：`GuiDB.TransManager.Undo ｜ GuiDB.TransManager.Redo ｜ GuiDB.TransManager.IfUndoRedoGoingOn`
- **可用性条件**：撤销栈非空；不能在事务未关闭时调用
- **副作用**：回退/重做数据库状态
- **探测方式**：调用断言：写入→Undo→比较图元属性回到初值
- **对接建议**：Rhino 侧 Undo 与 EasyBIM Undo 是两套栈：约定一次 Rhino 命令 = 一条 EasyBIM 事务，由网关统一触发，禁止逐对象撤销。

#### `EBC.TXN.STACK_QUERY` — 撤销栈信息查询

- **域 / 类别**：TXN / query
- **优先级**：Optional
- **签名**：`GuiDB.TransManager.GetUndoStackInformation ｜ GuiDB.TransManager.GetRedoStack ｜ GuiDB.TransManager.GetUndoStack ｜ GuiDB.TransManager.GetRedoStack`
- **可用性条件**：任意；返回描述字符串集合
- **副作用**：无
- **探测方式**：调用断言：栈深与操作次数一致
- **对接建议**：用于同步状态诊断面板（显示“上次同步事务名”），不做业务判定。

#### `EBC.TXN.ACTIVATE_TYPE` — 重算范围控制

- **域 / 类别**：TXN / enum
- **优先级**：Required
- **签名**：`EBAPI.Enums.ActivateType.None ｜ EBAPI.Enums.ActivateType.Act2D ｜ EBAPI.Enums.ActivateType.Act3D ｜ EBAPI.Enums.ActivateType.Act2D3D`
- **可用性条件**：属性变更后按影响面选择
- **副作用**：触发 2D/3D 重算（性能敏感）
- **探测方式**：调用断言：仅改名称用 None，不触发几何重算
- **对接建议**：映射规则固定：只改元数据→None；只改显示→Act2D；改截面/高度→Act3D；改位置→Act2D3D。

#### `EBC.TXN.RECORD` — 事务记录接口

- **域 / 类别**：TXN / model
- **优先级**：Optional
- **签名**：`GuiDB.Transaction.AddTranOperation(GuiDB.ITransRecord) ｜ GuiDB.Transaction.GetRecord ｜ GuiDB.ITransRecord`
- **可用性条件**：自定义事务需实现 ITransRecord
- **副作用**：决定撤销时的执行体
- **探测方式**：静态 + 调用断言：自定义记录能被执行
- **对接建议**：M2 不自定义 ITransRecord（语义未公开）；沿用宿主 Push 记录，待私有 SDK 确认后再扩展。

#### `EBC.TXN.CLEAR` — 事务清空

- **域 / 类别**：TXN / mutate
- **优先级**：Optional
- **签名**：`GuiDB.TransManager.ClearCurTran ｜ GuiDB.TransManager.Clear`
- **可用性条件**：谨慎使用；会丢弃撤销历史
- **副作用**：清空撤销/重做栈（不可恢复）
- **探测方式**：调用断言：Clear 后 CanUndo=false
- **对接建议**：仅用于“导入完成后的历史压缩”，且需用户确认；同步流程中禁止调用。

#### `PLT.TXN.UNDO_RECORD` — Rhino 撤销记录

- **域 / 类别**：TXN / mutate
- **优先级**：Required
- **签名**：`RhinoDoc.BeginUndoRecord(string) / EndUndoRecord(bool)`
- **可用性条件**：RhinoDoc 已就绪；必须成对
- **副作用**：写撤销栈
- **探测方式**：调用断言：一次命令后 Rhino 撤销一次即回到初值
- **对接建议**：与 EasyBIM 事务一一对应：Begin→EasyBIM Transaction→End，异常时 EndUndoRecord(false) 丢弃。

#### `PLT.TXN.DOC_EVENT` — 文档变更事件

- **域 / 类别**：TXN / event
- **优先级**：Optional
- **签名**：`RhinoDoc.AddRhinoObject / DeleteRhinoObject / ModifyObjectAttributes 事件`
- **可用性条件**：RhinoDoc 已就绪；回调在 Rhino 线程
- **副作用**：事件回调（可能递归触发）
- **探测方式**：运行期：写入时事件触发次数与对象数一致（含防回环标记）
- **对接建议**：不用于自动写回 EasyBIM（回环风险高）；只用于刷新映射缓存与标记“待同步”。

### 4.7 UI（29 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.UI.RIBBON_TAB` | Required | Ribbon 选项卡 |
| `EBC.UI.RIBBON_GROUP` | Required | Ribbon 分组 |
| `EBC.UI.RIBBON_BUTTON` | Required | Ribbon 按钮 |
| `EBC.UI.RIBBON_SPLIT` | Optional | 下拉按钮 |
| `EBC.UI.RIBBON_SHORTCUT` | Optional | 快捷键注册 |
| `EBC.UI.MSG_DIALOG` | Required | 消息对话框 |
| `EBC.UI.DIALOGS` | Optional | 输入/向导对话框 |
| `EBC.UI.WINDOW_HOST` | Optional | 自定义窗口承载 |
| `EBC.UI.CMDLINE` | Required | 命令行输出/输入 |
| `EBC.UI.PAGE` | Optional | 页面区域管理 |
| `EBC.UI.SNAP` | Required | 对象捕捉 |
| `EBC.UI.SELECTION` | Required | 选择集 |
| `EBC.UI.PICK_POINT` | Required | 点拾取 |
| `EBC.UI.PICK_LINE_RECT` | Optional | 线/矩形拾取 |
| `EBC.UI.PICK_ELEMENT` | Required | 图元拾取 |
| `EBC.UI.PICK_PLANE` | Optional | 平面拾取 |
| `EBC.UI.DYNAMIC_FUNCTION` | Optional | 动态函数 |
| `EBC.UI.CLEAR_TEMP` | Required | 临时图元清理 |
| `EBC.UI.REDRAW` | Optional | 视图重绘 |
| `EBC.UI.THREAD_CHILD` | Required | 子线程执行 |
| `EBC.UI.THREAD_MAIN` | Required | 主线程调度 |
| `EBC.UI.VIEW_NAV` | Optional | 视图打开/缩放 |
| `EBC.UI.VIEW3D` | Optional | 三维视图交互 |
| `PLT.UI.REDRAW` | Required | 视口重绘 |
| `PLT.UI.MESSAGE` | Required | 消息输出 |
| `PLT.UI.PICK` | Optional | Rhino 交互拾取 |
| `PLT.UI.TEMP_DISPLAY` | Optional | 临时显示 |
| `PLT.UI.MAIN_THREAD` | Required | UI 线程调度 |
| `PLT.UI.VIEWPORT` | Optional | 视口/视图 |

#### `EBC.UI.RIBBON_TAB` — Ribbon 选项卡

- **域 / 类别**：UI / mutate
- **优先级**：Required
- **签名**：`public void AddTab( RibbonTabItem tabItem ) ｜ public void RemoveTab( string tabName ) ｜ public void LockTab( string tabName ) ｜ public void UnLockTab( string tabName ) ｜ public void SelectTab( string tabName )`
- **可用性条件**：OnStartup 阶段；RibbonTabItem 来自 Fluent
- **副作用**：修改宿主 UI
- **探测方式**：运行期：启动后可见“Rhino.Inside”选项卡（M0 已验证）
- **对接建议**：M0 已有入口沿用；选项卡名固定 `Rhino.Inside`，便于回归脚本断言。

#### `EBC.UI.RIBBON_GROUP` — Ribbon 分组

- **域 / 类别**：UI / mutate
- **优先级**：Required
- **签名**：`public void AddGroup( string tabName, RibbonGroupBox groupBox, bool ifSelect = true ) ｜ public void RemoveGroup( string tabName, string groupName ) ｜ public void LockGroup( string tabName, string groupName ) ｜ public void UnLockGroup( string tabName, string groupName )`
- **可用性条件**：选项卡已创建
- **副作用**：修改宿主 UI
- **探测方式**：运行期：分组名可见
- **对接建议**：按能力域分组（模型/几何/IO），与 EBC 域一一对应，降低界面与实现漂移。

#### `EBC.UI.RIBBON_BUTTON` — Ribbon 按钮

- **域 / 类别**：UI / mutate
- **优先级**：Required
- **签名**：`public void AddButton( GalleryPanel galleryPanel, string toolTip, string functionName, string iconUri, double width, double height, Thickness margin ) ｜ public void AddButton( RibbonGroupBox groupBox, string buttonName, string functionName, string iconUri, TextAlignType textAlignType = TextAlignType.Bottom, string toolTip = "" ) ｜ public void AddButton( StackPanel stackPanel, string toolTip, string functionName, string iconUri )`
- **可用性条件**：分组已创建；functionName 形如 `程序集名.类名`
- **副作用**：修改宿主 UI
- **探测方式**：运行期：点击按钮执行命令并返回成功
- **对接建议**：按钮命令字符串用 `EasyBim.RhinoInside.Commands.<类名>`，与部署程序集名严格一致。

#### `EBC.UI.RIBBON_SPLIT` — 下拉按钮

- **域 / 类别**：UI / mutate
- **优先级**：Optional
- **签名**：`public void AddSplitButton( RibbonGroupBox groupBox, List<string> splitButtonNames, List<string> splitFunctionNames, List<string> splitIconUris ) ｜ public void AddSplitButton( RibbonGroupBox groupBox, string buttonName, string iconUri, List<string> splitButtonNames, List<string> splitFunctionNames, List<string> splitIconUris )`
- **可用性条件**：分组已创建；支持主按钮/非主按钮两种语义
- **副作用**：修改宿主 UI
- **探测方式**：运行期：下拉项均可执行
- **对接建议**：用于“多版本/多方向同步”入口，避免按钮爆炸。

#### `EBC.UI.RIBBON_SHORTCUT` — 快捷键注册

- **域 / 类别**：UI / mutate
- **优先级**：Optional
- **签名**：`public void AddShortcutKey( string commandName, string shortcutKey, string description, string className )`
- **可用性条件**：命令已注册
- **副作用**：修改宿主快捷键表
- **探测方式**：运行期：快捷键触发命令
- **对接建议**：注册前检测冲突；冲突则跳过并提示，不覆盖宿主已有快捷键。

#### `EBC.UI.MSG_DIALOG` — 消息对话框

- **域 / 类别**：UI / service
- **优先级**：Required
- **签名**：`public void ShowMessageDialog( string message, double width = 300, double height = 180 )`
- **可用性条件**：UI 线程；会阻塞
- **副作用**：阻塞 UI
- **探测方式**：运行期：M0 结果对话框（已验证）
- **对接建议**：仅用于错误与结果确认；批量流程中用 WriteCmdLine 代替，避免打断自动化。

#### `EBC.UI.DIALOGS` — 输入/向导对话框

- **域 / 类别**：UI / service
- **优先级**：Optional
- **签名**：`public int ShowGuideDialog( string title, List<string> guideTexts, List<string> optionTexts ) ｜ public string ShowStringInputDialog( string title, string labelText ) ｜ public string ShowRenameDialog( string oldName )`
- **可用性条件**：UI 线程；模态
- **副作用**：阻塞 UI
- **探测方式**：人工：返回值语义符合预期
- **对接建议**：不为同步流程引入模态输入；仅人工工具使用。

#### `EBC.UI.WINDOW_HOST` — 自定义窗口承载

- **域 / 类别**：UI / service
- **优先级**：Optional
- **签名**：`public void ShowWindow( Window window, bool isModal = false ) ｜ public List<Window> GetOpenDialogWindows()`
- **可用性条件**：UI 线程；支持模态/非模态
- **副作用**：新增窗口
- **探测方式**：人工：窗口可打开/关闭且不泄漏
- **对接建议**：Rhino 侧面板优先用 Rhino/Eto 窗口；EasyBIM 窗口仅用于宿主内配置页。

#### `EBC.UI.CMDLINE` — 命令行输出/输入

- **域 / 类别**：UI / service
- **优先级**：Required
- **签名**：`public void WriteCmdLine( string title = null, string content = null, string tag = null, bool isHighlight = false ) ｜ public string GetUserInput( string prompt )`
- **可用性条件**：命令行可用；支持高亮样式
- **副作用**：追加命令行文本/阻塞等待输入
- **探测方式**：运行期：命令执行后命令行出现日志行
- **对接建议**：同步进度与统计走 WriteCmdLine（不阻塞），供 MCP/CI 抓取输出作为验证证据。

#### `EBC.UI.PAGE` — 页面区域管理

- **域 / 类别**：UI / mutate
- **优先级**：Optional
- **签名**：`public void InsertPage( EBPage page, PageRegion region = PageRegion.Main ) ｜ public bool ActivatePage( string pageName, PageRegion region = PageRegion.Main ) ｜ public void RemovePage( string pageName, PageRegion region = PageRegion.Main ) ｜ EBCore.EBPage`
- **可用性条件**：UI 已初始化；PageRegion 为 Main/Left/Right
- **副作用**：修改停靠布局
- **探测方式**：人工：页面插入到指定区域
- **对接建议**：用于把 Rhino 视口嵌入宿主侧栏；M0 已用隐藏窗口方式，M4 再评估嵌入。

#### `EBC.UI.SNAP` — 对象捕捉

- **域 / 类别**：UI / mutate
- **优先级**：Required
- **签名**：`public void SetSnapMode( SnapMode mode ) ｜ public SnapMode GetSnapMode()`
- **可用性条件**：任意；SnapMode 可组合
- **副作用**：修改全局捕捉状态（影响用户后续操作）
- **探测方式**：调用断言：设置后 GetSnapMode 一致；退出命令后恢复原值
- **对接建议**：进入拾取前保存原捕捉、结束后恢复；否则污染用户环境（真实可用性问题）。

#### `EBC.UI.SELECTION` — 选择集

- **域 / 类别**：UI / mutate
- **优先级**：Required
- **签名**：`public void ClearSelection() ｜ public List<DbElement> GetSelectedElements() ｜ public void AddToSelection( DbElement element ) ｜ public void AddToSelection( List<DbElement> elements )`
- **可用性条件**：项目已打开
- **副作用**：修改宿主选择集（高亮变化）
- **探测方式**：调用断言：AddToSelection 后 GetSelectedElements 含该图元
- **对接建议**：Rhino 选择与 EasyBIM 选择双向同步是高频需求：以 UniqueId 集合为中介，加防回环标记。

#### `EBC.UI.PICK_POINT` — 点拾取

- **域 / 类别**：UI / service
- **优先级**：Required
- **签名**：`public DbPt PickPoint( string prompt, out string userInput ) ｜ public List<DbPt> PickPoints( string prompt, out string userInput )`
- **可用性条件**：活动视图；out userInput 可为空串（取消）
- **副作用**：进入交互态，可能阻塞
- **探测方式**：人工：Esc 取消返回 null 且不抛异常
- **对接建议**：取消语义必须显式判空，不能当作 (0,0,0)；Rhino 侧 GetPoint 与之语义对齐。

#### `EBC.UI.PICK_LINE_RECT` — 线/矩形拾取

- **域 / 类别**：UI / service
- **优先级**：Optional
- **签名**：`public DbLine PickLine( string prompt, out string userInput ) ｜ public DbRec PickRectangle( string prompt, out string userInput ) ｜ EBAPI.Core.UserInterface.PickRectangleIn3D(System.String,System.String@)`
- **可用性条件**：2D/3D 视图；PickRectangleIn3D 为三维两点矩形
- **副作用**：进入交互态
- **探测方式**：人工：三维矩形返回轴对齐 DbRec
- **对接建议**：Rhino 框选与 EasyBIM 框选语义不同（前者屏幕空间），不强行统一。

#### `EBC.UI.PICK_ELEMENT` — 图元拾取

- **域 / 类别**：UI / service
- **优先级**：Required
- **签名**：`public DbElement SingleSelect( string prompt, out string userInput, out DbPt clickPt, out Db clickDb, ApiElementFilter filter = null, bool ifClear = false, bool ifUseLastSels = false ) ｜ public List<DbElement> BoxSelect( string prompt, out string userInput, ApiElementFilter filter = null, bool ifOnce = false, bool ifClear = false, bool ifUseLastSels = false )`
- **可用性条件**：项目已打开；可带 ApiElementFilter；ifUseLastSels 复用上次选择
- **副作用**：修改选择集
- **探测方式**：调用断言：过滤后仅返回允许类型
- **对接建议**：Rhino 中“选择对象 → 在 EasyBIM 定位”的主通道；返回值可能为 null（取消）。

#### `EBC.UI.PICK_PLANE` — 平面拾取

- **域 / 类别**：UI / service
- **优先级**：Optional
- **签名**：`public TDPlane PickPlane( string prompt )`
- **可用性条件**：三维视图
- **副作用**：进入交互态
- **探测方式**：人工：返回 TDPlane 法线与视图一致
- **对接建议**：Rhino 建模平面与 EasyBIM 工作平面互通的入口；M3 启用。

#### `EBC.UI.DYNAMIC_FUNCTION` — 动态函数

- **域 / 类别**：UI / service
- **优先级**：Optional
- **签名**：`public interface IDynamicFunction ｜ List<DbElement> GetElements( DbPt curPt ) ｜ public DbPt DynamicFunction( IDynamicFunction function, string prompt, out string userInput, DbPt catchPt = null ) ｜ EBAPI.Core.MidFunction2D ｜ EBAPI.Core.MidFunction3D`
- **可用性条件**：需实现 IDynamicFunction；配合临时图元
- **副作用**：进入交互态 + 临时图元
- **探测方式**：人工：动态过程中临时图元随光标刷新
- **对接建议**：Rhino 侧已有实时预览（Conduit），不重复实现；仅当需要宿主内预览时使用。

#### `EBC.UI.CLEAR_TEMP` — 临时图元清理

- **域 / 类别**：UI / mutate
- **优先级**：Required
- **签名**：`public void ClearTempElements()`
- **可用性条件**：任意；用于解决动态函数残留
- **副作用**：清除临时显示
- **探测方式**：调用断言：清理后 View.TempElements 为空
- **对接建议**：所有含临时预览的命令在 finally 中调用；M0 已出现残留问题，此处必须兜底。

#### `EBC.UI.REDRAW` — 视图重绘

- **域 / 类别**：UI / mutate
- **优先级**：Optional
- **签名**：`public void RedrawActiveView( ReDrawType redrawType = ReDrawType.All ) ｜ public void RedrawAllViews( ReDrawType redrawType = ReDrawType.All )`
- **可用性条件**：任意；RedrawAllViews 性能开销大
- **副作用**：强制重绘
- **探测方式**：运行期：写入后画面立即更新，无残影
- **对接建议**：默认不调用（宿主自动重绘）；仅在“写完立即截图/验证”的 CI 路径使用活动视图重绘。

#### `EBC.UI.THREAD_CHILD` — 子线程执行

- **域 / 类别**：UI / service
- **优先级**：Required
- **签名**：`public void RunInChildThread( FuncEvent_obj1 commandAction, Object parameter, bool allowRepeat = false ) ｜ public void RunInChildThread( FuncEvent_void commandAction, bool allowRepeat = false ) ｜ public void RunInChildThread( IExternalCommand externalCommand )`
- **可用性条件**：三种重载：无参委托、单参委托、IExternalCommand；allowRepeat 控制重入
- **副作用**：切换线程上下文
- **探测方式**：运行期：子线程内访问 Document 是否抛异常（待对齐 03）
- **对接建议**：约定：几何计算放子线程，任何 Document 读写回主线程；线程模型未公开，M1 只做单线程调用并留开关。

#### `EBC.UI.THREAD_MAIN` — 主线程调度

- **域 / 类别**：UI / service
- **优先级**：Required
- **签名**：`public void RunInMainThread( Action action ) ｜ public void RunInMainThread( Action<Object> action, Object state )`
- **可用性条件**：任意线程调用；内部走宿主命令调度
- **副作用**：切换到 UI 线程执行
- **探测方式**：调用断言：委托内 Thread.CurrentThread 为 UI 线程
- **对接建议**：Rhino 回调（如 RhinoDoc 事件）切入 EasyBIM 写库必须经此调度；禁止直接跨线程调用 Document。

#### `EBC.UI.VIEW_NAV` — 视图打开/缩放

- **域 / 类别**：UI / mutate
- **优先级**：Optional
- **签名**：`public void OpenView( View view, bool openInActiveView = false ) ｜ public void ZoomView()`
- **可用性条件**：项目已打开；ZoomView 有 4 个重载
- **副作用**：切换活动视图/视口缩放
- **探测方式**：人工：打开视图后 ZoomView(elements) 居中
- **对接建议**：用于“同步后定位到目标构件”的体验闭环；CI 中跳过。

#### `EBC.UI.VIEW3D` — 三维视图交互

- **域 / 类别**：UI / service
- **优先级**：Optional
- **签名**：`EB3D.View3D.GetMousePoint(EB3DDB.TDPlane) ｜ EB3D.View3D.AddEle3D(GuiDB.DbElement,System.String) ｜ EB3D.View3D.GetBitMap(System.Boolean,System.Boolean,System.Boolean,System.Boolean,System.Boolean,System.Int32) ｜ EB3D.View3D.SetCursor(EB3DDB.CursorType,System.Boolean)`
- **可用性条件**：三维视图已打开；GetBitMap 可截图
- **副作用**：交互/截图/写库（AddEle3D 自动事务）
- **探测方式**：运行期：GetBitMap 返回非空位图（可作为回归证据）
- **对接建议**：GetBitMap 是自动化验收的廉价视觉证据，M1 起纳入回归产物。

#### `PLT.UI.REDRAW` — 视口重绘

- **域 / 类别**：UI / mutate
- **优先级**：Required
- **签名**：`RhinoDoc.Views.Redraw() / RedrawViews()`
- **可用性条件**：RhinoDoc 已就绪
- **副作用**：刷新显示
- **探测方式**：运行期：写入后视口立即可见
- **对接建议**：批量写入结束后只重绘一次；命令中间不重绘（性能）。

#### `PLT.UI.MESSAGE` — 消息输出

- **域 / 类别**：UI / service
- **优先级**：Required
- **签名**：`RhinoApp.WriteLine(string, params object[]) / Rhino.UI.Dialogs.ShowMessage(string, string)`
- **可用性条件**：RhinoCore 已启动
- **副作用**：写命令行/弹窗
- **探测方式**：运行期：WriteLine 内容出现在 Rhino 命令行（可脚本抓取）
- **对接建议**：统一用 WriteLine 输出结构化日志行（带 EBC ID），便于 MCP/CI 抓取；弹窗只用于致命错误。

#### `PLT.UI.PICK` — Rhino 交互拾取

- **域 / 类别**：UI / service
- **优先级**：Optional
- **签名**：`Rhino.Input.Custom.GetPoint / GetObject / GetLine；RhinoGet.GetString`
- **可用性条件**：活动视图存在
- **副作用**：进入交互态
- **探测方式**：人工：Esc 取消返回 Cancel
- **对接建议**：交互优先在 EasyBIM 侧完成（用户认知在宿主），Rhino 拾取仅用于“在 Rhino 视口内选对象”。

#### `PLT.UI.TEMP_DISPLAY` — 临时显示

- **域 / 类别**：UI / service
- **优先级**：Optional
- **签名**：`Rhino.Display.DisplayConduit（DrawViewportWires / DrawViewportMeshes）`
- **可用性条件**：RhinoCore 已启动；需 Enabled 管理
- **副作用**：仅显示（不入文档）
- **探测方式**：运行期：预览对象不出现在对象表中
- **对接建议**：同步预览用 Conduit 而非往文档写临时对象，避免污染模型与撤销栈。

#### `PLT.UI.MAIN_THREAD` — UI 线程调度

- **域 / 类别**：UI / service
- **优先级**：Required
- **签名**：`RhinoApp.InvokeOnUiThread(Action)  ※ RhinoCommon，需反射确认目标版本存在`
- **可用性条件**：任意线程；RhinoCore 已启动
- **副作用**：切换线程上下文
- **探测方式**：反射：typeof(RhinoApp).GetMethod("InvokeOnUiThread") 非空 + 委托内线程断言
- **对接建议**：Rhino 文档只能在 UI 线程改写；所有从 EasyBIM 子线程发起的写入必须经此调度。

#### `PLT.UI.VIEWPORT` — 视口/视图

- **域 / 类别**：UI / query
- **优先级**：Optional
- **签名**：`RhinoDoc.Views.ActiveView / RhinoView.ActiveViewport`
- **可用性条件**：RhinoDoc 已就绪
- **副作用**：无
- **探测方式**：运行期：ActiveView 非空且尺寸合理
- **对接建议**：截图与视口操作的目标；隐藏窗口模式下 ActiveView 可能为空，需分支处理。

### 4.8 IO（9 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.IO.EXPORT_PDF` | Required | 导出 PDF |
| `EBC.IO.EXPORT_DWG` | Required | 导出 DWG |
| `EBC.IO.PRINT_STYLE` | Optional | 打印样式与图纸信息 |
| `EBC.IO.FAMILY` | Optional | 族文件加载与放置 |
| `EBC.IO.PROJECT_REF` | Optional | 外部工程/DWG 参照 |
| `PLT.IO.THREEDM` | Required | 3dm 读写 |
| `PLT.IO.IMPORT_DWG` | Optional | DWG 导入 |
| `PLT.IO.MESH_EXPORT` | Optional | 网格/模型导出 |
| `PLT.IO.SCRIPT` | Optional | 脚本通道 |

#### `EBC.IO.EXPORT_PDF` — 导出 PDF

- **域 / 类别**：IO / mutate
- **优先级**：Required
- **签名**：`public string ExportToPdf( PrintMapInfo printMapInfo, DbPt ptLU, DbPt ptRD, string outputPath, PrintData printData, bool isLandscape = true, double margin = 3.2, double printerMargin = 0 ) ｜ public PrintMapInfo CreatePrintMapInfo( View view = null, string mapName = "xxxx" ) ｜ …（共 3 项）`
- **可用性条件**：项目已打开；需先建打印信息；输出路径可写
- **副作用**：写文件 + 可能弹打印设置
- **探测方式**：调用断言：返回路径文件存在且大小 > 0
- **对接建议**：M1 起作为回归产物（与 Rhino 出图对照）；打印样式先传 null 用默认。

#### `EBC.IO.EXPORT_DWG` — 导出 DWG

- **域 / 类别**：IO / mutate
- **优先级**：Required
- **签名**：`public string ExportToDwg( string dwgFilePath, List<View> views, double offsetX = 0, double offsetY = 0, bool exportViewRefAsBlock = false, bool bindDwgReference = false )`
- **可用性条件**：项目已打开；views 列表非空
- **副作用**：写文件（可绑定参照）
- **探测方式**：调用断言：返回路径存在；再用 Rhino 导入校验实体数
- **对接建议**：Rhino 作为“几何二道校验器”：导出的 DWG 回读进 Rhino 比对实体数，是 M0.5 之后的可信验收手段。

#### `EBC.IO.PRINT_STYLE` — 打印样式与图纸信息

- **域 / 类别**：IO / model
- **优先级**：Optional
- **签名**：`public PrintMapInfo CreatePrintMapInfo( View view = null, string mapName = "xxxx" ) ｜ public PrintData LoadPrintData( string filePath = null ) ｜ GuiDB.PrintData ｜ EB3D.PrintMapInfo`
- **可用性条件**：项目已打开；PrintData 可从文件加载
- **副作用**：读文件/生成图纸对象
- **探测方式**：调用断言：CreatePrintMapInfo 返回对象非空
- **对接建议**：打印样式（CTB 类）暂按文件直传，不做语义解析。

#### `EBC.IO.FAMILY` — 族文件加载与放置

- **域 / 类别**：IO / mutate
- **优先级**：Optional
- **签名**：`public Family LoadFamily( string filePath, bool replaceExisting = false ) ｜ public FamilyInstance PlaceFamilyInstance( Family family, DbPt position, string typeName = "", double rotation = 0 ) ｜ …（共 3 项）`
- **可用性条件**：项目已打开；EFB 文件存在；需活动视图
- **副作用**：写文件引用 + 写库
- **探测方式**：调用断言：PlaceFamilyInstance 返回非空且可查属性
- **对接建议**：Rhino Block ↔ EFB 族的桥只在“放置”方向做；不解析族定义内部结构。

#### `EBC.IO.PROJECT_REF` — 外部工程/DWG 参照

- **域 / 类别**：IO / mutate
- **优先级**：Optional
- **签名**：`public bool AttachProject( string projectPath ) ｜ public bool AttachDwgRef( string dwgFilePath ) ｜ public void BindDwgRefData( RefData refData, bool keepPrefix ) ｜ public List<RefData> GetDwgRefData()`
- **可用性条件**：文件存在且未被占用
- **副作用**：写库 + 文件监听
- **探测方式**：调用断言：GetDwgRefData 命中路径
- **对接建议**：参照关系只在 EasyBIM 侧维护；Rhino 通过导出/导入中介，不建立跨程序集引用。

#### `PLT.IO.THREEDM` — 3dm 读写

- **域 / 类别**：IO / mutate
- **优先级**：Required
- **签名**：`Rhino.FileIO.File3dm.Read(string) / Write(string, int)；RhinoDoc.Write3dmFile(string, FileWriteOptions)`
- **可用性条件**：路径可写
- **副作用**：写文件
- **探测方式**：调用断言：写出文件可被再次 Read，对象数一致
- **对接建议**：作为“Rhino 侧快照”产物：每次同步前存一份 3dm，失败可回放。

#### `PLT.IO.IMPORT_DWG` — DWG 导入

- **域 / 类别**：IO / mutate
- **优先级**：Optional
- **签名**：`RhinoDoc.Import(string, string) / FileDwg.Read`
- **可用性条件**：DWG 文件存在；导入器可用
- **副作用**：写文档
- **探测方式**：调用断言：导入后对象数增加
- **对接建议**：与 EasyBIM 的 DWG 参照职责冲突，约定 DWG 只走一侧；此处仅用于“导出结果回读校验”。

#### `PLT.IO.MESH_EXPORT` — 网格/模型导出

- **域 / 类别**：IO / mutate
- **优先级**：Optional
- **签名**：`Rhino.FileIO.FileObj.Write / FileStl.Write / File3dm.Write`
- **可用性条件**：几何存在；路径可写
- **副作用**：写文件
- **探测方式**：调用断言：导出文件大小 > 0 且顶点数可解析
- **对接建议**：M4 评估；当前验收以 3dm 与截图为主。

#### `PLT.IO.SCRIPT` — 脚本通道

- **域 / 类别**：IO / service
- **优先级**：Optional
- **签名**：`RhinoApp.RunScript(string, bool)`
- **可用性条件**：RhinoCore 已启动
- **副作用**：执行任意 Rhino 命令（副作用不可控）
- **探测方式**：运行期：RunScript("_-New") 返回 true
- **对接建议**：只作为集成测试的“外部驱动”手段，不进入产品路径（不可控副作用）。

### 4.9 MCP（6 项）

| ID | 优先级 | 名称 |
| --- | --- | --- |
| `EBC.MCP.SERVER` | Required | MCP 服务端点 |
| `EBC.MCP.TOOL_LIST` | Required | 工具清单 |
| `EBC.MCP.QUERY_ELEMENTS` | Required | 模型查询工具 |
| `EBC.MCP.CURRENT_VIEW` | Optional | 当前视图工具 |
| `EBC.MCP.CONFIG` | Required | 客户端配置 |
| `EBC.MCP.SKILLS` | Optional | 官方技能包 |

#### `EBC.MCP.SERVER` — MCP 服务端点

- **域 / 类别**：MCP / protocol
- **优先级**：Required
- **签名**：`McpFramework.dll：Streamable HTTP + JSON-RPC 2.0，http://localhost:9876/mcp`
- **可用性条件**：宿主已启动且 MCP 开关打开（MCPON）；端口 9876 监听
- **副作用**：启动/停止本地服务
- **探测方式**：运行期：TCP 探测 9876 + initialize 握手
- **对接建议**：M0.5 的自动化验收通道：CI 以 MCP 作为“外部观察者”查询模型，避免把验证逻辑写进被测插件。

#### `EBC.MCP.TOOL_LIST` — 工具清单

- **域 / 类别**：MCP / protocol
- **优先级**：Required
- **签名**：`JSON-RPC list_tools → 80+ 工具 / 22 模块（官方 MCP.md 口径）`
- **可用性条件**：MCP 已连接
- **副作用**：无
- **探测方式**：调用 list_tools，按模块名分组计数并落盘
- **对接建议**：把 list_tools 快照纳入版本回归：工具集合变化即为宿主升级信号。

#### `EBC.MCP.QUERY_ELEMENTS` — 模型查询工具

- **域 / 类别**：MCP / protocol
- **优先级**：Required
- **签名**：`工具 query_elements（参数 schema 未公开，[待确认]）`
- **可用性条件**：MCP 已连接且项目已打开
- **副作用**：无（只读）
- **探测方式**：调用并断言返回数量 ≥ 视图中可见图元数的一部分
- **对接建议**：作为“写入成功”的独立证据源：写入后由 MCP 统计数量/属性，与被测代码的返回值交叉验证。

#### `EBC.MCP.CURRENT_VIEW` — 当前视图工具

- **域 / 类别**：MCP / protocol
- **优先级**：Optional
- **签名**：`工具 get_current_view`
- **可用性条件**：MCP 已连接
- **副作用**：无
- **探测方式**：调用并比对 Document.ActiveView2D.UniqueId
- **对接建议**：用于断言“同步发生在预期视图”，避免误写其他楼层。

#### `EBC.MCP.CONFIG` — 客户端配置

- **域 / 类别**：MCP / model
- **优先级**：Required
- **签名**：`MCPResources\.mcp.json：{"mcpServers":{"local-server":{"url":"http://localhost:9876/mcp","transportType":"streamable-http"}}}`
- **可用性条件**：安装目录存在 MCPResources
- **副作用**：无（客户端配置）
- **探测方式**：静态核对安装目录文件；缺失即判定版本过旧
- **对接建议**：部署脚本只读该文件并复制到 CI 客户端配置，不硬编码 URL。

#### `EBC.MCP.SKILLS` — 官方技能包

- **域 / 类别**：MCP / model
- **优先级**：Optional
- **签名**：`MCPResources\skills\SKILL.md（按 query/draw/edit/select/arch/struct/rebar/hvac/elec/pipe/family/layer/tag/geom/floor/template 分域）`
- **可用性条件**：随宿主版本更新
- **副作用**：无
- **探测方式**：静态核对目录与 SKILL.md 数量
- **对接建议**：仅作参考实现研究（思路可借鉴，代码不可复制）；不作为本仓库运行依赖。

## 5. 公开面全量普查（100% 有结论）

逐类型结论在 `docs/api-surface.csv`（UTF-8，逗号分隔，3272 行数据）：`Assembly, Namespace, Type, FullName, Kind, Methods, Properties, Fields, Events, Members, Domain, Priority, Reason`。

分类规则（脚本按此顺序判定，可复核、可重跑）：

| 序 | 规则 | 结果 |
| --- | --- | --- |
| 1 | 命中「能力条目直接引用的类型」人工分诊表（67 个） | 对应域 + Required |
| 2 | 命中「扩展类型」人工分诊表（29 个：视图/三维视图/样式/矩阵/宿主 UI 辅助等） | 对应域 + Optional |
| 3 | 命名空间为 `GuiMath` | GEOM |
| 4 | 类型名含 `Transaction/TransManager/UndoRedo/TransOperation/ITransRecord` | TXN |
| 5 | 类型名含 `Window/Dlg/Page/Control/ViewModel/Btn/Wpf_/ComboBox/DataGrid/TextBox/Panel/Toolbar/Grid` | UI |
| 6 | 程序集为 `DBARC/DBSTR/DBHVA/DBREB` | ELEM（专业图元库） |
| 7 | 程序集为 `FamilyEditor/FamilyCategory` | ELEM（族） |
| 8 | 程序集为 `EB3D/EB3DCore` | GEOM（渲染/三维核心） |
| 9 | 其余 | ELEM |

按程序集分布：

| 程序集 | 类型数 | Required | Optional | Out-of-scope |
| --- | --- | --- | --- | --- |
| DBARC | 564 | 0 | 0 | 564 |
| DBHVA | 200 | 0 | 0 | 200 |
| DBREB | 142 | 0 | 0 | 142 |
| DBSTR | 565 | 0 | 0 | 565 |
| EB3D | 81 | 2 | 10 | 69 |
| EB3DCore | 116 | 6 | 2 | 108 |
| EBAPI | 22 | 20 | 1 | 1 |
| EBCore | 44 | 2 | 3 | 39 |
| FamilyCategory | 107 | 0 | 0 | 107 |
| FamilyEditor | 399 | 3 | 0 | 396 |
| GuiDB | 1032 | 34 | 11 | 987 |

按域 × 优先级（类型级）：

| 域 | Required | Optional | Out-of-scope | 合计 |
| --- | --- | --- | --- | --- |
| HOST | 5 | 1 | 0 | 6 |
| DOC | 17 | 6 | 0 | 23 |
| ELEM | 9 | 0 | 2736 | 2745 |
| GEOM | 15 | 15 | 178 | 208 |
| PROP | 0 | 0 | 0 | 0 |
| TXN | 5 | 0 | 7 | 12 |
| UI | 11 | 5 | 257 | 273 |
| IO | 5 | 0 | 0 | 5 |
| MCP | 0 | 0 | 0 | 0 |

### 5.1 Out-of-scope 及理由

| 理由码 | 类型数 | 理由 | 重新评估触发条件 |
| --- | --- | --- | --- |
| `OOS-DISCIPLINE` | 1471 | 专业图元库（DBARC/DBSTR/DBHVA/DBREB）。这些类型的语义由专业规则与授权模块决定（钢筋排布、管道连接、墙柱自动处理），接入等于重写专业规则，且与“Rhino 几何 ↔ BIM 数据”主链路无关。 | 需求变成“在 Rhino 里编辑专业构件语义”时 |
| `OOS-FAMILY` | 503 | 族编辑器与族分类（FamilyEditor/FamilyCategory）。族定义内部结构（约束、公式、阵列）不是几何数据，属于族建模器领域。 | 需要生成/编辑 .EFB 族定义时；届时只做“放置”不做“定义” |
| `OOS-GUI` | 86 | 宿主界面内部实现（窗口、对话框、停靠、VM、控件）。本仓库只使用 Ribbon/UserInterface 的公开交互入口，不嵌入宿主内部视图。 | 需要把 Rhino 视口嵌入宿主停靠面板时（M4 评估） |
| `OOS-RENDER` | 166 | EB3D 渲染内部（RenderType、显示配置、颜色窗口等）。渲染管线的输入输出不是本项目承诺的几何数据面。 | 需要与宿主渲染一致的可视化证据时，改用截图 |
| `OOS-GEOM-EXT` | 5 | GMath 中未列入 Required 的算法（约 1100 个方法）。几何计算默认交给 RhinoCommon，只在“必须与宿主结果逐位一致”时才复用 GMath 的具体实现。 | 出现与宿主结果对不上的几何用例时，按用例逐个纳入 |
| `OOS-INTERNAL` | 947 | 宿主内部辅助类型（安装/网络/FTP/进度/加密/测试数据等）。无稳定语义或无公开契约。 | 不评估 |

合计 Out-of-scope **3178** 个类型；均可在 CSV 中按 `Reason` 过滤得到完整清单。

## 6. 文档缺口、特性与条件编译

这一节是“公开面 100%% 有结论”的例外说明：**结论是“公开资料无法确认”**，不是“没有”。

### 6.1 两套文档的实测差异

- **XML 有、CHM 无**：`Document.SafeSet`、`Document.GetElementView`、`Document.GetUnifiedView`、`Document.IsListClosed`、`MidFunction2D/3D`、`UserInterface.PickRectangle3D` 等；这些成员**没有逐成员 HTML 页**，只有 XML 注释。
- **CHM 有、XML 无**（关键缺口，共 13 个成员 + 1 个嵌套类型）：
  - 项目文件：`Document.OpenProject`、`CloseProject`、`SaveProject`、`SaveProjectAs`、`CreateNewProject`；
  - 三维视图：`Document.Create3DViewFrame`；
  - 线型：`CreateLineStyle`、`GetAllLineStyles`、`GetLineStyle`、`GetLineStyleByName`、`ModifyLineStyle`、`DeleteLineStyle`、`IsLineStyleInUse`；
  - 嵌套类型：`Document.LineStyleInfo`（4 个属性）。
  → **只用 XML 做清点会漏掉这 14 项**，这也是本文两源并用的原因。
- **有签名、无类型文档**：`DocumentLineStyleInfo`、`EB3D.Frame`（`Create3DViewFrame` 的返回类型）在 `Docs/xml` 中没有 `T:` 条目，却出现在真实 C# 签名里 → 只能反射确认。
- **生命周期缺项**：XML 只记录 `IExternalApplication.OnStartup/OnProLoad`，而 `AGENTS.md` 明确要求四方法全实现（缺 `OnProClosed` 会 `TypeLoadException`）。公开文档与真实契约不一致，**以 AGENTS.md + 反射为准**。

### 6.2 `[Obsolete]`

在 11 个 XML 与 1763 个 HTML 中检索 `Obsolete`：**0 命中**。结论：

- 公开资料**无法给出**“哪些成员已废弃”的结论；
- 因此本清单**不标注任何成员为废弃**，也不据此降低优先级；
- 探测方式：真机反射 `GetCustomAttributes(typeof(ObsoleteAttribute), false)`，结果回填本文（M1 一次性任务，见待对齐 01）。

### 6.3 条件编译

文档由某一配置（Debug/Release 之一）编译产物生成，`#if` 分支不可见。结论：

- **无法从公开资料判定**任一成员是否受条件编译保护；
- 已知的间接证据：宿主安装目录同时存在 `*.xml`（与实际运行版本一致）与 `*.pdb` 时，可直接以运行期程序集为准；
- 探测方式：对 `EBAPI.dll` 与 `GuiDB.dll` 做 `ildasm`/`ILSpy` 导出，比对 `#if` 保留分支；或直接反射运行期程序集成员集与本文 CS 比对（差异即条件编译或版本漂移）。

### 6.4 类型种类（Kind）的可信度

CHM 只给出 22 个类型页（EBAPI 全部 + `DbElement`），其余 3250 个类型的 class/struct/enum/interface 归属只能由成员结构推定：CSV 中 `Kind` 列带 `?` 后缀（如 `class?`）即为推定值（约 3272 个），`enum`/`interface` 无后缀者为 CHM 实证。

### 6.5 嵌套类型、泛型与接口默认实现

- **嵌套类型**：已覆盖。3272 个类型中含 **144 个嵌套类型**（父路径本身是类型），例如 `EBAPI.Core.UserInterface.PickRectangle3D`、``GuiDB.UndoRedoStack.TransOperation`1``；嵌套关系由 `FullName` 前缀判定，全部落在 CSV 中。
- **泛型类型**：29 个（名称含反引号，如 ``TransOperation`1``、``HashSetComparer`1``），按 XML 成员 ID 原样记录，未做开放泛型展开。
- **接口默认实现（DIM）**：**结论：不适用**。数据源目标框架为 .NET Framework 4.7.2（C# 7.3），语言层面不支持接口默认实现；本仓库为 net48，同样不支持。若宿主未来迁移到 .NET 8 且公开面出现 DIM，`IExternalApplication` 的“四方法必须全实现”约束将失效，需重评本清单 HOST 域。
- **`[Obsolete]`**：见 6.2（公开资料 0 命中，结论为“不可判定”）。
- **条件编译**：见 6.3（不可判定，给出探针）。

## 7. 真机复现（M1 一次性任务）

在装有 EasyBIM 的 Windows 机器上执行以下步骤，用反射结果覆盖本文的推定项（命令以仓库根目录为工作目录）：

```powershell
# 1) 定位安装目录（存在 EBAPI.dll）
$EasyBimHome = $env:EasyBimHome; if (-not $EasyBimHome) { $EasyBimHome = "$env:LOCALAPPDATA\CSWADI EasyBIM" }

# 2) 反射导出公开面（PowerShell + .NET Framework，x64）
$asm = [Reflection.Assembly]::LoadFrom("$EasyBimHome\EBAPI.dll")
$asm.GetExportedTypes() | ForEach-Object {
  $t = $_
  $t.GetMembers("Public,Instance,Static,DeclaredOnly") | ForEach-Object {
    "{0}`t{1}`t{2}`t{3}" -f $t.FullName, $_.MemberType, $_.Name, ($_.GetCustomAttributes([ObsoleteAttribute], $false).Count)
  }
} | Export-Csv -NoTypeInformation -Encoding UTF8 .\api-surface-reflection.csv

# 3) 把结果与 docs/api-surface.csv 比对：类型/成员差集 = 文档缺口或版本漂移
```

对齐判定：反射得到的类型集合 ⊇ 本文 CSV；差异项逐条登记到矩阵文档的待对齐清单。

## 8. 出口自检

- [x] 公开面 100% 有结论：3272 个 public 类型逐条给出域/优先级/理由（CSV），156 条能力条目逐条给出域/类别/可用性/副作用/探测/优先级。
- [x] Required 项逐条给出对接建议（第 4 节，共 92 条）。
- [x] Out-of-scope 写明理由（5.1 节，6 类理由码覆盖 3178 个类型）。
- [x] 未复制 `easybim2rhino` 代码：该仓库无 LICENSE，本文只引用思路；所有签名与结论均取自 `easybim-api`（MIT）与 Rhino.Inside（MIT）。
- [x] 不可确认项全部进入矩阵文档待对齐清单，标注 `[待确认]` + 探针方法。
