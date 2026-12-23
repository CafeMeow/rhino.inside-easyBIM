using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters
{
    /// <summary>
    /// EasyBIM 构件参数。用于在 GH 画布上保留构件引用并支持右键设置持久数据。
    /// </summary>
    public sealed class Param_EasyBimElement : GH_PersistentParam<EasyBimElementGoo>
    {
        public Param_EasyBimElement()
            : base(
                "EasyBIM Element",
                "EB Element",
                "EasyBIM 构件引用（UniqueId + DocumentId + 类别）",
                "EasyBIM",
                "Primitive")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("2efee53a-1907-4f1b-9c36-883c8f299476"); }
        }

        protected override GH_GetterResult Prompt_Singular(ref EasyBimElementGoo value)
        {
            // 构件只能来自 EasyBIM Query / Selection，不提供画布拾取。
            return GH_GetterResult.cancel;
        }

        protected override GH_GetterResult Prompt_Plural(ref List<EasyBimElementGoo> values)
        {
            return GH_GetterResult.cancel;
        }
    }
}
