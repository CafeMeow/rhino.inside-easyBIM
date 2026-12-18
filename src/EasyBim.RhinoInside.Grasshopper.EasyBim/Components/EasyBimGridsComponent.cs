using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Grids：读取轴网名称与轴线。
    /// [待确认] 公开能力清单没有独立轴网枚举条目，真实数据来源待真机确认。
    /// </summary>
    public sealed class EasyBimGridsComponent : EasyBimComponentBase
    {
        public EasyBimGridsComponent()
            : base(
                "EasyBIM Grids",
                "EB Grids",
                "读取 EasyBIM 轴网名称与轴线（Rhino PolylineCurve）。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("4bcdfab4-d566-4ab6-90aa-2f7a7f6825a1"); }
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
            pManager.AddTextParameter("GridNames", "Names", "轴网名列表", GH_ParamAccess.list);
            pManager.AddCurveParameter("Curves", "Curves", "轴线（与 GridNames 对应）", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "有效轴网数量", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            DA.GetData(0, ref documentGoo);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            var grids = EasyBimGatewayAccess.Call(gateway => gateway.GetGrids(document)) ??
                        new List<EasyBimGrid>();

            var names = new List<string>();
            var curves = new List<Curve>();
            var skipped = 0;

            for (var i = 0; i < grids.Count; i++)
            {
                var grid = grids[i];
                if (grid == null || grid.Curve == null || grid.Curve.Points.Count < 2)
                {
                    skipped++;
                    continue;
                }

                var points = new List<Point3d>();
                for (var p = 0; p < grid.Curve.Points.Count; p++)
                {
                    var point = grid.Curve.Points[p];
                    if (point != null)
                        points.Add(new Point3d(point.X, point.Y, point.Z));
                }

                if (points.Count < 2)
                {
                    skipped++;
                    continue;
                }

                if (grid.Curve.Closed &&
                    !points[0].EpsilonEquals(points[points.Count - 1], 0.001))
                {
                    points.Add(points[0]);
                }

                var curve = new PolylineCurve(points);
                if (!curve.IsValid)
                {
                    skipped++;
                    continue;
                }

                names.Add(grid.Name);
                curves.Add(curve);
            }

            DA.SetDataList(0, names);
            DA.SetDataList(1, curves);
            DA.SetData(2, names.Count);

            if (names.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "EasyBIM 返回 0 条有效轴线。若项目实际有轴网，请检查轴网数据来源（[待确认]）。");
            }
            else if (skipped > 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "有 " + skipped + " 条轴网因缺少有效轴线被跳过。");
            }
        }
    }
}
