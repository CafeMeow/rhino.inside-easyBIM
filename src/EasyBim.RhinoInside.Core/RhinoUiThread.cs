using System;
using System.Threading;
using System.Windows.Threading;

namespace EasyBim.RhinoInside.Core
{
    /// <summary>
    /// 进程内唯一的 Rhino UI 线程（专用 STA + Dispatcher）。
    /// RhinoCore 在哪个线程创建，Rhino 的 UI 线程就是哪个线程；本类型把该线程固定下来，
    /// 供 RhinoHost、EasyBIM 命令与 Rhino 视口面板共用，避免跨线程访问 RhinoCommon。
    /// </summary>
    public static class RhinoUiThread
    {
        static readonly object Gate = new object();
        static Thread thread;
        static Dispatcher dispatcher;

        /// <summary>当前调用是否已经位于 Rhino UI 线程。</summary>
        public static bool IsCurrent
        {
            get
            {
                var owner = thread;
                return owner != null && Thread.CurrentThread == owner;
            }
        }

        /// <summary>Rhino UI 线程的托管线程 ID；线程尚未创建时为 0。</summary>
        public static int ThreadId
        {
            get
            {
                var owner = thread;
                return owner == null ? 0 : owner.ManagedThreadId;
            }
        }

        /// <summary>
        /// 在 Rhino UI 线程上同步执行；若当前线程就是该线程，直接内联执行以避免重入死锁。
        /// </summary>
        public static void Invoke(Action action)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));

            Invoke<object>(() =>
            {
                action();
                return null;
            });
        }

        /// <summary>
        /// 在 Rhino UI 线程上同步执行并返回结果；若当前线程就是该线程，直接内联执行。
        /// </summary>
        public static T Invoke<T>(Func<T> func)
        {
            if (func == null) throw new ArgumentNullException(nameof(func));

            Dispatcher target;
            Thread owner;
            lock (Gate)
            {
                EnsureStartedLocked();
                target = dispatcher;
                owner = thread;
            }

            if (Thread.CurrentThread == owner)
                return func();

            return target.Invoke(func);
        }

        /// <summary>
        /// 在 Rhino UI 线程上同步执行；若当前线程就是该线程，直接内联执行。
        /// 超时返回 false，用于宿主退出时避免无限等待。
        /// </summary>
        public static bool TryInvoke(Action action, TimeSpan timeout)
        {
            if (action == null) throw new ArgumentNullException(nameof(action));

            Dispatcher target;
            Thread owner;
            lock (Gate)
            {
                EnsureStartedLocked();
                target = dispatcher;
                owner = thread;
            }

            if (Thread.CurrentThread == owner)
            {
                action();
                return true;
            }

            try
            {
                target.Invoke(
                    action,
                    DispatcherPriority.Send,
                    System.Threading.CancellationToken.None,
                    timeout);
                return true;
            }
            catch (TimeoutException)
            {
                EasyBimLog.Write(
                    "RhinoUiThread",
                    "等待 Rhino UI 线程超时（" + timeout.TotalSeconds + " s），已放弃本次调用。");
                return false;
            }
        }

        static void EnsureStartedLocked()
        {
            if (dispatcher != null)
                return;

            var ready = new ManualResetEventSlim(false);

            thread = new Thread(() =>
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                ready.Set();

                // 作为后台线程持续泵消息，Rhino 与视口 HWND 的消息都依赖该线程。
                Dispatcher.Run();
            })
            {
                Name = "RhinoInside-EasyBIM-STA",
                IsBackground = true
            };

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();

            ready.Wait();
            EasyBimLog.Write("RhinoUiThread", "Rhino UI 线程已创建，ManagedThreadId=" + thread.ManagedThreadId);
        }
    }
}
