using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using Grasshopper;
using Grasshopper.Kernel;
using Grasshopper.Kernel.Data;
using Grasshopper.Kernel.Special;
using Grasshopper.Kernel.Types;
using Rhino.Geometry;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// headless Grasshopper 执行体：创建 GH_Document、读取 .ghx、注入输入、NewSolution、读取输出并 Bake。
    /// 本类型集中出现 Grasshopper 类型，只能在 GrasshopperLoader 完成程序集加载后由 GhPlayer 经
    /// NoInlining 边界调用。
    /// </summary>
    internal static class GhEngine
    {
        static readonly object Sync = new object();
        static bool initialized;
        static int libraryCount;

        internal static void Run(GhRunRequest request, GhRunResult result)
        {
            EnsureInitialized(request, result);

            if (!System.IO.File.Exists(request.GhxPath))
                throw new System.IO.FileNotFoundException("找不到 .ghx 文件：" + request.GhxPath);

            var io = new GH_DocumentIO();
            if (!io.Open(request.GhxPath))
            {
                throw new InvalidOperationException(
                    "Grasshopper 无法打开定义：" + request.GhxPath +
                    "。请确认文件是 .ghx（XML）格式，且由当前 Grasshopper 版本保存。");
            }

            var document = io.Document;
            if (document == null)
                throw new InvalidOperationException("GH_DocumentIO 返回了空文档：" + request.GhxPath);

            // headless：不启用文档，避免向 Rhino 视口绘制 GH 预览（无 Canvas 时预览会失败）。
            document.Enabled = false;
            result.Steps.Add("已读取 GH 定义（headless，Enabled = false）");

            CountObjects(document, result);
            AssertNoProxies(document);

            if (request.Inputs.Count > 0)
                ApplyInputs(document, request, result);

            var watch = Stopwatch.StartNew();
            document.NewSolution(true, GH_SolutionMode.Silent);
            watch.Stop();

            result.SolutionMs = watch.ElapsedMilliseconds;
            result.SolutionState = document.SolutionState.ToString();
            result.Steps.Add("NewSolution(expireAllObjects = true, Silent) 完成，状态 " + result.SolutionState);

            CollectRuntimeMessages(document, result);
            CollectOutputs(document, request, result);
        }

        internal static void EnsureInitialized(GhRunRequest request, GhRunResult result)
        {
            lock (Sync)
            {
                if (initialized)
                {
                    result.LibraryCount = libraryCount;
                    result.Steps.Add("Grasshopper 运行时已初始化（复用当前进程）");
                    return;
                }

                if (!Instances.RunningHeadless)
                {
                    // Instances.RunHeadless() 为 internal；GH_RhinoScriptInterface.RunHeadless() 是公开的同义入口。
                    var scriptInterface = new global::Grasshopper.Plugin.GH_RhinoScriptInterface();
                    scriptInterface.RunHeadless();
                    result.Steps.Add("GH_RhinoScriptInterface.RunHeadless()");
                }

                // 触发内核组件注册（GH_ComponentServer 为懒加载）。
                var server = Instances.ComponentServer;
                result.Steps.Add("ComponentServer 已初始化");

                if (request.LoadExternalLibraries)
                {
                    // Rhino 8 的标准几何组件（Construct Box、Mesh 等）位于外部 .gha，不加载会出现 proxy。
                    var files = GH_ComponentServer.ExternalFiles(false, false);
                    result.Steps.Add("扫描到外部 GH 组件库 " + files.Count + " 个");

                    if (files.Count > 0)
                        server.LoadExternalFiles(false);

                    for (var i = 0; i < server.LoadingExceptions.Count; i++)
                    {
                        var exception = server.LoadingExceptions[i];
                        result.Warnings.Add("组件库加载失败：" + exception);
                    }
                }

                result.LibraryCount = server.Libraries.Count;
                libraryCount = result.LibraryCount;
                result.Steps.Add("已加载组件库 " + result.LibraryCount + " 个");

                initialized = true;
            }
        }

        static void CountObjects(GH_Document document, GhRunResult result)
        {
            var components = 0;
            var parameters = 0;

            for (var i = 0; i < document.Objects.Count; i++)
            {
                var obj = document.Objects[i];
                if (obj is IGH_Component)
                    components++;
                else if (obj is IGH_Param)
                    parameters++;
            }

            result.ComponentCount = components;
            result.ParamCount = parameters;
            result.Steps.Add("组件 " + components + " 个，参数 " + parameters + " 个");
        }

        static void AssertNoProxies(GH_Document document)
        {
            var proxies = new List<string>();

            for (var i = 0; i < document.Objects.Count; i++)
            {
                var obj = document.Objects[i];
                if (obj == null)
                    continue;

                var isProxy = obj is IGH_ProxyParameter ||
                              obj.GetType().Name.IndexOf("Proxy", StringComparison.OrdinalIgnoreCase) >= 0;

                if (isProxy && proxies.Count < 10)
                    proxies.Add(obj.NickName + " (" + obj.GetType().Name + ")");
            }

            if (proxies.Count > 0)
            {
                throw new InvalidOperationException(
                    "定义包含未注册组件（proxy）：" + string.Join(", ", proxies.ToArray()) +
                    "。请安装对应 Grasshopper 插件，或改用只依赖 Rhino 自带组件的定义。");
            }
        }

        static void ApplyInputs(GH_Document document, GhRunRequest request, GhRunResult result)
        {
            foreach (var input in request.Inputs)
            {
                var parameters = FindParameters(document, input.Key);
                if (parameters.Count == 0)
                {
                    result.MissingInputs.Add(input.Key);
                    continue;
                }

                for (var i = 0; i < parameters.Count; i++)
                    SetParameterValue(parameters[i], input.Value, result);

                result.AppliedInputCount++;
                result.Steps.Add("输入 " + input.Key + " → " + parameters.Count + " 个参数");
            }
        }

        static List<IGH_Param> FindParameters(GH_Document document, string name)
        {
            var matches = new List<IGH_Param>();

            for (var i = 0; i < document.Objects.Count; i++)
            {
                var parameter = document.Objects[i] as IGH_Param;
                if (parameter == null)
                    continue;

                if (NameEquals(parameter.NickName, name) || NameEquals(parameter.Name, name))
                    matches.Add(parameter);
            }

            return matches;
        }

        static void SetParameterValue(IGH_Param parameter, object value, GhRunResult result)
        {
            var slider = parameter as GH_NumberSlider;
            if (slider != null)
            {
                var number = ConvertToDecimal(value);
                if (!slider.TrySetSliderValue(number))
                    slider.SetSliderValue(number);

                result.Steps.Add("滑杆 " + parameter.NickName + " = " + number.ToString(CultureInfo.InvariantCulture));
                return;
            }

            // GH_PersistentParam<T> 的脚本接口：先清空再加持久数据，NewSolution 会按持久数据收集。
            var type = parameter.GetType();
            var clear = type.GetMethod("Script_ClearPersistentData", Type.EmptyTypes);
            var add = type.GetMethod("Script_AddPersistentData", new[] { typeof(List<object>) });

            if (clear != null && add != null)
            {
                clear.Invoke(parameter, null);
                add.Invoke(parameter, new object[] { new List<object> { value } });
                result.Steps.Add("参数 " + parameter.NickName + " 已写入持久数据");
                return;
            }

            parameter.AddVolatileData(new GH_Path(0), 0, value);
            result.Warnings.Add("参数 " + parameter.NickName + " 不支持持久数据写入，已退回 VolatileData 注入。");
        }

        static decimal ConvertToDecimal(object value)
        {
            if (value == null)
                throw new InvalidOperationException("输入值为 null，无法写入数字滑杆。");

            if (value is decimal)
                return (decimal)value;

            if (value is double)
            {
                var number = (double)value;
                if (double.IsNaN(number) || double.IsInfinity(number))
                    throw new InvalidOperationException("输入值 " + number + " 不是有效数字。");

                return Convert.ToDecimal(number, CultureInfo.InvariantCulture);
            }

            if (value is int || value is long || value is float || value is short || value is byte)
                return Convert.ToDecimal(value, CultureInfo.InvariantCulture);

            if (value is string)
                return decimal.Parse((string)value, NumberStyles.Float, CultureInfo.InvariantCulture);

            throw new InvalidOperationException("输入值类型 " + value.GetType().Name + " 无法写入数字滑杆。");
        }

        static void CollectRuntimeMessages(GH_Document document, GhRunResult result)
        {
            for (var i = 0; i < document.Objects.Count; i++)
            {
                var active = document.Objects[i] as IGH_ActiveObject;
                if (active == null)
                    continue;

                if (active.RuntimeMessageLevel == GH_RuntimeMessageLevel.Error)
                {
                    var errors = active.RuntimeMessages(GH_RuntimeMessageLevel.Error);
                    for (var e = 0; e < errors.Count; e++)
                        result.RuntimeErrors.Add(active.NickName + ": " + errors[e]);
                }
                else if (active.RuntimeMessageLevel == GH_RuntimeMessageLevel.Warning && result.Warnings.Count < 20)
                {
                    var warnings = active.RuntimeMessages(GH_RuntimeMessageLevel.Warning);
                    for (var w = 0; w < warnings.Count; w++)
                        result.Warnings.Add(active.NickName + ": " + warnings[w]);
                }
            }
        }

        static void CollectOutputs(GH_Document document, GhRunRequest request, GhRunResult result)
        {
            for (var i = 0; i < document.Objects.Count; i++)
            {
                var parameter = document.Objects[i] as IGH_Param;
                if (parameter == null || parameter is GH_NumberSlider)
                    continue;

                if (!IsRequestedOutput(parameter, request))
                    continue;

                var structure = parameter.VolatileData;
                if (structure == null || structure.DataCount == 0)
                    continue;

                var info = new GhOutputInfo
                {
                    NickName = parameter.NickName,
                    Name = parameter.Name,
                    ParamType = parameter.GetType().Name,
                    DataCount = structure.DataCount
                };

                var geometries = new List<GeometryBase>();
                var unsupported = new List<string>();

                var branches = structure.StructureProxy;
                if (branches == null)
                    continue;

                for (var p = 0; p < branches.Count; p++)
                {
                    var branch = branches[p];
                    if (branch == null)
                        continue;

                    for (var b = 0; b < branch.Count; b++)
                    {
                        var raw = branch[b];
                        if (raw == null)
                            continue;

                        var goo = raw as IGH_Goo;
                        var value = goo != null ? goo.ScriptVariable() : raw;
                        if (goo != null)
                            info.TypeNames.Add(goo.TypeName);

                        GhGeometryConverter.Convert(value, geometries, unsupported);
                    }
                }

                info.GeometryCount = geometries.Count;
                info.GeometrySummary = Summarize(geometries);

                for (var u = 0; u < unsupported.Count; u++)
                {
                    if (!info.UnsupportedTypes.Contains(unsupported[u]))
                        info.UnsupportedTypes.Add(unsupported[u]);
                }

                result.Outputs.Add(info);
                result.OutputParamCount++;
                result.GeometryCount += info.GeometryCount;
                result.UnsupportedCount += unsupported.Count;

                if (request.Bake && geometries.Count > 0)
                    GhGeometryConverter.Bake(geometries, parameter.NickName, result);
            }
        }

        static bool IsRequestedOutput(IGH_Param parameter, GhRunRequest request)
        {
            if (request.OutputNickNames.Count == 0)
                return true;

            for (var i = 0; i < request.OutputNickNames.Count; i++)
            {
                var name = request.OutputNickNames[i];
                if (NameEquals(parameter.NickName, name) || NameEquals(parameter.Name, name))
                    return true;
            }

            return false;
        }

        static string Summarize(IList<GeometryBase> geometries)
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var order = new List<string>();

            for (var i = 0; i < geometries.Count; i++)
            {
                var key = GhGeometryConverter.Describe(geometries[i]);
                if (!counts.ContainsKey(key))
                {
                    counts[key] = 0;
                    order.Add(key);
                }

                counts[key] = counts[key] + 1;
            }

            var parts = new List<string>();
            for (var i = 0; i < order.Count; i++)
                parts.Add(order[i] + "×" + counts[order[i]].ToString(CultureInfo.InvariantCulture));

            return string.Join(", ", parts.ToArray());
        }

        static bool NameEquals(string left, string right)
        {
            return string.Equals(left, right, StringComparison.OrdinalIgnoreCase);
        }
    }
}
