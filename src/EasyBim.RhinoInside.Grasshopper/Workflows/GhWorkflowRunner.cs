using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>一次工作流运行的结果。</summary>
    public sealed class GhWorkflowRunResult
    {
        public GhWorkflowRunResult(GhWorkflowInfo workflow)
        {
            Workflow = workflow;
            Inputs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Log = new List<string>();
        }

        public GhWorkflowInfo Workflow { get; }

        public bool Success { get; set; }

        public string Message { get; set; }

        public bool Bake { get; set; }

        public GhRunResult Run { get; set; }

        public Exception Error { get; set; }

        public Dictionary<string, string> Inputs { get; private set; }

        public List<string> Log { get; private set; }

        public string ToReport()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Rhino.Inside easyBIM — GH 工作流");
            builder.AppendLine("工作流: " + (Workflow == null ? "未选择" : Workflow.DisplayName));
            builder.AppendLine("定义: " + (Workflow == null ? "未指定" : Workflow.GhxPath));
            builder.AppendLine("Bake: " + (Bake ? "是" : "否"));

            if (Inputs.Count > 0)
            {
                builder.AppendLine("输入:");
                foreach (var pair in Inputs)
                    builder.AppendLine("  " + pair.Key + " = " + pair.Value);
            }

            if (!string.IsNullOrEmpty(Message))
                builder.AppendLine("说明: " + Message);

            if (Log.Count > 0)
            {
                builder.AppendLine();
                for (var i = 0; i < Log.Count; i++)
                    builder.AppendLine("  - " + Log[i]);
            }

            if (Run != null)
            {
                builder.AppendLine();
                builder.Append(Run.ToReport());
            }
            else if (Error != null)
            {
                builder.AppendLine();
                builder.AppendLine("错误: " + Error);
            }

            return builder.ToString();
        }
    }

    /// <summary>
    /// 工作流执行器：把 metadata 输入转换为 GhRunRequest，复用 GhPlayer/GhEngine 执行。
    /// 线程约束：必须在 Rhino UI 线程（STA）调用；WPF 窗口与 EasyBIM 命令天然满足。
    /// </summary>
    public static class GhWorkflowRunner
    {
        public static GhWorkflowRunResult Run(
            GhWorkflowInfo workflow,
            IDictionary<string, string> inputs,
            bool bake)
        {
            var result = new GhWorkflowRunResult(workflow);
            result.Bake = bake;

            try
            {
                if (workflow == null)
                    throw new ArgumentNullException("workflow");

                if (string.IsNullOrEmpty(workflow.GhxPath))
                    throw new ArgumentException("工作流没有 .ghx 路径。", "workflow");

                if (!File.Exists(workflow.GhxPath))
                {
                    throw new FileNotFoundException(
                        "找不到工作流定义：" + workflow.GhxPath +
                        "。请检查文件是否被移动，或刷新工作流列表。",
                        workflow.GhxPath);
                }

                var request = new GhRunRequest
                {
                    GhxPath = workflow.GhxPath,
                    Bake = bake
                };

                if (workflow.Outputs.Count > 0)
                    request.OutputNickNames.AddRange(workflow.Outputs);

                if (inputs != null)
                {
                    foreach (var pair in inputs)
                    {
                        if (string.IsNullOrEmpty(pair.Key))
                            continue;

                        // 输入统一按字符串注入；数字滑杆由 GhEngine 内部转换为 decimal，
                        // 文本参数保持原样，避免 "001" 之类被数值化。
                        request.Inputs[pair.Key] = pair.Value ?? string.Empty;
                        result.Inputs[pair.Key] = pair.Value ?? string.Empty;
                    }
                }

                result.Log.Add("工作流定义已就绪，开始 headless 运行。");
                result.Run = GhPlayer.Run(request);
                result.Success = result.Run.Success;
                result.Message = result.Run.Message;

                // GH Player 以“有几何或 Bake”为成功；工作流可能只做 EasyBIM 写回，
                // 这时有输出参数、无 RuntimeError 也应视为求解成功。
                if (!result.Success &&
                    result.Run.RuntimeErrors.Count == 0 &&
                    result.Run.OutputParamCount > 0)
                {
                    result.Success = true;
                    result.Message = "工作流求解完成；没有可 Bake 的 Rhino 几何（若工作流只做 EasyBIM 写回，这是预期结果）。";
                }

                if (!result.Success && string.IsNullOrEmpty(result.Message))
                    result.Message = "工作流运行失败，详见运行报告。";
            }
            catch (Exception exception)
            {
                result.Success = false;
                result.Error = exception;
                result.Message = "工作流运行失败：" + exception.Message;
            }

            return result;
        }
    }
}
