using System;
using System.Collections.Generic;
using System.IO;

namespace EasyBim.ReflectionDump
{
    /// <summary>在限定深度内按文件名查找程序集，所有 IO 异常都退化为“未找到”。</summary>
    internal static class FileProbe
    {
        public static string FindFileInDirectories(IEnumerable<string> directories, string fileName, int maxDepth)
        {
            if (directories == null)
            {
                return null;
            }

            foreach (string directory in directories)
            {
                string found = FindFile(directory, fileName, maxDepth);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        /// <summary>maxDepth 为 0 时只看本目录，1 时含一级子目录，依此类推。</summary>
        public static string FindFile(string directory, string fileName, int maxDepth)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                return null;
            }

            string direct = Path.Combine(directory, fileName);
            if (File.Exists(direct))
            {
                return direct;
            }

            if (maxDepth <= 0)
            {
                return null;
            }

            foreach (string subdirectory in SortedSubdirectories(directory))
            {
                string found = FindFile(subdirectory, fileName, maxDepth - 1);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }

        public static IList<string> SortedSubdirectories(string directory)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
            {
                return result;
            }

            try
            {
                string[] items = Directory.GetDirectories(directory);
                Array.Sort(items, StringComparer.OrdinalIgnoreCase);
                result.AddRange(items);
            }
            catch (Exception)
            {
                // 权限不足或目录被占用时忽略该目录。
            }

            return result;
        }
    }
}
