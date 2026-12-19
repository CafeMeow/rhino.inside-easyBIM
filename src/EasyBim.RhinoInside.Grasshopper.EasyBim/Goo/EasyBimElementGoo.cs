using System;
using EasyBim.RhinoInside.Contracts;
using GH_IO.Serialization;
using Grasshopper.Kernel.Types;

namespace EasyBim.RhinoInside.Grasshopper.EasyBim.Goo
{
    /// <summary>
    /// EasyBIM 构件引用 Goo：让 Query / Selection 的输出能直接连到 Identity / Parameters / Geometry。
    /// 只携带 UniqueId、DocumentId、类别等标识，不持有宿主对象，可安全跨数据流复制。
    /// </summary>
    public sealed class EasyBimElementGoo : GH_Goo<EasyBimElementRef>
    {
        public EasyBimElementGoo()
        {
        }

        public EasyBimElementGoo(EasyBimElementRef value)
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
                    return "构件引用为空。";
                return Value.IsValid ? string.Empty : "构件 UniqueId 为空。";
            }
        }

        public override string TypeName
        {
            get { return "EasyBIM Element"; }
        }

        public override string TypeDescription
        {
            get { return "EasyBIM 构件引用（UniqueId + DocumentId + 类别）"; }
        }

        public override IGH_Goo Duplicate()
        {
            return new EasyBimElementGoo(Value);
        }

        public override bool CastFrom(object source)
        {
            var goo = source as EasyBimElementGoo;
            if (goo != null)
            {
                Value = goo.Value;
                return true;
            }

            var value = source as EasyBimElementRef;
            if (value != null)
            {
                Value = value;
                return true;
            }

            return false;
        }

        public override bool CastTo<Q>(ref Q target)
        {
            if (typeof(Q).IsAssignableFrom(typeof(EasyBimElementRef)) && Value != null)
            {
                target = (Q)(object)Value;
                return true;
            }

            if (typeof(Q) == typeof(string) && Value != null)
            {
                target = (Q)(object)Value.UniqueId;
                return true;
            }

            return false;
        }

        public override string ToString()
        {
            return Value == null ? "空 EasyBIM 构件" : Value.ToString();
        }

        public override bool Write(GH_IWriter writer)
        {
            if (Value == null)
                return true;

            writer.SetString("unique_id", Value.UniqueId);
            writer.SetString("document_id", Value.DocumentId);
            writer.SetString("category", Value.Category);
            writer.SetString("type_name", Value.TypeName);
            writer.SetInt32("layer_id", Value.LayerId);
            writer.SetString("layer_name", Value.LayerName);
            return true;
        }

        public override bool Read(GH_IReader reader)
        {
            string uniqueId = string.Empty;
            string documentId = string.Empty;
            string category = string.Empty;
            string typeName = string.Empty;
            string layerName = string.Empty;
            int layerId = -1;

            reader.TryGetString("unique_id", ref uniqueId);
            reader.TryGetString("document_id", ref documentId);
            reader.TryGetString("category", ref category);
            reader.TryGetString("type_name", ref typeName);
            reader.TryGetString("layer_name", ref layerName);
            reader.TryGetInt32("layer_id", ref layerId);

            Value = new EasyBimElementRef(uniqueId, documentId, category, typeName, layerId, layerName);
            return true;
        }
    }
}
