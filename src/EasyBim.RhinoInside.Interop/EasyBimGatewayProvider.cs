using System;
using EasyBim.RhinoInside.Contracts;

namespace EasyBim.RhinoInside.Interop
{
    /// <summary>
    /// 网关选择入口。GH 组件通过 Current 取网关，不直接 new 具体实现。
    ///
    /// 默认策略：
    ///   - 进程已加载 EBAPI（例如在 EasyBIM 宿主内）→ EbapiEasyBimGateway 骨架（会明确报 NotImplemented）；
    ///   - 否则 → StubEasyBimGateway（明确报 Unavailable）。
    /// [待确认] 真实适配器完成后，由 EasyBIM 插件在 OnProLoad 时调用 Register 注入可用的网关实例。
    /// </summary>
    public static class EasyBimGatewayProvider
    {
        static readonly object Gate = new object();
        static IEasyBimGateway current;

        public static IEasyBimGateway Current
        {
            get
            {
                lock (Gate)
                {
                    if (current == null)
                        current = CreateDefault();
                    return current;
                }
            }
        }

        /// <summary>宿主/测试注入网关。传 null 恢复默认策略。</summary>
        public static void Register(IEasyBimGateway gateway)
        {
            lock (Gate)
            {
                current = gateway;
            }
        }

        static IEasyBimGateway CreateDefault()
        {
            if (EbapiEasyBimGateway.IsEbapiLoaded())
                return new EbapiEasyBimGateway();

            // Stub 必须显式启用，避免在真实 EasyBIM 进程里把内存模拟数据当成项目数据。
            var useStub = string.Equals(
                Environment.GetEnvironmentVariable("EASYBIM_USE_STUB"),
                "1",
                StringComparison.OrdinalIgnoreCase);

            return new StubEasyBimGateway(useStub);
        }
    }
}
