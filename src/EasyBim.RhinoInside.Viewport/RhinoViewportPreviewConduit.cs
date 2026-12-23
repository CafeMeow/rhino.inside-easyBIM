using System.Drawing;
using Rhino.Display;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Viewport
{
    /// <summary>
    /// 视口示例几何：用 DisplayConduit 直接绘制，不写入 Rhino 文档，
    /// 避免污染宿主文档或触发退出时的未保存提示。
    /// </summary>
    internal sealed class RhinoViewportPreviewConduit : DisplayConduit
    {
        readonly Brep preview;
        readonly BoundingBox bounds;
        readonly DisplayMaterial material;

        public RhinoViewportPreviewConduit()
        {
            var box = new Box(
                Plane.WorldXY,
                new Interval(0, 100),
                new Interval(0, 60),
                new Interval(0, 40));

            preview = Brep.CreateFromBox(box);
            bounds = preview == null ? BoundingBox.Empty : preview.GetBoundingBox(true);
            material = new DisplayMaterial(Color.FromArgb(210, 120, 160, 220));
        }

        protected override void CalculateBoundingBox(CalculateBoundingBoxEventArgs e)
        {
            if (!bounds.IsValid)
                return;

            e.IncludeBoundingBox(bounds);
        }

        protected override void PostDrawObjects(DrawEventArgs e)
        {
            if (preview == null)
                return;

            e.Display.DrawBrepShaded(preview, material);
            e.Display.DrawBrepWires(preview, Color.Black, 1);
        }
    }
}
