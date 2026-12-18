using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;

namespace EasyBim.RhinoInside.Interop
{
    /// <summary>
    /// 真实 EasyBIM 适配器骨架（[待确认]，本批次不启用）。
    ///
    /// 实现约束：
    /// 1) 只能在 EasyBIM 宿主主线程（Rhino UI 线程，STA）访问 Document；
    /// 2) 所有 EBAPI / GuiDB / EB3D 类型只允许出现在本类内；
    /// 3) 宿主异常必须转换成 EasyBimGatewayException，不向 GH 组件泄漏 EBAPI 类型。
    ///
    /// 公开资料已确认可直接使用的签名：
    ///   - Document.GetAllLayers() / GetLayer(int) / GetLayer(string)      （EBC.DOC.LAYER_LIST）
    ///   - Document.GetElements(View, DimensionFilter, bool)                （EBC.DOC.ELEMENT_QUERY）
    ///   - GuiDB.DbElement.UniqueId / ClassName / ClassCName / LayerId / LayerName（EBC.ELEM.ELE_IDENTITY）
    ///   - GuiDB.DbElement.ConPts / Lines / Circles / _solid               （EBC.ELEM.ELE_GEOM_REFS）
    ///   - EB3DDB.Solid.verticesF / indexF                                  （EBC.GEOM.SOLID_MESH）
    ///   - UserInterface.GetSelectedElements()                              （EBC.UI.SELECTION）
    ///
    /// 公开资料未确认、必须真机核对的项见 docs/GH-EasyBIM-Components.md 的 [待确认] 清单，
    /// 其中最关键的阻塞项是：在 GH 组件（非 IExternalCommand 回调）内如何取得当前 Document 实例。
    /// </summary>
    public sealed class EbapiEasyBimGateway : IEasyBimGateway
    {
        public const string SkeletonMessage =
            "EbapiEasyBimGateway 骨架尚未接入真实 EasyBIM API [待确认]。" +
            "需要先在 Windows 上确认当前 Document 的获取方式（建议在 OnProLoad 时缓存并通过 " +
            "EasyBimGatewayProvider.Register 注入），再实现图层/构件/参数/几何读取。";

        public string Name
        {
            get { return "EBAPI（骨架）"; }
        }

        public bool IsAvailable
        {
            get { return false; }
        }

        public string AvailabilityMessage
        {
            get { return SkeletonMessage; }
        }

        /// <summary>检测当前进程是否已加载 EBAPI 程序集。仅用于诊断，不反射调用成员。</summary>
        public static bool IsEbapiLoaded()
        {
            try
            {
                var assemblies = AppDomain.CurrentDomain.GetAssemblies();
                for (var i = 0; i < assemblies.Length; i++)
                {
                    var name = assemblies[i].GetName().Name;
                    if (string.Equals(name, "EBAPI", StringComparison.OrdinalIgnoreCase))
                        return true;
                }

                return Type.GetType("EBAPI.Core.Document, EBAPI", false) != null;
            }
            catch
            {
                return false;
            }
        }

        public EasyBimDocumentInfo GetCurrentDocument()
        {
            throw NotImplemented(
                "无法获取当前 EasyBIM 文档。[待确认] GH 组件内没有 ExternalCommandData，需要宿主在 OnProLoad/OnStartup 时缓存 Document 并注入网关。");
        }

        public IReadOnlyList<EasyBimLayer> GetLayers(EasyBimDocumentInfo document)
        {
            throw NotImplemented(
                "图层读取尚未实现。[待确认] 需确认 Document.GetAllLayers() 的返回元素类型（GuiDB.Layer）与专业字段。");
        }

        public IReadOnlyList<EasyBimElementRef> QueryElements(
            EasyBimDocumentInfo document,
            EasyBimElementQuery query)
        {
            throw NotImplemented(
                "构件查询尚未实现。[待确认] 需确认 GetElements 的视图参数、DimensionFilter 以及类别/图层/参数二次过滤的字段来源。");
        }

        public EasyBimElementRef GetElementIdentity(
            EasyBimDocumentInfo document,
            EasyBimElementRef element)
        {
            throw NotImplemented(
                "构件身份读取尚未实现。[待确认] 需确认 DbElement.UniqueId 的字符串形式与 ClassCName 的含义。");
        }

        public IReadOnlyList<EasyBimParameter> GetParameters(
            EasyBimDocumentInfo document,
            EasyBimElementRef element)
        {
            throw NotImplemented(
                "构件参数读取尚未实现。[待确认] 公开资料只提到 GetElementProperties 字典，未给出签名与返回类型。");
        }

        public EasyBimGeometry GetGeometry(
            EasyBimDocumentInfo document,
            EasyBimElementRef element,
            EasyBimGeometryOptions options)
        {
            throw NotImplemented(
                "构件几何读取尚未实现。[待确认] 需确认 ConPts/Lines 的坐标结构、圆弧编码与 Solid 顶点/索引的三角化规则。");
        }

        public IReadOnlyList<EasyBimElementRef> GetSelection(EasyBimDocumentInfo document)
        {
            throw NotImplemented(
                "选择集读取尚未实现。[待确认] 需确认 UserInterface.GetSelectedElements() 在 GH 求解线程上的可调用性与返回类型。");
        }

        static EasyBimGatewayException NotImplemented(string message)
        {
            return new EasyBimGatewayException(EasyBimGatewayErrorCode.NotImplemented, message);
        }
    }
}
