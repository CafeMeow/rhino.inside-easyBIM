using System;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Transform Element：对构件应用 Rhino Transform。
    /// 未接事务时自动短事务并提交；失败回滚当前事务并返回结构化错误。
    /// </summary>
    public sealed class EasyBimTransformElementComponent : EasyBimComponentBase
    {
        public EasyBimTransformElementComponent()
            : base(
                "EasyBIM Transform Element",
                "EB Move",
                "对 EasyBIM 构件应用 Rhino Transform（4×4 矩阵）。未接事务时自动使用短事务。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("b3c4d5e6-f7a8-4b9c-8d0e-2f3a4b5c6d7e"); }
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
                "待变换的 EasyBIM 构件",
                GH_ParamAccess.item);
            pManager.AddTransformParameter(
                "Transform",
                "Xform",
                "Rhino Transform（4×4 矩阵）",
                GH_ParamAccess.item);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Element",
                "E",
                "变换后的构件引用（UniqueId 不变）",
                GH_ParamAccess.item);
            pManager.AddBooleanParameter("Success", "OK", "变换是否成功", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "结构化结果与回滚信息", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            EasyBimTransactionGoo transactionGoo = null;
            EasyBimElementGoo elementGoo = null;
            var rhinoTransform = Transform.Identity;

            DA.GetData(0, ref documentGoo);
            DA.GetData(1, ref transactionGoo);
            DA.GetData(2, ref elementGoo);
            DA.GetData(3, ref rhinoTransform);

            var element = elementGoo == null ? null : elementGoo.Value;
            if (element == null || !element.IsValid)
            {
                Fail(DA, "Element 输入为空或 UniqueId 无效。请连接 EasyBIM Query Elements / Selection / By UniqueId。");
                return;
            }

            var transform = new EasyBimTransform(
                rhinoTransform.M00, rhinoTransform.M01, rhinoTransform.M02, rhinoTransform.M03,
                rhinoTransform.M10, rhinoTransform.M11, rhinoTransform.M12, rhinoTransform.M13,
                rhinoTransform.M20, rhinoTransform.M21, rhinoTransform.M22, rhinoTransform.M23,
                rhinoTransform.M30, rhinoTransform.M31, rhinoTransform.M32, rhinoTransform.M33);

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
                gateway => gateway.TransformElement(document, scope.Transaction, element, transform));
            result = scope.Complete(result, "变换构件 " + element.UniqueId);

            DA.SetData(1, result.Success);
            DA.SetData(2, result.ToString());

            if (!result.Success || result.Element == null)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    result.Message);
                return;
            }

            DA.SetData(0, new EasyBimElementGoo(result.Element));
        }

        void Fail(IGH_DataAccess DA, string message)
        {
            DA.SetData(1, false);
            DA.SetData(2, message);
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);
        }
    }
}
