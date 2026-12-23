using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace EasyBim.ReflectionDump
{
    /// <summary>按类型全名/短名做通配符过滤；多个模式用逗号、分号或竖线分隔。</summary>
    internal sealed class TypeNameFilter
    {
        private readonly Regex[] patterns;
        private readonly string raw;

        public TypeNameFilter(string filter)
        {
            raw = string.IsNullOrWhiteSpace(filter) ? "*" : filter;
            List<Regex> compiled = new List<Regex>();
            foreach (string part in raw.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string pattern = part.Trim();
                if (pattern.Length == 0)
                {
                    continue;
                }

                compiled.Add(new Regex(WildcardToRegex(pattern), RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
            }

            if (compiled.Count == 0)
            {
                compiled.Add(new Regex("^.*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
            }

            patterns = compiled.ToArray();
        }

        public string Raw
        {
            get { return raw; }
        }

        public bool IsMatch(Type type)
        {
            if (type == null)
            {
                return false;
            }

            return IsMatch(type.FullName) || IsMatch(type.Name);
        }

        public bool IsMatch(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            for (int i = 0; i < patterns.Length; i++)
            {
                if (patterns[i].IsMatch(name))
                {
                    return true;
                }
            }

            return false;
        }

        private static string WildcardToRegex(string pattern)
        {
            string escaped = Regex.Escape(pattern).Replace("\\*", ".*").Replace("\\?", ".");
            return "^" + escaped + "$";
        }
    }
}
