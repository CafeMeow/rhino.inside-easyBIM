using System;
using System.Collections.Generic;
using System.Globalization;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>构件过滤操作符。</summary>
    public enum EasyBimFilterOperator
    {
        /// <summary>参数值完全相等（忽略首尾空白）。</summary>
        Equals,

        /// <summary>参数值包含指定文本（忽略大小写）。</summary>
        Contains,

        /// <summary>参数键存在（忽略 Value）。</summary>
        Exists,

        /// <summary>参数键不存在（忽略 Value）。</summary>
        NotExists,

        /// <summary>参数值按数值大于（双方都能解析为数字）。</summary>
        GreaterThan,

        /// <summary>参数值按数值小于（双方都能解析为数字）。</summary>
        LessThan
    }

    /// <summary>
    /// 构件过滤匹配逻辑（无宿主依赖，可在 harness / net8 驱动中直接验证）。
    /// GH 侧 EasyBIM Filter Elements 只负责收集输入并把失败原因写进 Report。
    /// </summary>
    public static class EasyBimFilter
    {
        public static EasyBimFilterOperator ParseOperator(string text)
        {
            var value = (text ?? string.Empty).Trim();
            if (value.Length == 0)
                return EasyBimFilterOperator.Exists;

            if (value.StartsWith("=", StringComparison.Ordinal) || value.StartsWith("==", StringComparison.Ordinal))
                return EasyBimFilterOperator.Equals;

            if (string.Equals(value, "equals", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "equal", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "等于", StringComparison.Ordinal))
                return EasyBimFilterOperator.Equals;

            if (string.Equals(value, "contains", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "包含", StringComparison.Ordinal))
                return EasyBimFilterOperator.Contains;

            if (string.Equals(value, "exists", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "存在", StringComparison.Ordinal))
                return EasyBimFilterOperator.Exists;

            if (string.Equals(value, "not-exists", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "notexists", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "不存在", StringComparison.Ordinal))
                return EasyBimFilterOperator.NotExists;

            if (string.Equals(value, ">", StringComparison.Ordinal) ||
                string.Equals(value, "gt", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "greater", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "大于", StringComparison.Ordinal))
                return EasyBimFilterOperator.GreaterThan;

            if (string.Equals(value, "<", StringComparison.Ordinal) ||
                string.Equals(value, "lt", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "less", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(value, "小于", StringComparison.Ordinal))
                return EasyBimFilterOperator.LessThan;

            throw new ArgumentException(
                "未知的过滤操作符：" + text + "。可用值：equals / contains / exists / not-exists / > / <（也接受 = / gt / lt）。");
        }

        public static string DescribeOperator(EasyBimFilterOperator op)
        {
            switch (op)
            {
                case EasyBimFilterOperator.Equals:
                    return "equals";
                case EasyBimFilterOperator.Contains:
                    return "contains";
                case EasyBimFilterOperator.Exists:
                    return "exists";
                case EasyBimFilterOperator.NotExists:
                    return "not-exists";
                case EasyBimFilterOperator.GreaterThan:
                    return ">";
                case EasyBimFilterOperator.LessThan:
                    return "<";
                default:
                    return op.ToString();
            }
        }

        /// <summary>
        /// 判断构件是否命中过滤条件。空条件表示该维度不筛选。
        /// reason 在返回 false 时给出可读原因（用于 Report，不抛异常）。
        /// </summary>
        public static bool Match(
            EasyBimElementRef element,
            IReadOnlyList<EasyBimParameter> parameters,
            string category,
            string layer,
            string typeName,
            string parameterKey,
            EasyBimFilterOperator op,
            string value,
            out string reason)
        {
            reason = string.Empty;

            if (element == null || !element.IsValid)
            {
                reason = "构件引用无效";
                return false;
            }

            if (!MatchesText(element.Category, category))
            {
                reason = "类别不匹配（" + element.Category + "）";
                return false;
            }

            if (!MatchesText(element.LayerName, layer))
            {
                reason = "图层不匹配（" + element.LayerName + "）";
                return false;
            }

            if (!MatchesText(element.TypeName, typeName))
            {
                reason = "类型不匹配（" + element.TypeName + "）";
                return false;
            }

            var key = (parameterKey ?? string.Empty).Trim();
            if (key.Length == 0)
                return true;

            EasyBimParameter found = null;
            if (parameters != null)
            {
                for (var i = 0; i < parameters.Count; i++)
                {
                    var parameter = parameters[i];
                    if (parameter != null &&
                        string.Equals(parameter.Key, key, StringComparison.OrdinalIgnoreCase))
                    {
                        found = parameter;
                        break;
                    }
                }
            }

            if (op == EasyBimFilterOperator.Exists)
            {
                if (found == null)
                {
                    reason = "缺少参数 " + key;
                    return false;
                }

                return true;
            }

            if (op == EasyBimFilterOperator.NotExists)
            {
                if (found != null)
                {
                    reason = "已存在参数 " + key;
                    return false;
                }

                return true;
            }

            if (found == null)
            {
                reason = "缺少参数 " + key;
                return false;
            }

            var expected = (value ?? string.Empty).Trim();
            var actual = (found.Value ?? string.Empty).Trim();

            switch (op)
            {
                case EasyBimFilterOperator.Equals:
                    if (!string.Equals(actual, expected, StringComparison.OrdinalIgnoreCase))
                    {
                        reason = key + "=" + actual + " 不等于 " + expected;
                        return false;
                    }

                    return true;

                case EasyBimFilterOperator.Contains:
                    if (actual.IndexOf(expected, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        reason = key + "=" + actual + " 不包含 " + expected;
                        return false;
                    }

                    return true;

                case EasyBimFilterOperator.GreaterThan:
                case EasyBimFilterOperator.LessThan:
                    double actualNumber;
                    double expectedNumber;
                    if (!TryParse(actual, out actualNumber) || !TryParse(expected, out expectedNumber))
                    {
                        reason = key + " 的数值比较失败：'" + actual + "' 与 '" + expected + "' 需要都是数字";
                        return false;
                    }

                    if (op == EasyBimFilterOperator.GreaterThan)
                    {
                        if (!(actualNumber > expectedNumber))
                        {
                            reason = key + "=" + actual + " 不大于 " + expected;
                            return false;
                        }
                    }
                    else
                    {
                        if (!(actualNumber < expectedNumber))
                        {
                            reason = key + "=" + actual + " 不小于 " + expected;
                            return false;
                        }
                    }

                    return true;

                default:
                    reason = "不支持的过滤操作符：" + op;
                    return false;
            }
        }

        public static bool TryParse(string text, out double value)
        {
            return double.TryParse(
                (text ?? string.Empty).Trim(),
                NumberStyles.Float | NumberStyles.AllowThousands,
                CultureInfo.InvariantCulture,
                out value);
        }

        static bool MatchesText(string actual, string expected)
        {
            var filter = (expected ?? string.Empty).Trim();
            if (filter.Length == 0)
                return true;

            return string.Equals((actual ?? string.Empty).Trim(), filter, StringComparison.OrdinalIgnoreCase);
        }
    }
}
