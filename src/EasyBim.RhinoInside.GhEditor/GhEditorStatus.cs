using System;
using System.Globalization;
using System.Text;

namespace EasyBim.RhinoInside.GhEditor
{
    /// <summary>
    /// GH 编辑器会话的一次状态快照（不含 Grasshopper 类型，可安全跨方法传递）。
    /// </summary>
    public sealed class GhEditorStatus
    {
        public bool Embedded { get; set; }

        /// <summary>宿主方式说明，例如「嵌入 WindowsFormsHost」「独立窗口（fallback）」。</summary>
        public string Mode { get; set; }

        /// <summary>退回独立窗口时记录的原因（策略 1/2 的失败信息）。</summary>
        public string FallbackReason { get; set; }

        public string GrasshopperVersion { get; set; }

        public string RhinoSystemDirectory { get; set; }

        public string FilePath { get; set; }

        public int ObjectCount { get; set; }

        public int ComponentCount { get; set; }

        public int ParamCount { get; set; }

        public string SolutionState { get; set; }

        public bool IsModified { get; set; }

        public long LastSolutionMs { get; set; }

        public string Message { get; set; }

        public bool HasDocument
        {
            get { return !string.IsNullOrEmpty(SolutionState); }
        }

        public string FileDisplay
        {
            get { return string.IsNullOrEmpty(FilePath) ? "（未命名）" : FilePath; }
        }

        /// <summary>状态栏单行文本。</summary>
        public string ToLine()
        {
            var builder = new StringBuilder();
            builder.Append("模式：").Append(Mode ?? "未连接");
            builder.Append("  |  GH：").Append(string.IsNullOrEmpty(GrasshopperVersion) ? "未知" : GrasshopperVersion);
            builder.Append("  |  文件：").Append(FileDisplay);

            if (HasDocument)
            {
                builder.Append("  |  对象：")
                    .Append(ComponentCount.ToString(CultureInfo.InvariantCulture))
                    .Append(" 组件 / ")
                    .Append(ParamCount.ToString(CultureInfo.InvariantCulture))
                    .Append(" 参数");

                builder.Append("  |  状态：").Append(SolutionState);
                if (IsModified)
                    builder.Append("（已修改）");

                if (LastSolutionMs > 0)
                {
                    builder.Append("  |  上次求解：")
                        .Append(LastSolutionMs.ToString(CultureInfo.InvariantCulture))
                        .Append(" ms");
                }
            }

            return builder.ToString();
        }

        public string ToReport()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Rhino.Inside easyBIM — GH 编辑器");
            builder.AppendLine("宿主方式: " + (Mode ?? "未连接"));
            builder.AppendLine("嵌入成功: " + (Embedded ? "是" : "否"));
            if (!string.IsNullOrEmpty(FallbackReason))
                builder.AppendLine("回退原因: " + FallbackReason);
            builder.AppendLine("Grasshopper: " + (GrasshopperVersion ?? "未知"));
            builder.AppendLine("Rhino System: " + (RhinoSystemDirectory ?? "未知"));
            builder.AppendLine("文件: " + FileDisplay);
            builder.AppendLine("对象: " + ObjectCount.ToString(CultureInfo.InvariantCulture) +
                               "（组件 " + ComponentCount.ToString(CultureInfo.InvariantCulture) +
                               " / 参数 " + ParamCount.ToString(CultureInfo.InvariantCulture) + "）");
            builder.AppendLine("求解状态: " + (SolutionState ?? "无文档"));
            builder.AppendLine("已修改: " + (IsModified ? "是" : "否"));
            builder.AppendLine("上次求解耗时: " + LastSolutionMs.ToString(CultureInfo.InvariantCulture) + " ms");
            if (!string.IsNullOrEmpty(Message))
                builder.AppendLine("消息: " + Message);
            return builder.ToString();
        }
    }
}
