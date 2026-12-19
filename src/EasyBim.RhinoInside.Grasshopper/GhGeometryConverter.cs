using System;
using System.Collections;
using System.Collections.Generic;
using Rhino;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// GH 输出值 → Rhino 几何的转换与 Bake。刻意不引用 Grasshopper 类型，
    /// 便于在只有 RhinoCommon 的上下文里复用与排查。
    /// </summary>
    internal static class GhGeometryConverter
    {
        internal static void Convert(object value, IList<GeometryBase> geometries, IList<string> unsupported)
        {
            if (value == null)
                return;

            var geometry = value as GeometryBase;
            if (geometry != null)
            {
                if (geometry.IsValid)
                    geometries.Add(geometry);
                else
                    unsupported.Add("无效几何(" + Describe(geometry) + ")");

                return;
            }

            var box = value as Box?;
            if (box.HasValue)
            {
                var brep = Brep.CreateFromBox(box.Value);
                if (brep != null)
                    geometries.Add(brep);
                else
                    unsupported.Add("Box");

                return;
            }

            if (value is Point3d)
            {
                geometries.Add(new Point((Point3d)value));
                return;
            }

            if (value is Line)
            {
                geometries.Add(new LineCurve((Line)value));
                return;
            }

            if (value is Circle)
            {
                geometries.Add(((Circle)value).ToNurbsCurve());
                return;
            }

            if (value is Arc)
            {
                geometries.Add(new ArcCurve((Arc)value));
                return;
            }

            if (value is Rectangle3d)
            {
                geometries.Add(((Rectangle3d)value).ToNurbsCurve());
                return;
            }

            var text = value as string;
            if (text != null)
            {
                unsupported.Add("string");
                return;
            }

            var items = value as IEnumerable;
            if (items != null)
            {
                foreach (var item in items)
                    Convert(item, geometries, unsupported);

                return;
            }

            unsupported.Add(value.GetType().Name);
        }

        internal static string Describe(GeometryBase geometry)
        {
            if (geometry is Brep)
                return "Brep";
            if (geometry is Mesh)
                return "Mesh";
            if (geometry is Extrusion)
                return "Extrusion";
            if (geometry is Surface)
                return "Surface";
            if (geometry is Curve)
                return "Curve";
            if (geometry is PointCloud)
                return "PointCloud";
            if (geometry is Point)
                return "Point";
            if (geometry is SubD)
                return "SubD";

            return geometry.GetType().Name;
        }

        internal static void Bake(IEnumerable<GeometryBase> geometries, string name, GhRunResult result)
        {
            var document = RhinoDoc.ActiveDoc;
            if (document == null)
            {
                result.Warnings.Add("当前没有活动 Rhino 文档，跳过 Bake。");
                return;
            }

            uint undoSerial = 0;
            try
            {
                undoSerial = document.BeginUndoRecord("Rhino.Inside easyBIM: 运行 GH 定义");
            }
            catch (Exception exception)
            {
                result.Warnings.Add("无法开始 Undo 记录：" + exception.Message);
            }

            try
            {
                var added = 0;
                foreach (var geometry in geometries)
                {
                    var attributes = document.CreateDefaultAttributes();
                    if (!string.IsNullOrEmpty(name))
                        attributes.Name = name;

                    var id = document.Objects.Add(geometry, attributes);
                    if (id != Guid.Empty)
                    {
                        result.BakedObjectIds.Add(id);
                        added++;
                    }
                }

                result.BakedCount += added;
                if (added > 0)
                    document.Views.Redraw();
            }
            finally
            {
                if (undoSerial != 0)
                    document.EndUndoRecord(undoSerial);
            }
        }
    }
}
