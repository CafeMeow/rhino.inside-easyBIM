using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Element Parameters：读取构件参数集，输出键值对。
    /// [待确认] 公开资料只确认 GetElementProperties 字典，返回类型与键集合需真机核对。
    /// </summary>
    public sealed class EasyBimElementParametersComponent : EasyBimComponentBase
    {
        public EasyBimElementParametersComponent()
            : base(
                "EasyBIM Element Parameters",
                "EB Params",
                "读取 EasyBIM 构件参数集，按键值对输出。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("cc0b5f47-b9d0-45c3-8092-211f9da04b1d"); }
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
                "Element",
                "E",
                "EasyBIM 构件（来自 Query Elements 或 Selection）",
                GH_ParamAccess.list);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddTextParameter("Keys", "Keys", "参数键列表（按构件顺序展开）", GH_ParamAccess.list);
            pManager.AddTextParameter("Values", "Values", "参数值列表，与 Keys 一一对应", GH_ParamAccess.list);
            pManager.AddIntegerParameter("Count", "Count", "参数键值对总数", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "读取结果摘要", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var goos = new List<EasyBimElementGoo>();
            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, goos);

            if (goos.Count == 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "未提供构件。请把 EasyBIM Query Elements 或 EasyBIM Selection 的 Elements 输出连接到 Element 输入。");
                return;
            }

            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);
            var keys = new List<string>();
            var values = new List<string>();
            var reports = new List<string>();

            for (var i = 0; i < goos.Count; i++)
            {
                var goo = goos[i];
                var element = goo == null ? null : goo.Value;
                if (element == null || !element.IsValid)
                {
                    AddRuntimeMessage(
                        GH_RuntimeMessageLevel.Warning,
                        "第 " + (i + 1) + " 个构件引用无效（UniqueId 为空），已跳过。");
                    continue;
                }

                var parameters = EasyBimGatewayAccess.Call(
                    gateway => gateway.GetParameters(document, element)) ?? new List<EasyBimParameter>();

                var before = keys.Count;
                for (var p = 0; p < parameters.Count; p++)
                {
                    var parameter = parameters[p];
                    if (parameter == null)
                        continue;

                    keys.Add(parameter.Key);
                    values.Add(parameter.Value);
                }

                var added = keys.Count - before;
                reports.Add(element.UniqueId + "：" + added + " 个参数");
                if (added == 0)
                {
                    AddRuntimeMessage(
                        GH_RuntimeMessageLevel.Warning,
                        "构件 " + element.UniqueId + " 没有可读参数；若预期有参数，请检查 GetElementProperties 适配（[待确认]）。");
                }
            }

            DA.SetDataList(0, keys);
            DA.SetDataList(1, values);
            DA.SetData(2, keys.Count);
            DA.SetData(
                3,
                "读取 " + reports.Count + " 个构件，参数 " + keys.Count + " 项：" +
                (reports.Count == 0 ? "无" : string.Join("；", reports.ToArray())) + "。");
        }
    }
}
