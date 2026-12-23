using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using EasyBim.RhinoInside.Core;
using Rhino;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// GH Player 公共入口：加载 Grasshopper、运行 .ghx、读取输出并可选 Bake。
    ///
    /// 线程要求：所有调用必须发生在 Rhino UI 线程（STA）。EasyBIM 命令与 Rhino 命令天然在 UI 线程；
    /// 自建线程必须先切到 STA 并通过 RhinoApp.InvokeOnUiThread 调度。
    /// </summary>
    public static class GhPlayer
    {
        /// <summary>
        /// 运行一个 .ghx 定义。失败时返回 Success = false，并在 Message / Error 中给出可操作原因。
        /// </summary>
        public static GhRunResult Run(GhRunRequest request)
        {
            var result = new GhRunResult();
            var watch = Stopwatch.StartNew();

            try
            {
                if (request == null)
                    throw new ArgumentNullException("request");

                if (string.IsNullOrEmpty(request.GhxPath))
                    throw new ArgumentException("必须提供 .ghx 路径。", "request");

                result.GhxPath = request.GhxPath;

                try
                {
                    result.RhinoVersion = RhinoApp.Version.ToString();
                }
                catch (Exception exception)
                {
                    throw new InvalidOperationException(
                        "RhinoCommon 不可用：请先通过 RhinoHost 启动 RhinoCore。", exception);
                }

                GhThreadGuard.AssertRhinoUiThread();

                result.Steps.Add("加载 Grasshopper 程序集");
                var load = GrasshopperLoader.EnsureLoaded();
                result.Grasshopper = load;
                if (!load.Success)
                    throw new InvalidOperationException(load.Message, load.Error);

                result.Steps.Add("程序集就绪，开始运行定义");
                RunCore(request, result);

                result.Success = result.RuntimeErrors.Count == 0 &&
                                 (result.GeometryCount > 0 || result.BakedCount > 0);

                if (!result.Success)
                {
                    if (result.RuntimeErrors.Count > 0)
                        result.Message = "GH 求解出现错误，详见“求解错误”。";
                    else if (result.OutputParamCount == 0)
                        result.Message = "定义中没有可读取的输出。请在 Grasshopper 中把结果接到 Geometry 参数并保存 .ghx。";
                    else
                        result.Message = "求解完成，但输出中没有可 Bake 的 Rhino 几何（见“不支持类型”）。";
                }
                else
                {
                    result.Message = "GH 定义运行成功。";
                }
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Error = exception;
                if (string.IsNullOrEmpty(result.Message))
                    result.Message = "GH 定义运行失败：" + exception.Message;
            }
            finally
            {
                watch.Stop();
                result.TotalMs = watch.ElapsedMilliseconds;
                result.LogFile = EasyBimLog.Write("GH", result.ToReport() + Environment.NewLine);
            }

            return result;
        }

        /// <summary>
        /// 在当前 Rhino/GH 环境中生成最小示例定义（Number Slider → Construct Box → Geometry）。
        /// 示例必须由 GH 自身序列化，避免手写 .ghx 与 GH 版本不兼容。
        /// </summary>
        public static void WriteSampleGhx(string path)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("必须提供示例 .ghx 输出路径。", "path");

            GhThreadGuard.AssertRhinoUiThread();

            var load = GrasshopperLoader.EnsureLoaded();
            if (!load.Success)
                throw new InvalidOperationException(load.Message, load.Error);

            WriteSampleCore(path);
            EasyBimLog.Write("GH.Sample", "示例定义已生成：" + path);
        }

        // RhinoCommon / Grasshopper 的加载边界：EnsureLoaded 完成前不 JIT 这些方法。
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void RunCore(GhRunRequest request, GhRunResult result)
        {
            GhEngine.Run(request, result);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void WriteSampleCore(string path)
        {
            // 示例里的 Construct Box 来自外部 .gha，必须先把 GH 运行时与组件库初始化好。
            var result = new GhRunResult();
            GhEngine.EnsureInitialized(new GhRunRequest(), result);
            GhSampleBuilder.CreateMinimalBox(path);
        }
    }

    /// <summary>
    /// Rhino/GH 调用线程约束。RhinoCore 与 Grasshopper 都要求宿主 UI 线程（STA）。
    /// </summary>
    public static class GhThreadGuard
    {
        public static void AssertRhinoUiThread()
        {
            if (RhinoApp.InvokeRequired)
            {
                throw new InvalidOperationException(
                    "Grasshopper 必须在 Rhino UI 线程（STA）执行：当前线程不是 Rhino UI 线程。" +
                    "请从 EasyBIM / Rhino 命令（UI 线程）调用，或在自建 STA 线程中通过 RhinoApp.InvokeOnUiThread 调度后再运行。");
            }
        }
    }
}
