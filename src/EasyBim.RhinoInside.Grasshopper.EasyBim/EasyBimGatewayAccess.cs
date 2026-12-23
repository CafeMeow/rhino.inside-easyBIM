using System;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Interop;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim
{
    /// <summary>
    /// GH 组件 → 网关的统一调用入口。
    /// 所有 EasyBIM 调用都在这里切到 Rhino UI 线程，并把“不可用”转成可操作的异常信息。
    /// </summary>
    internal static class EasyBimGatewayAccess
    {
        public static EasyBimDocumentInfo ResolveDocument(EasyBimDocumentGoo documentGoo)
        {
            if (documentGoo != null && documentGoo.Value != null)
            {
                if (!documentGoo.Value.IsValid)
                {
                    throw new EasyBimGatewayException(
                        EasyBimGatewayErrorCode.NoDocument,
                        "传入的 EasyBIM 文档缺少 DocumentId。请重新连接 EasyBIM Document 组件，或断开 Document 输入改用宿主当前文档。");
                }

                return documentGoo.Value;
            }

            var document = Call(gateway => gateway.GetCurrentDocument());
            if (document == null || !document.IsValid)
            {
                throw new EasyBimGatewayException(
                    EasyBimGatewayErrorCode.NoDocument,
                    "没有可用的 EasyBIM 项目文档。请先在 EasyBIM 中打开项目，再右键组件 → Recompute。");
            }

            return document;
        }

        public static T Call<T>(Func<IEasyBimGateway, T> call)
        {
            return GhUiThread.Invoke(
                delegate
                {
                    var gateway = EasyBimGatewayProvider.Current;
                    if (!gateway.IsAvailable)
                    {
                        throw new EasyBimGatewayException(
                            EasyBimGatewayErrorCode.Unavailable,
                            gateway.AvailabilityMessage);
                    }

                    return call(gateway);
                },
                "EasyBIM API 调用");
        }
    }
}
