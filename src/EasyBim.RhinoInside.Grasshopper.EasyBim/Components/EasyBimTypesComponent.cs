using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Types：按类别读取图元类型、类型 Id 与默认参数。
    /// [待确认] DbElementType 的显示名/类别/默认参数字段未在公开资料中确认。
    /// </summary>
    public sealed class EasyBimTypesComponent : EasyBimComponentBase
    {
        public EasyBimTypesComponent()
            : base(
                "EasyBIM Types",
                "EB Types",
                "按类别读取 EasyBIM 图元类型（DbElementType）及其默认参数。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("913bf3b9-ba57-4f22-9fcc-5b23cc732c46"); }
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

            pManager.AddTextParameter(
                "Category",
                "Cat",
                "类别名；留空表示读取全部类型",
                GH_ParamAccess.item,
                string.Empty);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("TypeNames", "Names", "类型显示名列表", GH_ParamAccess.list);
            pManager.AddTextParameter("TypeIds", "Ids", "类型 UniqueId 列表（稳定键）", GH_ParamAccess.list);
            pManager.AddTextParameter("Parameters", "Params", "每个类型的默认参数，格式 key=value; key=value", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "类型数量", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var category = string.Empty;
            DA.GetData(0, ref documentGoo);
            DA.GetData(1, ref category);

            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);
            var types = EasyBimGatewayAccess.Call(
                gateway => gateway.GetElementTypes(document, category)) ??
                new List<EasyBimElementTypeInfo>();

            var names = new List<string>();
            var ids = new List<string>();
            var parameters = new List<string>();

            for (var i = 0; i < types.Count; i++)
            {
                var type = types[i];
                if (type == null)
                    continue;

                names.Add(type.Name);
                ids.Add(type.TypeId);
                parameters.Add(DescribeParameters(type.Parameters));
            }

            DA.SetDataList(0, names);
            DA.SetDataList(1, ids);
            DA.SetDataList(2, parameters);
            DA.SetData(3, names.Count);

            if (names.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    string.IsNullOrEmpty(category)
                        ? "EasyBIM 返回 0 个类型。请检查 GetAllElementTypes 适配（[待确认]）。"
                        : "类别“" + category + "”下没有类型。请先用 EasyBIM Categories 确认类别名，或留空 Category 读取全部。");
            }
        }

        static string DescribeParameters(IReadOnlyList<EasyBimParameter> parameters)
        {
            if (parameters == null || parameters.Count == 0)
                return string.Empty;

            var parts = new List<string>();
            for (var i = 0; i < parameters.Count; i++)
            {
                var parameter = parameters[i];
                if (parameter != null)
                    parts.Add(parameter.Key + "=" + parameter.Value);
            }

            return string.Join("; ", parts);
        }
    }
}
