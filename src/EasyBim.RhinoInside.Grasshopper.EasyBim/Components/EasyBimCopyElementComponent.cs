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
    /// EasyBIM Copy Element：按 Offset / Rotation / Count 复制构件。
    /// 复用 Add（CreateElement）+ Transform（TransformElement）语义：
    /// 副本先按 Offset×序号平移，再绕自身包围盒中心、Z 轴旋转 Rotation 度。
    /// 一个事务内完成；任一失败整批回滚。
    /// </summary>
    public sealed class EasyBimCopyElementComponent : EasyBimComponentBase
    {
        public EasyBimCopyElementComponent()
            : base(
                "EasyBIM Copy Element",
                "EB Copy",
                "复制 EasyBIM 构件：Offset 平移、Rotation 绕副本自身中心旋转、Count 控制份数；复用 Add + Transform。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("bdff68c4-150c-45a7-bb97-938cfe463117"); }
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
                new Param_EasyBimTransaction(),
                "Transaction",
                "Tx",
                "可选；连接 EasyBIM Transaction 时由外层提交/回滚，否则自动短事务",
                GH_ParamAccess.item);
            pManager[1].Optional = true;

            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Element",
                "E",
                "源构件列表",
                GH_ParamAccess.list);

            pManager.AddVectorParameter(
                "Offset",
                "Offset",
                "每份副本相对前一份的平移向量（mm）",
                GH_ParamAccess.item,
                Vector3d.Zero);

            pManager.AddNumberParameter(
                "Rotation",
                "Rot",
                "每份副本绕自身中心、Z 轴的旋转角度（度）",
                GH_ParamAccess.item,
                0.0);

            pManager.AddIntegerParameter(
                "Count",
                "Count",
                "每个源构件复制份数；<=0 视为 1",
                GH_ParamAccess.item,
                1);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Elements",
                "E",
                "新建的副本构件",
                GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "成功创建的副本数量；回滚时为 0", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "逐份副本结果与事务信息", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            EasyBimTransactionGoo transactionGoo = null;
            var elementGoos = new List<EasyBimElementGoo>();
            var offset = Vector3d.Zero;
            var rotation = 0.0;
            var count = 1;

            DA.GetData(0, ref documentGoo);
            DA.GetData(1, ref transactionGoo);
            DA.GetDataList(2, elementGoos);
            DA.GetData(3, ref offset);
            DA.GetData(4, ref rotation);
            DA.GetData(5, ref count);

            if (elementGoos.Count == 0)
            {
                Fail(DA, "Element 为空。请连接 EasyBIM Query Elements / Selection 的构件。");
                return;
            }

            if (count <= 0)
                count = 1;

            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            EasyBimTransactionScope scope;
            try
            {
                scope = EasyBimTransactionScope.Begin(document, transactionGoo);
            }
            catch (EasyBimGatewayException exception)
            {
                Fail(DA, exception.Message);
                return;
            }

            var created = new List<EasyBimElementGoo>();
            var failures = new List<string>();
            var details = new List<string>();
            var attempts = 0;

            for (var i = 0; i < elementGoos.Count; i++)
            {
                var element = elementGoos[i] == null ? null : elementGoos[i].Value;
                if (element == null || !element.IsValid)
                {
                    failures.Add("第 " + (i + 1) + " 个构件引用无效（UniqueId 为空）。");
                    continue;
                }

                var geometry = EasyBimGatewayAccess.Call(
                    gateway => gateway.GetGeometry(document, element, new EasyBimGeometryOptions()));
                if (geometry == null || geometry.IsEmpty)
                {
                    failures.Add(element.UniqueId + "：几何为空，无法复制。请先用 EasyBIM Element Geometry 确认。");
                    continue;
                }

                IReadOnlyList<EasyBimParameter> parameters;
                try
                {
                    parameters = EasyBimGatewayAccess.Call(
                                     gateway => gateway.GetParameters(document, element)) ??
                                 new List<EasyBimParameter>();
                }
                catch (EasyBimGatewayException exception)
                {
                    parameters = new List<EasyBimParameter>();
                    details.Add(element.UniqueId + "：读取参数失败（" + exception.Message + "），副本不带参数。");
                }

                var bounds = EasyBimGeometryMeasure.ComputeBounds(geometry);

                for (var copy = 1; copy <= count; copy++)
                {
                    attempts++;

                    var dx = offset.X * copy;
                    var dy = offset.Y * copy;
                    var dz = offset.Z * copy;
                    var moved = Translate(geometry, dx, dy, dz);

                    var draft = new EasyBimElementDraft(
                        element.Category,
                        element.TypeName,
                        element.LayerId,
                        moved,
                        parameters);

                    EasyBimElementResult createResult;
                    try
                    {
                        createResult = EasyBimGatewayAccess.Call(
                            gateway => gateway.CreateElement(document, scope.Transaction, draft));
                    }
                    catch (EasyBimGatewayException exception)
                    {
                        failures.Add(element.UniqueId + " 副本 " + copy + "：" + exception.Message);
                        continue;
                    }

                    if (createResult == null || !createResult.Success)
                    {
                        failures.Add(
                            element.UniqueId + " 副本 " + copy + "：" +
                            (createResult == null ? "网关未返回结果" : createResult.Message));
                        continue;
                    }

                    if (Math.Abs(rotation) > 1e-9 && bounds.IsValid)
                    {
                        var center = bounds.Center;
                        var transform = RotationAboutZ(
                            center.X + dx,
                            center.Y + dy,
                            rotation * Math.PI / 180.0);

                        var target = createResult.Element;
                        EasyBimElementResult transformResult;
                        try
                        {
                            transformResult = EasyBimGatewayAccess.Call(
                                gateway => gateway.TransformElement(
                                    document, scope.Transaction, target, transform));
                        }
                        catch (EasyBimGatewayException exception)
                        {
                            failures.Add(element.UniqueId + " 副本 " + copy + " 变换失败：" + exception.Message);
                            continue;
                        }

                        if (transformResult == null || !transformResult.Success)
                        {
                            failures.Add(
                                element.UniqueId + " 副本 " + copy + " 变换失败：" +
                                (transformResult == null ? "网关未返回结果" : transformResult.Message));
                            continue;
                        }
                    }

                    created.Add(new EasyBimElementGoo(createResult.Element));
                    details.Add(
                        createResult.Element == null
                            ? element.UniqueId + " 副本 " + copy + " 已创建"
                            : createResult.Element.UniqueId + " ← " + element.UniqueId + " 副本 " + copy);
                }
            }

            if (failures.Count > 0 || created.Count == 0)
            {
                var rollback = scope.Complete(
                    EasyBimWriteResult.Fail(
                        EasyBimGatewayErrorCode.ApiFailure,
                        "复制构件失败"),
                    "复制构件");

                DA.SetDataList(0, new List<EasyBimElementGoo>());
                DA.SetData(1, 0);
                DA.SetData(
                    2,
                    "复制失败并回滚：尝试 " + attempts + " 份，成功 " + created.Count +
                    " 份，失败 " + failures.Count + " 份。" + rollback.Message +
                    (failures.Count > 0
                        ? Environment.NewLine + "失败原因：" + string.Join("；", failures.ToArray())
                        : string.Empty));

                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    failures.Count > 0
                        ? "复制构件失败，整批已回滚（原子）。第一处失败：" + failures[0]
                        : "没有创建任何副本，请检查 Count / Element 输入。");
                return;
            }

            var commit = scope.Complete(
                EasyBimWriteResult.Ok("复制 " + created.Count + " 份"),
                "复制构件");

            DA.SetDataList(0, created);
            DA.SetData(1, created.Count);
            DA.SetData(
                2,
                "复制完成：" + created.Count + " 份（源 " + elementGoos.Count + " 个，Offset=" +
                Format(offset.X) + "," + Format(offset.Y) + "," + Format(offset.Z) +
                "，Rotation=" + Format(rotation) + "°）。" + commit.Message +
                (details.Count > 0 ? Environment.NewLine + string.Join(Environment.NewLine, details.ToArray()) : string.Empty));

            if (!commit.Success)
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, commit.Message);
        }

        void Fail(IGH_DataAccess DA, string message)
        {
            DA.SetDataList(0, new List<EasyBimElementGoo>());
            DA.SetData(1, 0);
            DA.SetData(2, message);
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);
        }

        static EasyBimGeometry Translate(EasyBimGeometry geometry, double dx, double dy, double dz)
        {
            var points = new List<EasyBimPoint3d>();
            for (var i = 0; i < geometry.Points.Count; i++)
                points.Add(Move(geometry.Points[i], dx, dy, dz));

            var curves = new List<EasyBimCurveData>();
            for (var i = 0; i < geometry.Curves.Count; i++)
            {
                var curve = geometry.Curves[i];
                if (curve == null)
                    continue;

                var moved = new List<EasyBimPoint3d>();
                for (var p = 0; p < curve.Points.Count; p++)
                    moved.Add(Move(curve.Points[p], dx, dy, dz));

                curves.Add(new EasyBimCurveData(moved, curve.Closed));
            }

            var meshes = new List<EasyBimMeshData>();
            for (var i = 0; i < geometry.Meshes.Count; i++)
            {
                var mesh = geometry.Meshes[i];
                if (mesh == null)
                    continue;

                var moved = new List<EasyBimPoint3d>();
                for (var v = 0; v < mesh.Vertices.Count; v++)
                    moved.Add(Move(mesh.Vertices[v], dx, dy, dz));

                meshes.Add(new EasyBimMeshData(moved, mesh.FaceIndices));
            }

            return new EasyBimGeometry(points, curves, meshes);
        }

        static EasyBimPoint3d Move(EasyBimPoint3d point, double dx, double dy, double dz)
        {
            if (point == null)
                return null;

            return new EasyBimPoint3d(point.X + dx, point.Y + dy, point.Z + dz);
        }

        static EasyBimTransform RotationAboutZ(double centerX, double centerY, double radians)
        {
            var cos = Math.Cos(radians);
            var sin = Math.Sin(radians);

            return new EasyBimTransform(
                cos, -sin, 0, centerX - cos * centerX + sin * centerY,
                sin, cos, 0, centerY - sin * centerX - cos * centerY,
                0, 0, 1, 0,
                0, 0, 0, 1);
        }

        static string Format(double value)
        {
            return value.ToString("F3", System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
