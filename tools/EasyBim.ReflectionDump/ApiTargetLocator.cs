using System;
using System.Collections.Generic;
using System.IO;

namespace EasyBim.ReflectionDump
{
    /// <summary>确定要反射的目标程序集，以及依赖程序集的探测目录。</summary>
    internal sealed class ApiTargetLocator
    {
        private static readonly string[] TargetFileNames = { "EBAPI.dll", "GuiDB.dll" };

        private readonly List<string> probeDirectories;
        private readonly List<string> targetAssemblies;
        private readonly List<LoadIssue> issues;

        private ApiTargetLocator()
        {
            probeDirectories = new List<string>();
            targetAssemblies = new List<string>();
            issues = new List<LoadIssue>();
        }

        public IList<string> ProbeDirectories
        {
            get { return probeDirectories; }
        }

        public IList<string> TargetAssemblies
        {
            get { return targetAssemblies; }
        }

        public IList<LoadIssue> Issues
        {
            get { return issues; }
        }

        public string EasyBimHome { get; private set; }

        public static ApiTargetLocator Create(DumpOptions options)
        {
            ApiTargetLocator locator = new ApiTargetLocator();

            if (!string.IsNullOrWhiteSpace(options.AssemblyDir))
            {
                string directory = Path.GetFullPath(options.AssemblyDir);
                if (!Directory.Exists(directory))
                {
                    throw new DumpException("-AssemblyDir 不存在：" + directory);
                }

                locator.AddProbeDirectory(directory);
            }

            string home = options.EasyBimHome;
            if (string.IsNullOrWhiteSpace(home))
            {
                home = Environment.GetEnvironmentVariable("EasyBimHome");
            }

            if (string.IsNullOrWhiteSpace(home))
            {
                string local = Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "CSWADI EasyBIM");
                if (Directory.Exists(local))
                {
                    home = local;
                }
            }

            if (!string.IsNullOrWhiteSpace(home))
            {
                string fullHome = Path.GetFullPath(home);
                if (!Directory.Exists(fullHome))
                {
                    throw new DumpException("-EasyBimHome 不存在：" + fullHome);
                }

                locator.EasyBimHome = fullHome;
                locator.AddProbeDirectory(fullHome);
                foreach (string subdirectory in FileProbe.SortedSubdirectories(fullHome))
                {
                    locator.AddProbeDirectory(subdirectory);
                }

                foreach (string subdirectory in FileProbe.SortedSubdirectories(Path.Combine(fullHome, "Plugins")))
                {
                    locator.AddProbeDirectory(subdirectory);
                }

                locator.AddProbeDirectory(Path.Combine(fullHome, "bin"));
            }

            if (locator.probeDirectories.Count == 0)
            {
                throw new DumpException("没有可用的程序集目录：请用 -EasyBimHome 或 -AssemblyDir 指定 EasyBIM 安装目录。");
            }

            foreach (string fileName in TargetFileNames)
            {
                string path = FileProbe.FindFileInDirectories(locator.probeDirectories, fileName, 2);
                if (path == null)
                {
                    locator.issues.Add(new LoadIssue
                    {
                        Severity = "error",
                        Stage = "locate",
                        Target = fileName,
                        Message = "在探测目录中未找到 " + fileName + "，跳过该程序集。"
                    });
                    continue;
                }

                locator.AddTarget(path);
            }

            return locator;
        }

        private void AddProbeDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
            {
                return;
            }

            string full = Path.GetFullPath(directory);
            for (int i = 0; i < probeDirectories.Count; i++)
            {
                if (string.Equals(probeDirectories[i], full, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            probeDirectories.Add(full);
        }

        private void AddTarget(string path)
        {
            string full = Path.GetFullPath(path);
            for (int i = 0; i < targetAssemblies.Count; i++)
            {
                if (string.Equals(targetAssemblies[i], full, StringComparison.OrdinalIgnoreCase))
                {
                    return;
                }
            }

            targetAssemblies.Add(full);
        }
    }
}
