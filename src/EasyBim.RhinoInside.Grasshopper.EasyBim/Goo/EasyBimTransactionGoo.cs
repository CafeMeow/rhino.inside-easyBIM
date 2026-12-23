using System;
using EasyBim.RhinoInside.Contracts;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Goo
{
    /// <summary>
    /// EasyBIM 事务 Goo。事务只在当前 GH 求解会话内有效，不能随 .ghx 保存：
    /// 保存时只记录诊断用的 TransactionId，重新打开后 IsValid = false。
    /// </summary>
    public sealed class EasyBimTransactionGoo : GH_Goo<IEasyBimTransaction>
    {
        public EasyBimTransactionGoo()
        {
        }

        public EasyBimTransactionGoo(IEasyBimTransaction value)
            : base(value)
        {
        }

        public override bool IsValid
        {
            get { return Value != null && Value.IsActive; }
        }

        public override string IsValidWhyNot
        {
            get
            {
                if (Value == null)
                    return "事务为空或未开始。";
                return Value.IsActive ? string.Empty : "事务已提交或回滚。";
            }
        }

        public override string TypeName
        {
            get { return "EasyBIM Transaction"; }
        }

        public override string TypeDescription
        {
            get { return "EasyBIM 写事务（仅在当前 GH 会话内有效）"; }
        }

        public override IGH_Goo Duplicate()
        {
            return new EasyBimTransactionGoo(Value);
        }

        public override bool CastFrom(object source)
        {
            var goo = source as EasyBimTransactionGoo;
            if (goo != null)
            {
                Value = goo.Value;
                return true;
            }

            var transaction = source as IEasyBimTransaction;
            if (transaction != null)
            {
                Value = transaction;
                return true;
            }

            return false;
        }

        public override bool CastTo<Q>(ref Q target)
        {
            if (typeof(Q).IsAssignableFrom(typeof(IEasyBimTransaction)) && Value != null)
            {
                target = (Q)(object)Value;
                return true;
            }

            if (typeof(Q) == typeof(string) && Value != null)
            {
                target = (Q)(object)Value.Id;
                return true;
            }

            return false;
        }

        public override string ToString()
        {
            if (Value == null)
                return "空 EasyBIM 事务";

            return Value.Id + (Value.IsActive ? "（活动中）" : "（已结束）");
        }

        public override bool Write(GH_IWriter writer)
        {
            if (Value != null)
                writer.SetString("transaction_id", Value.Id);

            return true;
        }

        public override bool Read(GH_IReader reader)
        {
            // 事务不能跨进程/跨文档恢复，读回后必须由 EasyBIM Transaction 组件重新开始。
            Value = null;
            return true;
        }
    }
}
