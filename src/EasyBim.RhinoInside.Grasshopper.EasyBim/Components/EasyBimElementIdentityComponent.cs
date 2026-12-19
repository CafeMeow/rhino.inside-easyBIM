using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Element Identity：输出构件的 UniqueId、DocumentId、类别与图层。
    /// 数据来自构件 Goo（由 Query / Selection 读取），不重复访问宿主。
    /// </summary>
    public sealed class EasyBimElementIdentityComponent : EasyBimComponentBase
    {
        public EasyBimElementIdentityComponent()
            : base(
                "EasyBIM Element Identity",
                "EB Identity",
                "读取 EasyBIM 构件的 UniqueId、DocumentId、类别、类型与图层。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("64d832cc-57d7-43d0-a044-227244ae3a3a"); }
        }

        protected override void RegisterInputParams(GH_InputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Element",
                "E",
                "EasyBIM 构件（来自 Query Elements 或 Selection）",
                GH_ParamAccess.list);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("UniqueId", "Uid", "构件 UniqueId（唯一绑定键）", GH_ParamAccess.list);
            pManager.AddTextParameter("DocumentId", "DocId", "所属 EasyBIM 项目 UniqueId", GH_ParamAccess.list);
            pManager.AddTextParameter("Category", "Cat", "类别（DbElement.ClassName，[待确认]）", GH_ParamAccess.list);
            pManager.AddTextParameter("TypeName", "Type", "类型显示名（DbElement.ClassCName，[待确认]）", GH_ParamAccess.list);
            pManager.AddTextParameter("Layer", "Layer", "图层名", GH_ParamAccess.list);
            pManager.AddTextParameter("Report", "Report", "身份读取摘要", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            var goos = new List<EasyBimElementGoo>();
            DA.GetDataList(0, goos);

            if (goos.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "未提供构件。请把 EasyBIM Query Elements 或 EasyBIM Selection 的 Elements 输出连接到 Element 输入。");
                return;
            }

            var uniqueIds = new List<string>();
            var documentIds = new List<string>();
            var categories = new List<string>();
            var typeNames = new List<string>();
            var layerNames = new List<string>();
            var valid = 0;

            for (var i = 0; i < goos.Count; i++)
            {
                var goo = goos[i];
                var element = goo == null ? null : goo.Value;
                if (element == null || !element.IsValid)
                {
                    AddRuntimeMessage(
                        GH_RuntimeMessageLevel.Warning,
                        "第 " + (i + 1) + " 个构件引用无效（UniqueId 为空），已输出空字符串。");
                    uniqueIds.Add(string.Empty);
                    documentIds.Add(string.Empty);
                    categories.Add(string.Empty);
                    typeNames.Add(string.Empty);
                    layerNames.Add(string.Empty);
                    continue;
                }

                valid++;
                uniqueIds.Add(element.UniqueId);
                documentIds.Add(element.DocumentId);
                categories.Add(element.Category);
                typeNames.Add(element.TypeName);
                layerNames.Add(element.LayerName);
            }

            DA.SetDataList(0, uniqueIds);
            DA.SetDataList(1, documentIds);
            DA.SetDataList(2, categories);
            DA.SetDataList(3, typeNames);
            DA.SetDataList(4, layerNames);
            DA.SetData(5, "读取 " + valid + "/" + goos.Count + " 个构件的身份标识。");
        }
    }
}
