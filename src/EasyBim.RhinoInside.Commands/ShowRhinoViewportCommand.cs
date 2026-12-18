using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using EBAPI.Core;
using EasyBim.RhinoInside.Core;
using EasyBim.RhinoInside.Viewport;
using GuiDB;

namespace EasyBim.RhinoInside.Commands
{
    /// <summary>
    /// EasyBIM 命令入口：打开 Rhino 视口面板（spike）。
    /// 窗口必须在 EasyBIM 的 WPF UI 线程创建；RhinoCore 启动与视口创建由面板内部
    /// 异步编组到 Rhino UI 线程，命令本身立即返回。
    /// </summary>
    [CommandType("Rhino.Inside", "Rhino 视口面板")]
    public sealed class ShowRhinoViewportCommand : IExternalCommand
    {
        static RhinoViewportWindow window;

        public Result Execute(ExternalCommandData commandData)
        {
            EasyBimLog.Write(
                "ViewportCommand",
                "Execute 入口：ManagedThreadId=" + Thread.CurrentThread.ManagedThreadId
                + "，ApartmentState=" + Thread.CurrentThread.GetApartmentState());

            try
            {
                var application = Application.Current;
                if (application == null)
                {
                    EasyBimLog.Write("ViewportCommand", "当前进程没有 WPF Application，无法显示视口面板。");
                    return Result.Failed;
                }

                if (application.Dispatcher.CheckAccess())
                    return ShowOnUiThread(application);

                return application.Dispatcher.Invoke(() => ShowOnUiThread(application));
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ShowRhinoViewportCommand", exception);
                MessageBox.Show(
                    "打开 Rhino 视口面板失败：" + Environment.NewLine + exception,
                    "Rhino.Inside easyBIM - 视口",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return Result.Failed;
            }
        }

        static Result ShowOnUiThread(Application application)
        {
            if (window != null)
            {
                if (window.WindowState == WindowState.Minimized)
                    window.WindowState = WindowState.Normal;

                window.Activate();
                return Result.Succeeded;
            }

            window = RhinoViewportWindow.ShowWindow(ResolveOwnerWindowHandle(application));
            window.Closed += OnWindowClosed;
            EasyBimLog.Write("ViewportCommand", "视口工具窗已显示。");
            return Result.Succeeded;
        }

        static void OnWindowClosed(object sender, EventArgs e)
        {
            window = null;
        }

        static IntPtr ResolveOwnerWindowHandle(Application application)
        {
            // Process.MainWindowHandle 无线程亲和，优先使用；WPF 主窗口作为后备。
            try
            {
                var handle = Process.GetCurrentProcess().MainWindowHandle;
                if (handle != IntPtr.Zero)
                    return handle;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportCommand.Owner.Process", exception);
            }

            try
            {
                if (application.MainWindow != null)
                    return new WindowInteropHelper(application.MainWindow).Handle;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("ViewportCommand.Owner.Wpf", exception);
            }

            return IntPtr.Zero;
        }
    }
}
