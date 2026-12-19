using System;
using System.IO;
using EasyBim.RhinoInside.Grasshopper;
using Rhino;
using Rhino.Commands;
using Rhino.Input;

namespace EasyBim.RhinoInside.RhinoPlugin
{
    /// <summary>
    /// 生成示例工作流 .ghx。需要 EasyBIM .gha 已安装到 Grasshopper Libraries。
    /// 供 samples/gh/workflows/wall-area-parameter/build-workflow.ps1 在 Windows 上调用。
    /// </summary>
    public sealed class BuildWallAreaWorkflowRhinoCommand : Command
    {
        public override string EnglishName
        {
            get { return "EasyBimBuildWallAreaWorkflow"; }
        }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                GhWorkflowSampleBuilder.WorkflowFileName);

            var result = RhinoGet.GetString("输出 .ghx 路径", false, ref path);
            if (result != Result.Success)
                return result;

            path = (path ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrEmpty(path))
            {
                RhinoApp.WriteLine("未提供 .ghx 输出路径。");
                return Result.Cancel;
            }

            try
            {
                RhinoApp.WriteLine(GhWorkflowSampleBuilder.BuildWallAreaWorkflow(path));
                return Result.Success;
            }
            catch (Exception exception)
            {
                RhinoApp.WriteLine("生成工作流失败：" + exception.Message);
                return Result.Failure;
            }
        }
    }
}
