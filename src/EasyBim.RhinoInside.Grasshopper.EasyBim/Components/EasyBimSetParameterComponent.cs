using System;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Set Parameter：写构件参数。未接事务时自动短事务并提交。
    /// 失败返回 Success=false + 结构化错误码信息，并回滚当前事务。
    /// </summary>
    public sealed class EasyBimSetParameterComponent : EasyBimComponentBase
    {
        public EasyBimSetParameterComponent()
            : base(
                "EasyBIM Set Parameter",
                "EB SetParam",
                "写入 EasyBIM 构件参数；未接事务时自动使用短事务。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("f18c2d3e-4a5b-4c6d-8e7f-9a0b1c2d3e4f"); }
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

            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Element",
                "E",
                "目标 EasyBIM 构件",
                GH_ParamAccess.item);
            pManager.AddTextParameter("Key", "Key", "参数键", GH_ParamAccess.item);
            pManager.AddTextParameter("Value", "Value", "参数值", GH_ParamAccess.item);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddBooleanParameter("Success", "OK", "写入是否成功", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "结构化结果与回滚信息", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            EasyBimTransactionGoo transactionGoo = null;
            EasyBimElementGoo elementGoo = null;
            var key = string.Empty;
            var value = string.Empty;

            DA.GetData(0, ref documentGoo);
            DA.GetData(1, ref transactionGoo);
            DA.GetData(2, ref elementGoo);
            DA.GetData(3, ref key);
            DA.GetData(4, ref value);

            var element = elementGoo == null ? null : elementGoo.Value;
            if (element == null || !element.IsValid)
            {
                Fail(DA, "Element 输入为空或 UniqueId 无效。请连接 EasyBIM Query Elements / Selection / By UniqueId。");
                return;
            }

            if (string.IsNullOrEmpty(key))
            {
                Fail(DA, "参数 Key 不能为空。");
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
                Fail(DA, exception.Message);
                return;
            }

            var result = EasyBimGatewayAccess.Call(
                gateway => gateway.SetParameter(document, scope.Transaction, element, key, value));
            result = scope.Complete(result, "写参数 " + key);

            DA.SetData(0, result.Success);
            DA.SetData(1, result.ToString());

            if (!result.Success)
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, result.Message);
        }

        void Fail(IGH_DataAccess DA, string message)
        {
            DA.SetData(0, false);
            DA.SetData(1, message);
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);
        }
    }
}
