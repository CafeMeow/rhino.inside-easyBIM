using System;
using EasyBim.RhinoInside.Core;

namespace EasyBim.RhinoInside.Commands
{
    /// <summary>
    /// 兼容层：EasyBIM 的 EBDB.CmdRun 在 MTA 后台线程执行外部命令，而 RhinoCore、WPF
    /// InputManager 与 Rhino 视口都要求 STA。线程实体已上移到 Core 的
    /// <see cref="RhinoUiThread"/>，与 RhinoHost、Rhino 视口面板共用同一个专用 STA。
    /// </summary>
    internal static class RhinoStaInvoker
    {
        /// <summary>
        /// 在 Rhino UI 线程上同步执行 <paramref name="func"/>；
        /// 若当前线程就是该线程，则直接内联执行以避免重入死锁。
        /// </summary>
        public static T Invoke<T>(Func<T> func)
        {
            return RhinoUiThread.Invoke(func);
        }
    }
}
