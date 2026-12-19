using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters
{
    /// <summary>EasyBIM 事务参数。</summary>
    public sealed class Param_EasyBimTransaction : GH_PersistentParam<EasyBimTransactionGoo>
    {
        public Param_EasyBimTransaction()
            : base(
                "EasyBIM Transaction",
                "EB Tx",
                "EasyBIM 写事务；不连接时写组件自动开短事务",
                "EasyBIM",
                "Primitive")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("d2cde5cd-227d-4398-adda-f72b22b8cabd"); }
        }

        protected override GH_GetterResult Prompt_Singular(ref EasyBimTransactionGoo value)
        {
            return GH_GetterResult.cancel;
        }

        protected override GH_GetterResult Prompt_Plural(ref List<EasyBimTransactionGoo> values)
        {
            return GH_GetterResult.cancel;
        }
    }
}
