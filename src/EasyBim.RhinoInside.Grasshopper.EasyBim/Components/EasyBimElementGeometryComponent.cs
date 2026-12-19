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
    /// EasyBIM Element Geometry：把构件几何转换为 Rhino Brep / Mesh / Curve / Point。
    /// 实体的三角网格会同时输出 Mesh 与有损 Brep；二维闭合轮廓会生成平面 Brep。
    /// </summary>
    public sealed class EasyBimElementGeometryComponent : EasyBimComponentBase
    {
        public EasyBimElementGeometryComponent()
            : base(
                "EasyBIM Element Geometry",
                "EB Geom",
                "读取 EasyBIM 构件几何，输出 Rhino Brep / Mesh / Curve / Point。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("65b4b494-c391-4229-bc1f-bdc574004553"); }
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
                "EasyBIM 构件（来自 Query Elements 或 Selection）",
                GH_ParamAccess.list);

            pManager.AddNumberParameter(
                "Tolerance",
                "Tol",
                "几何/平面 Brep 容差（mm）",
                GH_ParamAccess.item,
                0.01);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddBrepParameter("Brep", "Brep", "构件 Brep（三角网格转换为有损 Brep；闭合二维轮廓生成平面 Brep）", GH_ParamAccess.list);
            pManager.AddMeshParameter("Mesh", "Mesh", "构件三角网格", GH_ParamAccess.list);
            pManager.AddCurveParameter("Curves", "Curves", "构件折线（圆弧暂以离散点表达，[待确认]）", GH_ParamAccess.list);
            pManager.AddPointParameter("Points", "Points", "构件控制点", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "输出 Rhino 几何总数", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "几何读取摘要与降级信息", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var goos = new List<EasyBimElementGoo>();
            var tolerance = 0.01;

            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, goos);
            DA.GetData(2, ref tolerance);

            if (goos.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "未提供构件。请把 EasyBIM Query Elements 或 EasyBIM Selection 的 Elements 输出连接到 Element 输入。");
                return;
            }

            if (tolerance <= 0 || double.IsNaN(tolerance) || double.IsInfinity(tolerance))
            {
                throw new EasyBimGatewayException(
                    EasyBimGatewayErrorCode.InvalidArgument,
                    "Tolerance 必须是大于 0 的有限数值（单位 mm）。");
            }

            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);
            var options = new EasyBimGeometryOptions { Tolerance = tolerance };

            var breps = new List<Brep>();
            var meshes = new List<Mesh>();
            var curves = new List<Curve>();
            var points = new List<Point3d>();
            var problems = new List<string>();
            var elementCount = 0;

            for (var i = 0; i < goos.Count; i++)
            {
                var goo = goos[i];
                var element = goo == null ? null : goo.Value;
                if (element == null || !element.IsValid)
                {
                    problems.Add("第 " + (i + 1) + " 个构件引用无效（UniqueId 为空），已跳过。");
                    continue;
                }

                var geometry = EasyBimGatewayAccess.Call(
                    gateway => gateway.GetGeometry(document, element, options));

                if (geometry == null || geometry.IsEmpty)
                {
                    problems.Add("构件 " + element.UniqueId + " 没有几何。");
                    continue;
                }

                elementCount++;
                EasyBimGeometryConverter.Convert(geometry, tolerance, breps, meshes, curves, points, problems);
            }

            var count = breps.Count + meshes.Count + curves.Count + points.Count;
            DA.SetDataList(0, breps);
            DA.SetDataList(1, meshes);
            DA.SetDataList(2, curves);
            DA.SetDataList(3, points);
            DA.SetData(4, count);

            var report =
                "构件 " + elementCount + "/" + goos.Count +
                "，Brep " + breps.Count +
                "，Mesh " + meshes.Count +
                "，Curve " + curves.Count +
                "，Point " + points.Count + "。";
            DA.SetData(5, report + DescribeProblems(problems));

            if (count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "没有输出任何几何。请确认构件包含 ConPts / Lines / _solid 数据；" +
                    "若 EasyBIM 只提供渲染实体，需先确认 Solid.verticesF / indexF 的读取方式（[待确认]）。");
            }
            else if (problems.Count > 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "部分几何被跳过：" + DescribeProblems(problems).TrimStart(' ', '；'));
            }
        }

        static string DescribeProblems(IList<string> problems)
        {
            if (problems == null || problems.Count == 0)
                return string.Empty;

            var shown = new List<string>();
            for (var i = 0; i < problems.Count && i < 8; i++)
                shown.Add(problems[i]);

            var text = "；降级/跳过 " + problems.Count + " 项：" + string.Join("；", shown.ToArray());
            if (problems.Count > shown.Count)
                text += "；…";

            return text;
        }
    }
}
