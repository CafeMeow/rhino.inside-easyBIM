using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>参数 Schema 中的单个键。</summary>
    public sealed class EasyBimParameterSchemaEntry
    {
        public EasyBimParameterSchemaEntry(
            string key,
            string valueType,
            string defaultValue,
            int occurrence,
            int elementCount)
        {
            Key = key ?? string.Empty;
            ValueType = valueType ?? string.Empty;
            DefaultValue = defaultValue ?? string.Empty;
            Occurrence = occurrence;
            ElementCount = elementCount;
        }

        public string Key { get; }

        /// <summary>推断值类型：number / boolean / text / empty。</summary>
        public string ValueType { get; }

        /// <summary>出现次数最多的取值，作为默认值候选。</summary>
        public string DefaultValue { get; }

        /// <summary>包含该键的构件数。</summary>
        public int Occurrence { get; }

        /// <summary>参与统计的构件总数。</summary>
        public int ElementCount { get; }

        /// <summary>
        /// 是否只读。[待确认] EasyBIM 公开属性 API 未暴露只读标记，
        /// 当前统一返回 false，由组件在 Report 中标注。
        /// </summary>
        public bool ReadOnly
        {
            get { return false; }
        }

        public override string ToString()
        {
            return Key + " : " + ValueType +
                   (Occurrence == ElementCount
                       ? "（全部构件）"
                       : "（" + Occurrence.ToString(CultureInfo.InvariantCulture) + "/" +
                         ElementCount.ToString(CultureInfo.InvariantCulture) + "）");
        }
    }

    /// <summary>
    /// 由多组构件参数聚合出参数 Schema（无宿主依赖）。
    /// GH 侧 EasyBIM Parameter Schema 负责取数与展示，聚合逻辑在这里，便于 harness 验证。
    /// </summary>
    public static class EasyBimParameterSchema
    {
        public static IReadOnlyList<EasyBimParameterSchemaEntry> Build(
            IEnumerable<IEnumerable<EasyBimParameter>> elementParameters,
            out int elementCount)
        {
            elementCount = 0;

            // 键 → 取值 → 出现次数，保持首次出现顺序便于稳定输出。
            var keys = new List<string>();
            var values = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);
            var counts = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);

            if (elementParameters != null)
            {
                foreach (var parameters in elementParameters)
                {
                    if (parameters == null)
                        continue;

                    elementCount++;
                    var seenInElement = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                    foreach (var parameter in parameters)
                    {
                        if (parameter == null || string.IsNullOrEmpty(parameter.Key))
                            continue;

                        if (!seenInElement.Add(parameter.Key))
                            continue;

                        if (!values.ContainsKey(parameter.Key))
                        {
                            keys.Add(parameter.Key);
                            values[parameter.Key] = new List<string>();
                            counts[parameter.Key] = new Dictionary<string, int>(StringComparer.Ordinal);
                        }

                        var keyValues = values[parameter.Key];
                        if (!keyValues.Contains(parameter.Value))
                            keyValues.Add(parameter.Value);

                        var keyCounts = counts[parameter.Key];
                        int current;
                        keyCounts.TryGetValue(parameter.Value, out current);
                        keyCounts[parameter.Value] = current + 1;
                    }
                }
            }

            var result = new List<EasyBimParameterSchemaEntry>();
            for (var i = 0; i < keys.Count; i++)
            {
                var key = keys[i];
                var keyValues = values[key];
                var keyCounts = counts[key];

                var defaultIndex = 0;
                for (var v = 1; v < keyValues.Count; v++)
                {
                    if (keyCounts[keyValues[v]] > keyCounts[keyValues[defaultIndex]])
                        defaultIndex = v;
                }

                var defaultText = keyValues.Count == 0 ? string.Empty : keyValues[defaultIndex];
                var occurrence = 0;
                for (var v = 0; v < keyValues.Count; v++)
                {
                    int count;
                    keyCounts.TryGetValue(keyValues[v], out count);
                    occurrence += count;
                }

                result.Add(new EasyBimParameterSchemaEntry(
                    key,
                    InferType(defaultText),
                    defaultText,
                    occurrence,
                    elementCount));
            }

            return new ReadOnlyCollection<EasyBimParameterSchemaEntry>(result);
        }

        /// <summary>按取值推断类型，供 Types 输出与下游类型转换使用。</summary>
        public static string InferType(string value)
        {
            var text = (value ?? string.Empty).Trim();
            if (text.Length == 0)
                return "empty";

            bool boolean;
            if (bool.TryParse(text, out boolean))
                return "boolean";

            double number;
            if (double.TryParse(
                text,
                NumberStyles.Float | NumberStyles.AllowThousands,
                CultureInfo.InvariantCulture,
                out number))
                return "number";

            return "text";
        }
    }
}
