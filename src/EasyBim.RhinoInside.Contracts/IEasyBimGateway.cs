using System;
using System.Collections.Generic;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// EasyBIM 只读网关。GH 组件只允许依赖本接口，禁止直接引用 EBAPI / GuiDB / EB3D 类型。
    ///
    /// 线程约束：实现方必须在 EasyBIM 宿主主线程（Rhino UI 线程，STA）上访问 Document；
    /// GH 侧通过 GhUiThread 统一调度。实现方不得自行切线程或缓存跨线程的 Document 上下文。
    /// </summary>
    public interface IEasyBimGateway
    {
        /// <summary>适配器名称，用于日志与报告。</summary>
        string Name { get; }

        /// <summary>当前是否已连接可用的 EasyBIM API。</summary>
        bool IsAvailable { get; }

        /// <summary>不可用原因与可操作建议；可用时为空。</summary>
        string AvailabilityMessage { get; }

        /// <summary>获取当前 EasyBIM 项目文档；没有已打开项目时抛 NoDocument。</summary>
        EasyBimDocumentInfo GetCurrentDocument();

        /// <summary>读取图层列表（EBC.DOC.LAYER_LIST）。</summary>
        IReadOnlyList<EasyBimLayer> GetLayers(EasyBimDocumentInfo document);

        /// <summary>
        /// 查询构件（EBC.DOC.ELEMENT_QUERY）。公开 API 原生只支持视图与二维/三维过滤，
        /// 类别/图层/类型/参数由适配器二次过滤。
        /// </summary>
        IReadOnlyList<EasyBimElementRef> QueryElements(
            EasyBimDocumentInfo document,
            EasyBimElementQuery query);

        /// <summary>读取单个构件的身份标识（EBC.ELEM.ELE_IDENTITY）。</summary>
        EasyBimElementRef GetElementIdentity(
            EasyBimDocumentInfo document,
            EasyBimElementRef element);

        /// <summary>读取构件参数（EBC.DOC.ELEMENT_PROPS）。</summary>
        IReadOnlyList<EasyBimParameter> GetParameters(
            EasyBimDocumentInfo document,
            EasyBimElementRef element);

        /// <summary>读取构件几何（EBC.ELEM.ELE_GEOM_REFS / EBC.GEOM.SOLID_MESH）。</summary>
        EasyBimGeometry GetGeometry(
            EasyBimDocumentInfo document,
            EasyBimElementRef element,
            EasyBimGeometryOptions options);

        /// <summary>读取当前选择集（EBC.UI.SELECTION）；空选择返回空列表。</summary>
        IReadOnlyList<EasyBimElementRef> GetSelection(EasyBimDocumentInfo document);

        /// <summary>读取视图列表（EBC.DOC.VIEW_LIST）。</summary>
        IReadOnlyList<EasyBimView> GetViews(EasyBimDocumentInfo document);

        /// <summary>
        /// 读取标高列表。[待确认] 公开能力清单没有独立 Level 枚举，
        /// 可能需从楼层视图 TopLevel/BotLevel 或 GuiDB.Level 推导。
        /// </summary>
        IReadOnlyList<EasyBimLevel> GetLevels(EasyBimDocumentInfo document);

        /// <summary>读取轴网列表。[待确认] 公开能力清单没有独立轴网枚举条目。</summary>
        IReadOnlyList<EasyBimGrid> GetGrids(EasyBimDocumentInfo document);

        /// <summary>
        /// 读取类别列表。公开资料没有独立类别实体，当前由图元类型/类名归并，
        /// [待确认] ClassName/ClassCName 与类别的稳定映射。
        /// </summary>
        IReadOnlyList<EasyBimCategory> GetCategories(EasyBimDocumentInfo document);

        /// <summary>按类别读取图元类型（EBC.DOC.ELEMENT_TYPES）；category 为空表示全部。</summary>
        IReadOnlyList<EasyBimElementTypeInfo> GetElementTypes(
            EasyBimDocumentInfo document,
            string category);

        /// <summary>
        /// 写入选择集（EBC.UI.SELECTION）。
        /// Replace = ClearSelection + AddToSelection；Add = AddToSelection；
        /// Remove 公开 API 未提供，适配器需读取当前选择后重建（[待确认]）。
        /// 必须在 EasyBIM 宿主主线程调用。
        /// </summary>
        EasyBimSelectionEditResult SetSelection(
            EasyBimDocumentInfo document,
            IReadOnlyList<EasyBimElementRef> elements,
            EasyBimSelectionMode mode);

        /// <summary>
        /// 开始事务（EBC.TXN.SCOPE / EBC.TXN.PUSH）。
        /// 必须在 EasyBIM 宿主主线程调用；返回的事务对象由调用方 Commit/Rollback。
        /// </summary>
        IEasyBimTransaction BeginTransaction(EasyBimDocumentInfo document);

        /// <summary>按 UniqueId 查找构件（EBC.ELEM.ELE_IDENTITY）。未找到返回 NotFound，不抛异常。</summary>
        EasyBimElementResult FindElementByUniqueId(EasyBimDocumentInfo document, string uniqueId);

        /// <summary>
        /// 创建构件（EBC.DOC.ELEMENT_ADD / EBC.ELEM.CUSTOM_ELEMENT）。
        /// 必须在事务内执行；失败返回结构化错误码，不抛裸异常。
        /// </summary>
        EasyBimElementResult CreateElement(
            EasyBimDocumentInfo document,
            IEasyBimTransaction transaction,
            EasyBimElementDraft draft);

        /// <summary>写构件参数（EBC.DOC.ELEMENT_PROPS）。必须在事务内执行。</summary>
        EasyBimWriteResult SetParameter(
            EasyBimDocumentInfo document,
            IEasyBimTransaction transaction,
            EasyBimElementRef element,
            string key,
            string value);

        /// <summary>删除构件（EBC.DOC.ELEMENT_REMOVE）。必须在事务内执行。</summary>
        EasyBimWriteResult DeleteElement(
            EasyBimDocumentInfo document,
            IEasyBimTransaction transaction,
            EasyBimElementRef element);

        /// <summary>变换构件（EBC.DOC.ELEMENT_TRANSFORM2D / 3D）。必须在事务内执行。</summary>
        EasyBimElementResult TransformElement(
            EasyBimDocumentInfo document,
            IEasyBimTransaction transaction,
            EasyBimElementRef element,
            EasyBimTransform transform);
    }

    public enum EasyBimGatewayErrorCode
    {
        /// <summary>成功（仅用于结构化结果）。</summary>
        None,

        /// <summary>API 不可用（未连接 EasyBIM、stub、程序集未加载等）。</summary>
        Unavailable,

        /// <summary>没有已打开的 EasyBIM 项目文档。</summary>
        NoDocument,

        /// <summary>没有选择集或选择集为空。</summary>
        NoSelection,

        /// <summary>按 UniqueId 未找到构件。</summary>
        NotFound,

        /// <summary>适配器骨架尚未实现，或宿主版本缺少所需能力。</summary>
        NotImplemented,

        /// <summary>调用 EasyBIM API 失败。</summary>
        ApiFailure,

        /// <summary>调用方传入的参数不合法。</summary>
        InvalidArgument
    }

    /// <summary>
    /// 网关统一异常。所有实现都必须把宿主异常（包括 EBAPI.Core.ApiException）转换成该类型，
    /// 避免 GH 组件接触宿主异常类型。
    /// </summary>
    public sealed class EasyBimGatewayException : Exception
    {
        public EasyBimGatewayException(EasyBimGatewayErrorCode code, string message)
            : base(message)
        {
            Code = code;
        }

        public EasyBimGatewayException(EasyBimGatewayErrorCode code, string message, Exception innerException)
            : base(message, innerException)
        {
            Code = code;
        }

        public EasyBimGatewayErrorCode Code { get; }
    }
}
