using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// 创建构件的输入草稿：类别/类型/图层 + 几何 + 初始参数。
    /// 不包含宿主类型，GH 组件负责把 Rhino 几何转换为本 DTO。
    /// </summary>
    public sealed class EasyBimElementDraft
    {
        public EasyBimElementDraft(
            string category,
            string typeName,
            int layerId,
            EasyBimGeometry geometry,
            IEnumerable<EasyBimParameter> parameters)
        {
            Category = category ?? string.Empty;
            TypeName = typeName ?? string.Empty;
            LayerId = layerId;
            Geometry = geometry ?? new EasyBimGeometry(null, null, null);

            var list = new List<EasyBimParameter>();
            if (parameters != null)
            {
                foreach (var parameter in parameters)
                {
                    if (parameter != null && !string.IsNullOrEmpty(parameter.Key))
                        list.Add(parameter);
                }
            }

            Parameters = new ReadOnlyCollection<EasyBimParameter>(list);
        }

        /// <summary>类别（对应 DbElement.ClassName 或自定义图元类型名）。[待确认]</summary>
        public string Category { get; }

        /// <summary>类型显示名（对应 DbElement.ClassCName）。[待确认]</summary>
        public string TypeName { get; }

        /// <summary>目标图层 Id；-1 表示使用宿主当前图层/默认图层。</summary>
        public int LayerId { get; }

        public EasyBimGeometry Geometry { get; }

        public IReadOnlyList<EasyBimParameter> Parameters { get; }
    }
}
