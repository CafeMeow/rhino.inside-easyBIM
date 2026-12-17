using EasyBim.RhinoInside.Core;
using Rhino;
using Rhino.Commands;

namespace EasyBim.RhinoInside.RhinoPlugin
{
    /// <summary>
    /// 独立 Rhino 侧的 M0 验证命令，会把结果 Mesh 写入当前文档。
    /// </summary>
    public sealed class M0BrepToMeshRhinoCommand : Command
    {
        public override string EnglishName
        {
            get { return "EasyBimM0BrepToMesh"; }
        }

        protected override Result RunCommand(RhinoDoc doc, RunMode mode)
        {
            var result = M0Verification.Run(addToDocument: true);
            RhinoApp.WriteLine(result.ToReport());

            return result.Success ? Result.Success : Result.Failure;
        }
    }
}
