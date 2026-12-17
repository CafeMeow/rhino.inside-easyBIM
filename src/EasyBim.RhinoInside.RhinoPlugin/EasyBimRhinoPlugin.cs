using Rhino;
using Rhino.PlugIns;

namespace EasyBim.RhinoInside.RhinoPlugin
{
    /// <summary>
    /// 独立 Rhino 插件入口，用于验证 .rhp 打包与同一套 M0 逻辑。
    /// Rhino.Inside 宿主启动时不依赖本插件，本插件只是可选的调试通道。
    /// </summary>
    public sealed class EasyBimRhinoPlugin : PlugIn
    {
        public EasyBimRhinoPlugin()
        {
            Instance = this;
        }

        public static EasyBimRhinoPlugin Instance { get; private set; }

        protected override LoadReturnCode OnLoad(ref string errorMessage)
        {
            RhinoApp.WriteLine("Rhino.Inside easyBIM M0 插件已加载，命令：EasyBimM0BrepToMesh");
            return LoadReturnCode.Success;
        }
    }
}
