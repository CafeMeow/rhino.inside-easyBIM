using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim
{
    /// <summary>
    /// Rhino 几何 → EasyBIM 中立几何 DTO。
    /// Brep 先网格化（与 M0 相同的 MeshingParameters 路径），Curve 优先折线，Point 直接收集。
    /// 该转换是有损的：Report 会记录不支持的类型。
    /// </summary>
    internal static class EasyBimRhinoGeometryConverter
    {
        internal static EasyBimGeometry Convert(
            IEnumerable<GeometryBase> geometry,
            double tolerance,
            IList<string> notes)
        {
            var points = new List<EasyBimPoint3d>();
            var curves = new List<EasyBimCurveData>();
            var meshes = new List<EasyBimMeshData>();

            if (geometry == null)
                return new EasyBimGeometry(points, curves, meshes);

            var meshing = new MeshingParameters(tolerance <= 0 ? 0.01 : tolerance)
            {
                SimplePlanes = true
            };

            foreach (var item in geometry)
            {
                if (item == null)
                    continue;

                var mesh = item as Mesh;
                if (mesh != null)
                {
                    AddMesh(mesh, meshes, notes);
                    continue;
                }

                var brep = item as Brep;
                if (brep != null)
                {
                    if (!brep.IsValid)
                    {
                        notes.Add("Brep 无效，已跳过。");
                        continue;
                    }

                    var brepMeshes = Mesh.CreateFromBrep(brep, meshing);
                    if (brepMeshes == null || brepMeshes.Length == 0)
                    {
                        notes.Add("Brep 网格化失败，已跳过。");
                        continue;
                    }

                    for (var i = 0; i < brepMeshes.Length; i++)
                        AddMesh(brepMeshes[i], meshes, notes);

                    continue;
                }

                var curve = item as Curve;
                if (curve != null)
                {
                    AddCurve(curve, curves, notes);
                    continue;
                }

                var point = item as Point;
                if (point != null)
                {
                    points.Add(new EasyBimPoint3d(point.Location.X, point.Location.Y, point.Location.Z));
                    continue;
                }

                notes.Add("不支持几何类型 " + item.GetType().Name + "，已跳过。");
            }

            return new EasyBimGeometry(points, curves, meshes);
        }

        static void AddMesh(Mesh mesh, IList<EasyBimMeshData> meshes, IList<string> notes)
        {
            if (mesh == null || !mesh.IsValid || mesh.Vertices.Count == 0 || mesh.Faces.Count == 0)
            {
                notes.Add("Mesh 为空或无效，已跳过。");
                return;
            }

            var vertices = new List<EasyBimPoint3d>();
            for (var i = 0; i < mesh.Vertices.Count; i++)
            {
                var vertex = mesh.Vertices[i];
                vertices.Add(new EasyBimPoint3d(vertex.X, vertex.Y, vertex.Z));
            }

            var indices = new List<int>();
            for (var i = 0; i < mesh.Faces.Count; i++)
            {
                var face = mesh.Faces[i];
                indices.Add(face.A);
                indices.Add(face.B);
                indices.Add(face.C);

                if (face.IsQuad)
                {
                    indices.Add(face.A);
                    indices.Add(face.C);
                    indices.Add(face.D);
                }
            }

            meshes.Add(new EasyBimMeshData(vertices, indices));
        }

        static void AddCurve(Curve curve, IList<EasyBimCurveData> curves, IList<string> notes)
        {
            var points = new List<EasyBimPoint3d>();
            bool closed;

            Polyline polyline;
            if (curve.TryGetPolyline(out polyline))
            {
                closed = polyline.IsClosed;
                foreach (var point in polyline)
                    points.Add(new EasyBimPoint3d(point.X, point.Y, point.Z));
            }
            else
            {
                closed = curve.IsClosed;
                var sampled = curve.DivideByCount(32, true);
                if (sampled != null)
                {
                    var parameters = sampled;
                    for (var i = 0; i < parameters.Length; i++)
                    {
                        var point = curve.PointAt(parameters[i]);
                        points.Add(new EasyBimPoint3d(point.X, point.Y, point.Z));
                    }
                }
            }

            if (points.Count < 2)
            {
                notes.Add("Curve 无法离散出至少 2 个点，已跳过。");
                return;
            }

            curves.Add(new EasyBimCurveData(points, closed));
        }
    }
}
