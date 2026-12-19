using EasyBim.RhinoInside.Contracts;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Goo
{
    /// <summary>
    /// EasyBIM 文档 Goo：DocumentId 是 Rhino 文档与 EasyBIM 项目的稳定绑定键。
    /// 其他组件可以接收该 Goo；不连接时回退到宿主当前文档。
    /// </summary>
    public sealed class EasyBimDocumentGoo : GH_Goo<EasyBimDocumentInfo>
    {
        public EasyBimDocumentGoo()
        {
        }

        public EasyBimDocumentGoo(EasyBimDocumentInfo value)
            : base(value)
        {
        }

        public override bool IsValid
        {
            get { return Value != null && Value.IsValid; }
        }

        public override string IsValidWhyNot
        {
            get
            {
                if (Value == null)
                    return "EasyBIM 文档为空。";
                return Value.IsValid ? string.Empty : "DocumentId 为空。";
            }
        }

        public override string TypeName
        {
            get { return "EasyBIM Document"; }
        }

        public override string TypeDescription
        {
            get { return "EasyBIM 项目文档（DocumentId 为稳定绑定键）"; }
        }

        public override IGH_Goo Duplicate()
        {
            return new EasyBimDocumentGoo(Value);
        }

        public override bool CastFrom(object source)
        {
            var goo = source as EasyBimDocumentGoo;
            if (goo != null)
            {
                Value = goo.Value;
                return true;
            }

            var value = source as EasyBimDocumentInfo;
            if (value != null)
            {
                Value = value;
                return true;
            }

            return false;
        }

        public override bool CastTo<Q>(ref Q target)
        {
            if (typeof(Q).IsAssignableFrom(typeof(EasyBimDocumentInfo)) && Value != null)
            {
                target = (Q)(object)Value;
                return true;
            }

            if (typeof(Q) == typeof(string) && Value != null)
            {
                target = (Q)(object)Value.DocumentId;
                return true;
            }

            return false;
        }

        public override string ToString()
        {
            return Value == null ? "空 EasyBIM 文档" : Value.ToString();
        }

        public override bool Write(GH_IWriter writer)
        {
            if (Value == null)
                return true;

            writer.SetString("document_id", Value.DocumentId);
            writer.SetString("title", Value.Title);
            writer.SetString("project_path", Value.ProjectPath);
            writer.SetString("host_version", Value.HostVersion);
            return true;
        }

        public override bool Read(GH_IReader reader)
        {
            string documentId = string.Empty;
            string title = string.Empty;
            string projectPath = string.Empty;
            string hostVersion = string.Empty;

            reader.TryGetString("document_id", ref documentId);
            reader.TryGetString("title", ref title);
            reader.TryGetString("project_path", ref projectPath);
            reader.TryGetString("host_version", ref hostVersion);

            Value = new EasyBimDocumentInfo(documentId, title, projectPath, hostVersion);
            return true;
        }
    }
}
