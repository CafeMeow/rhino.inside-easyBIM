using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using EBAPI.Core;
using EasyBim.RhinoInside.Core;
using GuiDB;

namespace EasyBim.RhinoInside.Commands
{
    /// <summary>
    /// EasyBIM 命令入口：启动 Rhino.Inside，然后执行一次 Brep→Mesh。
    /// 命名空间必须与程序集名一致，命令字符串为 "EasyBim.RhinoInside.Commands.M0BrepToMeshCommand"。
    /// </summary>
    [CommandType("Rhino.Inside", "Brep 转 Mesh (M0)")]
    public sealed class M0BrepToMeshCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData)
        {
            // EasyBIM 的 EBDB.CmdRun 在 MTA 后台线程上调用 Execute（见“程序运行失败”堆栈
            // EBCore.EBDB.<>c__DisplayClass637_1.<CmdRun>b__0），而 WPF InputManager 与
            // RhinoCore 均要求 STA。先记录真实单元状态，再把全部 Rhino.Inside 工作编组到
            // 进程内唯一的专用 STA 线程执行；若调用本身已在该线程则直接执行。
            EasyBimLog.Write(
                "M0Command",
                "Execute 入口：ManagedThreadId=" + Thread.CurrentThread.ManagedThreadId
                + "，ApartmentState=" + Thread.CurrentThread.GetApartmentState());

            try
            {
                return RhinoStaInvoker.Invoke(() => ExecuteCore(commandData));
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("M0BrepToMeshCommand.Marshal", exception);
                MessageBox.Show(
                    "STA 调度失败：" + Environment.NewLine + exception,
                    "Rhino.Inside easyBIM - 调度异常",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return Result.Failed;
            }
        }

        static Result ExecuteCore(ExternalCommandData commandData)
        {
            try
            {
                EasyBimLog.Write(
                    "M0Command",
                    "STA 线程开始执行：ManagedThreadId=" + Thread.CurrentThread.ManagedThreadId
                    + "，ApartmentState=" + Thread.CurrentThread.GetApartmentState());

                var start = RhinoHost.Start(GetHostWindowHandle());
                if (!start.Success)
                {
                    MessageBox.Show(
                        BuildStartupFailureReport(start),
                        "Rhino.Inside easyBIM - 启动失败",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return Result.Failed;
                }

                var result = M0Verification.Run(addToDocument: false);
                MessageBox.Show(
                    result.ToReport(),
                    "Rhino.Inside easyBIM - M0",
                    MessageBoxButton.OK,
                    result.Success ? MessageBoxImage.Information : MessageBoxImage.Error);

                return result.Success ? Result.Succeeded : Result.Failed;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("M0BrepToMeshCommand", exception);
                MessageBox.Show(
                    "命令执行异常：" + Environment.NewLine + exception,
                    "Rhino.Inside easyBIM - 异常",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return Result.Failed;
            }
        }

        static string BuildStartupFailureReport(RhinoHostStartResult start)
        {
            var report = start.Message;

            if (start.Steps.Count > 0)
            {
                report += Environment.NewLine + Environment.NewLine + "已执行步骤：";
                for (var i = 0; i < start.Steps.Count; i++)
                    report += Environment.NewLine + "  " + (i + 1) + ". " + start.Steps[i];
            }

            if (start.Error != null)
            {
                report += Environment.NewLine + Environment.NewLine + start.Error;
            }

            report += Environment.NewLine + Environment.NewLine + "日志目录：" + EasyBimLog.DirectoryPath;
            return report;
        }

        static IntPtr GetHostWindowHandle()
        {
            // 本方法运行在专用 STA 线程（非 EasyBIM 主 WPF 线程）。
            // Application.Current.MainWindow 具有 Dispatcher 线程亲和，直接读取会抛
            // InvalidOperationException；因此优先使用无线程亲和的 Win32/Process 句柄，
            // 最后才通过 Dispatcher 回到拥有 WPF Application 的线程读取。
            try
            {
                // Process.GetCurrentProcess() 每次返回新实例，MainWindowHandle 实时枚举，
                // 不会复用已销毁窗口的缓存句柄。
                IntPtr processHandle = Process.GetCurrentProcess().MainWindowHandle;
                if (processHandle != IntPtr.Zero)
                    return processHandle;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("M0BrepToMeshCommand.GetHostWindowHandle.Process", exception);
            }

            try
            {
                var application = Application.Current;
                if (application == null)
                    return IntPtr.Zero;

                if (application.Dispatcher.CheckAccess())
                {
                    return GetWpfMainWindowHandle(application);
                }

                // 从专用 STA 线程同步回到主 WPF 线程；此时主 UI 线程在消息循环中空闲，不会死锁。
                return application.Dispatcher.Invoke(() => GetWpfMainWindowHandle(application));
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("M0BrepToMeshCommand.GetHostWindowHandle.Wpf", exception);
                return IntPtr.Zero;
            }
        }

        static IntPtr GetWpfMainWindowHandle(Application application)
        {
            var mainWindow = application.MainWindow;
            if (mainWindow == null)
                return IntPtr.Zero;

            var helper = new System.Windows.Interop.WindowInteropHelper(mainWindow);
            return helper.Handle;
        }
    }
}
