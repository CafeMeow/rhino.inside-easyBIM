using System;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Element By UniqueId：按 UniqueId 查找构件。
    /// 未找到时输出 Found=false 并给可操作 RuntimeError，不抛裸异常。
    /// </summary>
    public sealed class EasyBimElementByUniqueIdComponent : EasyBimComponentBase
    {
        public EasyBimElementByUniqueIdComponent()
            : base(
                "EasyBIM Element By UniqueId",
                "EB ById",
                "按 UniqueId 查找 EasyBIM 构件，输出可继续连接的构件引用。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("c4a2e3f1-6b0d-4c2e-9f31-2a7d5e8b1c40"); }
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
                "UniqueId",
                "Uid",
                "EasyBIM 构件 UniqueId",
                GH_ParamAccess.item);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimElement(),
                "Element",
                "E",
                "找到的 EasyBIM 构件；未找到时为空",
                GH_ParamAccess.item);
            pManager.AddBooleanParameter("Found", "Found", "是否找到", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "查找结果", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var uniqueId = string.Empty;
            DA.GetData(0, ref documentGoo);
            DA.GetData(1, ref uniqueId);

            if (string.IsNullOrEmpty(uniqueId))
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    "UniqueId 为空。请连接 EasyBIM Element Identity 的 UniqueId，或输入构件唯一标识。");
                DA.SetData(1, false);
                DA.SetData(2, "UniqueId 为空。");
                return;
            }

            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);
            var result = EasyBimGatewayAccess.Call(
                gateway => gateway.FindElementByUniqueId(document, uniqueId));

            DA.SetData(1, result != null && result.Success);
            DA.SetData(2, result == null ? "查找未返回结果。" : result.Message);

            if (result == null || !result.Success || result.Element == null)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    result == null ? "查找构件失败：网关未返回结果。" : result.Message);
                return;
            }

            DA.SetData(0, new EasyBimElementGoo(result.Element));
        }
    }
}
