# EasyBIM ↔ Rhino API 对接矩阵（M0.5）

> 配套文档：[API 能力清单](api-inventory.md)（ID、签名、可用性、副作用、探测方式）。本文只回答四个问题：**往哪个方向流、由哪一层承载、失败怎么退、什么时候验**。
> 状态：**156 条能力全覆盖，无“待定”行**；唯一未决的是第 5 节的私有 SDK 待对齐项，已逐条给出探针方法。

## 1. 里程碑

| 里程碑 | 内容 | 出口标准 |
| --- | --- | --- |
| M0.5 | 能力清单与对接矩阵（本文 + 清单 + CSV） | 公开面 100% 有结论；Required 逐条有建议；待对齐项有探针 |
| M1 | 只读镜像：宿主探针、项目/视图/图层/图元读取、MCP 验收通道 | Rhino 侧能还原“视图-图层-图元”三级结构，数量与宿主一致（容差 0） |
| M2 | 写入闭环：图元创建/更新/删除 + 事务 + 属性 + 撤销 | 一次操作 = 两侧各一条撤销记录；属性往返一致率 100%（白名单内） |
| M3 | 几何双向：Brep↔Mesh↔Solid、曲线互转、变换与容差 | 固定用例几何误差 ≤ 1e-6 mm（离散类 ≤ 0.01 mm） |
| M4 | IO 与工程化：出图、DWG 回读校验、族放置、CI 回归 | 回归用例全绿且有产物（PDF/DWG/3dm/截图） |

## 2. 承载层

| 承载层 | 职责 | 禁止 |
| --- | --- | --- |
| `Contracts` | 不可变 DTO、ID 类型、错误码、UserText 键常量 | 引用 EBAPI/GuiDB/RhinoCommon |
| `Interop` | EasyBIM 适配器实现（唯一允许 `using EBAPI/GuiDB/EB3D` 的地方） | 承载 UI 与业务流程 |
| `Core` | Rhino 宿主、几何转换、事务编排、日志 | 直接引用宿主 WPF 类型 |
| `Services` | 用例编排（查询/同步/出图）、降级与重试策略 | 直接 new 宿主对象 |
| `Addin` | 生命周期入口、Ribbon、命令、宿主交互 | 长耗时几何计算 |

## 3. 方向与纳管

| 方向 | 含义 |
| --- | --- |
| `EB→RH` | 以 EasyBIM 为真值，单向导入 Rhino |
| `RH→EB` | 以 Rhino 为真值，单向写入 EasyBIM |
| `双向` | 需显式同步指令，**不做自动双向**（回环风险） |
| `EB→外部` | 宿主经 MCP 暴露给外部客户端（不经过 Rhino） |
| `内部` | 仅用于两侧内部一致性（如深拷贝） |
| `—` | 无数据流向（平台能力、不使用项） |

**纳管原则**：同一能力只允许一个方向作为真值源；`双向` 能力必须带“同步方向”显式入参，禁止事件驱动自动回写。

## 4. 矩阵

### 4.1 HOST（14 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.HOST.APP_STARTUP` | EB→RH | Addin | IEbHostAdapter | OnStartup 抛异常 → 整个插件不加载；捕获后写日志并降级为“仅命令可用” | M1 | `TC-EBC.HOST.APP_STARTUP-probe`<br>`TC-EBC.HOST.APP_STARTUP-degrade`<br>`TC-EBC.HOST.APP_STARTUP-consume` |
| `EBC.HOST.PRO_LOAD` | EB→RH | Addin | IEbHostAdapter | 失败仅记日志，保留上一次项目上下文 | M1 | `TC-EBC.HOST.PRO_LOAD-probe`<br>`TC-EBC.HOST.PRO_LOAD-degrade`<br>`TC-EBC.HOST.PRO_LOAD-consume` |
| `EBC.HOST.PRO_CLOSED` | EB→RH | Addin | IEbHostAdapter | 未实现 → 插件整体不加载，无降级空间 | M1 | `TC-EBC.HOST.PRO_CLOSED-probe`<br>`TC-EBC.HOST.PRO_CLOSED-degrade`<br>`TC-EBC.HOST.PRO_CLOSED-consume` |
| `EBC.HOST.SHUTDOWN` | EB→RH | Addin | IEbHostAdapter | 释放超时 → 记录并强杀子进程，避免宿主悬挂 | M1 | `TC-EBC.HOST.SHUTDOWN-probe`<br>`TC-EBC.HOST.SHUTDOWN-degrade`<br>`TC-EBC.HOST.SHUTDOWN-consume` |
| `EBC.HOST.CMD_EXECUTE` | EB→RH | Addin | IEbHostAdapter | 异常 → 捕获并 ShowMessageDialog，返回 Result.Failed | M1 | `TC-EBC.HOST.CMD_EXECUTE-probe`<br>`TC-EBC.HOST.CMD_EXECUTE-degrade`<br>`TC-EBC.HOST.CMD_EXECUTE-consume` |
| `EBC.HOST.CMD_DATA` | EB→RH | Contracts | IEbHostAdapter | 字段为空 → 立即返回失败，不进入业务逻辑 | M1 | `TC-EBC.HOST.CMD_DATA-probe`<br>`TC-EBC.HOST.CMD_DATA-degrade`<br>`TC-EBC.HOST.CMD_DATA-consume` |
| `EBC.HOST.ASM_LOAD` | EB→RH | Addin | IEbHostAdapter | 返回 false → 记录 dll 路径与版本，禁用相关命令 | M1 | `TC-EBC.HOST.ASM_LOAD-probe`<br>`TC-EBC.HOST.ASM_LOAD-degrade`<br>`TC-EBC.HOST.ASM_LOAD-consume` |
| `EBC.HOST.VERSION_PROBE` | EB→RH | Services | IEbHostAdapter | 版本无法解析 → 记录字符串原文，按“未知版本”放行 | M1 | `TC-EBC.HOST.VERSION_PROBE-probe`<br>`TC-EBC.HOST.VERSION_PROBE-degrade`<br>`TC-EBC.HOST.VERSION_PROBE-consume` |
| `EBC.HOST.ERROR_MODEL` | EB→RH | Contracts | IEbHostAdapter | 非 ApiException 的异常一律按未知错误包装 | M2 | `TC-EBC.HOST.ERROR_MODEL-probe`<br>`TC-EBC.HOST.ERROR_MODEL-degrade`<br>`TC-EBC.HOST.ERROR_MODEL-consume` |
| `EBC.HOST.PLUGIN_MANIFEST` | EB→RH | Addin | IEbHostAdapter | 配置缺失 → 插件不加载；脚本演练模式只打印计划 | M1 | `TC-EBC.HOST.PLUGIN_MANIFEST-probe`<br>`TC-EBC.HOST.PLUGIN_MANIFEST-degrade`<br>`TC-EBC.HOST.PLUGIN_MANIFEST-consume` |
| `PLT.HOST.RESOLVER_INIT` | EB→RH | Core | IRhinoHostAdapter | 失败 → 直接报“未找到 Rhino 8”，不尝试降级到 Rhino 7 路径 | M1 | `TC-PLT.HOST.RESOLVER_INIT-probe`<br>`TC-PLT.HOST.RESOLVER_INIT-degrade`<br>`TC-PLT.HOST.RESOLVER_INIT-consume` |
| `PLT.HOST.CORE_START` | EB→RH | Core | IRhinoHostAdapter | 启动失败 → 释放残留句柄并在下次点击重试 | M1 | `TC-PLT.HOST.CORE_START-probe`<br>`TC-PLT.HOST.CORE_START-degrade`<br>`TC-PLT.HOST.CORE_START-consume` |
| `PLT.HOST.CORE_DISPOSE` | RH→EB | Core | IRhinoHostAdapter | 释放超时 → 标记会话失效，禁止再次使用已释放实例 | M1 | `TC-PLT.HOST.CORE_DISPOSE-probe`<br>`TC-PLT.HOST.CORE_DISPOSE-degrade`<br>`TC-PLT.HOST.CORE_DISPOSE-consume` |
| `PLT.HOST.DOC_BIND` | RH→EB | Core | IRhinoDocumentGateway | ActiveDoc 为空 → 引导用户新建文档后重试 | M1 | `TC-PLT.HOST.DOC_BIND-probe`<br>`TC-PLT.HOST.DOC_BIND-degrade`<br>`TC-PLT.HOST.DOC_BIND-consume` |

### 4.2 DOC（36 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.DOC.PROJECT_INFO` | EB→RH | Interop | IEbDocumentGateway | UniqueId 为空 → 退化为 ProPath+Title 组合键并标记低可信 | M1 | `TC-EBC.DOC.PROJECT_INFO-probe`<br>`TC-EBC.DOC.PROJECT_INFO-degrade`<br>`TC-EBC.DOC.PROJECT_INFO-consume` |
| `EBC.DOC.PROJECT_LIFECYCLE` | EB→RH | Services | IEbDocumentGateway | 失败 → 保留当前项目并回滚 UI 状态 | M3 | `TC-EBC.DOC.PROJECT_LIFECYCLE-probe`<br>`TC-EBC.DOC.PROJECT_LIFECYCLE-degrade`<br>`TC-EBC.DOC.PROJECT_LIFECYCLE-consume` |
| `EBC.DOC.VIEW_LIST` | EB→RH | Services | IEbViewService | 返回空 → 记录 ViewFilter 与项目专业，跳过该专业 | M1 | `TC-EBC.DOC.VIEW_LIST-probe`<br>`TC-EBC.DOC.VIEW_LIST-degrade`<br>`TC-EBC.DOC.VIEW_LIST-consume` |
| `EBC.DOC.VIEW_LOOKUP` | EB→RH | Interop | IEbViewService | 未命中 → 返回 null 并记录查询键 | M1 | `TC-EBC.DOC.VIEW_LOOKUP-probe`<br>`TC-EBC.DOC.VIEW_LOOKUP-degrade`<br>`TC-EBC.DOC.VIEW_LOOKUP-consume` |
| `EBC.DOC.VIEW_CREATE_FLOOR` | RH→EB | Interop | IEbViewService | 创建失败 → 复用同名楼层视图，仍失败则跳过该层 | M2 | `TC-EBC.DOC.VIEW_CREATE_FLOOR-probe`<br>`TC-EBC.DOC.VIEW_CREATE_FLOOR-degrade`<br>`TC-EBC.DOC.VIEW_CREATE_FLOOR-consume` |
| `EBC.DOC.VIEW_CREATE_DRAWING` | RH→EB | Interop | IEbViewService | 失败 → 回退到活动二维视图并提示 | M3 | `TC-EBC.DOC.VIEW_CREATE_DRAWING-probe`<br>`TC-EBC.DOC.VIEW_CREATE_DRAWING-degrade`<br>`TC-EBC.DOC.VIEW_CREATE_DRAWING-consume` |
| `EBC.DOC.VIEW_EDIT` | RH→EB | Interop | IEbViewService | 删除失败 → 保留视图并跳过 | M3 | `TC-EBC.DOC.VIEW_EDIT-probe`<br>`TC-EBC.DOC.VIEW_EDIT-degrade`<br>`TC-EBC.DOC.VIEW_EDIT-consume` |
| `EBC.DOC.VIEW_TEMPLATE` | EB→RH | Services | IEbViewService | 样板缺失 → 使用项目默认显示，不阻断出图 | M3 | `TC-EBC.DOC.VIEW_TEMPLATE-probe`<br>`TC-EBC.DOC.VIEW_TEMPLATE-degrade`<br>`TC-EBC.DOC.VIEW_TEMPLATE-consume` |
| `EBC.DOC.VIEW_TPL_RULE` | RH→EB | Interop | IEbViewService | 规则创建失败 → 跳过样式，仅同步几何 | M3 | `TC-EBC.DOC.VIEW_TPL_RULE-probe`<br>`TC-EBC.DOC.VIEW_TPL_RULE-degrade`<br>`TC-EBC.DOC.VIEW_TPL_RULE-consume` |
| `EBC.DOC.VIEW_REF` | EB→RH | Services | IEbViewService | 参照不可用 → 展开为普通图元只读列表 | M3 | `TC-EBC.DOC.VIEW_REF-probe`<br>`TC-EBC.DOC.VIEW_REF-degrade`<br>`TC-EBC.DOC.VIEW_REF-consume` |
| `EBC.DOC.VIEW_BINDING` | EB→RH | Interop | IEbElementGateway | 跨视图 → 按视图分组多次写入，保持原子性 | M2 | `TC-EBC.DOC.VIEW_BINDING-probe`<br>`TC-EBC.DOC.VIEW_BINDING-degrade`<br>`TC-EBC.DOC.VIEW_BINDING-consume` |
| `EBC.DOC.LAYER_LIST` | 双向 | Interop | IEbDocumentGateway | 名称重复 → 以 Id 优先，名称加后缀 | M2 | `TC-EBC.DOC.LAYER_LIST-probe`<br>`TC-EBC.DOC.LAYER_LIST-degrade`<br>`TC-EBC.DOC.LAYER_LIST-consume` |
| `EBC.DOC.LAYER_CRUD` | RH→EB | Interop | IEbDocumentGateway | 重名 → 复用已有图层 Id | M2 | `TC-EBC.DOC.LAYER_CRUD-probe`<br>`TC-EBC.DOC.LAYER_CRUD-degrade`<br>`TC-EBC.DOC.LAYER_CRUD-consume` |
| `EBC.DOC.LAYER_VISIBILITY` | 双向 | Services | IEbDocumentGateway | 隔离不支持 → 退化为隐藏其他图层 | M2 | `TC-EBC.DOC.LAYER_VISIBILITY-probe`<br>`TC-EBC.DOC.LAYER_VISIBILITY-degrade`<br>`TC-EBC.DOC.LAYER_VISIBILITY-consume` |
| `EBC.DOC.STYLE_TEXT` | 双向 | Interop | IEbPropertyMapper | 字体缺失 → 保留样式名并回退系统字体 | M3 | `TC-EBC.DOC.STYLE_TEXT-probe`<br>`TC-EBC.DOC.STYLE_TEXT-degrade`<br>`TC-EBC.DOC.STYLE_TEXT-consume` |
| `EBC.DOC.STYLE_DIM` | — | Interop | IEbPropertyMapper | 不支持 → 忽略标注样式 | M4 | `TC-EBC.DOC.STYLE_DIM-probe`<br>`TC-EBC.DOC.STYLE_DIM-degrade`<br>`TC-EBC.DOC.STYLE_DIM-consume` |
| `EBC.DOC.STYLE_LINE` | 双向 | Interop | IEbPropertyMapper | 线型不可解析 → 使用 ByLayer | M4 | `TC-EBC.DOC.STYLE_LINE-probe`<br>`TC-EBC.DOC.STYLE_LINE-degrade`<br>`TC-EBC.DOC.STYLE_LINE-consume` |
| `EBC.DOC.CURRENT_STYLE` | — | Interop | IEbPropertyMapper | 不适用 → 全部显式指定样式 | M2 | `TC-EBC.DOC.CURRENT_STYLE-probe`<br>`TC-EBC.DOC.CURRENT_STYLE-degrade`<br>`TC-EBC.DOC.CURRENT_STYLE-consume` |
| `EBC.DOC.ELEMENT_TYPES` | EB→RH | Interop | IEbElementGateway | 空 → 记录专业，仅使用 ApiElement 自定义类型 | M2 | `TC-EBC.DOC.ELEMENT_TYPES-probe`<br>`TC-EBC.DOC.ELEMENT_TYPES-degrade`<br>`TC-EBC.DOC.ELEMENT_TYPES-consume` |
| `EBC.DOC.ELEMENT_TYPE_CRUD` | RH→EB | Interop | IEbElementGateway | 类型冲突 → 复用同 UniqueId 并提升 Version | M2 | `TC-EBC.DOC.ELEMENT_TYPE_CRUD-probe`<br>`TC-EBC.DOC.ELEMENT_TYPE_CRUD-degrade`<br>`TC-EBC.DOC.ELEMENT_TYPE_CRUD-consume` |
| `EBC.DOC.ELEMENT_ADD` | RH→EB | Interop | IEbElementGateway | 部分失败 → 记录失败图元 UniqueId，已成功项不回滚 | M2 | `TC-EBC.DOC.ELEMENT_ADD-probe`<br>`TC-EBC.DOC.ELEMENT_ADD-degrade`<br>`TC-EBC.DOC.ELEMENT_ADD-consume` |
| `EBC.DOC.ELEMENT_REMOVE` | RH→EB | Interop | IEbElementGateway | 未命中 → 视为已删除（幂等） | M2 | `TC-EBC.DOC.ELEMENT_REMOVE-probe`<br>`TC-EBC.DOC.ELEMENT_REMOVE-degrade`<br>`TC-EBC.DOC.ELEMENT_REMOVE-consume` |
| `EBC.DOC.ELEMENT_QUERY` | EB→RH | Interop | IEbElementGateway | 超大项目 → 分页/按视图分批拉取并缓存 | M1 | `TC-EBC.DOC.ELEMENT_QUERY-probe`<br>`TC-EBC.DOC.ELEMENT_QUERY-degrade`<br>`TC-EBC.DOC.ELEMENT_QUERY-consume` |
| `EBC.DOC.API_ELEMENTS` | 双向 | Interop | IEbElementGateway | 反序列化失败项 → 保留占位符 ProxyElement 并告警 | M2 | `TC-EBC.DOC.API_ELEMENTS-probe`<br>`TC-EBC.DOC.API_ELEMENTS-degrade`<br>`TC-EBC.DOC.API_ELEMENTS-consume` |
| `EBC.DOC.ELEMENT_TEXT_SET` | 双向 | Interop | IEbPropertyMapper | 多行/富文本 → 跳过写回并记录 | M3 | `TC-EBC.DOC.ELEMENT_TEXT_SET-probe`<br>`TC-EBC.DOC.ELEMENT_TEXT_SET-degrade`<br>`TC-EBC.DOC.ELEMENT_TEXT_SET-consume` |
| `EBC.DOC.ELEMENT_TRANSFORM2D` | RH→EB | Interop | IEbGeometryTranslator | 失败 → 回退“删+建”，UniqueId 变更需登记 | M2 | `TC-EBC.DOC.ELEMENT_TRANSFORM2D-probe`<br>`TC-EBC.DOC.ELEMENT_TRANSFORM2D-degrade`<br>`TC-EBC.DOC.ELEMENT_TRANSFORM2D-consume` |
| `EBC.DOC.ELEMENT_TRANSFORM3D` | RH→EB | Interop | IEbGeometryTranslator | 不支持 → 仅移动，旋转/镜像降级为提示 | M3 | `TC-EBC.DOC.ELEMENT_TRANSFORM3D-probe`<br>`TC-EBC.DOC.ELEMENT_TRANSFORM3D-degrade`<br>`TC-EBC.DOC.ELEMENT_TRANSFORM3D-consume` |
| `EBC.DOC.ELEMENT_TRANSFORM_DYN` | RH→EB | Services | IEbUiInteraction | 无交互环境 → 直接报不支持 | M4 | `TC-EBC.DOC.ELEMENT_TRANSFORM_DYN-probe`<br>`TC-EBC.DOC.ELEMENT_TRANSFORM_DYN-degrade`<br>`TC-EBC.DOC.ELEMENT_TRANSFORM_DYN-consume` |
| `EBC.DOC.ELEMENT_PROPS` | EB→RH | Interop | IEbPropertyMapper | 键缺失 → 以自定义 UserText 兜底 | M2 | `TC-EBC.DOC.ELEMENT_PROPS-probe`<br>`TC-EBC.DOC.ELEMENT_PROPS-degrade`<br>`TC-EBC.DOC.ELEMENT_PROPS-consume` |
| `EBC.DOC.REF_EB` | EB→RH | Services | IEbDocumentGateway | 参照丢失 → 跳过并在报告标注 | M3 | `TC-EBC.DOC.REF_EB-probe`<br>`TC-EBC.DOC.REF_EB-degrade`<br>`TC-EBC.DOC.REF_EB-consume` |
| `EBC.DOC.REF_DWG` | EB→RH | Services | IEbIoTarget | DWG 缺失 → 保留参照记录但标记断链 | M4 | `TC-EBC.DOC.REF_DWG-probe`<br>`TC-EBC.DOC.REF_DWG-degrade`<br>`TC-EBC.DOC.REF_DWG-consume` |
| `EBC.DOC.SAFE_SET` | RH→EB | Interop | IEbTransactionScope | 异常 → 返回失败并保留原值 | M2 | `TC-EBC.DOC.SAFE_SET-probe`<br>`TC-EBC.DOC.SAFE_SET-degrade`<br>`TC-EBC.DOC.SAFE_SET-consume` |
| `PLT.DOC.OBJECT_TABLE` | 双向 | Core | IRhinoDocumentGateway | FindId 失败（对象已删）→ 触发映射清理 | M2 | `TC-PLT.DOC.OBJECT_TABLE-probe`<br>`TC-PLT.DOC.OBJECT_TABLE-degrade`<br>`TC-PLT.DOC.OBJECT_TABLE-consume` |
| `PLT.DOC.LAYER_TABLE` | 双向 | Core | IRhinoDocumentGateway | 重名 → 复用已有图层并记录映射冲突 | M2 | `TC-PLT.DOC.LAYER_TABLE-probe`<br>`TC-PLT.DOC.LAYER_TABLE-degrade`<br>`TC-PLT.DOC.LAYER_TABLE-consume` |
| `PLT.DOC.USER_TEXT` | 双向 | Core | IRhinoDocumentGateway | 写入失败 → 内存映射并标记“不可持久化” | M2 | `TC-PLT.DOC.USER_TEXT-probe`<br>`TC-PLT.DOC.USER_TEXT-degrade`<br>`TC-PLT.DOC.USER_TEXT-consume` |
| `PLT.DOC.GROUP` | 双向 | Core | IRhinoDocumentGateway | 不使用 → 以普通对象 + UserText 表达 | M3 | `TC-PLT.DOC.GROUP-probe`<br>`TC-PLT.DOC.GROUP-degrade`<br>`TC-PLT.DOC.GROUP-consume` |

### 4.3 ELEM（19 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.ELEM.CUSTOM_ELEMENT` | RH→EB | Interop | IEbElementGateway | 反序列化失败 → 降级 ProxyElement 占位并保留原始二进制 | M2 | `TC-EBC.ELEM.CUSTOM_ELEMENT-probe`<br>`TC-EBC.ELEM.CUSTOM_ELEMENT-degrade`<br>`TC-EBC.ELEM.CUSTOM_ELEMENT-consume` |
| `EBC.ELEM.CUSTOM_TYPE` | RH→EB | Interop | IEbElementGateway | 类型缺失 → 实例降级占位符并只读 | M2 | `TC-EBC.ELEM.CUSTOM_TYPE-probe`<br>`TC-EBC.ELEM.CUSTOM_TYPE-degrade`<br>`TC-EBC.ELEM.CUSTOM_TYPE-consume` |
| `EBC.ELEM.CUSTOM_PARAM` | 双向 | Interop | IEbPropertyMapper | 参数缺失 → 以默认值重建 | M3 | `TC-EBC.ELEM.CUSTOM_PARAM-probe`<br>`TC-EBC.ELEM.CUSTOM_PARAM-degrade`<br>`TC-EBC.ELEM.CUSTOM_PARAM-consume` |
| `EBC.ELEM.CUSTOM_VERSION` | 双向 | Contracts | IEbElementGateway | 版本高于程序集 → 只读占位符，不允许写回 | M2 | `TC-EBC.ELEM.CUSTOM_VERSION-probe`<br>`TC-EBC.ELEM.CUSTOM_VERSION-degrade`<br>`TC-EBC.ELEM.CUSTOM_VERSION-consume` |
| `EBC.ELEM.CUSTOM_SERIALIZE` | 双向 | Interop | IEbElementGateway | 读取异常 → 停止该图元读取，保留剩余流位置不可恢复（须整项目重载） | M2 | `TC-EBC.ELEM.CUSTOM_SERIALIZE-probe`<br>`TC-EBC.ELEM.CUSTOM_SERIALIZE-degrade`<br>`TC-EBC.ELEM.CUSTOM_SERIALIZE-consume` |
| `EBC.ELEM.CUSTOM_COPY` | 内部 | Interop | IEbElementGateway | EleCopy 失败 → 放弃复制并记录 | M2 | `TC-EBC.ELEM.CUSTOM_COPY-probe`<br>`TC-EBC.ELEM.CUSTOM_COPY-degrade`<br>`TC-EBC.ELEM.CUSTOM_COPY-consume` |
| `EBC.ELEM.PROXY_STATE` | EB→RH | Interop | IEbElementGateway | 占位符 → 只导入包围盒/锚点，标注“未解析” | M1 | `TC-EBC.ELEM.PROXY_STATE-probe`<br>`TC-EBC.ELEM.PROXY_STATE-degrade`<br>`TC-EBC.ELEM.PROXY_STATE-consume` |
| `EBC.ELEM.ELE_IDENTITY` | 双向 | Interop | IEbElementGateway | UniqueId 缺失 → 使用 (视图,ClassName,控制点哈希) 弱匹配并标记 | M1 | `TC-EBC.ELEM.ELE_IDENTITY-probe`<br>`TC-EBC.ELEM.ELE_IDENTITY-degrade`<br>`TC-EBC.ELEM.ELE_IDENTITY-consume` |
| `EBC.ELEM.ELE_GEOM_REFS` | EB→RH | Interop | IEbGeometryTranslator | 无控制点 → 退化为 EleArea 轮廓近似 | M3 | `TC-EBC.ELEM.ELE_GEOM_REFS-probe`<br>`TC-EBC.ELEM.ELE_GEOM_REFS-degrade`<br>`TC-EBC.ELEM.ELE_GEOM_REFS-consume` |
| `EBC.ELEM.ELE_RECALC` | RH→EB | Interop | IEbElementGateway | 重算异常 → 保留旧几何并标记该图元需重建 | M2 | `TC-EBC.ELEM.ELE_RECALC-probe`<br>`TC-EBC.ELEM.ELE_RECALC-degrade`<br>`TC-EBC.ELEM.ELE_RECALC-consume` |
| `EBC.ELEM.ELE_VISIBILITY` | RH→EB | Interop | IEbPropertyMapper | 未知 → 保持默认并记录 | M2 | `TC-EBC.ELEM.ELE_VISIBILITY-probe`<br>`TC-EBC.ELEM.ELE_VISIBILITY-degrade`<br>`TC-EBC.ELEM.ELE_VISIBILITY-consume` |
| `EBC.ELEM.ELE_STYLE` | 双向 | Interop | IEbPropertyMapper | 真彩色 → 取最近索引色 + 告警 | M3 | `TC-EBC.ELEM.ELE_STYLE-probe`<br>`TC-EBC.ELEM.ELE_STYLE-degrade`<br>`TC-EBC.ELEM.ELE_STYLE-consume` |
| `EBC.ELEM.ELE_TRANSFORM_SELF` | RH→EB | Interop | IEbGeometryTranslator | 不使用 → 走 Document 级变换 | M3 | `TC-EBC.ELEM.ELE_TRANSFORM_SELF-probe`<br>`TC-EBC.ELEM.ELE_TRANSFORM_SELF-degrade`<br>`TC-EBC.ELEM.ELE_TRANSFORM_SELF-consume` |
| `EBC.ELEM.ELE_FILTER` | RH→EB | Interop | IEbElementGateway | 类型不可解析 → 不过滤（全放开）并提示 | M2 | `TC-EBC.ELEM.ELE_FILTER-probe`<br>`TC-EBC.ELEM.ELE_FILTER-degrade`<br>`TC-EBC.ELEM.ELE_FILTER-consume` |
| `EBC.ELEM.ELEMENT_TYPE_DEF` | EB→RH | Interop | IEbElementGateway | 类型不匹配 → 按实例导入并标注 | M3 | `TC-EBC.ELEM.ELEMENT_TYPE_DEF-probe`<br>`TC-EBC.ELEM.ELEMENT_TYPE_DEF-degrade`<br>`TC-EBC.ELEM.ELEMENT_TYPE_DEF-consume` |
| `EBC.ELEM.DISCIPLINE_ELEM` | — | — | — | 不接入 → 仅通过 DbElement 基类只读访问 | — | `TC-EBC.ELEM.DISCIPLINE_ELEM-probe`<br>`TC-EBC.ELEM.DISCIPLINE_ELEM-degrade`<br>`TC-EBC.ELEM.DISCIPLINE_ELEM-consume` |
| `PLT.ELEM.OBJ_REPLACE` | EB→RH | Core | IEbElementImportSink | Replace 失败 → 删除+新建并更新映射表 | M2 | `TC-PLT.ELEM.OBJ_REPLACE-probe`<br>`TC-PLT.ELEM.OBJ_REPLACE-degrade`<br>`TC-PLT.ELEM.OBJ_REPLACE-consume` |
| `PLT.ELEM.OBJ_DELETE` | EB→RH | Core | IEbElementImportSink | 删除失败 → 移入“已失效”图层并标记 | M2 | `TC-PLT.ELEM.OBJ_DELETE-probe`<br>`TC-PLT.ELEM.OBJ_DELETE-degrade`<br>`TC-PLT.ELEM.OBJ_DELETE-consume` |
| `PLT.ELEM.OBJ_ATTR` | 双向 | Core | IEbElementImportSink | 无法映射 → 用 ByLayer | M3 | `TC-PLT.ELEM.OBJ_ATTR-probe`<br>`TC-PLT.ELEM.OBJ_ATTR-degrade`<br>`TC-PLT.ELEM.OBJ_ATTR-consume` |

### 4.4 GEOM（28 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.GEOM.POINT` | 双向 | Interop | IEbGeometryTranslator | 精度超限 → 按 1e-6 mm 截断并记录 | M3 | `TC-EBC.GEOM.POINT-probe`<br>`TC-EBC.GEOM.POINT-degrade`<br>`TC-EBC.GEOM.POINT-consume` |
| `EBC.GEOM.POINT_META` | 双向 | Interop | IEbGeometryTranslator | 未知 PtType → 按普通点(0)处理并告警 | M3 | `TC-EBC.GEOM.POINT_META-probe`<br>`TC-EBC.GEOM.POINT_META-degrade`<br>`TC-EBC.GEOM.POINT_META-consume` |
| `EBC.GEOM.VECTOR_OPS` | — | Interop | IEbGeometryTranslator | 不适用 → 用 RhinoCommon 计算 | M3 | `TC-EBC.GEOM.VECTOR_OPS-probe`<br>`TC-EBC.GEOM.VECTOR_OPS-degrade`<br>`TC-EBC.GEOM.VECTOR_OPS-consume` |
| `EBC.GEOM.TRANSFORM_POINT` | — | Interop | IEbGeometryTranslator | 不使用 → 用 Rhino Transform | M3 | `TC-EBC.GEOM.TRANSFORM_POINT-probe`<br>`TC-EBC.GEOM.TRANSFORM_POINT-degrade`<br>`TC-EBC.GEOM.TRANSFORM_POINT-consume` |
| `EBC.GEOM.LINE` | 双向 | Interop | IEbGeometryTranslator | NURBS/椭圆弧 → 离散为多段弧段 | M3 | `TC-EBC.GEOM.LINE-probe`<br>`TC-EBC.GEOM.LINE-degrade`<br>`TC-EBC.GEOM.LINE-consume` |
| `EBC.GEOM.LINE_CTOR` | 双向 | Interop | IEbGeometryTranslator | 三点共线 → 退化为直线段 | M3 | `TC-EBC.GEOM.LINE_CTOR-probe`<br>`TC-EBC.GEOM.LINE_CTOR-degrade`<br>`TC-EBC.GEOM.LINE_CTOR-consume` |
| `EBC.GEOM.RECT` | 双向 | Interop | IEbGeometryTranslator | 三维包围盒 → 取 XY 投影 | M3 | `TC-EBC.GEOM.RECT-probe`<br>`TC-EBC.GEOM.RECT-degrade`<br>`TC-EBC.GEOM.RECT-consume` |
| `EBC.GEOM.CIRCLE_TEXT_HATCH` | 双向 | Interop | IEbGeometryTranslator | 填充 → 仅导入边界线 | M3 | `TC-EBC.GEOM.CIRCLE_TEXT_HATCH-probe`<br>`TC-EBC.GEOM.CIRCLE_TEXT_HATCH-degrade`<br>`TC-EBC.GEOM.CIRCLE_TEXT_HATCH-consume` |
| `EBC.GEOM.GMATH_BASE` | — | Interop | IEbGeometryTranslator | 异常 → 回退 RhinoCommon 并记录差异 | M3 | `TC-EBC.GEOM.GMATH_BASE-probe`<br>`TC-EBC.GEOM.GMATH_BASE-degrade`<br>`TC-EBC.GEOM.GMATH_BASE-consume` |
| `EBC.GEOM.GMATH_CROSS` | — | Interop | IEbGeometryTranslator | 无交点 → 返回空集而非异常 | M3 | `TC-EBC.GEOM.GMATH_CROSS-probe`<br>`TC-EBC.GEOM.GMATH_CROSS-degrade`<br>`TC-EBC.GEOM.GMATH_CROSS-consume` |
| `EBC.GEOM.GMATH_OFFSET` | — | Interop | IEbGeometryTranslator | 自交 → 放弃该段并记录 | M4 | `TC-EBC.GEOM.GMATH_OFFSET-probe`<br>`TC-EBC.GEOM.GMATH_OFFSET-degrade`<br>`TC-EBC.GEOM.GMATH_OFFSET-consume` |
| `EBC.GEOM.GMATH_REGION` | — | Interop | IEbGeometryTranslator | 非闭合 → 自动闭合后计算并标注 | M4 | `TC-EBC.GEOM.GMATH_REGION-probe`<br>`TC-EBC.GEOM.GMATH_REGION-degrade`<br>`TC-EBC.GEOM.GMATH_REGION-consume` |
| `EBC.GEOM.GMATH_MATRIX` | — | Interop | IEbGeometryTranslator | 不一致 → 以 Rhino 结果为准 | M3 | `TC-EBC.GEOM.GMATH_MATRIX-probe`<br>`TC-EBC.GEOM.GMATH_MATRIX-degrade`<br>`TC-EBC.GEOM.GMATH_MATRIX-consume` |
| `EBC.GEOM.SOLID_BASE` | 双向 | Interop | IEbGeometryTranslator | Brep → Mesh → Solid，保留原 Brep 供回读 | M3 | `TC-EBC.GEOM.SOLID_BASE-probe`<br>`TC-EBC.GEOM.SOLID_BASE-degrade`<br>`TC-EBC.GEOM.SOLID_BASE-consume` |
| `EBC.GEOM.SOLID_CTOR` | RH→EB | Interop | IEbGeometryTranslator | 无法构造 → 退化为多面体 Solid(List<TDFace>) | M3 | `TC-EBC.GEOM.SOLID_CTOR-probe`<br>`TC-EBC.GEOM.SOLID_CTOR-degrade`<br>`TC-EBC.GEOM.SOLID_CTOR-consume` |
| `EBC.GEOM.SOLID_MESH` | 双向 | Interop | IEbGeometryTranslator | 索引越界 → 丢弃该面并整块重建 | M3 | `TC-EBC.GEOM.SOLID_MESH-probe`<br>`TC-EBC.GEOM.SOLID_MESH-degrade`<br>`TC-EBC.GEOM.SOLID_MESH-consume` |
| `EBC.GEOM.FACE` | 双向 | Interop | IEbGeometryTranslator | 自交/多壳 → 拆分为多面或跳过 | M3 | `TC-EBC.GEOM.FACE-probe`<br>`TC-EBC.GEOM.FACE-degrade`<br>`TC-EBC.GEOM.FACE-consume` |
| `EBC.GEOM.PLANE` | 双向 | Interop | IEbGeometryTranslator | 法线反向 → 翻转 yDir 并记录 | M3 | `TC-EBC.GEOM.PLANE-probe`<br>`TC-EBC.GEOM.PLANE-degrade`<br>`TC-EBC.GEOM.PLANE-consume` |
| `EBC.GEOM.MATRIX3` | — | Interop | IEbGeometryTranslator | 奇异矩阵 → 放弃变换 | M3 | `TC-EBC.GEOM.MATRIX3-probe`<br>`TC-EBC.GEOM.MATRIX3-degrade`<br>`TC-EBC.GEOM.MATRIX3-consume` |
| `EBC.GEOM.DRAW_TEMP` | RH→EB | Services | IEbUiInteraction | 不支持 → 仅在 Rhino 视口预览 | M4 | `TC-EBC.GEOM.DRAW_TEMP-probe`<br>`TC-EBC.GEOM.DRAW_TEMP-degrade`<br>`TC-EBC.GEOM.DRAW_TEMP-consume` |
| `EBC.GEOM.BOOL` | RH→EB | Interop | IEbGeometryTranslator | 布尔失败 → 保留未合并实体 | M4 | `TC-EBC.GEOM.BOOL-probe`<br>`TC-EBC.GEOM.BOOL-degrade`<br>`TC-EBC.GEOM.BOOL-consume` |
| `PLT.GEOM.BREP_MESH` | RH→EB | Core | IRhinoGeometryTranslator | 网格化失败 → 退回 Brep 包围盒占位并标注 | M3 | `TC-PLT.GEOM.BREP_MESH-probe`<br>`TC-PLT.GEOM.BREP_MESH-degrade`<br>`TC-PLT.GEOM.BREP_MESH-consume` |
| `PLT.GEOM.TRANSFORM` | 双向 | Core | IRhinoGeometryTranslator | 不可逆变换 → 保留原始几何副本 | M3 | `TC-PLT.GEOM.TRANSFORM-probe`<br>`TC-PLT.GEOM.TRANSFORM-degrade`<br>`TC-PLT.GEOM.TRANSFORM-consume` |
| `PLT.GEOM.BBOX` | 双向 | Core | IRhinoGeometryTranslator | 退化几何 → 返回 Empty 并跳过 | M3 | `TC-PLT.GEOM.BBOX-probe`<br>`TC-PLT.GEOM.BBOX-degrade`<br>`TC-PLT.GEOM.BBOX-consume` |
| `PLT.GEOM.CURVE_CONVERT` | 双向 | Core | IRhinoGeometryTranslator | 无法表示 → 离散为折线并标记精度等级 | M3 | `TC-PLT.GEOM.CURVE_CONVERT-probe`<br>`TC-PLT.GEOM.CURVE_CONVERT-degrade`<br>`TC-PLT.GEOM.CURVE_CONVERT-consume` |
| `PLT.GEOM.MESH_CLEAN` | RH→EB | Core | IRhinoGeometryTranslator | 清理失败 → 放弃该网格并记录 | M3 | `TC-PLT.GEOM.MESH_CLEAN-probe`<br>`TC-PLT.GEOM.MESH_CLEAN-degrade`<br>`TC-PLT.GEOM.MESH_CLEAN-consume` |
| `PLT.GEOM.TOLERANCE` | — | Core | IRhinoGeometryTranslator | 容差不可读 → 使用 0.001 mm 常量并告警 | M3 | `TC-PLT.GEOM.TOLERANCE-probe`<br>`TC-PLT.GEOM.TOLERANCE-degrade`<br>`TC-PLT.GEOM.TOLERANCE-consume` |
| `PLT.GEOM.SOLID_JOIN` | RH→EB | Core | IRhinoGeometryTranslator | 布尔失败 → 保留未合并实体 | M4 | `TC-PLT.GEOM.SOLID_JOIN-probe`<br>`TC-PLT.GEOM.SOLID_JOIN-degrade`<br>`TC-PLT.GEOM.SOLID_JOIN-consume` |

### 4.5 PROP（6 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.PROP.CUSTOM_PARAM` | 双向 | Interop | IEbPropertyMapper | 键冲突 → 加前缀 `rhino_` 并保留原值 | M2 | `TC-EBC.PROP.CUSTOM_PARAM-probe`<br>`TC-EBC.PROP.CUSTOM_PARAM-degrade`<br>`TC-EBC.PROP.CUSTOM_PARAM-consume` |
| `EBC.PROP.DYNAMIC_PROPERTIES` | EB→RH | Interop | IEbPropertyMapper | 不可枚举 → 跳过并记录 | M3 | `TC-EBC.PROP.DYNAMIC_PROPERTIES-probe`<br>`TC-EBC.PROP.DYNAMIC_PROPERTIES-degrade`<br>`TC-EBC.PROP.DYNAMIC_PROPERTIES-consume` |
| `EBC.PROP.USER_TEXT_MAP` | 双向 | Services | IEbPropertyMapper | 写 UserText 失败 → 仅内存映射，标记不可持续 | M2 | `TC-EBC.PROP.USER_TEXT_MAP-probe`<br>`TC-EBC.PROP.USER_TEXT_MAP-degrade`<br>`TC-EBC.PROP.USER_TEXT_MAP-consume` |
| `EBC.PROP.UNITS_BASELINE` | 双向 | Contracts | IEbGeometryTranslator | 单位不一致 → 拒绝同步并提示，不静默换算 | M1 | `TC-EBC.PROP.UNITS_BASELINE-probe`<br>`TC-EBC.PROP.UNITS_BASELINE-degrade`<br>`TC-EBC.PROP.UNITS_BASELINE-consume` |
| `EBC.PROP.EDIT_RIGHT` | EB→RH | Interop | IEbPropertyMapper | 无权限 → 只读镜像并标注 | M2 | `TC-EBC.PROP.EDIT_RIGHT-probe`<br>`TC-EBC.PROP.EDIT_RIGHT-degrade`<br>`TC-EBC.PROP.EDIT_RIGHT-consume` |
| `EBC.PROP.GRID_REFRESH` | — | Addin | IEbUiInteraction | 调用失败 → 提示用户手动重选图元 | M2 | `TC-EBC.PROP.GRID_REFRESH-probe`<br>`TC-EBC.PROP.GRID_REFRESH-degrade`<br>`TC-EBC.PROP.GRID_REFRESH-consume` |

### 4.6 TXN（9 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.TXN.SCOPE` | — | Core | IEbTransactionScope | 无事务写入 → 拆分为单步最小事务并告警 | M2 | `TC-EBC.TXN.SCOPE-probe`<br>`TC-EBC.TXN.SCOPE-degrade`<br>`TC-EBC.TXN.SCOPE-consume` |
| `EBC.TXN.PUSH` | — | Core | IEbTransactionScope | Push 失败 → 终止本次写入并回滚到事务起点 | M2 | `TC-EBC.TXN.PUSH-probe`<br>`TC-EBC.TXN.PUSH-degrade`<br>`TC-EBC.TXN.PUSH-consume` |
| `EBC.TXN.UNDO_REDO` | RH→EB | Core | IEbTransactionScope | 撤销失败 → 用快照重建并记录 | M2 | `TC-EBC.TXN.UNDO_REDO-probe`<br>`TC-EBC.TXN.UNDO_REDO-degrade`<br>`TC-EBC.TXN.UNDO_REDO-consume` |
| `EBC.TXN.STACK_QUERY` | EB→RH | Services | IEbTransactionScope | 不可用 → 以日志代替 | M3 | `TC-EBC.TXN.STACK_QUERY-probe`<br>`TC-EBC.TXN.STACK_QUERY-degrade`<br>`TC-EBC.TXN.STACK_QUERY-consume` |
| `EBC.TXN.ACTIVATE_TYPE` | — | Interop | IEbElementGateway | 无法判定 → 用 Act2D3D（正确但慢） | M2 | `TC-EBC.TXN.ACTIVATE_TYPE-probe`<br>`TC-EBC.TXN.ACTIVATE_TYPE-degrade`<br>`TC-EBC.TXN.ACTIVATE_TYPE-consume` |
| `EBC.TXN.RECORD` | — | Core | IEbTransactionScope | 不使用 → 只用内置记录 | M4 | `TC-EBC.TXN.RECORD-probe`<br>`TC-EBC.TXN.RECORD-degrade`<br>`TC-EBC.TXN.RECORD-consume` |
| `EBC.TXN.CLEAR` | — | Core | IEbTransactionScope | 不适用 → 不调用 | M4 | `TC-EBC.TXN.CLEAR-probe`<br>`TC-EBC.TXN.CLEAR-degrade`<br>`TC-EBC.TXN.CLEAR-consume` |
| `PLT.TXN.UNDO_RECORD` | RH→EB | Core | IRhinoTransactionScope | 记录失败 → 继续但提示“Rhino 侧不可撤销” | M2 | `TC-PLT.TXN.UNDO_RECORD-probe`<br>`TC-PLT.TXN.UNDO_RECORD-degrade`<br>`TC-PLT.TXN.UNDO_RECORD-consume` |
| `PLT.TXN.DOC_EVENT` | RH→EB | Core | IRhinoTransactionScope | 事件异常 → 注销订阅并转为手动同步 | M3 | `TC-PLT.TXN.DOC_EVENT-probe`<br>`TC-PLT.TXN.DOC_EVENT-degrade`<br>`TC-PLT.TXN.DOC_EVENT-consume` |

### 4.7 UI（29 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.UI.RIBBON_TAB` | — | Addin | IEbRibbonHost | 创建失败 → 仅保留命令（命令行/命令窗触发） | M1 | `TC-EBC.UI.RIBBON_TAB-probe`<br>`TC-EBC.UI.RIBBON_TAB-degrade`<br>`TC-EBC.UI.RIBBON_TAB-consume` |
| `EBC.UI.RIBBON_GROUP` | — | Addin | IEbRibbonHost | 失败 → 合并到单一“其它”分组 | M1 | `TC-EBC.UI.RIBBON_GROUP-probe`<br>`TC-EBC.UI.RIBBON_GROUP-degrade`<br>`TC-EBC.UI.RIBBON_GROUP-consume` |
| `EBC.UI.RIBBON_BUTTON` | — | Addin | IEbRibbonHost | 图标缺失 → 用默认图标继续注册 | M1 | `TC-EBC.UI.RIBBON_BUTTON-probe`<br>`TC-EBC.UI.RIBBON_BUTTON-degrade`<br>`TC-EBC.UI.RIBBON_BUTTON-consume` |
| `EBC.UI.RIBBON_SPLIT` | — | Addin | IEbRibbonHost | 失败 → 退化为单按钮 | M3 | `TC-EBC.UI.RIBBON_SPLIT-probe`<br>`TC-EBC.UI.RIBBON_SPLIT-degrade`<br>`TC-EBC.UI.RIBBON_SPLIT-consume` |
| `EBC.UI.RIBBON_SHORTCUT` | — | Addin | IEbRibbonHost | 冲突 → 跳过注册 | M4 | `TC-EBC.UI.RIBBON_SHORTCUT-probe`<br>`TC-EBC.UI.RIBBON_SHORTCUT-degrade`<br>`TC-EBC.UI.RIBBON_SHORTCUT-consume` |
| `EBC.UI.MSG_DIALOG` | — | Addin | IEbUiInteraction | 无 UI（CI）→ 改为日志输出 | M1 | `TC-EBC.UI.MSG_DIALOG-probe`<br>`TC-EBC.UI.MSG_DIALOG-degrade`<br>`TC-EBC.UI.MSG_DIALOG-consume` |
| `EBC.UI.DIALOGS` | — | Addin | IEbUiInteraction | CI 环境 → 直接返回默认值 | M4 | `TC-EBC.UI.DIALOGS-probe`<br>`TC-EBC.UI.DIALOGS-degrade`<br>`TC-EBC.UI.DIALOGS-consume` |
| `EBC.UI.WINDOW_HOST` | — | Addin | IEbUiInteraction | 失败 → 改为命令行参数 | M3 | `TC-EBC.UI.WINDOW_HOST-probe`<br>`TC-EBC.UI.WINDOW_HOST-degrade`<br>`TC-EBC.UI.WINDOW_HOST-consume` |
| `EBC.UI.CMDLINE` | — | Addin | IEbUiInteraction | 命令行为空 → 退回日志文件 | M1 | `TC-EBC.UI.CMDLINE-probe`<br>`TC-EBC.UI.CMDLINE-degrade`<br>`TC-EBC.UI.CMDLINE-consume` |
| `EBC.UI.PAGE` | — | Addin | IEbRibbonHost | 失败 → 独立窗口显示 | M4 | `TC-EBC.UI.PAGE-probe`<br>`TC-EBC.UI.PAGE-degrade`<br>`TC-EBC.UI.PAGE-consume` |
| `EBC.UI.SNAP` | RH→EB | Addin | IEbUiInteraction | 设置失败 → 继续拾取但提示精度风险 | M2 | `TC-EBC.UI.SNAP-probe`<br>`TC-EBC.UI.SNAP-degrade`<br>`TC-EBC.UI.SNAP-consume` |
| `EBC.UI.SELECTION` | 双向 | Services | IEbUiInteraction | 同步失败 → 只保留一侧选择 | M2 | `TC-EBC.UI.SELECTION-probe`<br>`TC-EBC.UI.SELECTION-degrade`<br>`TC-EBC.UI.SELECTION-consume` |
| `EBC.UI.PICK_POINT` | — | Addin | IEbUiInteraction | CI 环境 → 返回预设点 | M2 | `TC-EBC.UI.PICK_POINT-probe`<br>`TC-EBC.UI.PICK_POINT-degrade`<br>`TC-EBC.UI.PICK_POINT-consume` |
| `EBC.UI.PICK_LINE_RECT` | — | Addin | IEbUiInteraction | 不支持 → 用点拾取近似 | M3 | `TC-EBC.UI.PICK_LINE_RECT-probe`<br>`TC-EBC.UI.PICK_LINE_RECT-degrade`<br>`TC-EBC.UI.PICK_LINE_RECT-consume` |
| `EBC.UI.PICK_ELEMENT` | 双向 | Services | IEbUiInteraction | 过滤类型不可解析 → 退化为全类型 | M2 | `TC-EBC.UI.PICK_ELEMENT-probe`<br>`TC-EBC.UI.PICK_ELEMENT-degrade`<br>`TC-EBC.UI.PICK_ELEMENT-consume` |
| `EBC.UI.PICK_PLANE` | RH→EB | Services | IEbUiInteraction | 失败 → 用当前视图平面 | M3 | `TC-EBC.UI.PICK_PLANE-probe`<br>`TC-EBC.UI.PICK_PLANE-degrade`<br>`TC-EBC.UI.PICK_PLANE-consume` |
| `EBC.UI.DYNAMIC_FUNCTION` | — | Addin | IEbUiInteraction | 不使用 → Rhino 预览 | M4 | `TC-EBC.UI.DYNAMIC_FUNCTION-probe`<br>`TC-EBC.UI.DYNAMIC_FUNCTION-degrade`<br>`TC-EBC.UI.DYNAMIC_FUNCTION-consume` |
| `EBC.UI.CLEAR_TEMP` | — | Addin | IEbUiInteraction | 失败 → 提示用户重绘视图 | M1 | `TC-EBC.UI.CLEAR_TEMP-probe`<br>`TC-EBC.UI.CLEAR_TEMP-degrade`<br>`TC-EBC.UI.CLEAR_TEMP-consume` |
| `EBC.UI.REDRAW` | — | Addin | IEbUiInteraction | 不调用 → 依赖宿主自动重绘 | M2 | `TC-EBC.UI.REDRAW-probe`<br>`TC-EBC.UI.REDRAW-degrade`<br>`TC-EBC.UI.REDRAW-consume` |
| `EBC.UI.THREAD_CHILD` | — | Core | IEbThreadDispatcher | 线程异常 → 全部回落主线程串行执行 | M2 | `TC-EBC.UI.THREAD_CHILD-probe`<br>`TC-EBC.UI.THREAD_CHILD-degrade`<br>`TC-EBC.UI.THREAD_CHILD-consume` |
| `EBC.UI.THREAD_MAIN` | RH→EB | Core | IEbThreadDispatcher | 调度不可用 → 排队到下一命令周期 | M2 | `TC-EBC.UI.THREAD_MAIN-probe`<br>`TC-EBC.UI.THREAD_MAIN-degrade`<br>`TC-EBC.UI.THREAD_MAIN-consume` |
| `EBC.UI.VIEW_NAV` | — | Addin | IEbUiInteraction | 失败 → 仅切换视图不缩放 | M3 | `TC-EBC.UI.VIEW_NAV-probe`<br>`TC-EBC.UI.VIEW_NAV-degrade`<br>`TC-EBC.UI.VIEW_NAV-consume` |
| `EBC.UI.VIEW3D` | — | Addin | IEbUiInteraction | 截图失败 → 仅记录日志 | M2 | `TC-EBC.UI.VIEW3D-probe`<br>`TC-EBC.UI.VIEW3D-degrade`<br>`TC-EBC.UI.VIEW3D-consume` |
| `PLT.UI.REDRAW` | — | Core | IRhinoUiGateway | 失败 → 忽略（仅影响显示） | M2 | `TC-PLT.UI.REDRAW-probe`<br>`TC-PLT.UI.REDRAW-degrade`<br>`TC-PLT.UI.REDRAW-consume` |
| `PLT.UI.MESSAGE` | — | Core | IRhinoUiGateway | 不可用 → 写本仓库日志文件 | M1 | `TC-PLT.UI.MESSAGE-probe`<br>`TC-PLT.UI.MESSAGE-degrade`<br>`TC-PLT.UI.MESSAGE-consume` |
| `PLT.UI.PICK` | — | Core | IRhinoUiGateway | CI 环境 → 使用预设输入 | M3 | `TC-PLT.UI.PICK-probe`<br>`TC-PLT.UI.PICK-degrade`<br>`TC-PLT.UI.PICK-consume` |
| `PLT.UI.TEMP_DISPLAY` | — | Core | IRhinoUiGateway | 不可用 → 不预览 | M3 | `TC-PLT.UI.TEMP_DISPLAY-probe`<br>`TC-PLT.UI.TEMP_DISPLAY-degrade`<br>`TC-PLT.UI.TEMP_DISPLAY-consume` |
| `PLT.UI.MAIN_THREAD` | EB→RH | Core | IRhinoUiGateway | 方法不存在 → 用命令队列在下次 UI 周期执行 | M2 | `TC-PLT.UI.MAIN_THREAD-probe`<br>`TC-PLT.UI.MAIN_THREAD-degrade`<br>`TC-PLT.UI.MAIN_THREAD-consume` |
| `PLT.UI.VIEWPORT` | — | Core | IRhinoUiGateway | 无活动视图 → 跳过截图 | M3 | `TC-PLT.UI.VIEWPORT-probe`<br>`TC-PLT.UI.VIEWPORT-degrade`<br>`TC-PLT.UI.VIEWPORT-consume` |

### 4.8 IO（9 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.IO.EXPORT_PDF` | EB→RH | Services | IEbIoTarget | 失败 → 只导出 DWG 作为替代产物 | M2 | `TC-EBC.IO.EXPORT_PDF-probe`<br>`TC-EBC.IO.EXPORT_PDF-degrade`<br>`TC-EBC.IO.EXPORT_PDF-consume` |
| `EBC.IO.EXPORT_DWG` | EB→RH | Services | IEbIoTarget | 导出失败 → 记录视图名并继续下一个 | M2 | `TC-EBC.IO.EXPORT_DWG-probe`<br>`TC-EBC.IO.EXPORT_DWG-degrade`<br>`TC-EBC.IO.EXPORT_DWG-consume` |
| `EBC.IO.PRINT_STYLE` | — | Interop | IEbIoTarget | 样式缺失 → 用默认线宽 | M4 | `TC-EBC.IO.PRINT_STYLE-probe`<br>`TC-EBC.IO.PRINT_STYLE-degrade`<br>`TC-EBC.IO.PRINT_STYLE-consume` |
| `EBC.IO.FAMILY` | RH→EB | Services | IEbIoTarget | 族缺失 → 跳过并记录文件路径 | M4 | `TC-EBC.IO.FAMILY-probe`<br>`TC-EBC.IO.FAMILY-degrade`<br>`TC-EBC.IO.FAMILY-consume` |
| `EBC.IO.PROJECT_REF` | — | Services | IEbIoTarget | 文件占用 → 延迟重试一次后跳过 | M4 | `TC-EBC.IO.PROJECT_REF-probe`<br>`TC-EBC.IO.PROJECT_REF-degrade`<br>`TC-EBC.IO.PROJECT_REF-consume` |
| `PLT.IO.THREEDM` | RH→EB | Core | IRhinoIoTarget | 写入失败 → 保留内存快照 | M2 | `TC-PLT.IO.THREEDM-probe`<br>`TC-PLT.IO.THREEDM-degrade`<br>`TC-PLT.IO.THREEDM-consume` |
| `PLT.IO.IMPORT_DWG` | EB→RH | Core | IRhinoIoTarget | 导入器缺失 → 跳过 DWG 校验 | M4 | `TC-PLT.IO.IMPORT_DWG-probe`<br>`TC-PLT.IO.IMPORT_DWG-degrade`<br>`TC-PLT.IO.IMPORT_DWG-consume` |
| `PLT.IO.MESH_EXPORT` | RH→EB | Core | IRhinoIoTarget | 失败 → 跳过该格式 | M4 | `TC-PLT.IO.MESH_EXPORT-probe`<br>`TC-PLT.IO.MESH_EXPORT-degrade`<br>`TC-PLT.IO.MESH_EXPORT-consume` |
| `PLT.IO.SCRIPT` | — | Core | IRhinoIoTarget | 禁用 → 仅保留 C# API 路径 | M4 | `TC-PLT.IO.SCRIPT-probe`<br>`TC-PLT.IO.SCRIPT-degrade`<br>`TC-PLT.IO.SCRIPT-consume` |

### 4.9 MCP（6 项）

| ID | 方向 | 承载层 | 适配器 | 降级行为 | 里程碑 | 验收用例 |
| --- | --- | --- | --- | --- | --- | --- |
| `EBC.MCP.SERVER` | EB→外部 | Services | IMcpProbe | 端口不通 → 退回人工截图与日志验收 | M1 | `TC-EBC.MCP.SERVER-probe`<br>`TC-EBC.MCP.SERVER-degrade`<br>`TC-EBC.MCP.SERVER-consume` |
| `EBC.MCP.TOOL_LIST` | EB→外部 | Services | IMcpProbe | 返回空 → 重启宿主后重试一次 | M1 | `TC-EBC.MCP.TOOL_LIST-probe`<br>`TC-EBC.MCP.TOOL_LIST-degrade`<br>`TC-EBC.MCP.TOOL_LIST-consume` |
| `EBC.MCP.QUERY_ELEMENTS` | EB→外部 | Services | IMcpProbe | 工具不可用 → 用 Document.GetElements 自证 | M1 | `TC-EBC.MCP.QUERY_ELEMENTS-probe`<br>`TC-EBC.MCP.QUERY_ELEMENTS-degrade`<br>`TC-EBC.MCP.QUERY_ELEMENTS-consume` |
| `EBC.MCP.CURRENT_VIEW` | EB→外部 | Services | IMcpProbe | 不可用 → 以日志中的视图名断言 | M2 | `TC-EBC.MCP.CURRENT_VIEW-probe`<br>`TC-EBC.MCP.CURRENT_VIEW-degrade`<br>`TC-EBC.MCP.CURRENT_VIEW-consume` |
| `EBC.MCP.CONFIG` | — | Services | IMcpProbe | 文件缺失 → 判定无 MCP 能力，跳过 MCP 验收 | M1 | `TC-EBC.MCP.CONFIG-probe`<br>`TC-EBC.MCP.CONFIG-degrade`<br>`TC-EBC.MCP.CONFIG-consume` |
| `EBC.MCP.SKILLS` | — | — | — | 不适用 → 不依赖 | — | `TC-EBC.MCP.SKILLS-probe`<br>`TC-EBC.MCP.SKILLS-degrade`<br>`TC-EBC.MCP.SKILLS-consume` |

验收用例命名：`TC-<能力ID>-{probe|degrade|consume}`。`probe` = 能力是否存在的探针（反射/静态/端口）；`degrade` = 注入失败后走降级路径且不崩溃；`consume` = 正常路径的结果断言。本文共定义 **468** 条用例（156 能力 × 3）。

## 5. 与私有 SDK 的待对齐项

这一节只收录**公开 API 无法确认、且会直接影响实现**的项。每条给出 `[待确认]` 结论、影响面与探针方法；在 M1 真机任务中一次性收口。

### 5.1 签名与类型

| # | 项 | 当前结论 | 影响 | 探针方法 |
| --- | --- | --- | --- | --- |
| 01 | `IExternalApplication` 四生命周期完整签名 | `[待确认]` 公开 XML 只有 `OnStartup/OnProLoad`；`OnProClosed/OnShutdown` 仅见于 `AGENTS.md` 文字约定 | 缺实现即 `TypeLoadException`，插件整体不加载 | `typeof(IExternalApplication).GetMethods()` 打印全部签名；同时 `GetInterfaces()` 反查 |
| 02 | 返回类型/参数名未知的成员（GuiDB/EBCore/EB3D 全部成员） | `[待确认]` IntelliSense XML 不含返回类型；仅 EBAPI/DbElement/GMath 有 CHM 声明 | 适配器接口签名无法最终定型 | `MethodInfo.ReturnType` + `ParameterInfo.Name` 导出为 CS；与 `docs/api-surface.csv` 差集即缺口 |
| 03 | 未文档化类型 `DocumentLineStyleInfo`、`EB3D.Frame` | `[待确认]` 出现在真实签名里，但无 `T:` 文档 | 线型/三维视图框能力无法编码 | `asm.GetType("GuiDB.DocumentLineStyleInfo")` / `EB3D.Frame`；`GetMembers()` |
| 04 | `[Obsolete]` 与条件编译成员 | `[待确认]` 公开文档 0 命中，无法判定 | 可能实现已废弃路径或缺失分支 | 反射 `ObsoleteAttribute`；`ildasm/ILSpy` 导出比对 |

### 5.2 线程模型

| # | 项 | 当前结论 | 影响 | 探针方法 |
| --- | --- | --- | --- | --- |
| 05 | `Document` 是否线程亲和；`RunInChildThread` 内部是否 marshal 回 UI 线程 | `[待确认]` 只有“在子线程执行”的描述，无同步语义说明；`RunInMainThread` 称“走系统命令调度机制” | 跨线程写库可能随机崩溃；决定 M2 是否必须全串行 | 子线程内读 `Document.Title` 与 `GetElements`，捕获异常类型；再在 `RunInMainThread` 内重复；记录 `Thread.CurrentThread.ManagedThreadId` |
| 06 | Rhino 回调（`RhinoDoc` 事件）切入 EasyBIM 的线程归属 | `[待确认]` Rhino 事件在 Rhino 线程，宿主 UI 在 WPF Dispatcher 线程 | 需决定统一调度点 | 在 `RhinoDoc.AddRhinoObject` 回调内打印两侧线程 ID；分别用 `RunInMainThread` 与直调对比 |

### 5.3 标识稳定性

| # | 项 | 当前结论 | 影响 | 探针方法 |
| --- | --- | --- | --- | --- |
| 07 | `DbElement.UniqueId` / `Document.UniqueId` / `View.FloorUid` 的稳定性 | `[待确认]` 文档只说“唯一标识”，未说明复制/粘贴、另存、外部参照、协同同步后的行为 | 映射表可能整体失效（最坏情况重复导入） | 脚本：记录 UniqueId → 复制图元 → 另存为新项目 → 重开 → 再记录；对比 4 组 |
| 08 | 图元 `Version` 与程序集版本、`ApplicationInfo.Version` 的语义 | `[待确认]` 字符串格式不一（`5-3.69` vs `2025-3.73`）；`Version` 为 `abstract int` 但无版本策略说明 | 版本漂移时无处判定“能否读取” | 打印 `ApplicationInfo.Version` + `AssemblyInformationalVersion` + `FileVersion`；写入 V+1 图元后用 V 程序集打开观察降级 |

### 5.4 配置与部署

| # | 项 | 当前结论 | 影响 | 探针方法 |
| --- | --- | --- | --- | --- |
| 09 | `PluginsConfig\*.config` 格式全集 | `[待确认]` 已确认字段 `Name/Major/Version/Assembly/EntryClass/Enabled`（一插件一文件、文件名=插件名）；可选字段、`Enabled` 取值、`Major` 多专业分隔与大小写规则未公开 | 部署脚本可能写错导致插件静默不加载 | 用最小配置逐字段增删做加载矩阵（6 字段 → 二进制组合）；观察 `Plugins_Debug.log` |
| 10 | 插件程序集加载时序与卸载 | `[待确认]` `LoadElementAssembly` 需早于项目打开；专业切换会卸载重载 | 图元降级为 `ProxyElement` | 在 `OnStartup`/`OnProLoad` 各加载一次，观察 `ApiElementTypes` 与占位符比例；切换专业复测 |

### 5.5 单位、坐标与容差

| # | 项 | 当前结论 | 影响 | 探针方法 |
| --- | --- | --- | --- | --- |
| 11 | 长度单位与坐标基准 | `[待确认]` 公开文档仅零散标注 `mm`（`View.TopLevel/BotLevel/Height`、`ViewRef` 标高）；项目基点/定位基准点（`ShowLocMark`）语义未说明 | 双向同步可能整体偏移或缩放 | 建 1000×1000 矩形 → 读 `DbPt` 与 `View` 范围 → 与 Rhino 实测长度比对；再改项目基点复测 |
| 12 | 2D/3D 角度单位混用 | **已确认**：2D 变换 `double angle`（度，`RotateElements`）、3D 变换 `angleRadian`（弧度，`RotateElements3D`）；`DbPt.Rotate(basePt, double)` 为度 | 直接传参会差 57.3 倍 | 单测：同一旋转分别走 2D/3D 接口，比对控制点坐标 |
| 13 | 几何容差常量 | `[待确认]` `GMath` 无公开容差属性；`TDFace.IfSelfCross(double)`、`IfOn(DbPt, double)` 等把容差作为参数 | 判定“重合/自交”的阈值不可复现 | 反射 `GMath` 全成员搜 `tolerance/eps/precision`；实测 `IfGeoEqual` 的临界值 |
| 14 | 三维面顶点顺序与法线朝向 | `[待确认]` `TDFace.Normal` 可 `CalNormal()` 重算，但未说明顶点绕序约定（CW/CCW） | 法线反向会导致渲染/布尔异常 | 用已知立方体 6 面构造，比对 `Normal` 与解析法线；反向绕序复测 |

### 5.6 协议与工具

| # | 项 | 当前结论 | 影响 | 探针方法 |
| --- | --- | --- | --- | --- |
| 15 | MCP 工具 schema、分页与鉴权 | `[待确认]` 已知端点 `http://localhost:9876/mcp`（Streamable HTTP + JSON-RPC 2.0）、`list_tools` 返回 80+ 工具/22 模块；`query_elements` 的参数与返回结构未公开；测试类功能仅对授权账户开放 | 验收脚本无法稳定断言 | MCPON 后 `list_tools` 落盘全量 schema；对 `query_elements` 做最小/边界参数探测 |
| 16 | `MCPResources\skills` 内容与版本 | `[待确认]` 只知按 16 个域组织 SKILL.md，随软件更新 | 不能作为稳定契约引用 | 静态列目录 + 记录 mtime；只作参考，不写入契约 |

## 6. 降级总则

1. **写操作失败不回滚已成功的批次**，但必须逐项登记失败对象 ID（`EBC.DOC.ELEMENT_ADD` 的降级约定）；由上层决定是否重试。
2. **几何不能无损表示时降级为“有损 + 标注”**，绝不静默近似：NURBS→多段弧、Brep→Mesh→Solid、真彩色→索引色，均带精度等级字段。
3. **任何 UI/交互能力在 CI 中直接降级为预设输入**，不允许阻塞（`EBC.UI.*` 全部遵守）。
4. **宿主能力缺失（版本过旧）时禁用对应按钮并提示升级**，不做“猜测式兼容”（与 `AGENTS.md`「不做旧版本兼容」一致）。
5. **两侧撤销必须成对**：EasyBIM 事务与 Rhino `BeginUndoRecord` 同生命周期；不成对时优先保证 EasyBIM 侧可撤销。

## 7. 关键路径（最关键的 10 个能力）

| # | 能力 | 为什么关键 |
| --- | --- | --- |
| 1 | `EBC.DOC.ELEMENT_QUERY`（图元查询） | 只读镜像的唯一数据入口，M1 验收全靠它 |
| 2 | `EBC.DOC.ELEMENT_ADD`（图元写入视图） | Rhino→EasyBIM 写入的唯一入口，M2 的核心 |
| 3 | `EBC.ELEM.CUSTOM_ELEMENT`（自定义图元基类） | Rhino 几何在宿主侧的承载单元（序列化边界） |
| 4 | `EBC.GEOM.SOLID_MESH`（实体网格数据） | 三维双向同步的唯一公开网格通道 |
| 5 | `PLT.GEOM.BREP_MESH`（Brep→Mesh 网格化） | M0 已验证的几何起点，决定精度基线 |
| 6 | `EBC.TXN.SCOPE`（事务作用域） | 写库正确性与可撤销性的前提 |
| 7 | `EBC.ELEM.ELE_IDENTITY`（图元身份标识） | 两侧对象映射的主键，决定同步是否幂等 |
| 8 | `EBC.DOC.LAYER_LIST`（图层读取） | 视图-图层-图元三级结构的第一级 |
| 9 | `EBC.UI.THREAD_MAIN`（主线程调度） | 跨线程写库的安全闸门 |
| 10 | `EBC.MCP.QUERY_ELEMENTS`（模型查询工具） | 独立于被测代码的验收证据源 |

## 8. 已知限制

- 本文的能力面来自**文档产物**而非运行期反射（数据源仓库无 DLL）；`docs/api-surface.csv` 中的 `Kind` 列带 `?` 者为结构推定值。
- 版本基线不锁定：EasyBIM 未公开稳定版本号规则，所有结论以“能力是否存在”为准，版本差异只记录不阻断（与团队准出约定一致）。
- 数据源仓库的 `master` 无 tag，本文结论对应提交 `3d524c7`；后续提交需重跑清点脚本比对差集。
- Rhino 侧结论基于 Rhino 8（M0 实测 8.37.26307.15001）；Rhino 7 单腿未验证，`PLT.*` 中标 `[待确认]` 的仅为方言差异，不影响条目本身。
