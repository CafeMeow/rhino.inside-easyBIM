using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Batch Set Parameter：在一个事务内给多个构件批量写参数。
    /// 原子语义：任何一个构件写失败，整批回滚（连接外层事务时回滚外层），SuccessCount 归 0，
    /// Failures 列出逐元素结果。
    /// </summary>
    public sealed class EasyBimBatchSetParameterComponent : EasyBimComponentBase
    {
        public EasyBimBatchSetParameterComponent()
            : base(
                "EasyBIM Batch Set Parameter",
                "EB Batch Set",
                "一次事务内给多个构件写参数：Elements + Keys + Values（Values 单个时广播到所有 Key）。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("b47a80a2-a254-4528-bc57-cf91cd7912dd"); }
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
                "Elements",
                "E",
                "目标构件列表（来自 Query / Selection / Filter）",
                GH_ParamAccess.list);

            pManager.AddTextParameter("Keys", "Keys", "参数键列表", GH_ParamAccess.list);

            pManager.AddTextParameter(
                "Values",
                "Values",
                "参数值列表，与 Keys 一一对应；只给 1 个值时广播到所有 Key",
                GH_ParamAccess.list);
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddIntegerParameter("SuccessCount", "OK", "成功写入的构件数；失败回滚时为 0", GH_ParamAccess.item);
            pManager.AddTextParameter("Failures", "Fail", "逐元素失败原因；全部成功时为空", GH_ParamAccess.list);
            pManager.AddTextParameter("Report", "Report", "事务与逐元素结果摘要", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            EasyBimTransactionGoo transactionGoo = null;
            var elementGoos = new List<EasyBimElementGoo>();
            var keys = new List<string>();
            var values = new List<string>();

            DA.GetData(0, ref documentGoo);
            DA.GetData(1, ref transactionGoo);
            DA.GetDataList(2, elementGoos);
            DA.GetDataList(3, keys);
            DA.GetDataList(4, values);

            if (elementGoos.Count == 0)
            {
                Fail(DA, "Elements 为空。请连接 EasyBIM Query Elements / Selection / Filter Elements 的输出。");
                return;
            }

            if (keys.Count == 0)
            {
                Fail(DA, "Keys 为空。请至少提供一个参数键。");
                return;
            }

            if (values.Count == 0)
            {
                Fail(DA, "Values 为空。请提供与 Keys 对应的值，或只给一个值广播。");
                return;
            }

            if (values.Count != 1 && values.Count != keys.Count)
            {
                Fail(
                    DA,
                    "Values 数量（" + values.Count + "）必须等于 Keys 数量（" + keys.Count + "），或只给 1 个值广播。");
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

            var failures = new List<string>();
            EasyBimGatewayErrorCode firstFailureCode = EasyBimGatewayErrorCode.ApiFailure;
            var hasFailure = false;
            var hasFailureCode = false;
            var attempted = 0;

            for (var i = 0; i < elementGoos.Count; i++)
            {
                var element = elementGoos[i] == null ? null : elementGoos[i].Value;
                if (element == null || !element.IsValid)
                {
                    hasFailure = true;
                    failures.Add("第 " + (i + 1) + " 个构件引用无效（UniqueId 为空），已跳过。");
                    continue;
                }

                for (var k = 0; k < keys.Count; k++)
                {
                    var key = (keys[k] ?? string.Empty).Trim();
                    if (key.Length == 0)
                    {
                        hasFailure = true;
                        failures.Add(element.UniqueId + "：Key 为空，已跳过。");
                        continue;
                    }

                    var value = values.Count == 1 ? values[0] : values[k];
                    attempted++;

                    EasyBimWriteResult result;
                    try
                    {
                        result = EasyBimGatewayAccess.Call(
                            gateway => gateway.SetParameter(document, scope.Transaction, element, key, value));
                    }
                    catch (EasyBimGatewayException exception)
                    {
                        result = EasyBimWriteResult.Fail(exception.Code, exception.Message);
                    }

                    if (result == null || !result.Success)
                    {
                        hasFailure = true;
                        if (!hasFailureCode)
                        {
                            firstFailureCode = result == null
                                ? EasyBimGatewayErrorCode.ApiFailure
                                : result.Code;
                            hasFailureCode = true;
                        }

                        failures.Add(
                            element.UniqueId + " / " + key + "：" +
                            (result == null ? "网关未返回结果" : result.Message));
                    }
                }
            }

            DA.SetDataList(1, failures);

            if (!hasFailure)
            {
                var complete = scope.Complete(
                    EasyBimWriteResult.Ok("批量写参数" + attempted + " 项"),
                    "批量写参数");

                DA.SetData(0, elementGoos.Count);
                DA.SetData(
                    2,
                    "批量写参数完成：" + elementGoos.Count + " 个构件 × " + keys.Count + " 个键 = " +
                    attempted + " 项；" + complete.Message);

                if (!complete.Success)
                    AddRuntimeMessage(GH_RuntimeMessageLevel.Error, complete.Message);

                return;
            }

            var rollbackResult = scope.Complete(
                EasyBimWriteResult.Fail(firstFailureCode, "批量写参数失败"),
                "批量写参数");

            DA.SetData(0, 0);
            DA.SetData(
                2,
                "批量写参数失败并回滚：尝试 " + attempted + " 项，失败 " + failures.Count + " 项。" +
                rollbackResult.Message + Environment.NewLine +
                "逐元素失败：" + string.Join("；", failures.ToArray()));

            AddRuntimeMessage(
                GH_RuntimeMessageLevel.Error,
                "批量写参数失败，整批已回滚（原子）。第一处失败：" + failures[0]);
        }

        void Fail(IGH_DataAccess DA, string message)
        {
            DA.SetData(0, 0);
            DA.SetDataList(1, new List<string> { message });
            DA.SetData(2, message);
            AddRuntimeMessage(GH_RuntimeMessageLevel.Error, message);
        }
    }
}
