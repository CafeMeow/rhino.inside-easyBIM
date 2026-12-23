using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim
{
    /// <summary>
    /// EasyBIM 中立几何 → Rhino 几何。
    /// 只依赖 Contracts 的 DTO，不接触 EBAPI 类型。
    /// </summary>
    internal static class EasyBimGeometryConverter
    {
        internal static void Convert(
            EasyBimGeometry geometry,
            double tolerance,
            IList<Brep> breps,
            IList<Mesh> meshes,
            IList<Curve> curves,
            IList<Point3d> points,
            IList<string> problems)
        {
            if (geometry == null)
            {
                problems.Add("网关返回空几何。");
                return;
            }

            for (var i = 0; i < geometry.Points.Count; i++)
            {
                var point = geometry.Points[i];
                if (point == null || !IsFinite(point))
                {
                    problems.Add("点坐标无效。");
                    continue;
                }

                points.Add(new Point3d(point.X, point.Y, point.Z));
            }

            for (var i = 0; i < geometry.Curves.Count; i++)
            {
                var curve = geometry.Curves[i];
                if (curve == null)
                    continue;

                var points3d = new List<Point3d>();
                for (var p = 0; p < curve.Points.Count; p++)
                {
                    var point = curve.Points[p];
                    if (point != null && IsFinite(point))
                        points3d.Add(new Point3d(point.X, point.Y, point.Z));
                }

                if (points3d.Count < 2)
                {
                    problems.Add("曲线点数不足 2，已跳过。");
                    continue;
                }

                if (curve.Closed && !points3d[0].EpsilonEquals(points3d[points3d.Count - 1], tolerance))
                    points3d.Add(points3d[0]);

                var polyline = new PolylineCurve(points3d);
                if (!polyline.IsValid)
                {
                    problems.Add("折线无效，已跳过。");
                    continue;
                }

                curves.Add(polyline);

                if (!curve.Closed)
                    continue;

                var planarBreps = Brep.CreatePlanarBreps(polyline, tolerance);
                if (planarBreps != null && planarBreps.Length > 0)
                {
                    for (var b = 0; b < planarBreps.Length; b++)
                    {
                        if (planarBreps[b] != null && planarBreps[b].IsValid)
                            breps.Add(planarBreps[b]);
                    }
                }
            }

            for (var i = 0; i < geometry.Meshes.Count; i++)
            {
                var meshData = geometry.Meshes[i];
                if (meshData == null || meshData.Vertices.Count == 0 || meshData.FaceIndices.Count < 3)
                {
                    problems.Add("网格数据为空或面索引不足。");
                    continue;
                }

                var mesh = new Mesh();
                for (var v = 0; v < meshData.Vertices.Count; v++)
                {
                    var vertex = meshData.Vertices[v];
                    if (vertex == null || !IsFinite(vertex))
                        continue;

                    mesh.Vertices.Add(vertex.X, vertex.Y, vertex.Z);
                }

                for (var f = 0; f + 2 < meshData.FaceIndices.Count; f += 3)
                {
                    var a = meshData.FaceIndices[f];
                    var b = meshData.FaceIndices[f + 1];
                    var c = meshData.FaceIndices[f + 2];
                    if (a < 0 || b < 0 || c < 0 ||
                        a >= mesh.Vertices.Count || b >= mesh.Vertices.Count || c >= mesh.Vertices.Count)
                    {
                        continue;
                    }

                    mesh.Faces.AddFace(a, b, c);
                }

                mesh.Normals.ComputeNormals();
                mesh.Compact();

                if (!mesh.IsValid || mesh.Faces.Count == 0)
                {
                    problems.Add("网格无效，已跳过。");
                    continue;
                }

                meshes.Add(mesh);

                // 三角网格 → Brep 是有损转换，仅用于需要 Brep 的下游；失败不阻断 Mesh 输出。
                var brep = Brep.CreateFromMesh(mesh, true);
                if (brep != null && brep.IsValid)
                    breps.Add(brep);
                else
                    problems.Add("网格无法转为 Brep（Mesh 仍可用）。");
            }
        }

        static bool IsFinite(EasyBimPoint3d point)
        {
            return !double.IsNaN(point.X) && !double.IsInfinity(point.X) &&
                   !double.IsNaN(point.Y) && !double.IsInfinity(point.Y) &&
                   !double.IsNaN(point.Z) && !double.IsInfinity(point.Z);
        }
    }
}
