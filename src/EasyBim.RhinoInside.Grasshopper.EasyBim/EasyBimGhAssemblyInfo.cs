using System;
using System.Drawing;
using Grasshopper.Kernel;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim
{
    /// <summary>
    /// GH 程序集信息。Grasshopper 通过该类型识别 .gha 的名称、版本与作者。
    /// </summary>
    public sealed class EasyBimGhAssemblyInfo : GH_AssemblyInfo
    {
        public override string Name
        {
            get { return "EasyBIM"; }
        }

        public override Bitmap Icon
        {
            get { return null; }
        }

        public override string Description
        {
            get { return "EasyBIM GH 组件 28 个：文档/图层/查询（含高级过滤）/身份/参数（含 Schema）/几何/选择集/视图/标高/轴网/类别/类型，事务/创建/写参数（含批量）/删除/变换/复制，以及包围盒、工程量、过滤、导出与 Brep→Mesh。"; }
        }

        public override Guid Id
        {
            get { return new Guid("dfc8c268-41e6-4641-9c91-52073b7480e8"); }
        }

        public override string AuthorName
        {
            get { return "rhino.inside-easyBIM"; }
        }

        public override string AuthorContact
        {
            get { return "https://github.com/CafeMeow/rhino.inside-easyBIM"; }
        }
    }
}
