using System;
using System.Collections.Generic;
using Grasshopper.Kernel;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// Brep → Mesh：复用 M0 的网格化路径，参数固定可复现（容差 + SimplePlanes）。
    /// 该组件不访问 EasyBIM，只做 Rhino 几何转换。
    /// </summary>
    public sealed class BrepToMeshComponent : GH_Component
    {
        public BrepToMeshComponent()
            : base(
                "Brep → Mesh",
                "Brep→Mesh",
                "把 Rhino Brep 网格化为三角网格；容差与 SimplePlanes 显式给定，保证结果可复现。",
                "EasyBIM",
                "Geometry")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("b70cf2b7-731f-4c3b-a1ed-038355b1900d"); }
        }

        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddBrepParameter("Brep", "Brep", "待网格化的 Rhino Brep", GH_ParamAccess.list);
            pManager.AddNumberParameter("Tolerance", "Tol", "网格容差（mm）", GH_ParamAccess.item, 0.01);
            pManager.AddBooleanParameter("SimplePlanes", "Simple", "平面区域使用简单网格", GH_ParamAccess.item, true);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddMeshParameter("Mesh", "Mesh", "网格化结果", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "输出 Mesh 数量", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "网格化摘要", GH_ParamAccess.item);
        }

        protected override void SolveInstance(IGH_DataAccess DA)
        {
            var breps = new List<Brep>();
            var tolerance = 0.01;
            var simplePlanes = true;

            DA.GetDataList(0, breps);
            DA.GetData(1, ref tolerance);
            DA.GetData(2, ref simplePlanes);

            if (breps.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "没有输入 Brep。请连接 Brep 或 EasyBIM Element Geometry 的 Brep 输出。");
                DA.SetDataList(0, new List<Mesh>());
                DA.SetData(1, 0);
                DA.SetData(2, "输入为空。");
                return;
            }

            if (tolerance <= 0 || double.IsNaN(tolerance) || double.IsInfinity(tolerance))
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "Tolerance 必须是大于 0 的有限数值（单位 mm）。");
                return;
            }

            var parameters = new MeshingParameters(tolerance)
            {
                SimplePlanes = simplePlanes
            };

            var meshes = new List<Mesh>();
            var vertexCount = 0;
            var faceCount = 0;
            var failed = 0;

            for (var i = 0; i < breps.Count; i++)
            {
                var brep = breps[i];
                if (brep == null || !brep.IsValid)
                {
                    failed++;
                    continue;
                }

                Mesh[] result;
                try
                {
                    result = Mesh.CreateFromBrep(brep, parameters);
                }
                catch (Exception exception)
                {
                    AddRuntimeMessage(
                        GH_RuntimeMessageLevel.Warning,
                        "第 " + (i + 1) + " 个 Brep 网格化失败：" + exception.Message);
                    failed++;
                    continue;
                }

                if (result == null || result.Length == 0)
                {
                    failed++;
                    continue;
                }

                for (var m = 0; m < result.Length; m++)
                {
                    var mesh = result[m];
                    if (mesh == null)
                        continue;

                    mesh.Normals.ComputeNormals();
                    mesh.Compact();
                    if (!mesh.IsValid || mesh.Faces.Count == 0)
                    {
                        failed++;
                        continue;
                    }

                    meshes.Add(mesh);
                    vertexCount += mesh.Vertices.Count;
                    faceCount += mesh.Faces.Count;
                }
            }

            DA.SetDataList(0, meshes);
            DA.SetData(1, meshes.Count);
            DA.SetData(
                2,
                "Brep " + breps.Count + " 个 → Mesh " + meshes.Count +
                " 个，顶点 " + vertexCount + "，面 " + faceCount +
                (failed > 0 ? "，失败/跳过 " + failed + " 个" : string.Empty) +
                "；Tolerance=" + tolerance + "，SimplePlanes=" + simplePlanes + "。");

            if (meshes.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "没有生成任何 Mesh。请检查 Brep 是否有效，或放宽容差后重试。");
            }
        }
    }
}
