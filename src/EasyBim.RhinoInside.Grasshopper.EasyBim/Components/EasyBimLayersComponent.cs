using System;
using System.Collections.Generic;
using System.Linq;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Layers：读取图层与专业列表。
    /// [待确认] 专业字段在 easybim-api 公开能力清单中未单列，Disciplines 可能为空。
    /// </summary>
    public sealed class EasyBimLayersComponent : EasyBimComponentBase
    {
        public EasyBimLayersComponent()
            : base(
                "EasyBIM Layers",
                "EB Layers",
                "读取 EasyBIM 图层列表（LayerId 为稳定键）与专业名。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("a93367b5-ab0d-4886-93ed-9f46d169337b"); }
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
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("LayerNames", "Names", "图层名列表（仅显示，可能重名）", GH_ParamAccess.list);
            pManager.AddIntegerParameter("LayerIds", "Ids", "图层 Id 列表（稳定键）", GH_ParamAccess.list);
            pManager.AddTextParameter("Disciplines", "Disc", "专业名列表；宿主不提供时为空字符串", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "图层数量", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "读取结果摘要", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            DA.GetData(0, ref documentGoo);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            var layers = EasyBimGatewayAccess.Call(gateway => gateway.GetLayers(document)) ??
                         new List<EasyBimLayer>();

            var names = new List<string>();
            var ids = new List<int>();
            var disciplines = new List<string>();
            for (var i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];
                if (layer == null)
                    continue;

                names.Add(layer.Name);
                ids.Add(layer.LayerId);
                disciplines.Add(layer.Discipline);
            }

            DA.SetDataList(0, names);
            DA.SetDataList(1, ids);
            DA.SetDataList(2, disciplines);
            DA.SetData(3, names.Count);

            var disciplineCount = disciplines.Where(d => !string.IsNullOrEmpty(d)).Distinct().Count();
            DA.SetData(
                4,
                "图层 " + names.Count + " 个" +
                (disciplineCount > 0 ? "，专业 " + disciplineCount + " 个" : "，专业字段未提供（[待确认]）") + "。");

            if (names.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "EasyBIM 返回 0 个图层。请确认项目已打开且至少有一个图层；若宿主版本不提供 GetAllLayers，请记录为 [待确认]。");
            }
        }
    }
}
