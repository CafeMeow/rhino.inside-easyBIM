using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows.Forms;
using EasyBim.RhinoInside.Core;
using EasyBim.RhinoInside.Grasshopper;
using Rhino;

namespace EasyBim.RhinoInside.GhHarness
{
    /// <summary>
    /// 无宿主（不启动 EasyBIM）的 net48 控制台 harness：
    /// 启动 RhinoCore → 加载 Rhino 自带 Grasshopper → headless 求解 .ghx → 校验输出 → 可选 Bake。
    /// --write-smoke 只验证 Stub 网关的写回/事务语义，--context-smoke 验证视图/标高/轴网/类别/类型/选择集。
    /// 两者都不启动 RhinoCore。常规模式必须在 Windows + 已安装 Rhino 的机器上运行；Linux 只保证编译。
    /// </summary>
    internal static class Program
    {
        const int DefaultIterations = 20;

        [STAThread]
        static int Main(string[] args)
        {
            try
            {
                Console.OutputEncoding = Encoding.UTF8;
            }
            catch
            {
                // 某些终端不支持切换编码，忽略。
            }

            if (Array.IndexOf(args, "--batch4-smoke") >= 0)
            {
                // 不启动 Rhino：验证 Batch 4 的过滤/Schema/工程量/导出/批量写回与工作流清单。
                return Batch4Smoke.Run(args);
            }

            if (Array.IndexOf(args, "--context-smoke") >= 0)
            {
                // 不启动 Rhino：验证视图/标高/轴网/类别/类型/选择集的 Stub 路径。
                return ContextSmoke.Run();
            }

            if (Array.IndexOf(args, "--write-smoke") >= 0)
            {
                // 必须放在 Run 之前：避免 JIT Run 时提前解析 Rhino / Grasshopper 类型。
                return WriteSmoke.Run();
            }

            try
            {
                return Run(args);
            }
            catch (Exception exception)
            {
                Console.Error.WriteLine("harness 未处理异常：" + exception);
                return 3;
            }
        }

        static int Run(string[] args)
        {
            var iterations = DefaultIterations;
            var bake = false;
            var loadExternalLibraries = true;
            var inputs = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
            string samplePath = null;
            string ghxPath = null;

            for (var i = 0; i < args.Length; i++)
            {
                var argument = args[i];
                if (string.Equals(argument, "--iterations", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    int.TryParse(args[++i], NumberStyles.Integer, CultureInfo.InvariantCulture, out iterations);
                }
                else if (string.Equals(argument, "--bake", StringComparison.OrdinalIgnoreCase))
                {
                    bake = true;
                }
                else if (string.Equals(argument, "--no-external-libraries", StringComparison.OrdinalIgnoreCase))
                {
                    loadExternalLibraries = false;
                }
                else if (string.Equals(argument, "--input", StringComparison.OrdinalIgnoreCase) && i + 1 < args.Length)
                {
                    var assignment = args[++i];
                    var separator = assignment.IndexOf('=');
                    if (separator <= 0)
                    {
                        Console.Error.WriteLine("--input 需要 Name=Value 形式，例如 --input Size=30");
                        return 2;
                    }

                    inputs[assignment.Substring(0, separator)] = assignment.Substring(separator + 1);
                }
                else if (string.Equals(argument, "--make-sample", StringComparison.OrdinalIgnoreCase))
                {
                    samplePath = i + 1 < args.Length && !args[i + 1].StartsWith("--", StringComparison.Ordinal)
                        ? args[++i]
                        : Path.Combine("samples", "gh", "minimal-box.ghx");
                }
                else if (!argument.StartsWith("--", StringComparison.Ordinal))
                {
                    ghxPath = argument;
                }
            }

            if (iterations <= 0)
                iterations = DefaultIterations;

            Console.WriteLine("== EasyBIM GH Player Harness (net48, 无 EasyBIM 宿主) ==");

            var start = RhinoHost.Start(IntPtr.Zero);
            if (!start.Success)
            {
                Console.Error.WriteLine("RhinoCore 启动失败：" + start.Message);
                if (start.Error != null)
                    Console.Error.WriteLine(start.Error);
                return 2;
            }

            try
            {
                Console.WriteLine("Rhino: " + RhinoApp.Version);
                Console.WriteLine("日志目录: " + EasyBimLog.DirectoryPath);

                if (samplePath != null)
                {
                    samplePath = Path.GetFullPath(samplePath);
                    Console.WriteLine("生成示例定义: " + samplePath);
                    GhPlayer.WriteSampleGhx(samplePath);
                    Console.WriteLine("示例已生成，可用 harness 自检：");
                    Console.WriteLine("  EasyBim.RhinoInside.GhHarness.exe \"" + samplePath + "\"");
                    return 0;
                }

                if (string.IsNullOrEmpty(ghxPath))
                    ghxPath = Path.Combine("samples", "gh", "minimal-box.ghx");

                ghxPath = Path.GetFullPath(ghxPath);
                Console.WriteLine("定义文件: " + ghxPath);

                if (!File.Exists(ghxPath))
                {
                    Console.Error.WriteLine("找不到 .ghx：" + ghxPath);
                    Console.Error.WriteLine("先在同目录生成示例：EasyBim.RhinoInside.GhHarness.exe --make-sample \"" + ghxPath + "\"");
                    return 2;
                }

                if (bake)
                {
                    try
                    {
                        var document = RhinoDoc.CreateHeadless(null);
                        Console.WriteLine(document == null
                            ? "Bake: 未创建无头文档，将跳过 Bake。"
                            : "Bake: 已创建无头 Rhino 文档。");
                    }
                    catch (Exception exception)
                    {
                        Console.WriteLine("Bake: 创建无头文档失败（继续只验证求解）：" + exception.Message);
                    }
                }

                Console.WriteLine("迭代次数: " + iterations.ToString(CultureInfo.InvariantCulture));
                if (inputs.Count > 0)
                    Console.WriteLine("输入参数: " + string.Join(", ", DescribeInputs(inputs).ToArray()));
                Console.WriteLine();

                var expectedGeometry = -1;
                var passed = 0;
                var failed = 0;
                var durations = new List<long>();

                for (var index = 1; index <= iterations; index++)
                {
                    var request = new GhRunRequest
                    {
                        GhxPath = ghxPath,
                        Bake = bake,
                        LoadExternalLibraries = loadExternalLibraries
                    };

                    foreach (var input in inputs)
                        request.Inputs[input.Key] = input.Value;

                    var run = GhPlayer.Run(request);

                    if (!run.Success)
                    {
                        failed++;
                        Console.WriteLine("[" + index + "/" + iterations + "] 失败：" + run.Message);
                        Console.WriteLine(run.ToReport());
                    }
                    else if (expectedGeometry < 0)
                    {
                        expectedGeometry = run.GeometryCount;
                        passed++;
                        durations.Add(run.SolutionMs);
                        Console.WriteLine("[" + index + "/" + iterations + "] 通过：几何 " + run.GeometryCount +
                                          "，" + Summarize(run) + "，求解 " + run.SolutionMs + " ms");
                    }
                    else if (run.GeometryCount != expectedGeometry)
                    {
                        failed++;
                        Console.WriteLine("[" + index + "/" + iterations + "] 失败：输出不稳定，期望几何 " +
                                          expectedGeometry + "，实际 " + run.GeometryCount);
                        Console.WriteLine(run.ToReport());
                    }
                    else
                    {
                        passed++;
                        durations.Add(run.SolutionMs);
                        Console.WriteLine("[" + index + "/" + iterations + "] 通过：几何 " + run.GeometryCount +
                                          "，" + Summarize(run) + "，求解 " + run.SolutionMs + " ms");
                    }

                    // Rhino.Inside 在 STA 线程上运行，定期泵消息，避免挂起的窗口消息影响后续迭代。
                    Application.DoEvents();
                }

                Console.WriteLine();
                Console.WriteLine("== 结果: " + passed + "/" + iterations + " 通过，失败 " + failed + " ==");

                if (durations.Count > 0)
                {
                    long min = long.MaxValue;
                    long max = long.MinValue;
                    long sum = 0;
                    for (var i = 0; i < durations.Count; i++)
                    {
                        min = Math.Min(min, durations[i]);
                        max = Math.Max(max, durations[i]);
                        sum += durations[i];
                    }

                    Console.WriteLine("求解耗时: 最小 " + min + " ms / 平均 " +
                                      (sum / durations.Count).ToString(CultureInfo.InvariantCulture) +
                                      " ms / 最大 " + max + " ms");
                }

                if (failed > 0)
                {
                    Console.WriteLine("日志目录: " + EasyBimLog.DirectoryPath);
                    return 1;
                }

                return 0;
            }
            finally
            {
                RhinoHost.Stop();
            }
        }

        static string Summarize(GhRunResult result)
        {
            var parts = new List<string>();
            for (var i = 0; i < result.Outputs.Count; i++)
            {
                var output = result.Outputs[i];
                parts.Add(output.NickName + "=" + output.GeometryCount);
            }

            return parts.Count == 0 ? "无输出参数" : string.Join(", ", parts.ToArray());
        }

        static List<string> DescribeInputs(Dictionary<string, object> inputs)
        {
            var parts = new List<string>();
            foreach (var input in inputs)
                parts.Add(input.Key + "=" + Convert.ToString(input.Value, CultureInfo.InvariantCulture));

            return parts;
        }
    }
}
