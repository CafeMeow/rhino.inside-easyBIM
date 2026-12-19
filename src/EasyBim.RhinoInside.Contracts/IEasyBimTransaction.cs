namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// 事务抽象。写方法必须携带事务；组件不接事务时自行开短事务并提交。
    ///
    /// 真实适配器建议映射：
    ///   BeginTransaction → using (new GuiDB.Transaction(name))
    ///   Commit           → 结束 using / TransManager.EndTransaction
    ///   Rollback         → 丢弃事务，不提交
    /// 具体 API 组合见 docs/GH-EasyBIM-Components.md 的 [待确认] 项。
    /// </summary>
    public interface IEasyBimTransaction
    {
        string Id { get; }

        bool IsActive { get; }

        EasyBimWriteResult Commit();

        EasyBimWriteResult Rollback();
    }
}
