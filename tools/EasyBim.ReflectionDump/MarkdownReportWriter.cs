using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EasyBim.ReflectionDump
{
    /// <summary>把导出模型写成人读的 Markdown 报告。</summary>
    internal sealed class MarkdownReportWriter
    {
        public string Write(DumpReport report)
        {
            StringBuilder builder = new StringBuilder();
            builder.AppendLine("# EasyBIM API 反射导出");
            builder.AppendLine();
            builder.AppendLine("> 由 `tools/EasyBim.ReflectionDump` 从本机 EasyBIM 安装目录反射生成，未引用私有 SDK 源码。");
            builder.AppendLine("> 机器可读版本见同目录 `easybim-api-dump.json`；命令与回填流程见 `docs/Windows-API-Dump.md`。");
            builder.AppendLine();
            builder.AppendLine("| 项 | 值 |");
            builder.AppendLine("| --- | --- |");
            AppendTableRow(builder, "生成时间（UTC）", report.GeneratedAtUtc);
            AppendTableRow(builder, "生成时间（本机）", report.GeneratedAtLocal);
            AppendTableRow(builder, "加载模式", report.Mode);
            AppendTableRow(builder, "EasyBimHome", Code(report.EasyBimHome));
            AppendTableRow(builder, "AssemblyDir", Code(report.AssemblyDir));
            AppendTableRow(builder, "类型过滤", Code(report.TypeFilter));
            AppendTableRow(builder, "工具版本", report.Tool + " " + report.ToolVersion);
            builder.AppendLine();

            AppendStatistics(builder, report);
            AppendAssemblySummary(builder, report);
            AppendIssues(builder, report);
            AppendDependencies(builder, report);

            foreach (AssemblyReport assembly in report.Assemblies)
            {
                AppendAssembly(builder, assembly);
            }

            builder.AppendLine("## 已知限制");
            builder.AppendLine();
            builder.AppendLine("- 只导出 public 成员；受保护/内部成员不导出。");
            builder.AppendLine("- 成员仅含类型自身声明的成员（DeclaredOnly），继承成员需沿 `baseType` 逐级查看。");
            builder.AppendLine("- 泛型约束以 `where` 形式写在签名尾部；约束解析失败时省略。");
            builder.AppendLine("- 参数默认值来自元数据；`decimal`/`DateTime` 常量特性参数等少数类型可能只显示为 `default`。");
            builder.AppendLine("- 依赖解析失败的程序集/类型会记录在“问题与警告”中，不会中断导出。");
            builder.AppendLine();

            return builder.ToString();
        }

        private static void AppendStatistics(StringBuilder builder, DumpReport report)
        {
            builder.AppendLine("## 统计");
            builder.AppendLine();
            builder.AppendLine("| public 类型 | 构造函数 | 方法 | 属性 | 字段 | 事件 | 特性 | Obsolete 项 | 警告 | 错误 | 耗时 |");
            builder.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- | --- | --- |");
            DumpStatistics stats = report.Stats;
            builder.Append("| ").Append(stats.TypeCount)
                .Append(" | ").Append(stats.ConstructorCount)
                .Append(" | ").Append(stats.MethodCount)
                .Append(" | ").Append(stats.PropertyCount)
                .Append(" | ").Append(stats.FieldCount)
                .Append(" | ").Append(stats.EventCount)
                .Append(" | ").Append(stats.AttributeCount)
                .Append(" | ").Append(stats.ObsoleteCount)
                .Append(" | ").Append(stats.WarningCount)
                .Append(" | ").Append(stats.ErrorCount)
                .Append(" | ").Append(stats.DurationMs).Append(" ms |")
                .AppendLine();
            if (stats.FilteredOutTypeCount > 0)
            {
                builder.AppendLine();
                builder.Append("- 被 `-TypeFilter` 过滤掉的类型：").Append(stats.FilteredOutTypeCount).AppendLine();
            }

            builder.AppendLine();
        }

        private static void AppendAssemblySummary(StringBuilder builder, DumpReport report)
        {
            builder.AppendLine("## 程序集清单");
            builder.AppendLine();
            builder.AppendLine("| 程序集 | 程序集版本 | 文件版本 | SHA256（前 16 位） | 类型 | 方法 | 属性 | 字段 | 事件 |");
            builder.AppendLine("| --- | --- | --- | --- | --- | --- | --- | --- | --- |");

            foreach (AssemblyReport assembly in report.Assemblies)
            {
                int methods = 0;
                int properties = 0;
                int fields = 0;
                int events = 0;
                foreach (TypeReport type in assembly.Types)
                {
                    methods += type.Methods.Count;
                    properties += type.Properties.Count;
                    fields += type.Fields.Count;
                    events += type.Events.Count;
                }

                builder.Append("| ").Append(EscapeCell(assembly.SimpleName ?? assembly.RequestedPath))
                    .Append(" | ").Append(EscapeCell(assembly.AssemblyVersion ?? "-"))
                    .Append(" | ").Append(EscapeCell(assembly.FileVersion ?? "-"))
                    .Append(" | `").Append(ShortHash(assembly.Sha256)).Append('`')
                    .Append(" | ").Append(assembly.Types.Count)
                    .Append(" | ").Append(methods)
                    .Append(" | ").Append(properties)
                    .Append(" | ").Append(fields)
                    .Append(" | ").Append(events)
                    .AppendLine(" |");
            }

            builder.AppendLine();
        }

        private static void AppendIssues(StringBuilder builder, DumpReport report)
        {
            builder.AppendLine("## 问题与警告");
            builder.AppendLine();
            if (report.Issues.Count == 0)
            {
                builder.AppendLine("无。");
                builder.AppendLine();
                return;
            }

            builder.AppendLine("| 级别 | 阶段 | 目标 | 异常类型 | 说明 |");
            builder.AppendLine("| --- | --- | --- | --- | --- |");
            foreach (LoadIssue issue in report.Issues)
            {
                builder.Append("| ").Append(EscapeCell(issue.Severity))
                    .Append(" | ").Append(EscapeCell(issue.Stage))
                    .Append(" | ").Append(EscapeCell(issue.Target))
                    .Append(" | ").Append(EscapeCell(issue.ExceptionType ?? "-"))
                    .Append(" | ").Append(EscapeCell(issue.Message))
                    .AppendLine(" |");
            }

            builder.AppendLine();
        }

        private static void AppendDependencies(StringBuilder builder, DumpReport report)
        {
            builder.AppendLine("## 依赖解析");
            builder.AppendLine();
            if (report.DependencyResolutions.Count == 0)
            {
                builder.AppendLine("目标程序集在反射过程中没有触发额外依赖解析。");
                builder.AppendLine();
                return;
            }

            builder.AppendLine("| 请求程序集 | 请求方 | 结果 |");
            builder.AppendLine("| --- | --- | --- |");
            foreach (DependencyResolution resolution in report.DependencyResolutions)
            {
                string result = resolution.Failure == null
                    ? Code(resolution.ResolvedPath)
                    : "失败：" + EscapeCell(resolution.Failure);
                builder.Append("| ").Append(EscapeCell(resolution.Requested))
                    .Append(" | ").Append(EscapeCell(resolution.RequestedBy ?? "-"))
                    .Append(" | ").Append(result)
                    .AppendLine(" |");
            }

            builder.AppendLine();
        }

        private static void AppendAssembly(StringBuilder builder, AssemblyReport assembly)
        {
            builder.Append("## 程序集：").Append(assembly.SimpleName ?? System.IO.Path.GetFileName(assembly.RequestedPath)).AppendLine();
            builder.AppendLine();
            builder.Append("- 完整名称：").Append(Code(assembly.FullName)).AppendLine();
            builder.Append("- 程序集版本：").Append(assembly.AssemblyVersion ?? "-").AppendLine();
            builder.Append("- 文件版本：").Append(assembly.FileVersion ?? "-").AppendLine();
            if (!string.IsNullOrEmpty(assembly.InformationalVersion))
            {
                builder.Append("- 信息版本：").Append(assembly.InformationalVersion).AppendLine();
            }

            builder.Append("- 哈希（SHA256）：`").Append(assembly.Sha256 ?? "-").Append("`（")
                .Append(assembly.SizeBytes.ToString(CultureInfo.InvariantCulture)).Append(" 字节）").AppendLine();
            builder.Append("- 运行时：").Append(assembly.ImageRuntimeVersion ?? "-")
                .Append("；目标框架：").Append(assembly.TargetFramework ?? "-").AppendLine();
            builder.Append("- 路径：").Append(Code(assembly.RequestedPath)).AppendLine();

            if (assembly.References.Count > 0)
            {
                builder.Append("- 引用：");
                List<string> references = new List<string>();
                foreach (AssemblyReferenceInfo reference in assembly.References)
                {
                    references.Add(reference.Name + " " + (reference.Version ?? "-"));
                }

                builder.Append(string.Join(", ", references.ToArray())).AppendLine();
            }

            foreach (string warning in assembly.Warnings)
            {
                builder.Append("- 警告：").Append(EscapeCell(warning)).AppendLine();
            }

            builder.AppendLine();

            if (assembly.Types.Count == 0)
            {
                builder.AppendLine("（该程序集没有可导出的 public 类型，或加载失败，详见“问题与警告”。）");
                builder.AppendLine();
                return;
            }

            foreach (TypeReport type in assembly.Types)
            {
                AppendType(builder, type);
            }
        }

        private static void AppendType(StringBuilder builder, TypeReport type)
        {
            string displayName = DisplayTypeName(type);
            builder.Append("### `").Append(displayName).Append("`").AppendLine();
            builder.AppendLine();
            builder.Append("```text").AppendLine();
            builder.Append(TypeDeclaration(type, displayName)).AppendLine();
            builder.Append("```").AppendLine();
            builder.AppendLine();

            StringBuilder details = new StringBuilder();
            if (!string.IsNullOrEmpty(type.DeclaringType))
            {
                details.Append("- 声明于：").Append(Code(CleanTypeName(type.DeclaringType))).AppendLine();
            }

            bool hasNoiseBase = type.BaseType == "System.Object" || type.BaseType == "System.ValueType" || type.BaseType == "System.Enum";
            bool isDelegate = type.Kind == "delegate";
            bool isEnum = type.Kind == "enum";

            if (!hasNoiseBase && !isDelegate && !isEnum && !string.IsNullOrEmpty(type.BaseType))
            {
                details.Append("- 基类：").Append(Code(type.BaseType)).AppendLine();
            }

            if (!isDelegate && !isEnum && type.Interfaces.Count > 0)
            {
                details.Append("- 接口：");
                List<string> interfaces = new List<string>();
                foreach (string contract in type.Interfaces)
                {
                    interfaces.Add(Code(contract));
                }

                details.Append(string.Join(", ", interfaces.ToArray())).AppendLine();
            }

            if (type.Attributes.Count > 0)
            {
                details.Append("- 特性：");
                List<string> attributes = new List<string>();
                foreach (AttributeReport attribute in type.Attributes)
                {
                    attributes.Add(Code(attribute.Display));
                }

                details.Append(string.Join(", ", attributes.ToArray())).AppendLine();
            }

            foreach (string warning in type.Warnings)
            {
                details.Append("- 警告：").Append(EscapeCell(warning)).AppendLine();
            }

            if (details.Length > 0)
            {
                builder.Append(details);
                builder.AppendLine();
            }

            List<string> lines = new List<string>();

            if (type.Kind == "enum")
            {
                if (type.Fields.Count > 0)
                {
                    foreach (FieldReport field in type.Fields)
                    {
                        lines.Add(EscapeEnumValue(field));
                    }
                }
            }
            else
            {
                AppendMemberLines(lines, "构造函数", type.Constructors.ConvertAll(GetMethodSignature));
                AppendMemberLines(lines, "方法", type.Methods.ConvertAll(GetMethodSignature));
                AppendMemberLines(lines, "属性", type.Properties.ConvertAll(GetPropertySignature));
                AppendMemberLines(lines, "字段", type.Fields.ConvertAll(GetFieldSignature));
                AppendMemberLines(lines, "事件", type.Events.ConvertAll(GetEventSignature));
            }

            if (lines.Count > 0)
            {
                builder.AppendLine("```csharp");
                foreach (string line in lines)
                {
                    builder.AppendLine(line);
                }

                builder.AppendLine("```");
            }

            builder.AppendLine();
        }

        private static string GetMethodSignature(MethodReport method)
        {
            return ToStatement(method.Signature, method.IsObsolete, method.ObsoleteMessage, method.ObsoleteIsError);
        }

        private static string GetPropertySignature(PropertyReport property)
        {
            return ToStatement(property.Signature, property.IsObsolete, property.ObsoleteMessage, property.ObsoleteIsError);
        }

        private static string GetFieldSignature(FieldReport field)
        {
            return ToStatement(field.Signature, field.IsObsolete, field.ObsoleteMessage, field.ObsoleteIsError);
        }

        private static string GetEventSignature(EventReport targetEvent)
        {
            return ToStatement(targetEvent.Signature, targetEvent.IsObsolete, targetEvent.ObsoleteMessage, targetEvent.ObsoleteIsError);
        }

        private static string ToStatement(string signature, bool isObsolete, string obsoleteMessage, bool isError)
        {
            StringBuilder builder = new StringBuilder();
            if (isObsolete)
            {
                builder.Append("[Obsolete");
                if (!string.IsNullOrEmpty(obsoleteMessage))
                {
                    builder.Append("(\"").Append(obsoleteMessage.Replace("\"", "\\\"")).Append('"');
                    if (isError)
                    {
                        builder.Append(", true");
                    }

                    builder.Append(')');
                }
                else if (isError)
                {
                    builder.Append("(IsError = true)");
                }

                builder.Append("] ");
            }

            builder.Append(signature);
            if (!signature.TrimEnd().EndsWith("}", StringComparison.Ordinal))
            {
                builder.Append(';');
            }

            return builder.ToString();
        }

        private static void AppendMemberLines(List<string> lines, string title, List<string> signatures)
        {
            if (signatures == null || signatures.Count == 0)
            {
                return;
            }

            lines.Add("// " + title + "（" + signatures.Count + "）");
            lines.AddRange(signatures);
        }

        private static string EscapeEnumValue(FieldReport field)
        {
            string value = string.IsNullOrEmpty(field.ConstantValue) ? "?" : field.ConstantValue;
            return field.Name + " = " + value + ",";
        }

        private static string TypeDeclaration(TypeReport type, string displayName)
        {
            if (type.Kind == "delegate")
            {
                MethodReport invoke = null;
                foreach (MethodReport method in type.Methods)
                {
                    if (method.Name == "Invoke")
                    {
                        invoke = method;
                        break;
                    }
                }

                if (invoke == null)
                {
                    return "public delegate " + displayName;
                }

                List<string> parameters = new List<string>();
                foreach (ParameterReport parameter in invoke.Parameters)
                {
                    parameters.Add(parameter.Signature ?? ((parameter.Type ?? "?") + " " + parameter.Name));
                }

                return "public delegate " + (invoke.ReturnType ?? "void") + " " + displayName
                    + "(" + string.Join(", ", parameters.ToArray()) + ")";
            }

            StringBuilder builder = new StringBuilder("public ");
            switch (type.Kind)
            {
                case "interface":
                    builder.Append("interface ").Append(displayName);
                    break;
                case "enum":
                    builder.Append("enum ").Append(displayName);
                    break;
                case "struct":
                    builder.Append("struct ").Append(displayName);
                    break;
                default:
                    if (type.IsStaticClass)
                    {
                        builder.Append("static class ");
                    }
                    else if (type.IsAbstract)
                    {
                        builder.Append("abstract class ");
                    }
                    else if (type.IsSealed)
                    {
                        builder.Append("sealed class ");
                    }
                    else
                    {
                        builder.Append("class ");
                    }

                    builder.Append(displayName);
                    break;
            }

            if (type.Kind == "enum")
            {
                return builder.ToString();
            }

            bool hasBase = !string.IsNullOrEmpty(type.BaseType)
                && type.BaseType != "System.Object"
                && type.BaseType != "System.Enum"
                && type.BaseType != "System.ValueType";
            if (hasBase)
            {
                builder.Append(" : ").Append(type.BaseType);
            }

            if (type.Interfaces.Count > 0)
            {
                builder.Append(hasBase ? ", " : " : ");
                builder.Append(string.Join(", ", type.Interfaces.ToArray()));
            }

            return builder.ToString();
        }

        private static string DisplayTypeName(TypeReport type)
        {
            string fullName = type.FullName ?? type.Name;
            if (!type.IsGeneric)
            {
                return fullName.Replace('+', '.');
            }

            StringBuilder builder = new StringBuilder(fullName.Length + 16);
            for (int i = 0; i < fullName.Length; i++)
            {
                char current = fullName[i];
                if (current == '`')
                {
                    while (i + 1 < fullName.Length && char.IsDigit(fullName[i + 1]))
                    {
                        i++;
                    }

                    continue;
                }

                builder.Append(current == '+' ? '.' : current);
            }

            if (type.GenericParameters.Count > 0)
            {
                builder.Append('<').Append(string.Join(", ", type.GenericParameters.ToArray())).Append('>');
            }

            return builder.ToString();
        }

        private static string CleanTypeName(string fullName)
        {
            if (string.IsNullOrEmpty(fullName))
            {
                return fullName;
            }

            StringBuilder builder = new StringBuilder(fullName.Length);
            for (int i = 0; i < fullName.Length; i++)
            {
                char current = fullName[i];
                if (current == '`')
                {
                    while (i + 1 < fullName.Length && char.IsDigit(fullName[i + 1]))
                    {
                        i++;
                    }

                    continue;
                }

                builder.Append(current == '+' ? '.' : current);
            }

            return builder.ToString();
        }

        private static void AppendTableRow(StringBuilder builder, string name, string value)
        {
            builder.Append("| ").Append(EscapeCell(name)).Append(" | ").Append(value ?? "-").AppendLine(" |");
        }

        private static string Code(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "-";
            }

            return "`" + value.Replace("`", "'") + "`";
        }

        private static string ShortHash(string hash)
        {
            if (string.IsNullOrEmpty(hash))
            {
                return "-";
            }

            return hash.Length <= 16 ? hash : hash.Substring(0, 16);
        }

        private static string EscapeCell(string value)
        {
            if (string.IsNullOrEmpty(value))
            {
                return "-";
            }

            return value.Replace("|", "\\|").Replace("\r", " ").Replace("\n", " ");
        }
    }
}
