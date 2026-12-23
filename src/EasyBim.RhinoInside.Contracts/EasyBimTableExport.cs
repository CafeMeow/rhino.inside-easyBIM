using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace EasyBim.RhinoInside.Contracts
{
    public enum EasyBimExportFormat
    {
        Csv,
        Json
    }

    /// <summary>导出结果；失败时 Message 给出可操作原因。</summary>
    public sealed class EasyBimExportResult
    {
        EasyBimExportResult(bool success, string path, int rowCount, string message)
        {
            Success = success;
            Path = path ?? string.Empty;
            RowCount = rowCount;
            Message = message ?? string.Empty;
        }

        public bool Success { get; }

        public string Path { get; }

        public int RowCount { get; }

        public string Message { get; }

        public static EasyBimExportResult Ok(string path, int rowCount, string message)
        {
            return new EasyBimExportResult(true, path, rowCount, message);
        }

        public static EasyBimExportResult Fail(string path, string message)
        {
            return new EasyBimExportResult(false, path, 0, message);
        }

        public override string ToString()
        {
            return (Success ? "已导出 " : "导出失败：") + Message;
        }
    }

    /// <summary>
    /// 表格导出（CSV / JSON），无 Rhino 依赖，harness 可直接验证。
    /// GH 侧 EasyBIM Export 只负责收集 Path / Format / Headers / Rows。
    /// </summary>
    public static class EasyBimTableExport
    {
        public static EasyBimExportFormat ParseFormat(string text)
        {
            var value = (text ?? string.Empty).Trim();
            if (value.Length == 0 ||
                string.Equals(value, "csv", StringComparison.OrdinalIgnoreCase))
                return EasyBimExportFormat.Csv;

            if (string.Equals(value, "json", StringComparison.OrdinalIgnoreCase))
                return EasyBimExportFormat.Json;

            throw new ArgumentException("未知导出格式：" + text + "。可用值：csv / json。");
        }

        public static string DescribeFormat(EasyBimExportFormat format)
        {
            return format == EasyBimExportFormat.Json ? "json" : "csv";
        }

        /// <summary>把一行文本拆成字段：含制表符按制表符，否则按逗号；支持双引号包裹与 "" 转义。</summary>
        public static IReadOnlyList<string> SplitRow(string row)
        {
            var text = row ?? string.Empty;
            var result = new List<string>();
            if (text.Length == 0)
                return result;

            var separator = text.IndexOf('\t') >= 0 ? '\t' : ',';
            var builder = new StringBuilder();
            var inQuotes = false;

            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];

                if (inQuotes)
                {
                    if (c == '"')
                    {
                        if (i + 1 < text.Length && text[i + 1] == '"')
                        {
                            builder.Append('"');
                            i++;
                        }
                        else
                        {
                            inQuotes = false;
                        }
                    }
                    else
                    {
                        builder.Append(c);
                    }

                    continue;
                }

                if (c == '"')
                {
                    inQuotes = true;
                    continue;
                }

                if (c == separator)
                {
                    result.Add(builder.ToString().Trim());
                    builder.Length = 0;
                    continue;
                }

                builder.Append(c);
            }

            result.Add(builder.ToString().Trim());
            return result;
        }

        public static EasyBimExportResult Write(
            string path,
            EasyBimExportFormat format,
            IReadOnlyList<string> headers,
            IReadOnlyList<string> rows)
        {
            var target = (path ?? string.Empty).Trim().Trim('"');
            if (target.Length == 0)
                return EasyBimExportResult.Fail(target, "Path 为空。请给出导出文件的完整路径，例如 D:\\out\\walls.csv。");

            if (headers == null || headers.Count == 0)
                return EasyBimExportResult.Fail(target, "Headers 为空。请至少提供一个表头（例如 UniqueId、Category、Area）。");

            var directory = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(directory) && !Directory.Exists(directory))
            {
                try
                {
                    Directory.CreateDirectory(directory);
                }
                catch (Exception exception)
                {
                    return EasyBimExportResult.Fail(
                        target,
                        "无法创建目录 " + directory + "：" + exception.Message + "。请检查路径与写权限。");
                }
            }

            var normalized = Normalize(rows, headers.Count, out var padded, out var truncated);

            try
            {
                if (format == EasyBimExportFormat.Json)
                    File.WriteAllText(target, BuildJson(headers, normalized), new UTF8Encoding(true));
                else
                    File.WriteAllText(target, BuildCsv(headers, normalized), new UTF8Encoding(true));
            }
            catch (Exception exception)
            {
                return EasyBimExportResult.Fail(
                    target,
                    "写文件失败：" + exception.Message +
                    "。请确认文件未被 Excel/其他程序占用、路径存在且有写权限。");
            }

            var notes = new List<string>();
            if (padded > 0)
                notes.Add("补齐 " + padded + " 行缺失字段（按空字符串）");
            if (truncated > 0)
                notes.Add("截断 " + truncated + " 行多余字段");

            var message = "已写入 " + target + "（" + normalized.Count + " 行，" +
                          DescribeFormat(format) + "）";
            if (notes.Count > 0)
                message += "；" + string.Join("；", notes.ToArray());
            message += "。";
            return EasyBimExportResult.Ok(target, normalized.Count, message);
        }

        static IReadOnlyList<IReadOnlyList<string>> Normalize(
            IReadOnlyList<string> rows,
            int columnCount,
            out int padded,
            out int truncated)
        {
            padded = 0;
            truncated = 0;

            var result = new List<IReadOnlyList<string>>();
            if (rows == null)
                return result;

            for (var i = 0; i < rows.Count; i++)
            {
                var fields = new List<string>(SplitRow(rows[i]));
                if (fields.Count < columnCount)
                {
                    padded++;
                    while (fields.Count < columnCount)
                        fields.Add(string.Empty);
                }
                else if (fields.Count > columnCount)
                {
                    truncated++;
                    fields.RemoveRange(columnCount, fields.Count - columnCount);
                }

                result.Add(fields);
            }

            return result;
        }

        static string BuildCsv(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
        {
            var builder = new StringBuilder();
            AppendCsvLine(builder, headers);

            for (var i = 0; i < rows.Count; i++)
                AppendCsvLine(builder, rows[i]);

            return builder.ToString();
        }

        static void AppendCsvLine(StringBuilder builder, IReadOnlyList<string> fields)
        {
            for (var i = 0; i < fields.Count; i++)
            {
                if (i > 0)
                    builder.Append(',');

                builder.Append(EscapeCsv(fields[i]));
            }

            builder.Append("\r\n");
        }

        static string EscapeCsv(string value)
        {
            var text = value ?? string.Empty;
            var needsQuote = text.IndexOf(',') >= 0 ||
                             text.IndexOf('"') >= 0 ||
                             text.IndexOf('\r') >= 0 ||
                             text.IndexOf('\n') >= 0;

            if (!needsQuote)
                return text;

            return "\"" + text.Replace("\"", "\"\"") + "\"";
        }

        static string BuildJson(IReadOnlyList<string> headers, IReadOnlyList<IReadOnlyList<string>> rows)
        {
            var builder = new StringBuilder();
            builder.Append('[');

            for (var r = 0; r < rows.Count; r++)
            {
                if (r > 0)
                    builder.Append(',');

                builder.Append("\r\n  {");
                var row = rows[r];
                for (var c = 0; c < headers.Count; c++)
                {
                    if (c > 0)
                        builder.Append(", ");

                    builder.Append('"').Append(EscapeJson(headers[c])).Append("\": ");
                    var value = c < row.Count ? row[c] : string.Empty;
                    builder.Append('"').Append(EscapeJson(value)).Append('"');
                }

                builder.Append('}');
            }

            if (rows.Count > 0)
                builder.Append("\r\n");

            builder.Append(']');
            return builder.ToString();
        }

        static string EscapeJson(string value)
        {
            var text = value ?? string.Empty;
            var builder = new StringBuilder(text.Length + 8);
            for (var i = 0; i < text.Length; i++)
            {
                var c = text[i];
                switch (c)
                {
                    case '"':
                        builder.Append("\\\"");
                        break;
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '\r':
                        builder.Append("\\r");
                        break;
                    case '\n':
                        builder.Append("\\n");
                        break;
                    case '\t':
                        builder.Append("\\t");
                        break;
                    default:
                        if (c < ' ')
                            builder.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        else
                            builder.Append(c);
                        break;
                }
            }

            return builder.ToString();
        }
    }
}
