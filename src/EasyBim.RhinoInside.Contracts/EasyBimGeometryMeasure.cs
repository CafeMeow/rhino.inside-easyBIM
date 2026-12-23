using System;
using System.Collections.Generic;
using System.Globalization;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>轴对齐包围盒（单位与输入几何一致：EasyBIM 为 mm）。</summary>
    public sealed class EasyBimBounds
    {
        public EasyBimBounds(
            double minX, double minY, double minZ,
            double maxX, double maxY, double maxZ)
        {
            MinX = minX; MinY = minY; MinZ = minZ;
            MaxX = maxX; MaxY = maxY; MaxZ = maxZ;
            IsValid = true;
        }

        EasyBimBounds()
        {
            IsValid = false;
        }

        public static EasyBimBounds Empty
        {
            get { return new EasyBimBounds(); }
        }

        public bool IsValid { get; }

        public double MinX { get; }
        public double MinY { get; }
        public double MinZ { get; }
        public double MaxX { get; }
        public double MaxY { get; }
        public double MaxZ { get; }

        public EasyBimPoint3d Min
        {
            get { return new EasyBimPoint3d(MinX, MinY, MinZ); }
        }

        public EasyBimPoint3d Max
        {
            get { return new EasyBimPoint3d(MaxX, MaxY, MaxZ); }
        }

        public EasyBimPoint3d Center
        {
            get
            {
                return new EasyBimPoint3d(
                    (MinX + MaxX) * 0.5,
                    (MinY + MaxY) * 0.5,
                    (MinZ + MaxZ) * 0.5);
            }
        }

        public double Width
        {
            get { return MaxX - MinX; }
        }

        public double Height
        {
            get { return MaxY - MinY; }
        }

        public double Depth
        {
            get { return MaxZ - MinZ; }
        }

        public override string ToString()
        {
            if (!IsValid)
                return "空包围盒";

            return "Min(" + Format(MinX) + ", " + Format(MinY) + ", " + Format(MinZ) + ") " +
                   "Max(" + Format(MaxX) + ", " + Format(MaxY) + ", " + Format(MaxZ) + ")";
        }

        static string Format(double value)
        {
            return value.ToString("F3", CultureInfo.InvariantCulture);
        }
    }

    /// <summary>构件工程量（面积/体积/长度）与诊断信息。</summary>
    public sealed class EasyBimQuantity
    {
        public EasyBimQuantity(double area, double volume, double length, int meshCount, int triangleCount, int curveCount, int pointCount)
        {
            Area = area;
            Volume = volume;
            Length = length;
            MeshCount = meshCount;
            TriangleCount = triangleCount;
            CurveCount = curveCount;
            PointCount = pointCount;
        }

        /// <summary>表面积（网格三角形面积之和）。</summary>
        public double Area { get; }

        /// <summary>体积（闭合网格的有向四面体求和；未闭合时为近似值）。</summary>
        public double Volume { get; }

        /// <summary>长度（折线各段之和）。</summary>
        public double Length { get; }

        public int MeshCount { get; }

        public int TriangleCount { get; }

        public int CurveCount { get; }

        public int PointCount { get; }
    }

    /// <summary>
    /// 由中立几何 DTO 计算包围盒与工程量。
    /// 纯数学、无 Rhino 依赖，harness / net8 驱动可直接验证；
    /// [待确认] 与 Rhino AreaMassProperties / VolumeMassProperties 的差异需在 Windows 真机对比。
    /// </summary>
    public static class EasyBimGeometryMeasure
    {
        public static EasyBimBounds ComputeBounds(EasyBimGeometry geometry)
        {
            if (geometry == null)
                return EasyBimBounds.Empty;

            var hasPoint = false;
            var minX = double.MaxValue;
            var minY = double.MaxValue;
            var minZ = double.MaxValue;
            var maxX = double.MinValue;
            var maxY = double.MinValue;
            var maxZ = double.MinValue;

            for (var i = 0; i < geometry.Points.Count; i++)
                Include(geometry.Points[i], ref hasPoint, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ);

            for (var i = 0; i < geometry.Curves.Count; i++)
            {
                var curve = geometry.Curves[i];
                if (curve == null)
                    continue;

                for (var p = 0; p < curve.Points.Count; p++)
                    Include(curve.Points[p], ref hasPoint, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ);
            }

            for (var i = 0; i < geometry.Meshes.Count; i++)
            {
                var mesh = geometry.Meshes[i];
                if (mesh == null)
                    continue;

                for (var v = 0; v < mesh.Vertices.Count; v++)
                    Include(mesh.Vertices[v], ref hasPoint, ref minX, ref minY, ref minZ, ref maxX, ref maxY, ref maxZ);
            }

            if (!hasPoint)
                return EasyBimBounds.Empty;

            return new EasyBimBounds(minX, minY, minZ, maxX, maxY, maxZ);
        }

        public static EasyBimQuantity ComputeQuantity(EasyBimGeometry geometry)
        {
            if (geometry == null)
                return new EasyBimQuantity(0, 0, 0, 0, 0, 0, 0);

            var area = 0.0;
            var volume = 0.0;
            var length = 0.0;
            var triangleCount = 0;

            for (var i = 0; i < geometry.Meshes.Count; i++)
            {
                var mesh = geometry.Meshes[i];
                if (mesh == null)
                    continue;

                for (var f = 0; f + 2 < mesh.FaceIndices.Count; f += 3)
                {
                    var a = VertexAt(mesh, mesh.FaceIndices[f]);
                    var b = VertexAt(mesh, mesh.FaceIndices[f + 1]);
                    var c = VertexAt(mesh, mesh.FaceIndices[f + 2]);
                    if (a == null || b == null || c == null)
                        continue;

                    triangleCount++;
                    area += TriangleArea(a, b, c);
                    volume += SignedTetraVolume(a, b, c);
                }
            }

            for (var i = 0; i < geometry.Curves.Count; i++)
            {
                var curve = geometry.Curves[i];
                if (curve == null)
                    continue;

                for (var p = 0; p + 1 < curve.Points.Count; p++)
                {
                    var a = curve.Points[p];
                    var b = curve.Points[p + 1];
                    if (a == null || b == null)
                        continue;

                    length += Distance(a, b);
                }
            }

            return new EasyBimQuantity(
                area,
                Math.Abs(volume),
                length,
                geometry.Meshes.Count,
                triangleCount,
                geometry.Curves.Count,
                geometry.Points.Count);
        }

        static void Include(
            EasyBimPoint3d point,
            ref bool hasPoint,
            ref double minX, ref double minY, ref double minZ,
            ref double maxX, ref double maxY, ref double maxZ)
        {
            if (point == null)
                return;

            if (double.IsNaN(point.X) || double.IsInfinity(point.X) ||
                double.IsNaN(point.Y) || double.IsInfinity(point.Y) ||
                double.IsNaN(point.Z) || double.IsInfinity(point.Z))
                return;

            hasPoint = true;
            minX = Math.Min(minX, point.X);
            minY = Math.Min(minY, point.Y);
            minZ = Math.Min(minZ, point.Z);
            maxX = Math.Max(maxX, point.X);
            maxY = Math.Max(maxY, point.Y);
            maxZ = Math.Max(maxZ, point.Z);
        }

        static EasyBimPoint3d VertexAt(EasyBimMeshData mesh, int index)
        {
            if (index < 0 || index >= mesh.Vertices.Count)
                return null;

            return mesh.Vertices[index];
        }

        static double TriangleArea(EasyBimPoint3d a, EasyBimPoint3d b, EasyBimPoint3d c)
        {
            var abx = b.X - a.X; var aby = b.Y - a.Y; var abz = b.Z - a.Z;
            var acx = c.X - a.X; var acy = c.Y - a.Y; var acz = c.Z - a.Z;

            var cx = aby * acz - abz * acy;
            var cy = abz * acx - abx * acz;
            var cz = abx * acy - aby * acx;

            return 0.5 * Math.Sqrt(cx * cx + cy * cy + cz * cz);
        }

        /// <summary>以原点为顶点的有向四面体体积；闭合网格求和后取绝对值即体积。</summary>
        static double SignedTetraVolume(EasyBimPoint3d a, EasyBimPoint3d b, EasyBimPoint3d c)
        {
            return (a.X * (b.Y * c.Z - b.Z * c.Y) -
                    a.Y * (b.X * c.Z - b.Z * c.X) +
                    a.Z * (b.X * c.Y - b.Y * c.X)) / 6.0;
        }

        static double Distance(EasyBimPoint3d a, EasyBimPoint3d b)
        {
            var dx = b.X - a.X;
            var dy = b.Y - a.Y;
            var dz = b.Z - a.Z;
            return Math.Sqrt(dx * dx + dy * dy + dz * dz);
        }
    }

    /// <summary>长度单位：EasyBIM 与 Rhino 模型都按 mm 处理，m 仅用于输出换算。</summary>
    public enum EasyBimLengthUnit
    {
        Millimeter,
        Meter
    }

    public static class EasyBimUnits
    {
        public static EasyBimLengthUnit Parse(string text)
        {
            var value = (text ?? string.Empty).Trim();
            if (value.Length == 0)
                return EasyBimLengthUnit.Millimeter;

            if (string.Equals(value, "mm", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "millimeter", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "毫米", StringComparison.Ordinal))
                return EasyBimLengthUnit.Millimeter;

            if (string.Equals(value, "m", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "meter", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "metre", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "米", StringComparison.Ordinal))
                return EasyBimLengthUnit.Meter;

            throw new ArgumentException("未知单位：" + text + "。可用值：mm / m。");
        }

        public static string Describe(EasyBimLengthUnit unit)
        {
            return unit == EasyBimLengthUnit.Meter ? "m" : "mm";
        }

        public static double LengthFactor(EasyBimLengthUnit unit)
        {
            return unit == EasyBimLengthUnit.Meter ? 0.001 : 1.0;
        }

        public static double AreaFactor(EasyBimLengthUnit unit)
        {
            return unit == EasyBimLengthUnit.Meter ? 1e-6 : 1.0;
        }

        public static double VolumeFactor(EasyBimLengthUnit unit)
        {
            return unit == EasyBimLengthUnit.Meter ? 1e-9 : 1.0;
        }
    }
}
