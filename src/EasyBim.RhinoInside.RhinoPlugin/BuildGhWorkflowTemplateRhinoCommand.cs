using System;
using System.IO;
using EasyBim.RhinoInside.Grasshopper;
using Rhino;
using Rhino.Commands;
using Rhino.Input;

namespace EasyBim.RhinoInside.RhinoPlugin
{
    /// <summary>
    /// 按模板名生成工作流 .ghx（Batch 4 的 3 个模板 + wall-area-parameter）。
    /// 需要 EasyBIM .gha 已安装到 Grasshopper Libraries；供 samples/gh/workflows/*/build-workflow.ps1 调用。
    /// </summary>
    public sealed class BuildGhWorkflowTemplateRhinoCommand : Command
    {
        public override string EnglishName
        {
            get { return "EasyBimBuildGhWorkflowTemplate"; }
        }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            var template = "layer-quantity";
            var prompt = "模板名（" + string.Join(" / ", GhWorkflowSampleBuilder.Templates) + "）";
            var templateResult = RhinoGet.GetString(prompt, false, ref template);
            if (templateResult != Result.Success)
                return templateResult;

            template = (template ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrEmpty(template))
            {
                RhinoApp.WriteLine("未提供模板名。可用模板：" + string.Join(" / ", GhWorkflowSampleBuilder.Templates));
                return Result.Cancel;
            }

            var path = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                template + ".ghx");

            var pathResult = RhinoGet.GetString("输出 .ghx 路径", false, ref path);
            if (pathResult != Result.Success)
                return pathResult;

            path = (path ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrEmpty(path))
            {
                RhinoApp.WriteLine("未提供 .ghx 输出路径。");
                return Result.Cancel;
            }

            try
            {
                RhinoApp.WriteLine(GhWorkflowSampleBuilder.BuildTemplate(template, path));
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
