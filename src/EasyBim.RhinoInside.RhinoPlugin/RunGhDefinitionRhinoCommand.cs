using EasyBim.RhinoInside.Grasshopper;
using Rhino;
using Rhino.Commands;
using Rhino.Input;

namespace EasyBim.RhinoInside.RhinoPlugin
{
    /// <summary>
    /// 独立 Rhino 侧的 GH Player 命令：输入 .ghx 路径 → headless 求解 → Bake。
    /// 用于排除 EasyBIM 宿主因素，单独验证 GH 加载与求解。
    /// </summary>
    public sealed class RunGhDefinitionRhinoCommand : Command
    {
        public override string EnglishName
        {
            get { return "EasyBimRunGhDefinition"; }
        }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            var path = string.Empty;
            var result = RhinoGet.GetString("Grasshopper 定义路径 (.ghx)", false, ref path);
            if (result != Result.Success)
                return result;

            path = (path ?? string.Empty).Trim().Trim('"');
            if (string.IsNullOrEmpty(path))
            {
                RhinoApp.WriteLine("未提供 .ghx 路径。");
                return Result.Cancel;
            }

            var run = GhPlayer.Run(new GhRunRequest
            {
                GhxPath = path,
                Bake = true
            });

            RhinoApp.WriteLine(run.ToReport());
            return run.Success ? Result.Success : Result.Failure;
        }
    }
}
