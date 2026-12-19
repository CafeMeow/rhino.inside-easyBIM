using System;
using System.Threading;
using EBAPI.Core;
using EasyBim.RhinoInside.Core;
using EasyBim.RhinoInside.GhEditor;
using GuiDB;

namespace EasyBim.RhinoInside.Commands
{
    /// <summary>
    /// EasyBIM 命令入口：打开「GH 编辑器」窗口。
    /// 命令字符串为 "EasyBim.RhinoInside.Commands.GhEditorCommand"。
    ///
    /// 命令放在 Commands 程序集：EasyBIM 只通过 PluginsConfig 注册首个命令程序集
    /// （EasyBim.RhinoInside.Commands.dll），独立程序集里的命令不会被索引。
    /// GhEditor 项目只保留窗口 / 会话 / 状态，不参与命令注册。
    ///
    /// 线程：EasyBIM 在 MTA 线程调用 Execute，而 RhinoCore / Grasshopper / WPF 输入都要求 STA，
    /// 因此整体编组到进程内唯一的 Rhino UI 线程执行；窗口在该线程上非模态显示。
    /// </summary>
    [CommandType("Rhino.Inside", "GH 编辑器")]
    public sealed class GhEditorCommand : IExternalCommand
    {
        static GhEditorWindow window;

        public Result Execute(ExternalCommandData commandData)
        {
            EasyBimLog.Write(
                "GhEditorCommand",
                "Execute 入口：ManagedThreadId=" + Thread.CurrentThread.ManagedThreadId
                + "，ApartmentState=" + Thread.CurrentThread.GetApartmentState());

            var ownerWindowHandle = ResolveOwnerWindowHandle();

            try
            {
                return RhinoUiThread.Invoke(() => ExecuteOnRhinoUiThread(ownerWindowHandle));
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditorCommand.Marshal", exception);
                System.Windows.MessageBox.Show(
                    "打开 GH 编辑器失败：" + Environment.NewLine + exception,
                    "Rhino.Inside easyBIM - GH 编辑器",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
                return Result.Failed;
            }
        }

        static Result ExecuteOnRhinoUiThread(IntPtr ownerWindowHandle)
        {
            if (window != null)
            {
                if (window.WindowState == System.Windows.WindowState.Minimized)
                    window.WindowState = System.Windows.WindowState.Normal;

                window.Activate();
                return Result.Succeeded;
            }

            var start = RhinoHost.Start(ownerWindowHandle);
            if (!start.Success)
            {
                System.Windows.MessageBox.Show(
                    BuildStartupFailureReport(start),
                    "Rhino.Inside easyBIM - 启动失败",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
                return Result.Failed;
            }

            window = new GhEditorWindow(ownerWindowHandle);
            window.Closed += delegate { window = null; };
            window.Show();

            EasyBimLog.Write("GhEditorCommand", "GH 编辑器窗口已显示。");
            return Result.Succeeded;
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
                report += Environment.NewLine + Environment.NewLine + start.Error;

            report += Environment.NewLine + Environment.NewLine + "日志目录：" + EasyBimLog.DirectoryPath;
            return report;
        }

        /// <summary>
        /// 解析 EasyBIM 主窗口句柄：先用与线程无关的 Process.MainWindowHandle，
        /// 再退回 HostWindow（内部会尝试 WPF 主窗口）。
        /// </summary>
        static IntPtr ResolveOwnerWindowHandle()
        {
            try
            {
                var handle = System.Diagnostics.Process.GetCurrentProcess().MainWindowHandle;
                if (handle != IntPtr.Zero)
                    return handle;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhEditorCommand.Owner.Process", exception);
            }

            return HostWindow.GetHandle();
        }
    }
}
