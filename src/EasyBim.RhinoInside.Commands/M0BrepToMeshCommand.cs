using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using EBAPI.Core;
using EBAPI.Enums;
using EasyBim.RhinoInside.Core;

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
            var previousCursor = Mouse.OverrideCursor;

            try
            {
                Mouse.OverrideCursor = Cursors.Wait;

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
            finally
            {
                Mouse.OverrideCursor = previousCursor;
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
            try
            {
                var mainWindow = Application.Current == null ? null : Application.Current.MainWindow;
                if (mainWindow != null)
                {
                    var helper = new System.Windows.Interop.WindowInteropHelper(mainWindow);
                    if (helper.Handle != IntPtr.Zero)
                        return helper.Handle;
                }

                var process = Process.GetCurrentProcess();
                return process.MainWindowHandle;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("M0BrepToMeshCommand.GetHostWindowHandle", exception);
                return IntPtr.Zero;
            }
        }
    }
}
