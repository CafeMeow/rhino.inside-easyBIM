using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Add Element：把 Rhino 几何 + 参数创建为 EasyBIM 构件。
    /// 未连接 Transaction 时自动开短事务并提交；连接时由外层事务提交/回滚。
    /// </summary>
    public sealed class EasyBimAddElementComponent : EasyBimComponentBase
    {
        public EasyBimAddElementComponent()
            : base(
                "EasyBIM Add Element",
                "EB Add",
                "创建 EasyBIM 构件：类别/类型 + Rhino 几何 + 参数。未接事务时自动使用短事务。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("e7b6c1d2-3f4a-4b8c-9d0e-5a6f7c8b9d01"); }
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
                new Param_EasyBimTransaction(),
                "Transaction",
                "Tx",
                "可选；连接 EasyBIM Transaction 时由外层提交/回滚，否则自动短事务",
                GH_ParamAccess.item);
            pManager[1].Optional = true;

            pManager.AddTextParameter("Category", "Cat", "类别（DbElement.ClassName 或自定义类型名）", GH_ParamAccess.item);
            pManager.AddTextParameter("Type", "Type", "类型显示名（DbElement.ClassCName，[待确认]）", GH_ParamAccess.item);
            pManager.AddIntegerParameter("LayerId", "Layer", "目标图层 Id；-1 表示宿主默认图层", GH_ParamAccess.item, -1);
            pManager.AddGeometryParameter(
                "Geometry",
                "Geo",
                "Brep / Mesh / Curve / Point；Brep 会先网格化",
                GH_ParamAccess.list);
            pManager.AddTextParameter(
                "Parameters",
                "Params",
                "初始参数，格式 key=value；可给多个",
                GH_ParamAccess.list);
            pManager[6].Optional = true;
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Element",
                "E",
                "新建的 EasyBIM 构件",
                GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "创建结果与降级信息", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            EasyBimTransactionGoo transactionGoo = null;
            var category = string.Empty;
            var typeName = string.Empty;
            var layerId = -1;
            var geometry = new List<GeometryBase>();
            var parameterTexts = new List<string>();

            DA.GetData(0, ref documentGoo);
            DA.GetData(1, ref transactionGoo);
            DA.GetData(2, ref category);
            DA.GetData(3, ref typeName);
            DA.GetData(4, ref layerId);
            DA.GetDataList(5, geometry);
            DA.GetDataList(6, parameterTexts);

            var parameters = new List<EasyBimParameter>();
            string parameterError;
            if (!TryParseParameters(parameterTexts, parameters, out parameterError))
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, parameterError);
                DA.SetData(1, parameterError);
                return;
            }

            var notes = new List<string>();
            var contractGeometry = EasyBimRhinoGeometryConverter.Convert(geometry, 0.01, notes);
            if (contractGeometry.IsEmpty)
            {
                var message = "没有可用几何。请连接 Brep / Mesh / Curve / Point；Brep 会先按 0.01 mm 容差网格化。";
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);
                DA.SetData(1, message);
                return;
            }

            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);
            EasyBimTransactionScope scope;
            try
            {
                scope = EasyBimTransactionScope.Begin(document, transactionGoo);
            }
            catch (EasyBimGatewayException exception)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, exception.Message);
                DA.SetData(1, exception.Message);
                return;
            }

            var draft = new EasyBimElementDraft(category, typeName, layerId, contractGeometry, parameters);
            var result = EasyBimGatewayAccess.Call(
                gateway => gateway.CreateElement(document, scope.Transaction, draft));
            result = scope.Complete(result, "创建构件");

            DA.SetData(1, result.ToString() + DescribeNotes(notes));

            if (!result.Success || result.Element == null)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    result.Message + DescribeNotes(notes));
                return;
            }

            DA.SetData(0, new EasyBimElementGoo(result.Element));
            if (notes.Count > 0)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "几何转换有降级：" + string.Join("；", notes));
            }
        }

        static bool TryParseParameters(
            IEnumerable<string> texts,
            IList<EasyBimParameter> parameters,
            out string error)
        {
            error = null;
            if (texts == null)
                return true;

            foreach (var text in texts)
            {
                if (string.IsNullOrEmpty(text) || text.Trim().Length == 0)
                    continue;

                var index = text.IndexOf('=');
                if (index <= 0)
                {
                    error = "参数格式应为 key=value（例如 编号=A-01），收到：" + text;
                    return false;
                }

                var key = text.Substring(0, index).Trim();
                var value = text.Substring(index + 1).Trim();
                if (key.Length == 0)
                {
                    error = "参数键不能为空：" + text;
                    return false;
                }

                parameters.Add(new EasyBimParameter(key, value));
            }

            return true;
        }

        static string DescribeNotes(IList<string> notes)
        {
            if (notes == null || notes.Count == 0)
                return string.Empty;

            return "；几何降级 " + notes.Count + " 项：" + string.Join("；", notes);
        }
    }
}
