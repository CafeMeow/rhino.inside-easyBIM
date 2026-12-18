using System;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Document：读取当前 EasyBIM 项目文档，输出 DocumentId 作为稳定绑定键。
    /// 线程：网关调用经 EasyBimGatewayAccess / GhUiThread 调度到 Rhino UI 线程。
    /// </summary>
    public sealed class EasyBimDocumentComponent : EasyBimComponentBase
    {
        public EasyBimDocumentComponent()
            : base(
                "EasyBIM Document",
                "EB Doc",
                "读取当前 EasyBIM 项目文档；DocumentId 是 Rhino 文档与 EasyBIM 项目的稳定绑定键。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("f6385fd5-aed6-4bc3-a2b7-10fc86ca751d"); }
        }

        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            // 当前文档无需输入。
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimDocument(),
                "Document",
                "Doc",
                "EasyBIM 文档快照，可连接到其他 EasyBIM 组件",
                GH_ParamAccess.item);
            pManager.AddTextParameter("DocumentId", "Id", "EasyBIM 项目 UniqueId", GH_ParamAccess.item);
            pManager.AddTextParameter("Title", "Title", "项目标题", GH_ParamAccess.item);
            pManager.AddTextParameter("ProjectPath", "Path", "项目文件路径（仅用于显示）", GH_ParamAccess.item);
            pManager.AddTextParameter("HostVersion", "Ver", "EasyBIM 宿主版本原文", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            var document = EasyBimGatewayAccess.Call(gateway => gateway.GetCurrentDocument());
            if (document == null || !document.IsValid)
            {
                throw new EasyBimGatewayException(
                    EasyBimGatewayErrorCode.NoDocument,
                    "EasyBIM 没有返回有效的项目文档。请先在 EasyBIM 中打开项目，再右键本组件 → Recompute。");
            }

            DA.SetData(0, new EasyBimDocumentGoo(document));
            DA.SetData(1, document.DocumentId);
            DA.SetData(2, document.Title);
            DA.SetData(3, document.ProjectPath);
            DA.SetData(4, document.HostVersion);
        }
    }
}
