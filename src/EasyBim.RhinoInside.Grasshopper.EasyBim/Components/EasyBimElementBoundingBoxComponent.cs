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
    /// EasyBIM Element BoundingBox：读取 EasyBIM 构件几何或直接连接的 Rhino 几何，输出轴对齐包围盒。
    /// 计算在 EasyBimGeometryMeasure 中完成（无宿主依赖，harness 可验证）。
    /// </summary>
    public sealed class EasyBimElementBoundingBoxComponent : EasyBimComponentBase
    {
        public EasyBimElementBoundingBoxComponent()
            : base(
                "EasyBIM Element BoundingBox",
                "EB BBox",
                "读取构件几何（或直接传入 Rhino 几何），输出 Min / Max / Center / Dimensions。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("f5c7f0e9-975d-47cd-8d8b-e74005ca85b9"); }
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

            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Element",
                "E",
                "EasyBIM 构件；与 Geometry 至少连接一个",
                GH_ParamAccess.list);
            pManager[1].Optional = true;

            pManager.AddGeometryParameter(
                "Geometry",
                "Geo",
                "Rhino 几何（Brep / Mesh / Curve / Point）；与 Element 至少连接一个",
                GH_ParamAccess.list);
            pManager[2].Optional = true;

            pManager.AddNumberParameter(
                "Tolerance",
                "Tol",
                "几何读取/离散容差（mm）",
                GH_ParamAccess.item,
                0.01);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddPointParameter("Min", "Min", "包围盒最小点", GH_ParamAccess.list);
            pManager.AddPointParameter("Max", "Max", "包围盒最大点", GH_ParamAccess.list);
            pManager.AddPointParameter("Center", "Center", "包围盒中心点", GH_ParamAccess.list);
            pManager.AddVectorParameter("Dimensions", "Size", "包围盒尺寸（X/Y/Z 方向长度）", GH_ParamAccess.list);
            pManager.AddTextParameter("Report", "Report", "逐项包围盒与诊断信息", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var elementGoos = new List<EasyBimElementGoo>();
            var geometry = new List<GeometryBase>();
            var tolerance = 0.01;

            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, elementGoos);
            DA.GetDataList(2, geometry);
            DA.GetData(3, ref tolerance);

            if (elementGoos.Count == 0 && geometry.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "Element 与 Geometry 都没有数据。请连接 EasyBIM Query Elements 的构件，或直接连接 Rhino 几何。");
                return;
            }

            if (tolerance <= 0)
                tolerance = 0.01;

            var mins = new List<Point3d>();
            var maxs = new List<Point3d>();
            var centers = new List<Point3d>();
            var sizes = new List<Vector3d>();
            var report = new List<string>();

            EasyBimDocumentInfo document = null;
            if (elementGoos.Count > 0)
                document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            for (var i = 0; i < elementGoos.Count; i++)
            {
                var element = elementGoos[i] == null ? null : elementGoos[i].Value;
                if (element == null || !element.IsValid)
                {
                    report.Add("第 " + (i + 1) + " 个构件引用无效，已跳过。");
                    continue;
                }

                var options = new EasyBimGeometryOptions
                {
                    Tolerance = tolerance,
                    IncludePoints = true,
                    IncludeCurves = true,
                    IncludeMeshes = true
                };

                var easyBimGeometry = EasyBimGatewayAccess.Call(
                    gateway => gateway.GetGeometry(document, element, options));
                Append(easyBimGeometry, element.UniqueId, mins, maxs, centers, sizes, report);
            }

            for (var i = 0; i < geometry.Count; i++)
            {
                var item = geometry[i];
                if (item == null)
                    continue;

                var notes = new List<string>();
                var converted = EasyBimRhinoGeometryConverter.Convert(
                    new[] { item },
                    tolerance,
                    notes);

                var label = "Rhino 几何 #" + (i + 1) + "（" + item.GetType().Name + "）";
                if (notes.Count > 0)
                    report.Add(label + "：" + string.Join("；", notes.ToArray()));

                Append(converted, label, mins, maxs, centers, sizes, report);
            }

            DA.SetDataList(0, mins);
            DA.SetDataList(1, maxs);
            DA.SetDataList(2, centers);
            DA.SetDataList(3, sizes);
            DA.SetData(4, report.Count == 0 ? "无包围盒。" : string.Join(Environment.NewLine, report.ToArray()));

            if (mins.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "没有可用的几何，无法计算包围盒。请检查构件是否有几何，或 Geometry 输入是否为空。");
            }
        }

        void Append(
            EasyBimGeometry geometry,
            string label,
            List<Point3d> mins,
            List<Point3d> maxs,
            List<Point3d> centers,
            List<Vector3d> sizes,
            List<string> report)
        {
            if (geometry == null || geometry.IsEmpty)
            {
                report.Add(label + "：几何为空。");
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    label + " 的几何为空，已跳过。若预期有几何，请检查 EasyBIM 几何读取适配（[待确认]）。");
                return;
            }

            var bounds = EasyBimGeometryMeasure.ComputeBounds(geometry);
            if (!bounds.IsValid)
            {
                report.Add(label + "：包围盒无效（坐标不是有限数）。");
                return;
            }

            mins.Add(new Point3d(bounds.MinX, bounds.MinY, bounds.MinZ));
            maxs.Add(new Point3d(bounds.MaxX, bounds.MaxY, bounds.MaxZ));

            var center = bounds.Center;
            centers.Add(new Point3d(center.X, center.Y, center.Z));
            sizes.Add(new Vector3d(bounds.Width, bounds.Height, bounds.Depth));

            report.Add(
                label + "：" + bounds +
                "，尺寸 " + Format(bounds.Width) + " × " + Format(bounds.Height) + " × " + Format(bounds.Depth));
        }

        static string Format(double value)
        {
            return value.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
