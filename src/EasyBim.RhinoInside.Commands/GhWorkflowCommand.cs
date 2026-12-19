using System;
using System.Windows;
using System.Windows.Interop;
using EBAPI.Core;
using EBAPI.Enums;
using EasyBim.RhinoInside.Core;

namespace EasyBim.RhinoInside.Commands
{
    /// <summary>
    /// EasyBIM 命令入口：打开「GH 工作流」窗口。
    /// 命令字符串为 "EasyBim.RhinoInside.Commands.GhWorkflowCommand"。
    /// </summary>
    [CommandType("Rhino.Inside", "GH 工作流")]
    public sealed class GhWorkflowCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData)
        {
            try
            {
                var hostHandle = HostWindow.GetHandle();
                var start = RhinoHost.Start(hostHandle);
                if (!start.Success)
                {
                    MessageBox.Show(
                        BuildStartupFailureReport(start),
                        "Rhino.Inside easyBIM - 启动失败",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return Result.Failed;
                }

                var window = new GhWorkflowWindow();
                if (hostHandle != IntPtr.Zero)
                    new WindowInteropHelper(window).Owner = hostHandle;

                window.ShowDialog();
                return Result.Succeeded;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("GhWorkflowCommand", exception);
                MessageBox.Show(
                    "打开 GH 工作流窗口失败：" + Environment.NewLine + exception,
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
                report += Environment.NewLine + Environment.NewLine + start.Error;

            report += Environment.NewLine + Environment.NewLine + "日志目录：" + EasyBimLog.DirectoryPath;
            return report;
        }
    }
}
