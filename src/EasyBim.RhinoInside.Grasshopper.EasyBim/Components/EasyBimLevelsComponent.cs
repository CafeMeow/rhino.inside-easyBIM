using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Levels：读取标高。
    /// [待确认] 公开能力清单没有独立 Level 枚举条目，真实数据来源待真机确认。
    /// </summary>
    public sealed class EasyBimLevelsComponent : EasyBimComponentBase
    {
        public EasyBimLevelsComponent()
            : base(
                "EasyBIM Levels",
                "EB Levels",
                "读取 EasyBIM 标高名称、标高值（mm）与 LevelId。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("d97eabe8-0190-4bab-9e86-ee2562e0a097"); }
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
            pManager.AddTextParameter("LevelNames", "Names", "标高名列表", GH_ParamAccess.list);
            pManager.AddNumberParameter("Elevations", "Elev", "标高值（mm）", GH_ParamAccess.list);
            pManager.AddTextParameter("LevelIds", "Ids", "LevelId 列表（稳定键）", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "标高数量", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            DA.GetData(0, ref documentGoo);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            var levels = EasyBimGatewayAccess.Call(gateway => gateway.GetLevels(document)) ??
                         new List<EasyBimLevel>();

            var names = new List<string>();
            var elevations = new List<double>();
            var ids = new List<string>();

            for (var i = 0; i < levels.Count; i++)
            {
                var level = levels[i];
                if (level == null)
                    continue;

                names.Add(level.Name);
                elevations.Add(level.Elevation);
                ids.Add(level.LevelId);
            }

            DA.SetDataList(0, names);
            DA.SetDataList(1, elevations);
            DA.SetDataList(2, ids);
            DA.SetData(3, names.Count);

            if (names.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "EasyBIM 返回 0 个标高。若项目实际有标高，请检查 Level 数据来源（[待确认]：GuiDB.Level 或楼层视图 TopLevel/BotLevel）。");
            }
        }
    }
}
