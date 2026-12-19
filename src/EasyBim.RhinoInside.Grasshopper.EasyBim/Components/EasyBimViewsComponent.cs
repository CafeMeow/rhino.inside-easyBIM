using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Views：读取视图列表与活动视图。
    /// [待确认] View 的 ViewType/活动状态字段未在公开资料中确认。
    /// </summary>
    public sealed class EasyBimViewsComponent : EasyBimComponentBase
    {
        public EasyBimViewsComponent()
            : base(
                "EasyBIM Views",
                "EB Views",
                "读取 EasyBIM 视图列表、视图 Id、活动视图与视图类型。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("1692ec38-0b1e-472f-964f-21c6bde7c9e4"); }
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
            pManager.AddTextParameter("ViewNames", "Names", "视图名列表", GH_ParamAccess.list);
            pManager.AddTextParameter("ViewIds", "Ids", "视图 UniqueId 列表（稳定键）", GH_ParamAccess.list);
            pManager.AddTextParameter("ActiveView", "Active", "当前活动视图名；无活动视图时为空", GH_ParamAccess.item);
            pManager.AddTextParameter("ViewType", "Type", "视图类型列表，与 ViewNames 对应", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "视图数量", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            DA.GetData(0, ref documentGoo);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            var views = EasyBimGatewayAccess.Call(gateway => gateway.GetViews(document)) ??
                        new List<EasyBimView>();

            var names = new List<string>();
            var ids = new List<string>();
            var types = new List<string>();
            var active = string.Empty;

            for (var i = 0; i < views.Count; i++)
            {
                var view = views[i];
                if (view == null)
                    continue;

                names.Add(view.Name);
                ids.Add(view.ViewId);
                types.Add(view.ViewType);
                if (view.IsActive)
                    active = view.Name;
            }

            DA.SetDataList(0, names);
            DA.SetDataList(1, ids);
            DA.SetData(2, active);
            DA.SetDataList(3, types);
            DA.SetData(4, names.Count);

            if (names.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "EasyBIM 返回 0 个视图。请确认项目已打开，或记录 View 枚举接口的 [待确认] 项。");
            }
            else if (string.IsNullOrEmpty(active))
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "没有识别到活动视图。当前实现依赖 View 的活动状态字段（[待确认]）。");
            }
        }
    }
}
