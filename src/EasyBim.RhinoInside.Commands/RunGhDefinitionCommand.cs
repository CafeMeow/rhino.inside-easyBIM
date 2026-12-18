using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using EBAPI.Core;
using EBAPI.Enums;
using EasyBim.RhinoInside.Core;
using EasyBim.RhinoInside.Grasshopper;

namespace EasyBim.RhinoInside.Commands
{
    /// <summary>
    /// EasyBIM 命令入口：选择 .ghx → headless 运行 → 报告输出 → Bake 到当前 Rhino 文档。
    /// 命令字符串为 "EasyBim.RhinoInside.Commands.RunGhDefinitionCommand"。
    /// </summary>
    [CommandType("Rhino.Inside", "运行 GH 定义")]
    public sealed class RunGhDefinitionCommand : IExternalCommand
    {
        public Result Execute(ExternalCommandData commandData)
        {
            var previousCursor = Mouse.OverrideCursor;

            try
            {
                Mouse.OverrideCursor = Cursors.Wait;

                var start = RhinoHost.Start(HostWindow.GetHandle());
                if (!start.Success)
                {
                    MessageBox.Show(
                        BuildStartupFailureReport(start),
                        "Rhino.Inside easyBIM - 启动失败",
                        MessageBoxButton.OK,
                        MessageBoxImage.Error);
                    return Result.Failed;
                }

                var path = PickGhxFile();
                if (string.IsNullOrEmpty(path))
                    return Result.Succeeded; // 用户取消选择，不作为失败

                var result = GhPlayer.Run(new GhRunRequest
                {
                    GhxPath = path,
                    Bake = true
                });

                MessageBox.Show(
                    result.ToReport(),
                    "Rhino.Inside easyBIM - GH Player",
                    MessageBoxButton.OK,
                    result.Success ? MessageBoxImage.Information : MessageBoxImage.Error);

                return result.Success ? Result.Succeeded : Result.Failed;
            }
            catch (Exception exception)
            {
                EasyBimLog.WriteException("RunGhDefinitionCommand", exception);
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

        static string PickGhxFile()
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = "选择 Grasshopper 定义 (.ghx)",
                Filter = "Grasshopper 定义 (*.ghx)|*.ghx|所有文件 (*.*)|*.*",
                CheckFileExists = true,
                Multiselect = false
            };

            return dialog.ShowDialog() == true ? dialog.FileName : null;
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
