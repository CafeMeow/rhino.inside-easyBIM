using EasyBim.RhinoInside.Contracts;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim
{
    /// <summary>
    /// 写组件的事务作用域：
    ///   - 连接了 Transaction 输入：复用外层事务，成功不提交，失败回滚外层事务；
    ///   - 未连接：自动开短事务，成功提交，失败回滚。
    /// 所有提交/回滚都经 EasyBimGatewayAccess → GhUiThread 在宿主 UI 线程执行。
    /// </summary>
    internal sealed class EasyBimTransactionScope
    {
        EasyBimTransactionScope(IEasyBimTransaction transaction, bool owns)
        {
            Transaction = transaction;
            Owns = owns;
        }

        public IEasyBimTransaction Transaction { get; }

        public bool Owns { get; }

        public static EasyBimTransactionScope Begin(
            EasyBimDocumentInfo document,
            EasyBimTransactionGoo transactionGoo)
        {
            if (transactionGoo != null && transactionGoo.Value != null)
            {
                var transaction = transactionGoo.Value;
                if (!transaction.IsActive)
                {
                    throw new EasyBimGatewayException(
                        EasyBimGatewayErrorCode.InvalidArgument,
                        "传入的事务已提交或回滚。请重新求解 EasyBIM Transaction 组件，或断开 Transaction 输入改用自动事务。");
                }

                return new EasyBimTransactionScope(transaction, false);
            }

            var created = EasyBimGatewayAccess.Call(gateway => gateway.BeginTransaction(document));
            if (created == null || !created.IsActive)
            {
                throw new EasyBimGatewayException(
                    EasyBimGatewayErrorCode.ApiFailure,
                    "无法开始 EasyBIM 事务：网关返回了空事务。请检查宿主事务 API（[待确认]）。");
            }

            return new EasyBimTransactionScope(created, true);
        }

        public EasyBimWriteResult Complete(EasyBimWriteResult result, string action)
        {
            if (result == null)
                return EasyBimWriteResult.Fail(
                    EasyBimGatewayErrorCode.ApiFailure,
                    action + "失败：网关未返回结果。");

            if (!result.Success)
            {
                var rollback = Rollback();
                return EasyBimWriteResult.Fail(
                    result.Code,
                    result.Message + rollback);
            }

            if (!Owns)
            {
                return EasyBimWriteResult.Ok(
                    action + "成功；事务由外层 EasyBIM Transaction 组件提交或回滚。");
            }

            var commit = EasyBimGatewayAccess.Call(gateway => Transaction.Commit());
            if (commit != null && commit.Success)
            {
                return EasyBimWriteResult.Ok(
                    action + "成功；自动事务已提交（" + Transaction.Id + "）。");
            }

            var commitMessage = commit == null ? "网关未返回提交结果。" : commit.Message;
            var rollbackAfterCommitFailure = Rollback();
            return EasyBimWriteResult.Fail(
                commit == null ? EasyBimGatewayErrorCode.ApiFailure : commit.Code,
                action + "已执行，但自动事务提交失败：" + commitMessage + rollbackAfterCommitFailure);
        }

        public EasyBimElementResult Complete(EasyBimElementResult result, string action)
        {
            if (result == null)
                return EasyBimElementResult.Fail(
                    EasyBimGatewayErrorCode.ApiFailure,
                    action + "失败：网关未返回结果。");

            if (!result.Success)
            {
                var rollback = Rollback();
                return EasyBimElementResult.Fail(
                    result.Code,
                    result.Message + rollback);
            }

            if (!Owns)
            {
                return EasyBimElementResult.Ok(
                    result.Element,
                    action + "成功；事务由外层 EasyBIM Transaction 组件提交或回滚。");
            }

            var commit = EasyBimGatewayAccess.Call(gateway => Transaction.Commit());
            if (commit != null && commit.Success)
            {
                return EasyBimElementResult.Ok(
                    result.Element,
                    action + "成功；自动事务已提交（" + Transaction.Id + "）。");
            }

            var commitMessage = commit == null ? "网关未返回提交结果。" : commit.Message;
            var rollbackAfterCommitFailure = Rollback();
            return EasyBimElementResult.Fail(
                commit == null ? EasyBimGatewayErrorCode.ApiFailure : commit.Code,
                action + "已执行，但自动事务提交失败：" + commitMessage + rollbackAfterCommitFailure);
        }

        string Rollback()
        {
            if (Transaction == null || !Transaction.IsActive)
                return string.Empty;

            var rollback = EasyBimGatewayAccess.Call(gateway => Transaction.Rollback());
            if (rollback != null && rollback.Success)
                return "；已回滚事务 " + Transaction.Id + "。";

            return "；回滚事务 " + Transaction.Id + " 失败：" +
                   (rollback == null ? "网关未返回回滚结果。" : rollback.Message);
        }
    }
}
