using System;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// EasyBIM 构件（图元）的只读引用。
    /// UniqueId 是唯一绑定键；Category / TypeName 只用于筛选与显示。
    /// </summary>
    public sealed class EasyBimElementRef
    {
        public EasyBimElementRef(
            string uniqueId,
            string documentId,
            string category,
            string typeName,
            int layerId,
            string layerName)
        {
            UniqueId = uniqueId ?? string.Empty;
            DocumentId = documentId ?? string.Empty;
            Category = category ?? string.Empty;
            TypeName = typeName ?? string.Empty;
            LayerId = layerId;
            LayerName = layerName ?? string.Empty;
        }

        /// <summary>EasyBIM 图元 UniqueId（GuiDB.DbElement.UniqueId）。</summary>
        public string UniqueId { get; }

        /// <summary>所属 EasyBIM 项目 UniqueId。</summary>
        public string DocumentId { get; }

        /// <summary>
        /// 类别：取 GuiDB.DbElement.ClassName（技术类名）。
        /// [待确认] 与 ClassCName / DbElementType 的映射需在 Windows 真机核对。
        /// </summary>
        public string Category { get; }

        /// <summary>
        /// 类型显示名：取 GuiDB.DbElement.ClassCName。
        /// [待确认] ClassCName 与 DbElementType.UniqueId 的对应关系未在公开资料中给出。
        /// </summary>
        public string TypeName { get; }

        /// <summary>图层 Id（GuiDB.DbElement.LayerId）；未知时为 -1。</summary>
        public int LayerId { get; }

        /// <summary>图层名（GuiDB.DbElement.LayerName）；仅用于显示，不作同步键。</summary>
        public string LayerName { get; }

        public bool IsValid
        {
            get { return !string.IsNullOrEmpty(UniqueId); }
        }

        public override string ToString()
        {
            var category = string.IsNullOrEmpty(Category) ? "EasyBIM 构件" : Category;
            return category + " " + UniqueId;
        }
    }
}
