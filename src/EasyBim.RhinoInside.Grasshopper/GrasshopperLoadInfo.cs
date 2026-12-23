using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// Grasshopper 程序集加载结果：记录来源目录、版本与加载顺序，便于在 Windows 上核对。
    /// </summary>
    public sealed class GrasshopperLoadInfo
    {
        public GrasshopperLoadInfo()
        {
            LoadOrder = new List<string>();
            Warnings = new List<string>();
        }

        public bool Success { get; set; }

        /// <summary>Rhino 进程启动前 Grasshopper 是否已由其他途径加载（例如用户已打开 GH 界面）。</summary>
        public bool AlreadyLoaded { get; set; }

        public string RhinoSystemDirectory { get; set; }

        public string GrasshopperPath { get; set; }

        public string GrasshopperVersion { get; set; }

        public string GhIoPath { get; set; }

        public string GhIoVersion { get; set; }

        public long DurationMs { get; set; }

        public string Message { get; set; }

        public Exception Error { get; set; }

        /// <summary>实际加载顺序，例如 "GH_IO.dll (8.0.23304.9001)"、"Grasshopper.dll (8.0.23304.9001)"。</summary>
        public List<string> LoadOrder { get; private set; }

        public List<string> Warnings { get; private set; }

        public string ToReport()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Grasshopper 程序集");
            builder.AppendLine("  状态: " + (Success ? "已加载" : "未加载"));
            builder.AppendLine("  Rhino System 目录: " + (RhinoSystemDirectory ?? "未知"));
            builder.AppendLine("  GH_IO: " + (GhIoPath ?? "未加载") + " (" + (GhIoVersion ?? "未知") + ")");
            builder.AppendLine("  Grasshopper: " + (GrasshopperPath ?? "未加载") + " (" + (GrasshopperVersion ?? "未知") + ")");
            builder.AppendLine("  启动前已加载: " + (AlreadyLoaded ? "是" : "否"));
            builder.AppendLine("  加载顺序: " + (LoadOrder.Count == 0 ? "无" : string.Join(" -> ", LoadOrder.ToArray())));
            builder.AppendLine("  耗时: " + DurationMs.ToString(CultureInfo.InvariantCulture) + " ms");

            if (!string.IsNullOrEmpty(Message))
                builder.AppendLine("  说明: " + Message);

            for (var i = 0; i < Warnings.Count; i++)
                builder.AppendLine("  警告: " + Warnings[i]);

            if (Error != null)
                builder.AppendLine("  异常: " + Error);

            return builder.ToString();
        }
    }
}
