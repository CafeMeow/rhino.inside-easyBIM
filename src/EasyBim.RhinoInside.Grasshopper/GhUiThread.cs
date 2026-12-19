using System;
using System.Runtime.ExceptionServices;
using System.Threading;
using Rhino;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// Rhino/Grasshopper 宿主 UI 线程调度。
    ///
    /// 线程约束：
    /// - RhinoCore、RhinoDoc 与 EasyBIM Document 都只能在 Rhino UI 线程（STA）访问；
    /// - 标准 GH 求解本身在 UI 线程执行，此时直接调用即可；
    /// - 若未来 GH 求解器切到工作线程，或从 Rhino 事件回调调用，必须经本类调度回 UI 线程。
    ///
    /// 禁止在 UI 线程正等待工作线程结果时反向调用本类，否则会死锁。
    /// </summary>
    public static class GhUiThread
    {
        const int DefaultTimeoutMs = 120000;

        /// <summary>当前线程是否就是 Rhino UI 线程。</summary>
        public static bool IsRhinoUiThread
        {
            get { return !RhinoApp.InvokeRequired; }
        }

        public static void Invoke(Action action, string operation)
        {
            if (action == null)
                throw new ArgumentNullException("action");

            Invoke<object>(
                delegate
                {
                    action();
                    return null;
                },
                operation);
        }

        public static T Invoke<T>(Func<T> function, string operation)
        {
            if (function == null)
                throw new ArgumentNullException("function");

            if (!RhinoApp.InvokeRequired)
            {
                // 已在 UI 线程：保留 GhThreadGuard 的断言，确保线程前提不被悄悄放宽。
                GhThreadGuard.AssertRhinoUiThread();
                return function();
            }

            T result = default(T);
            ExceptionDispatchInfo error = null;

            using (var done = new ManualResetEventSlim(false))
            {
                RhinoApp.InvokeOnUiThread(
                    (Action)delegate
                    {
                        try
                        {
                            result = function();
                        }
                        catch (Exception exception)
                        {
                            error = ExceptionDispatchInfo.Capture(exception);
                        }
                        finally
                        {
                            done.Set();
                        }
                    },
                    null);

                if (!done.Wait(DefaultTimeoutMs))
                {
                    throw new TimeoutException(
                        "等待 Rhino UI 线程执行“" + operation + "”超时（" + DefaultTimeoutMs +
                        " ms）。请确认 Rhino 主线程没有被模态对话框或长时间命令阻塞。");
                }
            }

            if (error != null)
                error.Throw();

            return result;
        }
    }
}
