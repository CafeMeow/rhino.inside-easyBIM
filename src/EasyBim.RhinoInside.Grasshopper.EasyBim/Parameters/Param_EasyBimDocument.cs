using System;
using System.Collections.Generic;
using EasyBim.RhinoInside.Grasshopper.EasyBim.Goo;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Parameters
{
    /// <summary>EasyBIM 文档参数。</summary>
    public sealed class Param_EasyBimDocument : GH_PersistentParam<EasyBimDocumentGoo>
    {
        public Param_EasyBimDocument()
            : base(
                "EasyBIM Document",
                "EB Doc",
                "EasyBIM 项目文档（DocumentId 为稳定绑定键）",
                "EasyBIM",
                "Primitive")
        {
        }

        public override Guid ComponentGuid
        {
            get { return new Guid("5c2af8b7-7e13-4827-8538-da7c39fdd7c3"); }
        }

        protected override GH_GetterResult Prompt_Singular(ref EasyBimDocumentGoo value)
        {
            return GH_GetterResult.cancel;
        }

        protected override GH_GetterResult Prompt_Plural(ref List<EasyBimDocumentGoo> values)
        {
            return GH_GetterResult.cancel;
        }
    }
}
