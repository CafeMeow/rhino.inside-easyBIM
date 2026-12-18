using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>与宿主无关的三维点，单位为 mm。</summary>
    public sealed class EasyBimPoint3d
    {
        public EasyBimPoint3d(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }

        public double Y { get; }

        public double Z { get; }

        public override string ToString()
        {
            return "(" + X + ", " + Y + ", " + Z + ")";
        }
    }

    /// <summary>
    /// 折线。EasyBIM 的圆弧暂以离散点表达（GuiDB.DbLine 内部是否带弧参数未公开）；
    /// [待确认] 圆弧/圆的三点或圆心-半径编码，需要 Windows 真机核对后再补充无损转换。
    /// </summary>
    public sealed class EasyBimCurveData
    {
        public EasyBimCurveData(IEnumerable<EasyBimPoint3d> points, bool closed)
        {
            Points = ToReadOnly(points);
            Closed = closed;
        }

        public IReadOnlyList<EasyBimPoint3d> Points { get; }

        public bool Closed { get; }

        static IReadOnlyList<EasyBimPoint3d> ToReadOnly(IEnumerable<EasyBimPoint3d> points)
        {
            if (points == null)
                return new ReadOnlyCollection<EasyBimPoint3d>(new EasyBimPoint3d[0]);

            var list = new List<EasyBimPoint3d>();
            foreach (var point in points)
            {
                if (point != null)
                    list.Add(point);
            }

            return new ReadOnlyCollection<EasyBimPoint3d>(list);
        }
    }

    /// <summary>三角网格。FaceIndices 每三个整数构成一个三角形。</summary>
    public sealed class EasyBimMeshData
    {
        public EasyBimMeshData(IEnumerable<EasyBimPoint3d> vertices, IEnumerable<int> faceIndices)
        {
            Vertices = ToReadOnly(vertices);
            FaceIndices = ToReadOnly(faceIndices);
        }

        public IReadOnlyList<EasyBimPoint3d> Vertices { get; }

        public IReadOnlyList<int> FaceIndices { get; }

        static IReadOnlyList<T> ToReadOnly<T>(IEnumerable<T> values)
        {
            if (values == null)
                return new ReadOnlyCollection<T>(new T[0]);

            return new ReadOnlyCollection<T>(new List<T>(values));
        }
    }

    /// <summary>构件的只读几何集合。</summary>
    public sealed class EasyBimGeometry
    {
        public EasyBimGeometry(
            IEnumerable<EasyBimPoint3d> points,
            IEnumerable<EasyBimCurveData> curves,
            IEnumerable<EasyBimMeshData> meshes)
        {
            Points = ToReadOnly(points);
            Curves = ToReadOnly(curves);
            Meshes = ToReadOnly(meshes);
        }

        public IReadOnlyList<EasyBimPoint3d> Points { get; }

        public IReadOnlyList<EasyBimCurveData> Curves { get; }

        public IReadOnlyList<EasyBimMeshData> Meshes { get; }

        public bool IsEmpty
        {
            get { return Points.Count == 0 && Curves.Count == 0 && Meshes.Count == 0; }
        }

        static IReadOnlyList<T> ToReadOnly<T>(IEnumerable<T> values)
        {
            if (values == null)
                return new ReadOnlyCollection<T>(new T[0]);

            return new ReadOnlyCollection<T>(new List<T>(values));
        }
    }

    /// <summary>几何读取选项。</summary>
    public sealed class EasyBimGeometryOptions
    {
        public EasyBimGeometryOptions()
        {
            Tolerance = 0.01;
            IncludePoints = true;
            IncludeCurves = true;
            IncludeMeshes = true;
        }

        /// <summary>网格/离散容差（mm）。[待确认] 与 EasyBIM 内部离散精度的对应关系。</summary>
        public double Tolerance { get; set; }

        public bool IncludePoints { get; set; }

        public bool IncludeCurves { get; set; }

        public bool IncludeMeshes { get; set; }
    }
}
