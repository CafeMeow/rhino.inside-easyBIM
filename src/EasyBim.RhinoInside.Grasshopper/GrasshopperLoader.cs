using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using EasyBim.RhinoInside.Core;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// 从 Rhino 安装目录加载 Grasshopper.dll / GH_IO.dll，不复制到插件输出目录。
    ///
    /// 加载顺序（与依赖顺序一致）：GH_IO.dll -> Grasshopper.dll。
    /// 前置条件：RhinoHost 已启动 RhinoCore（RhinoCommon 已从 Rhino 安装目录解析）。
    /// 线程要求：必须在 Rhino UI 线程（STA）调用；本类型不出现任何 Grasshopper 类型，
    /// 避免 JIT 在程序集就绪前提前解析。
    /// </summary>
    public static class GrasshopperLoader
    {
        const string GhIoFileName = "GH_IO.dll";
        const string GrasshopperFileName = "Grasshopper.dll";

        static readonly object Gate = new object();
        static GrasshopperLoadInfo cached;
        static string rhinoSystemDirectory;

        public static GrasshopperLoadInfo EnsureLoaded()
        {
            lock (Gate)
            {
                if (cached != null && cached.Success)
                    return cached;

                var info = new GrasshopperLoadInfo();
                var watch = Stopwatch.StartNew();

                try
                {
                    info.RhinoSystemDirectory = FindRhinoSystemDirectory();
                    if (string.IsNullOrEmpty(info.RhinoSystemDirectory))
                    {
                        throw new DirectoryNotFoundException(
                            "未能定位 Rhino 安装目录。请确认已在 Windows 上通过 RhinoHost 启动 RhinoCore，" +
                            "或设置环境变量 EASYBIM_RHINO_SYSTEM_DIR 指向 Rhino 的 System 目录（例如 C:\\Program Files\\Rhino 8\\System）。");
                    }

                    rhinoSystemDirectory = info.RhinoSystemDirectory;

                    var ghIoPath = Path.Combine(info.RhinoSystemDirectory, GhIoFileName);
                    var grasshopperPath = Path.Combine(info.RhinoSystemDirectory, GrasshopperFileName);

                    if (!File.Exists(ghIoPath) || !File.Exists(grasshopperPath))
                    {
                        throw new FileNotFoundException(
                            "Rhino 目录 " + info.RhinoSystemDirectory + " 下缺少 GH_IO.dll 或 Grasshopper.dll。" +
                            "请确认 Rhino 安装完整（Grasshopper 随 Rhino 安装，位于 <Rhino>\\System）。");
                    }

                    info.AlreadyLoaded = FindLoadedAssembly("Grasshopper") != null;
                    if (info.AlreadyLoaded)
                        info.Warnings.Add("Grasshopper 已被当前进程加载，将复用已加载程序集。");

                    // 先注册解析回调，保证 Grasshopper.dll 的 GH_IO 依赖能在同一目录命中。
                    AppDomain.CurrentDomain.AssemblyResolve -= ResolveFromRhinoSystemDirectory;
                    AppDomain.CurrentDomain.AssemblyResolve += ResolveFromRhinoSystemDirectory;

                    var ghIo = LoadAssembly(ghIoPath, info);
                    var grasshopper = LoadAssembly(grasshopperPath, info);

                    info.GhIoPath = ghIo.Location;
                    info.GhIoVersion = ghIo.GetName().Version.ToString();
                    info.GrasshopperPath = grasshopper.Location;
                    info.GrasshopperVersion = grasshopper.GetName().Version.ToString();
                    info.Success = true;
                    info.Message = "Grasshopper 程序集已从 Rhino 安装目录加载。";
                }
                catch (BadImageFormatException exception)
                {
                    info.Message = "Grasshopper 程序集位数不匹配：宿主进程必须是 x64。";
                    info.Error = exception;
                }
                catch (Exception exception)
                {
                    info.Message = "Grasshopper 加载失败：" + exception.Message;
                    info.Error = exception;
                }
                finally
                {
                    watch.Stop();
                    info.DurationMs = watch.ElapsedMilliseconds;
                    cached = info;
                    EasyBimLog.Write("Grasshopper.Load", info.ToReport());
                }

                return info;
            }
        }

        /// <summary>已加载的 Grasshopper 版本信息；未加载时返回 null。</summary>
        public static GrasshopperLoadInfo Current
        {
            get { return cached; }
        }

        static Assembly LoadAssembly(string path, GrasshopperLoadInfo info)
        {
            var simpleName = Path.GetFileNameWithoutExtension(path);
            var assembly = FindLoadedAssembly(simpleName);
            if (assembly == null)
                assembly = Assembly.LoadFrom(path);

            info.LoadOrder.Add(simpleName + ".dll (" + assembly.GetName().Version + ")");
            return assembly;
        }

        static Assembly FindLoadedAssembly(string simpleName)
        {
            var assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (var i = 0; i < assemblies.Length; i++)
            {
                var name = assemblies[i].GetName().Name;
                if (string.Equals(name, simpleName, StringComparison.OrdinalIgnoreCase))
                    return assemblies[i];
            }

            return null;
        }

        static string FindRhinoSystemDirectory()
        {
            try
            {
                var resolved = global::RhinoInside.Resolver.RhinoSystemDirectory;
                if (IsRhinoDirectory(resolved))
                    return resolved;
            }
            catch
            {
                // Resolver 尚未初始化时忽略。
            }

            try
            {
                // RhinoCore 启动后，RhinoCommon 一定来自 Rhino 安装目录。
                var location = typeof(Rhino.RhinoApp).Assembly.Location;
                if (!string.IsNullOrEmpty(location))
                {
                    var directory = Path.GetDirectoryName(location);
                    if (IsRhinoDirectory(directory))
                        return directory;
                }
            }
            catch
            {
                // RhinoCommon 未解析时忽略。
            }

            var fromEnvironment = Environment.GetEnvironmentVariable("EASYBIM_RHINO_SYSTEM_DIR");
            return IsRhinoDirectory(fromEnvironment) ? fromEnvironment : null;
        }

        static bool IsRhinoDirectory(string directory)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
                return false;

            return File.Exists(Path.Combine(directory, "RhinoCommon.dll")) ||
                   File.Exists(Path.Combine(directory, GrasshopperFileName));
        }

        static Assembly ResolveFromRhinoSystemDirectory(object sender, ResolveEventArgs args)
        {
            var requested = new AssemblyName(args.Name).Name;
            if (string.IsNullOrEmpty(requested) || string.IsNullOrEmpty(rhinoSystemDirectory))
                return null;

            if (!string.Equals(requested, "GH_IO", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(requested, "Grasshopper", StringComparison.OrdinalIgnoreCase) &&
                !requested.StartsWith("Grasshopper.", StringComparison.OrdinalIgnoreCase) &&
                !requested.StartsWith("GH_", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            var candidate = Path.Combine(rhinoSystemDirectory, requested + ".dll");
            return File.Exists(candidate) ? Assembly.LoadFrom(candidate) : null;
        }
    }
}
