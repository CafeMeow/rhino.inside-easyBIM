using System;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// 与宿主无关的 4×4 变换（行主序，与 Rhino.Geometry.Transform 的 M00..M33 对应）。
    /// GH 组件把 Rhino Transform 逐项复制到本 DTO，网关再映射为 EasyBIM 原生变换。
    /// </summary>
    public sealed class EasyBimTransform
    {
        public EasyBimTransform(
            double m00, double m01, double m02, double m03,
            double m10, double m11, double m12, double m13,
            double m20, double m21, double m22, double m23,
            double m30, double m31, double m32, double m33)
        {
            M00 = m00; M01 = m01; M02 = m02; M03 = m03;
            M10 = m10; M11 = m11; M12 = m12; M13 = m13;
            M20 = m20; M21 = m21; M22 = m22; M23 = m23;
            M30 = m30; M31 = m31; M32 = m32; M33 = m33;
        }

        public double M00 { get; }
        public double M01 { get; }
        public double M02 { get; }
        public double M03 { get; }
        public double M10 { get; }
        public double M11 { get; }
        public double M12 { get; }
        public double M13 { get; }
        public double M20 { get; }
        public double M21 { get; }
        public double M22 { get; }
        public double M23 { get; }
        public double M30 { get; }
        public double M31 { get; }
        public double M32 { get; }
        public double M33 { get; }

        public static EasyBimTransform Identity
        {
            get
            {
                return new EasyBimTransform(
                    1, 0, 0, 0,
                    0, 1, 0, 0,
                    0, 0, 1, 0,
                    0, 0, 0, 1);
            }
        }

        public static EasyBimTransform Translation(double dx, double dy, double dz)
        {
            return new EasyBimTransform(
                1, 0, 0, dx,
                0, 1, 0, dy,
                0, 0, 1, dz,
                0, 0, 0, 1);
        }

        public bool IsIdentity
        {
            get
            {
                return Near(M00, 1) && Near(M01, 0) && Near(M02, 0) && Near(M03, 0) &&
                       Near(M10, 0) && Near(M11, 1) && Near(M12, 0) && Near(M13, 0) &&
                       Near(M20, 0) && Near(M21, 0) && Near(M22, 1) && Near(M23, 0) &&
                       Near(M30, 0) && Near(M31, 0) && Near(M32, 0) && Near(M33, 1);
            }
        }

        public EasyBimPoint3d TransformPoint(EasyBimPoint3d point)
        {
            if (point == null)
                throw new ArgumentNullException("point");

            var x = M00 * point.X + M01 * point.Y + M02 * point.Z + M03;
            var y = M10 * point.X + M11 * point.Y + M12 * point.Z + M13;
            var z = M20 * point.X + M21 * point.Y + M22 * point.Z + M23;
            var w = M30 * point.X + M31 * point.Y + M32 * point.Z + M33;

            if (Math.Abs(w) > 1e-12 && Math.Abs(w - 1) > 1e-12)
            {
                x /= w;
                y /= w;
                z /= w;
            }

            return new EasyBimPoint3d(x, y, z);
        }

        static bool Near(double value, double expected)
        {
            return Math.Abs(value - expected) <= 1e-12;
        }
    }
}
