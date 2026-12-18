using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;

namespace EasyBim.RhinoInside.Interop
{
    /// <summary>
    /// 编译/无宿主环境下的占位网关。任何取数调用都会给出可操作的 Unavailable 错误，
    /// 不会静默返回空集合，避免 GH 定义把“未连接 EasyBIM”误判为“项目里没有构件”。
    /// </summary>
    public sealed class StubEasyBimGateway : IEasyBimGateway
    {
        public const string DefaultMessage =
            "EasyBIM API 不可用：当前使用编译占位网关（Stub）。" +
            "请在 Windows 上启动 EasyBIM 宿主并加载本插件，或在独立 Rhino 中通过 " +
            "EasyBimGatewayProvider.Register(...) 注入可用的 IEasyBimGateway 实现。";

        public string Name
        {
            get { return "Stub"; }
        }

        public bool IsAvailable
        {
            get { return false; }
        }

        public string AvailabilityMessage
        {
            get { return DefaultMessage; }
        }

        public EasyBimDocumentInfo GetCurrentDocument()
        {
            throw Unavailable();
        }

        public IReadOnlyList<EasyBimLayer> GetLayers(EasyBimDocumentInfo document)
        {
            throw Unavailable();
        }

        public IReadOnlyList<EasyBimElementRef> QueryElements(
            EasyBimDocumentInfo document,
            EasyBimElementQuery query)
        {
            throw Unavailable();
        }

        public EasyBimElementRef GetElementIdentity(
            EasyBimDocumentInfo document,
            EasyBimElementRef element)
        {
            throw Unavailable();
        }

        public IReadOnlyList<EasyBimParameter> GetParameters(
            EasyBimDocumentInfo document,
            EasyBimElementRef element)
        {
            throw Unavailable();
        }

        public EasyBimGeometry GetGeometry(
            EasyBimDocumentInfo document,
            EasyBimElementRef element,
            EasyBimGeometryOptions options)
        {
            throw Unavailable();
        }

        public IReadOnlyList<EasyBimElementRef> GetSelection(EasyBimDocumentInfo document)
        {
            throw Unavailable();
        }

        static EasyBimGatewayException Unavailable()
        {
            return new EasyBimGatewayException(EasyBimGatewayErrorCode.Unavailable, DefaultMessage);
        }
    }
}
