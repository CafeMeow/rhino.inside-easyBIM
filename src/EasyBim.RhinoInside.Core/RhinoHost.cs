using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;

namespace EasyBim.RhinoInside.Core
{
    /// <summary>
    /// Rhino.Inside 启动入口。
    /// 注意：本类型刻意不出现任何 RhinoCommon 类型，确保 JIT 编译 Start 时不会提前加载 RhinoCommon。
    /// </summary>
    public static class RhinoHost
    {
        static readonly object Gate = new object();
        static volatile bool started;

        public static bool IsStarted
        {
            get { return started; }
        }

        public static RhinoHostStartResult Start(IntPtr hostWindowHandle)
        {
            lock (Gate)
            {
                var result = new RhinoHostStartResult();

                if (started)
                {
                    result.Success = true;
                    result.AlreadyRunning = true;
                    result.Message = "RhinoCore 已启动，复用当前会话。";
                    result.Steps.Add("复用已启动的 RhinoCore");
                    EasyBimLog.Write("RhinoHost", result.Message);
                    return result;
                }

                var watch = Stopwatch.StartNew();

                try
                {
                    result.Steps.Add("RhinoInside.Resolver.Initialize()");
                    EasyBimLog.Write("RhinoHost", "开始 RhinoInside.Resolver.Initialize()");
                    global::RhinoInside.Resolver.Initialize();
                    EasyBimLog.Write("RhinoHost", "Resolver.Initialize() 完成");

                    result.Steps.Add("new RhinoCore(/scheme=Inside-EasyBIM, /nosplash, WindowStyle.Hidden)");
                    EasyBimLog.Write("RhinoHost", "开始创建 RhinoCore，宿主窗口句柄 = " + hostWindowHandle);
                    StartCore(hostWindowHandle);

                    started = true;
                    result.Success = true;
                    result.Message = "RhinoCore 启动成功。";
                    EasyBimLog.Write("RhinoHost", result.Message);
                }
                catch (Exception exception)
                {
                    result.Success = false;
                    result.Message = "RhinoCore 启动失败：" + exception.Message;
                    result.Error = exception;
                    EasyBimLog.WriteException("RhinoHost", exception);
                }
                finally
                {
                    watch.Stop();
                    result.DurationMs = watch.ElapsedMilliseconds;
                    EasyBimLog.Write("RhinoHost", string.Format("启动耗时 {0} ms", result.DurationMs));
                }

                return result;
            }
        }

        public static void Stop()
        {
            lock (Gate)
            {
                if (!started)
                    return;

                try
                {
                    StopCore();
                    EasyBimLog.Write("RhinoHost", "RhinoCore 已释放。");
                }
                catch (Exception exception)
                {
                    EasyBimLog.WriteException("RhinoHost.Stop", exception);
                }
                finally
                {
                    started = false;
                }
            }
        }

        // 这两个方法是 RhinoCommon 的加载边界：必须先完成 Resolver.Initialize()，JIT 才会编译到它们。
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void StartCore(IntPtr hostWindowHandle)
        {
            RhinoCoreHolder.Create(hostWindowHandle);
        }

        [MethodImpl(MethodImplOptions.NoInlining)]
        static void StopCore()
        {
            RhinoCoreHolder.Dispose();
        }
    }

    public sealed class RhinoHostStartResult
    {
        public RhinoHostStartResult()
        {
            Steps = new List<string>();
        }

        public bool Success { get; set; }

        public bool AlreadyRunning { get; set; }

        public long DurationMs { get; set; }

        public string Message { get; set; }

        public Exception Error { get; set; }

        public List<string> Steps { get; private set; }
    }
}
