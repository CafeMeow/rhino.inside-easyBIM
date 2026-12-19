using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;

namespace EasyBim.ReflectionDump
{
    /// <summary>
    /// 程序集加载器：目标程序集从指定路径加载，依赖程序集按探测目录逐个解析。
    /// 解析失败只记录，不抛异常，避免一个缺失依赖中断整份导出。
    /// </summary>
    internal sealed class AssemblyCatalog
    {
        private readonly IList<string> probeDirectories;
        private readonly LoadMode mode;
        private readonly Dictionary<string, string> resolvedPaths;
        private readonly HashSet<string> missing;
        private readonly List<DependencyResolution> resolutions;

        public AssemblyCatalog(IList<string> probeDirectories, LoadMode mode)
        {
            this.probeDirectories = probeDirectories;
            this.mode = mode;
            resolvedPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            missing = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            resolutions = new List<DependencyResolution>();
        }

        public IList<DependencyResolution> Resolutions
        {
            get { return resolutions; }
        }

        public void Attach()
        {
            AppDomain.CurrentDomain.AssemblyResolve += OnAssemblyResolve;
            AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve += OnReflectionOnlyAssemblyResolve;
        }

        public void Detach()
        {
            AppDomain.CurrentDomain.AssemblyResolve -= OnAssemblyResolve;
            AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve -= OnReflectionOnlyAssemblyResolve;
        }

        public Assembly LoadTarget(string path, out bool alreadyLoaded)
        {
            string fullPath = Path.GetFullPath(path);
            alreadyLoaded = false;

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                try
                {
                    if (string.Equals(assembly.Location, fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        alreadyLoaded = true;
                        return assembly;
                    }
                }
                catch (Exception)
                {
                    // 动态程序集或字节数组加载的程序集没有 Location。
                }
            }

            return mode == LoadMode.ReflectionOnly
                ? Assembly.ReflectionOnlyLoadFrom(fullPath)
                : Assembly.LoadFrom(fullPath);
        }

        private Assembly OnAssemblyResolve(object sender, ResolveEventArgs args)
        {
            return Resolve(args, false);
        }

        private Assembly OnReflectionOnlyAssemblyResolve(object sender, ResolveEventArgs args)
        {
            return Resolve(args, true);
        }

        private Assembly Resolve(ResolveEventArgs args, bool reflectionOnly)
        {
            string requested = args.Name;
            string requestedBy = null;
            if (args.RequestingAssembly != null)
            {
                try
                {
                    requestedBy = args.RequestingAssembly.GetName().Name;
                }
                catch (Exception)
                {
                    requestedBy = args.RequestingAssembly.FullName;
                }
            }

            string simpleName = null;
            try
            {
                AssemblyName name = new AssemblyName(args.Name);
                simpleName = name.Name;
            }
            catch (Exception)
            {
                // 名称格式异常时按整体名称记录。
            }

            if (string.IsNullOrEmpty(simpleName))
            {
                Record(requested, null, requestedBy, "程序集名称无法解析");
                return null;
            }

            string path;
            if (!TryFind(simpleName, out path))
            {
                Record(simpleName, null, requestedBy, "探测目录中没有同名 dll");
                return null;
            }

            try
            {
                Assembly assembly = reflectionOnly
                    ? Assembly.ReflectionOnlyLoadFrom(path)
                    : Assembly.LoadFrom(path);
                Record(simpleName, path, requestedBy, null);
                return assembly;
            }
            catch (Exception ex)
            {
                Record(simpleName, path, requestedBy, ex.GetType().Name + ": " + ex.Message);
                return null;
            }
        }

        private bool TryFind(string simpleName, out string path)
        {
            path = null;
            string cached;
            if (resolvedPaths.TryGetValue(simpleName, out cached))
            {
                path = cached;
                return true;
            }

            if (missing.Contains(simpleName))
            {
                return false;
            }

            string found = FileProbe.FindFileInDirectories(probeDirectories, simpleName + ".dll", 2);
            if (found == null)
            {
                found = FileProbe.FindFileInDirectories(probeDirectories, simpleName + ".exe", 1);
            }

            if (found == null)
            {
                missing.Add(simpleName);
                return false;
            }

            found = Path.GetFullPath(found);
            resolvedPaths[simpleName] = found;
            path = found;
            return true;
        }

        private void Record(string requested, string resolvedPath, string requestedBy, string failure)
        {
            resolutions.Add(new DependencyResolution
            {
                Requested = requested,
                ResolvedPath = resolvedPath,
                RequestedBy = requestedBy,
                Failure = failure
            });
        }
    }
}
