using System;
using System.Windows.Forms;
using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Components
{
    /// <summary>
    /// EasyBIM Transaction（实验性）：开始一个 EasyBIM 写事务，供下游写组件复用。
    ///
    /// GH 求解顺序不保证，事务组件必须放在写组件的上游/同一分支；
    /// 若连线不可靠，可断开 Transaction 输入，让每个写组件自动使用短事务。
    /// 右键菜单支持显式 Commit / Rollback；组件移除或求解异常时自动 Rollback。
    /// </summary>
    public sealed class EasyBimTransactionComponent : EasyBimComponentBase
    {
        IEasyBimTransaction transaction;
        bool autoStart = true;
        string state = "未开始";
        string lastMessage = "尚未开始事务。";

        public EasyBimTransactionComponent()
            : base(
                "EasyBIM Transaction",
                "EB Tx",
                "实验性：开始 EasyBIM 写事务；右键菜单可 Commit / Rollback。事务不能随 .ghx 保存。")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("a7f73b4e-ab2d-4d7d-b667-91bc5181f816"); }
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
        }

        protected override void RegisterOutputParams(GH_OutputParamManager pManager)
        {
            pManager.AddParameter(
                new Param_EasyBimTransaction(),
                "Transaction",
                "Tx",
                "事务对象；连接到写组件的 Transaction 输入",
                GH_ParamAccess.item);
            pManager.AddTextParameter("TransactionId", "Id", "事务 Id（仅诊断）", GH_ParamAccess.item);
            pManager.AddTextParameter("State", "State", "Active / Committed / RolledBack / Failed", GH_ParamAccess.item);
            pManager.AddTextParameter("Report", "Report", "事务状态与最近一次操作信息", GH_ParamAccess.item);
        }

        protected override void SolveSafe(IGH_DataAccess DA)
        {
            EasyBimDocumentGoo documentGoo = null;
            DA.GetData(0, ref documentGoo);
            var document = EasyBimGatewayAccess.ResolveDocument(documentGoo);

            try
            {
                if (autoStart && (transaction == null || !transaction.IsActive))
                {
                    transaction = EasyBimGatewayAccess.Call(gateway => gateway.BeginTransaction(document));
                    state = "Active";
                    lastMessage = "事务已开始：" + (transaction == null ? "（空）" : transaction.Id);
                }
            }
            catch
            {
                TryRollback("开始事务失败");
                throw;
            }

            DA.SetData(0, transaction == null ? null : new EasyBimTransactionGoo(transaction));
            DA.SetData(1, transaction == null ? string.Empty : transaction.Id);
            DA.SetData(2, state);
            DA.SetData(3, lastMessage);
        }

        protected override void AppendAdditionalComponentMenuItems(ToolStripDropDown menu)
        {
            base.AppendAdditionalComponentMenuItems(menu);

            var active = transaction != null && transaction.IsActive;
            Menu_AppendItem(menu, "提交事务（Commit）", OnCommit, active, false);
            Menu_AppendItem(menu, "回滚事务（Rollback）", OnRollback, active, false);
            Menu_AppendItem(menu, "回滚并重新开始（Restart）", OnRestart, true, false);
        }

        public override void RemovedFromDocument(GH_Document document)
        {
            TryRollback("组件移除");
            base.RemovedFromDocument(document);
        }

        void OnCommit(object sender, EventArgs e)
        {
            if (transaction == null || !transaction.IsActive)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "当前没有活动事务可提交。");
                return;
            }

            var result = EasyBimGatewayAccess.Call(gateway => transaction.Commit());
            lastMessage = result == null ? "提交未返回结果。" : result.Message;
            state = result != null && result.Success ? "Committed" : "Failed";
            if (result != null && result.Success)
                autoStart = false;

            if (result == null || !result.Success)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    result == null ? "提交事务失败：网关未返回结果。" : result.Message);
            }

            ExpireSolution(true);
        }

        void OnRollback(object sender, EventArgs e)
        {
            if (transaction == null || !transaction.IsActive)
            {
                AddRuntimeMessage(GH_RuntimeMessageLevel.Warning, "当前没有活动事务可回滚。");
                return;
            }

            var result = EasyBimGatewayAccess.Call(gateway => transaction.Rollback());
            lastMessage = result == null ? "回滚未返回结果。" : result.Message;
            state = "RolledBack";
            autoStart = false;

            if (result == null || !result.Success)
            {
                AddRuntimeMessage(
                    GH_RuntimeMessageLevel.Error,
                    result == null ? "回滚事务失败：网关未返回结果。" : result.Message);
            }

            ExpireSolution(true);
        }

        void OnRestart(object sender, EventArgs e)
        {
            TryRollback("手动重新开始");
            autoStart = true;
            ExpireSolution(true);
        }

        void TryRollback(string reason)
        {
            try
            {
                if (transaction != null && transaction.IsActive)
                {
                    var result = EasyBimGatewayAccess.Call(gateway => transaction.Rollback());
                    lastMessage = reason + "：" +
                                  (result == null ? "回滚未返回结果。" : result.Message);
                }
                else
                {
                    lastMessage = reason + "：没有活动事务。";
                }
            }
            catch (Exception exception)
            {
                lastMessage = reason + "：回滚失败 " + exception.Message;
            }
            finally
            {
                state = "RolledBack";
            }
        }
    }
}
