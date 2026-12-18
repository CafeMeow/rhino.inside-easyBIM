using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// 单个输出参数（顶层 GH 参数）的读取结果。
    /// </summary>
    public sealed class GhOutputInfo
    {
        public GhOutputInfo()
        {
            TypeNames = new List<string>();
            UnsupportedTypes = new List<string>();
        }

        public string NickName { get; set; }

        public string Name { get; set; }

        public string ParamType { get; set; }

        public int DataCount { get; set; }

        public int GeometryCount { get; set; }

        /// <summary>例如 "Brep×1, Mesh×2"。</summary>
        public string GeometrySummary { get; set; }

        /// <summary>GH 数据类型（IGH_Goo.TypeName），用于排查“输出为空/类型不支持”。</summary>
        public List<string> TypeNames { get; private set; }

        public List<string> UnsupportedTypes { get; private set; }

        public string ToLine()
        {
            var builder = new StringBuilder();
            builder.Append(NickName);
            builder.Append(" [").Append(ParamType).Append("]");
            builder.Append(" 数据 ").Append(DataCount.ToString(CultureInfo.InvariantCulture));
            builder.Append("，几何 ").Append(GeometryCount.ToString(CultureInfo.InvariantCulture));

            if (!string.IsNullOrEmpty(GeometrySummary))
                builder.Append("（").Append(GeometrySummary).Append("）");

            var typeNames = DistinctTypeNames();
            if (typeNames.Count > 0)
                builder.Append("，GH 类型 ").Append(string.Join("/", typeNames.ToArray()));

            if (UnsupportedTypes.Count > 0)
                builder.Append("，不支持 ").Append(string.Join(", ", UnsupportedTypes.ToArray()));

            return builder.ToString();
        }

        List<string> DistinctTypeNames()
        {
            var names = new List<string>();
            for (var i = 0; i < TypeNames.Count && names.Count < 5; i++)
            {
                if (!names.Contains(TypeNames[i]))
                    names.Add(TypeNames[i]);
            }

            return names;
        }
    }

    /// <summary>
    /// GH 定义运行结果，用于命令对话框与日志留档。
    /// </summary>
    public sealed class GhRunResult
    {
        public GhRunResult()
        {
            Outputs = new List<GhOutputInfo>();
            BakedObjectIds = new List<Guid>();
            Warnings = new List<string>();
            Steps = new List<string>();
            MissingInputs = new List<string>();
            RuntimeErrors = new List<string>();
        }

        public bool Success { get; set; }

        public string Message { get; set; }

        public string GhxPath { get; set; }

        public string RhinoVersion { get; set; }

        public GrasshopperLoadInfo Grasshopper { get; set; }

        public int LibraryCount { get; set; }

        public int ComponentCount { get; set; }

        public int ParamCount { get; set; }

        public int AppliedInputCount { get; set; }

        public List<string> MissingInputs { get; private set; }

        public string SolutionState { get; set; }

        public long SolutionMs { get; set; }

        public long TotalMs { get; set; }

        public int OutputParamCount { get; set; }

        public int GeometryCount { get; set; }

        public int UnsupportedCount { get; set; }

        public int BakedCount { get; set; }

        public List<Guid> BakedObjectIds { get; private set; }

        public List<string> RuntimeErrors { get; private set; }

        public List<string> Warnings { get; private set; }

        public List<string> Steps { get; private set; }

        public List<GhOutputInfo> Outputs { get; private set; }

        public Exception Error { get; set; }

        public string LogFile { get; set; }

        public string ToReport()
        {
            var builder = new StringBuilder();
            builder.AppendLine("Rhino.Inside easyBIM — GH Player");
            builder.AppendLine("状态: " + (Success ? "成功" : "失败"));
            builder.AppendLine("定义: " + (GhxPath ?? "未指定"));
            builder.AppendLine("Rhino: " + (RhinoVersion ?? "未知"));

            if (Grasshopper != null)
            {
                builder.AppendLine("Grasshopper: " + (Grasshopper.GrasshopperVersion ?? "未知") +
                                   "  (" + (Grasshopper.GrasshopperPath ?? "未加载") + ")");
                builder.AppendLine("GH_IO: " + (Grasshopper.GhIoVersion ?? "未知"));
            }

            builder.AppendLine("组件库: " + LibraryCount.ToString(CultureInfo.InvariantCulture) +
                               "，组件: " + ComponentCount.ToString(CultureInfo.InvariantCulture) +
                               "，参数: " + ParamCount.ToString(CultureInfo.InvariantCulture));
            builder.AppendLine("求解: " + SolutionState + "，" + SolutionMs.ToString(CultureInfo.InvariantCulture) + " ms");
            builder.AppendLine("总耗时: " + TotalMs.ToString(CultureInfo.InvariantCulture) + " ms");
            builder.AppendLine("输出参数: " + OutputParamCount.ToString(CultureInfo.InvariantCulture) +
                               "，几何: " + GeometryCount.ToString(CultureInfo.InvariantCulture) +
                               "，不支持类型: " + UnsupportedCount.ToString(CultureInfo.InvariantCulture));

            if (BakedCount > 0)
                builder.AppendLine("Bake 到当前文档: " + BakedCount.ToString(CultureInfo.InvariantCulture) + " 个对象");

            if (!string.IsNullOrEmpty(Message))
                builder.AppendLine("说明: " + Message);

            if (MissingInputs.Count > 0)
                builder.AppendLine("未找到的输入: " + string.Join(", ", MissingInputs.ToArray()));

            if (RuntimeErrors.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("求解错误:");
                for (var i = 0; i < RuntimeErrors.Count; i++)
                    builder.AppendLine("  - " + RuntimeErrors[i]);
            }

            if (Warnings.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("警告:");
                for (var i = 0; i < Warnings.Count; i++)
                    builder.AppendLine("  - " + Warnings[i]);
            }

            if (Outputs.Count > 0)
            {
                builder.AppendLine();
                builder.AppendLine("输出:");
                for (var i = 0; i < Outputs.Count; i++)
                    builder.AppendLine("  " + (i + 1) + ". " + Outputs[i].ToLine());
            }

            if (Error != null)
                builder.AppendLine(Environment.NewLine + "异常: " + Error);

            builder.AppendLine(Environment.NewLine + "日志: " + (LogFile ?? "未写入"));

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
