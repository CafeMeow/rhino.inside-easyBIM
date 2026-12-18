using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Selection：读取 EasyBIM 当前选择集。
    /// 空选择是错误而不是空输出，避免下游把“未选择”误判为“没有构件”。
    /// </summary>
    public sealed class EasyBimSelectionComponent : EasyBimComponentBase
    {
        public EasyBimSelectionComponent()
            : base(
                "EasyBIM Selection",
                "EB Select",
                "读取 EasyBIM 当前选择集，输出可直接连接 Identity / Parameters / Geometry 的构件。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("899a0c56-1855-455d-b1fe-e54aa2e56418"); }
        }

        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimDocument(),
                "Document",
                "Doc",
                "可选；不连接时使用宿主当前文档",
                GH_ParamAccess.item);
            pManager[0].Optional = true;
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Elements",
                "E",
                "EasyBIM 当前选择集中的构件",
                GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "选中构件数量", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "选择集读取摘要", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            DA.GetData(0, ref documentGoo);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            var selected = EasyBimGatewayAccess.Call(gateway => gateway.GetSelection(document)) ??
                           new List<EasyBimElementRef>();

            var output = new List<EasyBimElementGoo>();
            for (var i = 0; i < selected.Count; i++)
            {
                if (selected[i] != null && selected[i].IsValid)
                    output.Add(new EasyBimElementGoo(selected[i]));
            }

            DA.SetDataList(0, output);
            DA.SetData(1, output.Count);
            DA.SetData(2, "EasyBIM 当前选择集：" + output.Count + " 个构件。");

            if (output.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "EasyBIM 当前选择集为空。请先在 EasyBIM 视图中选择构件，再右键本组件 → Recompute；" +
                    "若已选择仍为空，请检查选择集 API 是否要求 UI 线程（本组件已通过 GhUiThread 调度）。");
            }
        }
    }
}
