using System;
using System.Diagnostics;
using System.Globalization;
using Rhino;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Core
{
    /// <summary>
    /// M0 最小验证：创建一个 Box Brep，再转成 Mesh 并校验结果。
    /// 不依赖 EasyBIM 类型，EasyBIM 命令和 .rhp 命令共用同一实现。
    /// </summary>
    public static class M0Verification
    {
        public static M0Result Run(bool addToDocument)
        {
            var result = new M0Result();
            var watch = Stopwatch.StartNew();

            try
            {
                result.RhinoVersion = RhinoApp.Version.ToString();
                result.Steps.Add("RhinoCommon 已加载，Rhino 版本 " + result.RhinoVersion);

                var box = new Box(
                    Plane.WorldXY,
                    new Interval(0, 100),
                    new Interval(0, 60),
                    new Interval(0, 40));

                result.Steps.Add("创建 Box(100 × 60 × 40)");
                var brep = Brep.CreateFromBox(box);
                if (brep == null)
                    throw new InvalidOperationException("Brep.CreateFromBox 返回 null。");

                result.BrepValid = brep.IsValid;
                result.Steps.Add("Brep.CreateFromBox 完成，IsValid = " + result.BrepValid);
                if (!result.BrepValid)
                    throw new InvalidOperationException("生成的 Brep 无效。");

                var meshes = Mesh.CreateFromBrep(brep, MeshingParameters.FastRenderMesh);
                result.MeshCount = meshes == null ? 0 : meshes.Length;
                result.Steps.Add("Mesh.CreateFromBrep 完成，返回 " + result.MeshCount + " 个 Mesh");

                if (result.MeshCount == 0)
                    throw new InvalidOperationException("Mesh.CreateFromBrep 未返回任何 Mesh。");

                var mesh = new Mesh();
                for (var i = 0; i < meshes.Length; i++)
                    mesh.Append(meshes[i]);

                result.VertexCount = mesh.Vertices.Count;
                result.FaceCount = mesh.Faces.Count;

                var bounds = mesh.GetBoundingBox(true);
                result.Bounds = string.Format(
                    CultureInfo.InvariantCulture,
                    "({0:F1}, {1:F1}, {2:F1}) - ({3:F1}, {4:F1}, {5:F1})",
                    bounds.Min.X, bounds.Min.Y, bounds.Min.Z,
                    bounds.Max.X, bounds.Max.Y, bounds.Max.Z);

                result.Steps.Add("合并 Mesh，顶点 " + result.VertexCount + "，面 " + result.FaceCount);

                if (!mesh.IsValid)
                    throw new InvalidOperationException("合并后的 Mesh 无效。");

                if (addToDocument)
                {
                    var document = RhinoDoc.ActiveDoc;
                    if (document == null)
                    {
                        result.Steps.Add("当前没有活动 Rhino 文档，跳过写入。");
                    }
                    else
                    {
                        result.AddedMeshId = document.Objects.AddMesh(mesh);
                        document.Views.Redraw();
                        result.AddedToDocument = result.AddedMeshId != Guid.Empty;
                        result.Steps.Add("Mesh 已写入活动文档，ObjectId = " + result.AddedMeshId);
                    }
                }

                result.Success = result.BrepValid && result.FaceCount > 0;
                result.Message = result.Success ? "Brep→Mesh 验证通过。" : "Mesh 面数为 0。";
                result.Steps.Add(result.Message);
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Message = "Brep→Mesh 验证失败：" + exception.Message;
                result.Error = exception;
                result.Steps.Add("异常：" + exception);
            }
            finally
            {
                watch.Stop();
                result.DurationMs = watch.ElapsedMilliseconds;
                result.LogFile = EasyBimLog.Write(
                    "M0",
                    result.ToReport() + Environment.NewLine);
            }

            return result;
        }
    }
}
