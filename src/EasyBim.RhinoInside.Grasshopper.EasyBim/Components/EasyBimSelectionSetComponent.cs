using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Selection Set：把构件写入 EasyBIM 选择集。
    /// Mode：0=Replace，1=Add，2=Remove。
    /// [待确认] 公开 API 没有 Remove，真实适配器需读取当前选择后重建。
    /// </summary>
    public sealed class EasyBimSelectionSetComponent : EasyBimComponentBase
    {
        public EasyBimSelectionSetComponent()
            : base(
                "EasyBIM Selection Set",
                "EB Sel Set",
                "写入 EasyBIM 选择集：Mode 0=Replace，1=Add，2=Remove。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("b72ff1da-13a1-4dea-98da-58d2a36a54a8"); }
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
                "要写入选择集的构件；Replace 时为空表示清空选择",
                GH_ParamAccess.list);
            pManager[1].Optional = true;

            pManager.AddIntegerParameter(
                "Mode",
                "Mode",
                "0=Replace，1=Add，2=Remove",
                GH_ParamAccess.item,
                0);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddBooleanParameter("Success", "OK", "选择集写入是否成功", GH_ParamAccess.item);
            pManager.AddIntegerParameter("Count", "Count", "操作后的选择数量", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            var goos = new List<EasyBimElementGoo>();
            var modeValue = 0;

            DA.GetData(0, ref documentGoo);
            DA.GetDataList(1, goos);
            DA.GetData(2, ref modeValue);

            EasyBimSelectionMode mode;
            if (!TryParseMode(modeValue, out mode))
            {
                Fail(DA, "Mode 必须是 0=Replace、1=Add、2=Remove；收到：" + modeValue);
                return;
            }

            var elements = new List<EasyBimElementRef>();
            for (var i = 0; i < goos.Count; i++)
            {
                var goo = goos[i];
                if (goo != null && goo.Value != null && goo.Value.IsValid)
                    elements.Add(goo.Value);
            }

            if (elements.Count == 0 && mode != EasyBimSelectionMode.Replace)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Warning,
                    "Elements 为空：Add/Remove 不会改变选择集。若想清空选择，请使用 Mode=0（Replace）。");
            }

            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);
            var result = EasyBimGatewayAccess.Call(
                gateway => gateway.SetSelection(document, elements, mode));

            if (result == null)
            {
                Fail(DA, "选择集写入失败：网关未返回结果。");
                return;
            }

            DA.SetData(0, result.Success);
            DA.SetData(1, result.Count);

            if (!result.Success)
                AddRuntimeMessage(GH_RuntimeMessageLevel.Error, result.Message);
        }

        static bool TryParseMode(int value, out EasyBimSelectionMode mode)
        {
            if (value == (int)EasyBimSelectionMode.Replace)
            {
                mode = EasyBimSelectionMode.Replace;
                return true;
            }

            if (value == (int)EasyBimSelectionMode.Add)
            {
                mode = EasyBimSelectionMode.Add;
                return true;
            }

            if (value == (int)EasyBimSelectionMode.Remove)
            {
                mode = EasyBimSelectionMode.Remove;
                return true;
            }

            mode = EasyBimSelectionMode.Replace;
            return false;
        }

        void Fail(IGH_DataAccess DA, string message)
        {
            DA.SetData(0, false);
            DA.SetData(1, 0);
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);
        }
    }
}
