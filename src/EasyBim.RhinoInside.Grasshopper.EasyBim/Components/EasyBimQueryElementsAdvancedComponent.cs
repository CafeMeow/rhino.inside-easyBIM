using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Query Elements Advanced：在基础查询上增加 Level / View / Selection / Parameter 过滤。
    /// Level / View 依赖构件参数里的标高/视图字段；公开 API 不保证暴露，无法判定时会给出
    /// Warning + [待确认]，不会静默忽略。
    /// </summary>
    public sealed class EasyBimQueryElementsAdvancedComponent : EasyBimComponentBase
    {
        static readonly string[] LevelKeys = { "标高", "楼层", "level", "storey" };
        static readonly string[] ViewKeys = { "视图", "视图名", "view", "viewname" };

        public EasyBimQueryElementsAdvancedComponent()
            : base(
                "EasyBIM Query Elements Advanced",
                "EB Query+",
                "按类别/图层/类型/参数查询构件，并额外支持 Level / View / Selection 过滤；无法生效的条件给 [待确认] 警告。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("6ed84345-ad1c-445c-bed4-dbb5c2228b51"); }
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

            pManager.AddTextParameter("Category", "Cat", "类别精确筛选；可多个，空表示不筛选", GH_ParamAccess.list);
            pManager[1].Optional = true;

            pManager.AddTextParameter("Layer", "Layer", "图层名精确筛选；可多个，空表示不筛选", GH_ParamAccess.list);
            pManager[2].Optional = true;

            pManager.AddTextParameter("Type", "Type", "类型显示名精确筛选；可多个，空表示不筛选", GH_ParamAccess.list);
            pManager[3].Optional = true;

            pManager.AddTextParameter("Parameters", "Params", "参数精确筛选，格式 key=value；可多个", GH_ParamAccess.list);
            pManager[4].Optional = true;

            pManager.AddTextParameter(
                "Level",
                "Level",
                "标高名过滤（匹配构件参数中的标高/楼层字段）；可多个。[待确认] 依赖参数键",
                GH_ParamAccess.list);
            pManager[5].Optional = true;

            pManager.AddTextParameter(
                "View",
                "View",
                "视图名过滤（匹配构件参数中的视图字段）；可多个。[待确认] 依赖参数键",
                GH_ParamAccess.list);
            pManager[6].Optional = true;

            pManager.AddBooleanParameter(
                "Selection",
                "Sel",
                "为 true 时只保留当前 EasyBIM 选择集内的构件",
                GH_ParamAccess.item,
                false);

            pManager.AddIntegerParameter("Limit", "Limit", "最多返回数量；0 表示不限制", GH_ParamAccess.item, 0);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Elements",
                "E",
                "命中全部过滤条件的构件",
                GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "返回数量", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "过滤条件、生效/跳过情况与数量", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var categories = new List<string>();
            var layers = new List<string>();
            var types = new List<string>();
            var parameterFilters = new List<string>();
            var levelFilters = new List<string>();
            var viewFilters = new List<string>();
            var useSelection = false;
            var limit = 0;

            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, categories);
            DA.GetDataList(2, layers);
            DA.GetDataList(3, types);
            DA.GetDataList(4, parameterFilters);
            DA.GetDataList(5, levelFilters);
            DA.GetDataList(6, viewFilters);
            DA.GetData(7, ref useSelection);
            DA.GetData(8, ref limit);

            var parameters = ParseParameterFilters(parameterFilters);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            // 先取全集（不含 Limit），再做选择集/标高/视图过滤，最后套 Limit。
            var query = new EasyBimElementQuery(categories, layers, types, parameters, 0);
            var elements = EasyBimGatewayAccess.Call(gateway => gateway.QueryElements(document, query)) ??
                           new List<EasyBimElementRef>();

            var notes = new List<string>();
            var candidates = new List<EasyBimElementRef>(elements);

            if (useSelection)
            {
                var selected = EasyBimGatewayAccess.Call(gateway => gateway.GetSelection(document)) ??
                               new List<EasyBimElementRef>();
                var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < selected.Count; i++)
                {
                    if (selected[i] != null && selected[i].IsValid)
                        ids.Add(selected[i].UniqueId);
                }

                var filtered = new List<EasyBimElementRef>();
                for (var i = 0; i < candidates.Count; i++)
                {
                    if (ids.Contains(candidates[i].UniqueId))
                        filtered.Add(candidates[i]);
                }

                notes.Add("Selection：选择集 " + ids.Count + " 个，交集后 " + filtered.Count + " 个");
                candidates = filtered;

                if (ids.Count == 0)
                {
                    AddRuntimeMessage(
                        GH_RuntimeMessageLevel.Warning,
                        "Selection=true，但当前 EasyBIM 选择集为空。请先在 EasyBIM 中选择构件，或把 Selection 设为 false。");
                }
            }

            var parameterCache = new Dictionary<string, IReadOnlyList<EasyBimParameter>>(StringComparer.OrdinalIgnoreCase);

            if (levelFilters.Count > 0)
            {
                candidates = FilterByParameterField(
                    document, candidates, levelFilters, LevelKeys, "Level", "标高", notes, parameterCache);
            }

            if (viewFilters.Count > 0)
            {
                candidates = FilterByParameterField(
                    document, candidates, viewFilters, ViewKeys, "View", "视图", notes, parameterCache);
            }

            if (limit > 0 && candidates.Count > limit)
            {
                notes.Add("Limit=" + limit + "，截断 " + (candidates.Count - limit) + " 个");
                candidates.RemoveRange(limit, candidates.Count - limit);
            }

            var output = new List<EasyBimElementGoo>();
            for (var i = 0; i < candidates.Count; i++)
            {
                if (candidates[i] != null && candidates[i].IsValid)
                    output.Add(new EasyBimElementGoo(candidates[i]));
            }

            DA.SetDataList(0, output);
            DA.SetData(1, output.Count);

            var report =
                "类别：" + JoinOrNone(categories) +
                "；图层：" + JoinOrNone(layers) +
                "；类型：" + JoinOrNone(types) +
                "；参数：" + (parameters.Count == 0 ? "无" : Describe(parameters)) +
                "；返回 " + output.Count + " 个构件。";
            if (notes.Count > 0)
                report += " 处理：" + string.Join("；", notes.ToArray()) + "。";

            DA.SetData(2, report);

            if (output.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "过滤后没有构件。请检查 Category / Layer / Type / Parameters / Level / View / Selection 的取值，" +
                    "或先用 EasyBIM Layers 与 EasyBIM Selection 确认项目内容。");
            }
        }

        /// <summary>
        /// 用构件参数中的某个字段做过滤。所有构件都没有该字段时只给 [待确认] 警告，不做静默筛选。
        /// </summary>
        List<EasyBimElementRef> FilterByParameterField(
            EasyBimDocumentInfo document,
            List<EasyBimElementRef> elements,
            List<string> wantedValues,
            string[] candidateKeys,
            string label,
            string fieldName,
            IList<string> notes,
            Dictionary<string, IReadOnlyList<EasyBimParameter>> cache)
        {
            var matched = new List<EasyBimElementRef>();
            var withField = 0;

            for (var i = 0; i < elements.Count; i++)
            {
                var element = elements[i];
                var parameters = ReadParameters(document, element, cache);
                var value = FindFieldValue(parameters, candidateKeys);
                if (value == null)
                    continue;

                withField++;
                for (var w = 0; w < wantedValues.Count; w++)
                {
                    var wanted = (wantedValues[w] ?? string.Empty).Trim();
                    if (wanted.Length == 0)
                        continue;

                    if (value.IndexOf(wanted, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        matched.Add(element);
                        break;
                    }
                }
            }

            if (elements.Count > 0 && withField == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    label + " 过滤未生效：[待确认] 构件的参数里没有找到" + fieldName +
                    "字段（尝试的键：" + string.Join("/", candidateKeys) + "）。当前结果未按" + fieldName +
                    "筛选；如需精确过滤，请先在 Windows 真机确认 EasyBIM 暴露的字段名。");
                notes.Add(label + "：未找到" + fieldName + "字段，已跳过（[待确认]）");
                return elements;
            }

            notes.Add(label + "：" + string.Join("/", wantedValues.ToArray()) +
                      " 命中 " + matched.Count + "/" + elements.Count + "（有字段 " + withField + " 个）");
            return matched;
        }

        IReadOnlyList<EasyBimParameter> ReadParameters(
            EasyBimDocumentInfo document,
            EasyBimElementRef element,
            Dictionary<string, IReadOnlyList<EasyBimParameter>> cache)
        {
            if (element == null || !element.IsValid)
                return new List<EasyBimParameter>();

            IReadOnlyList<EasyBimParameter> cached;
            if (cache.TryGetValue(element.UniqueId, out cached))
                return cached;

            var parameters = EasyBimGatewayAccess.Call(
                                 gateway => gateway.GetParameters(document, element)) ??
                             new List<EasyBimParameter>();

            cache[element.UniqueId] = parameters;
            return parameters;
        }

        static string FindFieldValue(IReadOnlyList<EasyBimParameter> parameters, string[] candidateKeys)
        {
            if (parameters == null)
                return null;

            for (var i = 0; i < parameters.Count; i++)
            {
                var parameter = parameters[i];
                if (parameter == null || string.IsNullOrEmpty(parameter.Key))
                    continue;

                for (var k = 0; k < candidateKeys.Length; k++)
                {
                    if (string.Equals(parameter.Key, candidateKeys[k], StringComparison.OrdinalIgnoreCase) ||
                        parameter.Key.IndexOf(candidateKeys[k], StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        return parameter.Value ?? string.Empty;
                    }
                }
            }

            return null;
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
