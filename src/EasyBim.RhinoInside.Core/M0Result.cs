using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EasyBim.RhinoInside.Core
{
    /// <summary>
    /// M0 验收结果：用于 UI 展示和日志留档。
    /// </summary>
    public sealed class M0Result
    {
        public M0Result()
        {
            Steps = new List<string>();
        }

        public bool Success { get; set; }

        public string RhinoVersion { get; set; }

        public bool BrepValid { get; set; }

        public int MeshCount { get; set; }

        public int VertexCount { get; set; }

        public int FaceCount { get; set; }

        public string Bounds { get; set; }

        public bool AddedToDocument { get; set; }

        public Guid AddedMeshId { get; set; }

        public long DurationMs { get; set; }

        public string Message { get; set; }

        public string LogFile { get; set; }

        public Exception Error { get; set; }

        public List<string> Steps { get; private set; }

        public string ToReport()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Rhino.Inside easyBIM — M0 Brep→Mesh");
            builder.AppendLine("状态: " + (Success ? "成功" : "失败"));
            builder.AppendLine("Rhino 版本: " + (RhinoVersion ?? "未知"));
            builder.AppendLine("耗时: " + DurationMs.ToString(CultureInfo.InvariantCulture) + " ms");
            builder.AppendLine("Brep 有效: " + (BrepValid ? "是" : "否"));
            builder.AppendLine("Mesh 数量: " + MeshCount.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("顶点数: " + VertexCount.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("面数: " + FaceCount.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("包围盒: " + (Bounds ?? "无"));

            if (AddedToDocument)
                builder.AppendLine("已写入 Rhino 文档: " + AddedMeshId);

            if (!string.IsNullOrEmpty(Message))
                builder.AppendLine("说明: " + Message);

            if (Error != null)
                builder.AppendLine("异常: " + Error);

            builder.AppendLine("日志: " + (LogFile ?? "未写入"));

            if (Steps.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("步骤:");
                for (var i = 0; i < Steps.Count; i++)
                    builder.AppendLine("  " + (i + 1) + ". " + Steps[i]);
            }

            return builder.ToString();
        }
    }
}
