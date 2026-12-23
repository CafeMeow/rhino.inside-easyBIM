using System;
using System.Collections.Generic;
using System.IO;

namespace EasyBim.ReflectionDump
{
    /// <summary>程序集加载方式。</summary>
    internal enum LoadMode
    {
        /// <summary>Assembly.LoadFrom：可读取自定义特性的构造参数，依赖由 AppDomain.AssemblyResolve 解析。</summary>
        LoadFrom,

        /// <summary>Assembly.ReflectionOnlyLoadFrom：完全不进入执行上下文，只读元数据。</summary>
        ReflectionOnly
    }

    /// <summary>参数/环境错误，出现即退出码 1。</summary>
    internal sealed class DumpException : Exception
    {
        public DumpException(string message) : base(message)
        {
        }
    }

    /// <summary>命令行参数。</summary>
    internal sealed class DumpOptions
    {
        public string EasyBimHome { get; set; }

        public string AssemblyDir { get; set; }

        public string OutDir { get; set; }

        public string TypeFilter { get; set; }

        public LoadMode Mode { get; set; }

        public bool ShowHelp { get; set; }

        public static bool TryParse(string[] args, out DumpOptions options, out string error)
        {
            options = new DumpOptions
            {
                OutDir = Path.Combine(Environment.CurrentDirectory, "artifacts", "api-dump"),
                TypeFilter = "*",
                Mode = LoadMode.LoadFrom
            };
            error = null;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (string.IsNullOrWhiteSpace(arg))
                {
                    continue;
                }

                if (IsHelp(arg))
                {
                    options.ShowHelp = true;
                    continue;
                }

                string key;
                string value;
                if (!SplitArgument(arg, out key, out value))
                {
                    error = "无法识别的参数：" + arg;
                    return false;
                }

                if (value == null)
                {
                    if (i + 1 >= args.Length)
                    {
                        error = "参数缺少取值：" + arg;
                        return false;
                    }

                    value = args[++i];
                }

                switch (key)
                {
                    case "easybimhome":
                        options.EasyBimHome = value;
                        break;
                    case "assemblydir":
                        options.AssemblyDir = value;
                        break;
                    case "outdir":
                        options.OutDir = value;
                        break;
                    case "typefilter":
                        options.TypeFilter = value;
                        break;
                    case "mode":
                        if (string.Equals(value, "LoadFrom", StringComparison.OrdinalIgnoreCase))
                        {
                            options.Mode = LoadMode.LoadFrom;
                        }
                        else if (string.Equals(value, "ReflectionOnly", StringComparison.OrdinalIgnoreCase))
                        {
                            options.Mode = LoadMode.ReflectionOnly;
                        }
                        else
                        {
                            error = "-Mode 只支持 LoadFrom 或 ReflectionOnly，收到：" + value;
                            return false;
                        }

                        break;
                    default:
                        error = "未知参数：-" + key;
                        return false;
                }
            }

            if (string.IsNullOrWhiteSpace(options.TypeFilter))
            {
                options.TypeFilter = "*";
            }

            if (string.IsNullOrWhiteSpace(options.OutDir))
            {
                error = "-OutDir 不能为空。";
                return false;
            }

            try
            {
                options.OutDir = Path.GetFullPath(options.OutDir);
            }
            catch (Exception ex)
            {
                error = "-OutDir 不是合法路径：" + ex.Message;
                return false;
            }

            return true;
        }

        public static void PrintUsage()
        {
            Console.WriteLine("EasyBim.ReflectionDump - 反射导出 EasyBIM 安装目录中的真实 public API");
            Console.WriteLine();
            Console.WriteLine("用法：");
            Console.WriteLine("  EasyBim.ReflectionDump.exe -EasyBimHome \"D:\\Program Files\\CSWADI EasyBIM\"");
            Console.WriteLine("  EasyBim.ReflectionDump.exe -AssemblyDir \"D:\\Program Files\\CSWADI EasyBIM\" [-TypeFilter \"EBAPI.*\"]");
            Console.WriteLine();
            Console.WriteLine("参数：");
            Console.WriteLine("  -EasyBimHome <dir>    EasyBIM 安装目录（含 EBAPI.dll / GuiDB.dll）。");
            Console.WriteLine("                        缺省依次取环境变量 EasyBimHome、%LOCALAPPDATA%\\CSWADI EasyBIM。");
            Console.WriteLine("  -AssemblyDir <dir>    直接指定程序集目录；与 -EasyBimHome 同时给出时优先在其中查找目标程序集，");
            Console.WriteLine("                        两者都会加入依赖探测路径。");
            Console.WriteLine("  -OutDir <dir>         输出目录，默认 <当前目录>\\artifacts\\api-dump。");
            Console.WriteLine("  -TypeFilter <pattern> 类型名过滤，逗号/分号分隔，支持 * 和 ?，默认 *（全量）。");
            Console.WriteLine("                        同时匹配完整类型名与短名，例如 \"EBAPI.Core.*,GuiDB.Result\"。");
            Console.WriteLine("  -Mode <mode>          LoadFrom（默认）或 ReflectionOnly（只读元数据，不执行任何目标代码）。");
            Console.WriteLine("  -h, -Help             显示本帮助。");
            Console.WriteLine();
            Console.WriteLine("退出码：0 全部成功；2 有程序集/类型加载失败（失败项已写入输出文件）；1 参数或环境错误。");
        }

        private static bool IsHelp(string arg)
        {
            string name = arg.TrimStart('-', '/').ToLowerInvariant();
            return name == "h" || name == "help" || name == "?";
        }

        private static bool SplitArgument(string arg, out string key, out string value)
        {
            key = null;
            value = null;
            if (!(arg.StartsWith("-", StringComparison.Ordinal) || arg.StartsWith("/", StringComparison.Ordinal)))
            {
                return false;
            }

            string body = arg.TrimStart('-', '/');
            if (body.Length == 0)
            {
                return false;
            }

            int separator = body.IndexOfAny(new[] { ':', '=' });
            if (separator >= 0)
            {
                key = body.Substring(0, separator);
                value = body.Substring(separator + 1);
            }
            else
            {
                key = body;
            }

            if (key.Length == 0)
            {
                return false;
            }

            key = key.ToLowerInvariant();
            if (value != null && value.Length == 0)
            {
                value = null;
            }

            return true;
        }
    }
}
