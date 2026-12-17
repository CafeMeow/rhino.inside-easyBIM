using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Rhino;
using Rhino.Runtime.InProcess;

namespace EasyBim.RhinoInside.Core
{
    /// <summary>
    /// 把 RhinoCommon 类型隔离在独立类型中，只在 Resolver.Initialize() 之后由 Create 触发加载。
    /// </summary>
    internal static class RhinoCoreHolder
    {
        static RhinoCore core;

        [MethodImpl(MethodImplOptions.NoInlining)]
        internal static void Create(IntPtr hostWindowHandle)
        {
            var args = new List<string>
            {
                "/scheme=Inside-EasyBIM",
                "/nosplash",
                "/notemplate"
            };

#if RHINO_8
            // net48 插件显式使用 .NET Framework 运行时；Rhino 7 没有该开关。
            args.Add("/netfx");
#endif

            core = new RhinoCore(args.ToArray(), WindowStyle.Hidden, hostWindowHandle);

            // 把 Rhino 启动期命令行输出降到最低，避免干扰宿主。
            RhinoApp.CommandWindowCaptureEnabled = false;
        }

        internal static void Dispose()
        {
            var local = core;
            core = null;

            if (local != null)
                local.Dispose();
        }
    }
}
