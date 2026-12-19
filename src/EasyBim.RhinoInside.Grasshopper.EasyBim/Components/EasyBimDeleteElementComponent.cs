using System;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Delete Element：删除构件。未接事务时自动短事务并提交。
    /// 失败返回 Success=false + 结构化信息，并回滚当前事务。
    /// </summary>
    public sealed class EasyBimDeleteElementComponent : EasyBimComponentBase
    {
        public EasyBimDeleteElementComponent()
            : base(
                "EasyBIM Delete Element",
                "EB Delete",
                "删除 EasyBIM 构件；未接事务时自动使用短事务。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("a2b3c4d5-e6f7-4a8b-9c0d-1e2f3a4b5c6d"); }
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
                "待删除的 EasyBIM 构件",
                GH_ParamAccess.item);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddBooleanParameter("Success", "OK", "删除是否成功", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "结构化结果与回滚信息", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            EasyBimTransactionGoo transactionGoo = null;
            EasyBimElementGoo elementGoo = null;

            DA.GetData(0, ref documentGoo);
            DA.GetData(1, ref transactionGoo);
            DA.GetData(2, ref elementGoo);

            var element = elementGoo == null ? null : elementGoo.Value;
            if (element == null || !element.IsValid)
            {
                Fail(DA, "Element 输入为空或 UniqueId 无效。请连接 EasyBIM Query Elements / Selection / By UniqueId。");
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
                gateway => gateway.DeleteElement(document, scope.Transaction, element));
            result = scope.Complete(result, "删除构件 " + element.UniqueId);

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
