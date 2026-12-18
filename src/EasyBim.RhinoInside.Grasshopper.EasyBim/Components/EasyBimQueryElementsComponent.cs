using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Query Elements：按类别、图层、类型、参数筛选构件。
    /// 公开 API 的 GetElements 原生只支持视图/二维三维过滤，其余条件由适配器二次过滤（[待确认] 性能）。
    /// </summary>
    public sealed class EasyBimQueryElementsComponent : EasyBimComponentBase
    {
        public EasyBimQueryElementsComponent()
            : base(
                "EasyBIM Query Elements",
                "EB Query",
                "按类别、图层、类型与参数筛选 EasyBIM 构件，输出可继续连接的构件引用。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("1333d676-e2ea-4927-8a3d-0f1b49b0b052"); }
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
                "类别（DbElement.ClassName）精确筛选；可给多个，空表示不筛选",
                GH_ParamAccess.list);
            pManager[1].Optional = true;

            pManager.AddTextParameter(
                "Layer",
                "Layer",
                "图层名精确筛选；可给多个，空表示不筛选",
                GH_ParamAccess.list);
            pManager[2].Optional = true;

            pManager.AddTextParameter(
                "Type",
                "Type",
                "类型显示名（DbElement.ClassCName）精确筛选；可给多个，空表示不筛选",
                GH_ParamAccess.list);
            pManager[3].Optional = true;

            pManager.AddTextParameter(
                "Parameters",
                "Params",
                "参数精确筛选，格式 key=value（键忽略大小写）；可给多个",
                GH_ParamAccess.list);
            pManager[4].Optional = true;

            pManager.AddIntegerParameter(
                "Limit",
                "Limit",
                "最多返回数量；0 表示不限制",
                GH_ParamAccess.item,
                0);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Elements",
                "E",
                "匹配的 EasyBIM 构件",
                GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "匹配数量", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "筛选条件与结果摘要", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var categories = new List<string>();
            var layers = new List<string>();
            var types = new List<string>();
            var parameterFilters = new List<string>();
            var limit = 0;

            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, categories);
            DA.GetDataList(2, layers);
            DA.GetDataList(3, types);
            DA.GetDataList(4, parameterFilters);
            DA.GetData(5, ref limit);

            var parameters = ParseParameterFilters(parameterFilters);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);
            var query = new EasyBimElementQuery(categories, layers, types, parameters, limit);

            var elements = EasyBimGatewayAccess.Call(gateway => gateway.QueryElements(document, query)) ??
                           new List<EasyBimElementRef>();

            var output = new List<EasyBimElementGoo>();
            for (var i = 0; i < elements.Count; i++)
            {
                if (elements[i] != null && elements[i].IsValid)
                    output.Add(new EasyBimElementGoo(elements[i]));
            }

            DA.SetDataList(0, output);
            DA.SetData(1, output.Count);

            var report =
                "类别：" + JoinOrNone(categories) +
                "；图层：" + JoinOrNone(layers) +
                "；类型：" + JoinOrNone(types) +
                "；参数：" + (parameters.Count == 0 ? "无" : Describe(parameters)) +
                "；返回 " + output.Count + " 个构件" +
                (limit > 0 ? "（Limit=" + limit + "）" : string.Empty) + "。";
            DA.SetData(2, report);

            if (output.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "筛选条件没有匹配到构件。请检查 Category / Layer / Type / Parameters 的取值，" +
                    "或先用 EasyBIM Layers 与 EasyBIM Selection 确认项目内容。");
            }
        }

        static Dictionary<string, string> ParseParameterFilters(IEnumerable<string> filters)
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (filters == null)
                return result;

            foreach (var filter in filters)
            {
                if (string.IsNullOrEmpty(filter) || filter.Trim().Length == 0)
                    continue;

                var index = filter.IndexOf('=');
                if (index <= 0)
                {
                    throw new EasyBimGatewayException(
                        EasyBimGatewayErrorCode.InvalidArgument,
                        "参数筛选格式应为 key=value（例如 编号=A-01），收到：" + filter);
                }

                var key = filter.Substring(0, index).Trim();
                var value = filter.Substring(index + 1).Trim();
                if (key.Length == 0)
                {
                    throw new EasyBimGatewayException(
                        EasyBimGatewayErrorCode.InvalidArgument,
                        "参数筛选的键不能为空：" + filter);
                }

                result[key] = value;
            }

            return result;
        }

        static string Describe(Dictionary<string, string> parameters)
        {
            var parts = new List<string>();
            foreach (var pair in parameters)
                parts.Add(pair.Key + "=" + pair.Value);

            return string.Join(", ", parts.ToArray());
        }
    }
}
