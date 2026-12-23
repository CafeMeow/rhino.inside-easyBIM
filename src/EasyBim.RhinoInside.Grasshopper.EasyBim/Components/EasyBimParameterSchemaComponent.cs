using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Parameter Schema：按类别/类型聚合构件参数，输出键、值类型、只读标记、默认值与数量。
    /// [待确认] 公开属性 API 未暴露只读标记，ReadOnly 当前全部为 false 并在 Report/Warning 中标注。
    /// </summary>
    public sealed class EasyBimParameterSchemaComponent : EasyBimComponentBase
    {
        public EasyBimParameterSchemaComponent()
            : base(
                "EasyBIM Parameter Schema",
                "EB Schema",
                "按类别/类型聚合 EasyBIM 构件参数，输出 Keys / Types / ReadOnly / Defaults / Count。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("e074a932-7da2-4f8b-9a5b-c2c60fc3cf6a"); }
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

            pManager.AddTextParameter("Category", "Cat", "类别筛选；可多个，空表示全部", GH_ParamAccess.list);
            pManager[1].Optional = true;

            pManager.AddTextParameter("Type", "Type", "类型显示名筛选；可多个，空表示全部", GH_ParamAccess.list);
            pManager[2].Optional = true;

            pManager.AddIntegerParameter(
                "Limit",
                "Limit",
                "参与统计的构件上限（防止大项目全量读取）；0 表示不限制",
                GH_ParamAccess.item,
                200);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("Keys", "Keys", "参数键（按首次出现顺序）", GH_ParamAccess.list);
            pManager.AddTextParameter("Types", "Types", "推断类型：number / boolean / text / empty", GH_ParamAccess.list);
            pManager.AddBooleanParameter("ReadOnly", "RO", "是否只读；[待确认] 当前恒为 false", GH_ParamAccess.list);
            pManager.AddTextParameter("Defaults", "Defaults", "出现次数最多的取值", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "参数键数量", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "统计摘要与 [待确认] 说明", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var categories = new List<string>();
            var types = new List<string>();
            var limit = 200;

            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, categories);
            DA.GetDataList(2, types);
            DA.GetData(3, ref limit);

            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);
            var query = new EasyBimElementQuery(categories, null, types, null, limit);
            var elements = EasyBimGatewayAccess.Call(gateway => gateway.QueryElements(document, query)) ??
                           new List<EasyBimElementRef>();

            var perElement = new List<IEnumerable<EasyBimParameter>>();
            for (var i = 0; i < elements.Count; i++)
            {
                var element = elements[i];
                if (element == null || !element.IsValid)
                    continue;

                perElement.Add(
                    EasyBimGatewayAccess.Call(gateway => gateway.GetParameters(document, element)) ??
                    new List<EasyBimParameter>());
            }

            int elementCount;
            var schema = EasyBimParameterSchema.Build(perElement, out elementCount);

            var keys = new List<string>();
            var valueTypes = new List<string>();
            var readOnly = new List<bool>();
            var defaults = new List<string>();

            for (var i = 0; i < schema.Count; i++)
            {
                keys.Add(schema[i].Key);
                valueTypes.Add(schema[i].ValueType);
                readOnly.Add(schema[i].ReadOnly);
                defaults.Add(schema[i].DefaultValue);
            }

            DA.SetDataList(0, keys);
            DA.SetDataList(1, valueTypes);
            DA.SetDataList(2, readOnly);
            DA.SetDataList(3, defaults);
            DA.SetData(4, keys.Count);

            var coverage = new List<string>();
            for (var i = 0; i < schema.Count && i < 5; i++)
                coverage.Add(schema[i].ToString());

            DA.SetData(
                5,
                "统计 " + elementCount + " 个构件，参数键 " + keys.Count + " 个" +
                (coverage.Count > 0 ? "；示例：" + string.Join("；", coverage.ToArray()) : string.Empty) +
                "。ReadOnly 为 [待确认]：公开属性 API 未暴露只读标记，当前统一输出 false。");

            if (elementCount == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "没有匹配的构件，无法统计参数。请检查 Category / Type，或先用 EasyBIM Query Elements 确认查询条件。");
            }
            else
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "ReadOnly 输出为 [待确认]：EasyBIM 公开属性 API 未提供只读标记，当前恒为 false。");
            }
        }
    }
}
