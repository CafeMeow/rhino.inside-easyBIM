using System;
using System.Collections.Generic;
using System.Globalization;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Element Quantity：由 Brep/Mesh（及折线）计算面积/体积/长度，按 mm 或 m 输出。
    /// 计算复用 EasyBimGeometryMeasure（网格三角形面积与有向四面体体积），
    /// [待确认] 与 Rhino AreaMassProperties / VolumeMassProperties 的偏差需真机对比。
    /// </summary>
    public sealed class EasyBimElementQuantityComponent : EasyBimComponentBase
    {
        public EasyBimElementQuantityComponent()
            : base(
                "EasyBIM Element Quantity",
                "EB Quantity",
                "读取构件几何并计算 Area / Volume / Length，单位可选 mm 或 m。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("2424e961-6416-4260-9e7c-8cad60790d7c"); }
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
                "Rhino 几何（Brep / Mesh / Curve）；与 Element 至少连接一个",
                GH_ParamAccess.list);
            pManager[2].Optional = true;

            pManager.AddTextParameter("Units", "Units", "输出单位：mm 或 m", GH_ParamAccess.item, "mm");
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddNumberParameter("Area", "Area", "表面积（mm² 或 m²）", GH_ParamAccess.list);
            pManager.AddNumberParameter("Volume", "Volume", "体积（mm³ 或 m³；未闭合网格为近似值）", GH_ParamAccess.list);
            pManager.AddNumberParameter("Length", "Length", "折线总长（mm 或 m）", GH_ParamAccess.list);
            pManager.AddTextParameter("Report", "Report", "逐项工程量、三角形数与单位说明", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var elementGoos = new List<EasyBimElementGoo>();
            var geometry = new List<GeometryBase>();
            var unitsText = "mm";

            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, elementGoos);
            DA.GetDataList(2, geometry);
            DA.GetData(3, ref unitsText);

            if (elementGoos.Count == 0 && geometry.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "Element 与 Geometry 都没有数据。请连接 EasyBIM Query Elements 的构件，或直接连接 Rhino 几何。");
                return;
            }

            EasyBimLengthUnit unit;
            try
            {
                unit = EasyBimUnits.Parse(unitsText);
            }
            catch (ArgumentException exception)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, exception.Message);
                return;
            }

            var areaFactor = EasyBimUnits.AreaFactor(unit);
            var volumeFactor = EasyBimUnits.VolumeFactor(unit);
            var lengthFactor = EasyBimUnits.LengthFactor(unit);
            var unitName = EasyBimUnits.Describe(unit);

            var areas = new List<double>();
            var volumes = new List<double>();
            var lengths = new List<double>();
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

                var easyBimGeometry = EasyBimGatewayAccess.Call(
                    gateway => gateway.GetGeometry(document, element, new EasyBimGeometryOptions()));

                Append(
                    easyBimGeometry,
                    element.UniqueId,
                    unitName, unit, areaFactor, volumeFactor, lengthFactor,
                    areas, volumes, lengths, report);
            }

            for (var i = 0; i < geometry.Count; i++)
            {
                var item = geometry[i];
                if (item == null)
                    continue;

                var notes = new List<string>();
                var converted = EasyBimRhinoGeometryConverter.Convert(new[] { item }, 0.01, notes);

                var label = "Rhino 几何 #" + (i + 1) + "（" + item.GetType().Name + "）";
                if (notes.Count > 0)
                    report.Add(label + "：" + string.Join("；", notes.ToArray()));

                Append(
                    converted,
                    label,
                    unitName, unit, areaFactor, volumeFactor, lengthFactor,
                    areas, volumes, lengths, report);
            }

            DA.SetDataList(0, areas);
            DA.SetDataList(1, volumes);
            DA.SetDataList(2, lengths);

            var summary = "单位：" + unitName +
                          "；面积单位 " + (unit == EasyBimLengthUnit.Meter ? "m²" : "mm²") +
                          "，体积单位 " + (unit == EasyBimLengthUnit.Meter ? "m³" : "mm³") +
                          "；共 " + areas.Count + " 项。体积按闭合网格有向四面体求和，未闭合网格为近似值（[待确认] 与 Rhino 质量属性对比）。";

            DA.SetData(
                3,
                summary + (report.Count == 0
                    ? string.Empty
                    : Environment.NewLine + string.Join(Environment.NewLine, report.ToArray())));

            if (areas.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "没有可计算的几何。请检查构件是否有 Mesh/Brep/Curve，或 Geometry 输入是否为空。");
            }
            else if (volumes.Count > 0 && AllZero(volumes))
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "体积全部为 0：网格可能未闭合或退化。请核对几何来源，必要时以 Rhino 质量属性复核（[待确认]）。");
            }
        }

        void Append(
            EasyBimGeometry geometry,
            string label,
            string unitName,
            EasyBimLengthUnit unit,
            double areaFactor,
            double volumeFactor,
            double lengthFactor,
            List<double> areas,
            List<double> volumes,
            List<double> lengths,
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

            var quantity = EasyBimGeometryMeasure.ComputeQuantity(geometry);
            var area = quantity.Area * areaFactor;
            var volume = quantity.Volume * volumeFactor;
            var length = quantity.Length * lengthFactor;

            areas.Add(area);
            volumes.Add(volume);
            lengths.Add(length);

            report.Add(
                label + "：面积 " + Format(area) + " " + (unit == EasyBimLengthUnit.Meter ? "m²" : "mm²") +
                "，体积 " + Format(volume) + " " + (unit == EasyBimLengthUnit.Meter ? "m³" : "mm³") +
                "，长度 " + Format(length) + " " + unitName +
                "（Mesh " + quantity.MeshCount + " / 三角面 " + quantity.TriangleCount +
                " / 折线 " + quantity.CurveCount + "）");
        }

        static bool AllZero(IEnumerable<double> values)
        {
            foreach (var value in values)
            {
                if (Math.Abs(value) > 1e-9)
                    return false;
            }

            return true;
        }

        static string Format(double value)
        {
            return value.ToString("F3", CultureInfo.InvariantCulture);
        }
    }
}
