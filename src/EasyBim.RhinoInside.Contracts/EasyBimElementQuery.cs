using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// 构件查询条件。空集合表示该维度不筛选。
    ///
    /// 公开 API 的 GetElements 只支持“视图 + 二维/三维”过滤（EBC.DOC.ELEMENT_QUERY），
    /// 类别/图层/类型/参数筛选由 Interop 适配器在返回结果上做二次过滤。
    /// [待确认] 大项目下的二次过滤性能与分页策略需在 Windows 真机验证。
    /// </summary>
    public sealed class EasyBimElementQuery
    {
        public EasyBimElementQuery()
        {
            Categories = Empty;
            Layers = Empty;
            Types = Empty;
            Parameters = new ReadOnlyDictionary<string, string>(
                new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase));
            Limit = 0;
        }

        public EasyBimElementQuery(
            IEnumerable<string> categories,
            IEnumerable<string> layers,
            IEnumerable<string> types,
            IDictionary<string, string> parameters,
            int limit)
        {
            Categories = ToReadOnly(categories);
            Layers = ToReadOnly(layers);
            Types = ToReadOnly(types);

            var copy = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (parameters != null)
            {
                foreach (var pair in parameters)
                {
                    if (!string.IsNullOrEmpty(pair.Key))
                        copy[pair.Key] = pair.Value ?? string.Empty;
                }
            }

            Parameters = new ReadOnlyDictionary<string, string>(copy);
            Limit = limit < 0 ? 0 : limit;
        }

        static readonly IReadOnlyList<string> Empty = new ReadOnlyCollection<string>(new string[0]);

        /// <summary>类别（GuiDB.DbElement.ClassName）精确匹配，忽略大小写；空表示不筛选。</summary>
        public IReadOnlyList<string> Categories { get; }

        /// <summary>图层名精确匹配，忽略大小写；空表示不筛选。</summary>
        public IReadOnlyList<string> Layers { get; }

        /// <summary>类型显示名（GuiDB.DbElement.ClassCName）精确匹配，忽略大小写；空表示不筛选。</summary>
        public IReadOnlyList<string> Types { get; }

        /// <summary>参数键值对精确匹配（键忽略大小写，值区分大小写）；空表示不筛选。</summary>
        public IReadOnlyDictionary<string, string> Parameters { get; }

        /// <summary>最多返回数量；0 表示不限制。</summary>
        public int Limit { get; }

        public bool HasAnyFilter
        {
            get
            {
                return Categories.Count > 0 ||
                       Layers.Count > 0 ||
                       Types.Count > 0 ||
                       Parameters.Count > 0;
            }
        }

        static IReadOnlyList<string> ToReadOnly(IEnumerable<string> values)
        {
            if (values == null)
                return Empty;

            var list = new List<string>();
            foreach (var value in values)
            {
                if (!string.IsNullOrEmpty(value) && !list.Contains(value))
                    list.Add(value);
            }

            return list.Count == 0
                ? Empty
                : new ReadOnlyCollection<string>(list);
        }
    }
}
