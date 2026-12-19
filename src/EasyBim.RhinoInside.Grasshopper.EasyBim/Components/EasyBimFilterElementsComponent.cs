using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Filter Elements：按类别/图层/类型/参数键值过滤构件。
    /// 匹配逻辑在 EasyBimFilter（无宿主依赖，harness 可验证）；
    /// 支持 equals / contains / exists / not-exists / &gt; / &lt;。
    /// </summary>
    public sealed class EasyBimFilterElementsComponent : EasyBimComponentBase
    {
        public EasyBimFilterElementsComponent()
            : base(
                "EasyBIM Filter Elements",
                "EB Filter",
                "按 Category / Layer / Type / ParameterKey + Operator + Value 过滤构件，输出命中的构件与数量。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("811179fd-e890-4eaa-be07-422595b248ec"); }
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

            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Elements",
                "E",
                "待过滤构件（来自 Query / Selection）",
                GH_ParamAccess.list);

            pManager.AddTextParameter("Category", "Cat", "类别精确匹配；空表示不筛选", GH_ParamAccess.item);
            pManager[2].Optional = true;

            pManager.AddTextParameter("Layer", "Layer", "图层名精确匹配；空表示不筛选", GH_ParamAccess.item);
            pManager[3].Optional = true;

            pManager.AddTextParameter("Type", "Type", "类型显示名精确匹配；空表示不筛选", GH_ParamAccess.item);
            pManager[4].Optional = true;

            pManager.AddTextParameter("ParameterKey", "Key", "参数键；空表示不按参数筛选", GH_ParamAccess.item);
            pManager[5].Optional = true;

            pManager.AddTextParameter(
                "Operator",
                "Op",
                "比较方式：equals / contains / exists / not-exists / > / <",
                GH_ParamAccess.item,
                "exists");

            pManager.AddTextParameter("Value", "Value", "比较值；exists / not-exists 可留空", GH_ParamAccess.item);
            pManager[7].Optional = true;
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Elements",
                "E",
                "命中过滤条件的构件",
                GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "命中数量", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "过滤条件、命中数量与未命中原因示例", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var elementGoos = new List<EasyBimElementGoo>();
            var category = string.Empty;
            var layer = string.Empty;
            var typeName = string.Empty;
            var parameterKey = string.Empty;
            var operatorText = "exists";
            var value = string.Empty;

            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, elementGoos);
            DA.GetData(2, ref category);
            DA.GetData(3, ref layer);
            DA.GetData(4, ref typeName);
            DA.GetData(5, ref parameterKey);
            DA.GetData(6, ref operatorText);
            DA.GetData(7, ref value);

            if (elementGoos.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "Elements 为空。请连接 EasyBIM Query Elements / Selection / Query Elements Advanced 的输出。");
                return;
            }

            EasyBimFilterOperator op;
            try
            {
                op = EasyBimFilter.ParseOperator(operatorText);
            }
            catch (ArgumentException exception)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, exception.Message);
                return;
            }

            var needParameters = !string.IsNullOrEmpty((parameterKey ?? string.Empty).Trim()) ||
                                 op == EasyBimFilterOperator.Exists ||
                                 op == EasyBimFilterOperator.NotExists;

            EasyBimDocumentInfo document = null;
            if (needParameters)
                document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            var matched = new List<EasyBimElementGoo>();
            var reasons = new List<string>();
            var missingParameterCount = 0;

            for (var i = 0; i < elementGoos.Count; i++)
            {
                var element = elementGoos[i] == null ? null : elementGoos[i].Value;
                if (element == null || !element.IsValid)
                {
                    reasons.Add("第 " + (i + 1) + " 个构件引用无效");
                    continue;
                }

                IReadOnlyList<EasyBimParameter> parameters = null;
                if (needParameters)
                {
                    parameters = EasyBimGatewayAccess.Call(
                                     gateway => gateway.GetParameters(document, element)) ??
                                 new List<EasyBimParameter>();
                }

                string reason;
                var hit = EasyBimFilter.Match(
                    element,
                    parameters,
                    category,
                    layer,
                    typeName,
                    parameterKey,
                    op,
                    value,
                    out reason);

                if (hit)
                {
                    matched.Add(new EasyBimElementGoo(element));
                    continue;
                }

                if (!string.IsNullOrEmpty(reason) && reason.StartsWith("缺少参数", StringComparison.Ordinal))
                    missingParameterCount++;

                if (reasons.Count < 5)
                    reasons.Add(element.UniqueId + "：" + reason);
            }

            DA.SetDataList(0, matched);
            DA.SetData(1, matched.Count);

            var report =
                "条件：类别=" + Describe(category) +
                "，图层=" + Describe(layer) +
                "，类型=" + Describe(typeName) +
                "，参数=" + Describe(parameterKey) +
                " " + EasyBimFilter.DescribeOperator(op) +
                " " + Describe(value) +
                "；命中 " + matched.Count + "/" + elementGoos.Count + " 个构件";
            if (reasons.Count > 0)
                report += "；未命中示例：" + string.Join("；", reasons.ToArray());
            DA.SetData(2, report + "。");

            if (matched.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "没有构件命中过滤条件。请检查 Category / Layer / Type / ParameterKey / Operator / Value；" +
                    "参数筛选需要 EasyBIM 属性读取可用（[待确认]）。");
            }
            else if (op == EasyBimFilterOperator.NotExists && missingParameterCount > 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Remark,
                    "not-exists 命中 " + matched.Count + " 个构件（其中 " + missingParameterCount +
                    " 个确实缺少参数 " + parameterKey + "）。");
            }
        }

        static string Describe(string value)
        {
            return string.IsNullOrEmpty(value) ? "（不筛选）" : value;
        }
    }
}
