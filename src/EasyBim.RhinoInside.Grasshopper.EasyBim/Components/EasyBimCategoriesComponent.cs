using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Categories：读取类别、专业与类型数量。
    /// [待确认] 公开资料没有独立类别实体，当前按类型/类名归并。
    /// </summary>
    public sealed class EasyBimCategoriesComponent : EasyBimComponentBase
    {
        public EasyBimCategoriesComponent()
            : base(
                "EasyBIM Categories",
                "EB Cats",
                "读取 EasyBIM 类别、专业与每个类别的类型数量。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("4cd89083-f48c-437d-897a-65f5524a7448"); }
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
            pManager.AddTextParameter("CategoryNames", "Names", "类别名列表", GH_ParamAccess.list);
            pManager.AddTextParameter("Disciplines", "Disc", "专业名列表；宿主不提供时为空", GH_ParamAccess.list);
            pManager.AddIntegerParameter("TypeCounts", "Types", "每个类别的类型数量", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "类别数量", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            DA.GetData(0, ref documentGoo);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            var categories = EasyBimGatewayAccess.Call(gateway => gateway.GetCategories(document)) ??
                             new List<EasyBimCategory>();

            var names = new List<string>();
            var disciplines = new List<string>();
            var typeCounts = new List<int>();

            for (var i = 0; i < categories.Count; i++)
            {
                var category = categories[i];
                if (category == null)
                    continue;

                names.Add(category.Name);
                disciplines.Add(category.Discipline);
                typeCounts.Add(category.TypeCount);
            }

            DA.SetDataList(0, names);
            DA.SetDataList(1, disciplines);
            DA.SetDataList(2, typeCounts);
            DA.SetData(3, names.Count);

            if (names.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "EasyBIM 返回 0 个类别。若项目实际有类型，请检查类别归并规则（[待确认]：DbElementType 类别字段/ClassCName）。");
            }
        }
    }
}
