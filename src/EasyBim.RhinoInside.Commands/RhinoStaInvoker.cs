using System;
using System.Threading;
using System.Windows.Threading;

namespace EasyBim.RhinoInside.Commands
{
    /// <summary>
    /// 进程内唯一的专用 STA + Dispatcher 线程。
    /// EasyBIM 的 EBDB.CmdRun 在 MTA 后台线程执行外部命令，而 RhinoCore 初始化、
    /// WPF InputManager 等要求 STA；所有 Rhino.Inside 相关调用统一编组到该线程，
    /// 并在插件/进程生命周期内复用同一线程（RhinoCore 单例也绑定于此）。
    /// </summary>
    internal static class RhinoStaInvoker
    {
        static readonly object Gate = new object();
        static Thread _thread;
        static Dispatcher _dispatcher;

        /// <summary>
        /// 在专用 STA 线程上同步执行 <paramref name="func"/>；
        /// 若当前线程就是该 STA 线程，则直接内联执行以避免重入死锁。
        /// </summary>
        public static T Invoke<T>(Func<T> func)
        {
            if (func == null) throw new ArgumentNullException(nameof(func));

            Dispatcher target;
            Thread staThread;
            lock (Gate)
            {
                EnsureStartedLocked();
                target = _dispatcher;
                staThread = _thread;
            }

            if (Thread.CurrentThread == staThread)
                return func();

            return target.Invoke(func);
        }

        static void EnsureStartedLocked()
        {
            if (_dispatcher != null)
                return;

            var ready = new ManualResetEventSlim(false);

            _thread = new Thread(() =>
            {
                // 在新 STA 线程上创建该线程专属的 Dispatcher，再释放等待者。
                _dispatcher = Dispatcher.CurrentDispatcher;
                ready.Set();

                // 推送 Dispatcher 帧，使编组调用与 Rhino/WPF 消息得以处理；
                // 作为后台线程，EasyBIM 进程退出时自动结束。
                Dispatcher.Run();
            })
            {
                Name = "RhinoInside-EasyBIM-STA",
                IsBackground = true
            };

            _thread.SetApartmentState(ApartmentState.STA);
            _thread.Start();

            ready.Wait();
        }
    }
}
