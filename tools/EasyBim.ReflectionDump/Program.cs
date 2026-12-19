using System;
using System.IO;
using System.Text;

namespace EasyBim.ReflectionDump
{
    internal static class Program
    {
        private static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch (Exception)
            {
                // 控制台编码不可设置时忽略（重定向场景）。
            }

            DumpOptions options;
            string error;
            if (!DumpOptions.TryParse(args, out options, out error))
            {
                Console.Error.WriteLine("参数错误：" + error);
                Console.Error.WriteLine();
                DumpOptions.PrintUsage();
                return 1;
            }

            if (options.ShowHelp)
            {
                DumpOptions.PrintUsage();
                return 0;
            }

            try
            {
                return Run(options);
            }
            catch (DumpException ex)
            {
                Console.Error.WriteLine("失败：" + ex.Message);
                return 1;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine("未处理异常：");
                Console.Error.WriteLine(ex);
                return 1;
            }
        }

        private static int Run(DumpOptions options)
        {
            Console.WriteLine("EasyBIM API 反射导出");
            Console.WriteLine("加载模式：" + options.Mode);

            ApiTargetLocator locator = ApiTargetLocator.Create(options);
            Console.WriteLine("EasyBimHome：" + (locator.EasyBimHome ?? "(未指定)"));
            Console.WriteLine("探测目录：" + locator.ProbeDirectories.Count + " 个");

            if (locator.TargetAssemblies.Count == 0)
            {
                Console.Error.WriteLine("未找到 EBAPI.dll / GuiDB.dll，请确认 -EasyBimHome 指向 EasyBIM 安装目录。");
                return 1;
            }

            foreach (string path in locator.TargetAssemblies)
            {
                Console.WriteLine("目标程序集：" + path);
            }

            AssemblyCatalog catalog = new AssemblyCatalog(locator.ProbeDirectories, options.Mode);
            catalog.Attach();
            try
            {
                DumpReport report = new ApiDumper(options, catalog).Dump(locator);

                Directory.CreateDirectory(options.OutDir);
                string jsonPath = Path.Combine(options.OutDir, "easybim-api-dump.json");
                string markdownPath = Path.Combine(options.OutDir, "easybim-api-dump.md");
                File.WriteAllText(jsonPath, new JsonReportWriter().Write(report), new UTF8Encoding(false));
                File.WriteAllText(markdownPath, new MarkdownReportWriter().Write(report), new UTF8Encoding(false));

                PrintSummary(report, jsonPath, markdownPath);
                return report.Stats.ErrorCount > 0 ? 2 : 0;
            }
            finally
            {
                catalog.Detach();
            }
        }

        private static void PrintSummary(DumpReport report, string jsonPath, string markdownPath)
        {
            Console.WriteLine();
            foreach (AssemblyReport assembly in report.Assemblies)
            {
                string name = assembly.SimpleName ?? Path.GetFileName(assembly.RequestedPath);
                Console.WriteLine(
                    "程序集 {0}：版本 {1}，public 类型 {2}，SHA256 {3}",
                    name,
                    assembly.AssemblyVersion ?? "-",
                    assembly.Types.Count,
                    ShortHash(assembly.Sha256));
            }

            DumpStatistics stats = report.Stats;
            Console.WriteLine(
                "统计：类型 {0} / 构造函数 {1} / 方法 {2} / 属性 {3} / 字段 {4} / 事件 {5} / Obsolete {6}",
                stats.TypeCount,
                stats.ConstructorCount,
                stats.MethodCount,
                stats.PropertyCount,
                stats.FieldCount,
                stats.EventCount,
                stats.ObsoleteCount);
            Console.WriteLine("输出：");
            Console.WriteLine("  JSON:     " + jsonPath);
            Console.WriteLine("  Markdown: " + markdownPath);

            int printed = 0;
            foreach (LoadIssue issue in report.Issues)
            {
                if (printed >= 10)
                {
                    Console.WriteLine("  ……其余问题请查看输出文件。");
                    break;
                }

                Console.WriteLine(string.Format(
                    "  [{0}] {1} {2}: {3}",
                    issue.Severity,
                    issue.Stage,
                    issue.Target,
                    issue.Message));
                printed++;
            }

            if (stats.ErrorCount > 0)
            {
                Console.WriteLine("存在加载失败项，已记录在输出文件中（退出码 2）。");
            }
        }

        private static string ShortHash(string hash)
        {
            if (string.IsNullOrEmpty(hash))
            {
                return "-";
            }

            return hash.Length <= 16 ? hash : hash.Substring(0, 16);
        }
    }
}
