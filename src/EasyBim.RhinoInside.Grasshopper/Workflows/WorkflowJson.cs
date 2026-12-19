using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// workflow.json 用的最小 JSON 解析器（无第三方依赖，也不依赖 System.Web.Extensions）。
    /// 只支持工作流清单需要的语法：对象、数组、字符串、数字、true/false/null。
    /// 解析失败抛出 FormatException，由 GhWorkflowCatalog 转成可读警告。
    /// </summary>
    internal static class WorkflowJson
    {
        public static object Parse(string text)
        {
            if (text == null)
                throw new FormatException("workflow.json 内容为空。");

            var parser = new Parser(text);
            var value = parser.ParseValue();
            parser.SkipWhitespace();
            if (!parser.End)
                throw parser.Error("JSON 结束后仍有多余内容");

            return value;
        }

        sealed class Parser
        {
            readonly string text;
            int index;

            public Parser(string text)
            {
                this.text = text;
            }

            public bool End
            {
                get { return index >= text.Length; }
            }

            public object ParseValue()
            {
                SkipWhitespace();
                if (End)
                    throw Error("期望值，但内容已结束");

                var c = text[index];
                if (c == '{')
                    return ParseObject();
                if (c == '[')
                    return ParseArray();
                if (c == '"')
                    return ParseString();
                if (c == 't' || c == 'f')
                    return ParseBoolean();
                if (c == 'n')
                    return ParseNull();

                return ParseNumber();
            }

            public void SkipWhitespace()
            {
                while (!End)
                {
                    var c = text[index];
                    if (c == ' ' || c == '\t' || c == '\r' || c == '\n' || c == '\uFEFF')
                    {
                        index++;
                        continue;
                    }

                    break;
                }
            }

            public FormatException Error(string message)
            {
                var line = 1;
                var column = 1;
                for (var i = 0; i < index && i < text.Length; i++)
                {
                    if (text[i] == '\n')
                    {
                        line++;
                        column = 1;
                    }
                    else
                    {
                        column++;
                    }
                }

                return new FormatException(message + "（第 " + line + " 行第 " + column + " 列）");
            }

            Dictionary<string, object> ParseObject()
            {
                var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
                index++; // {

                while (true)
                {
                    SkipWhitespace();
                    if (End)
                        throw Error("对象未闭合，缺少 }");

                    if (text[index] == '}')
                    {
                        index++;
                        return result;
                    }

                    if (text[index] != '"')
                        throw Error("对象的键必须是字符串");

                    var key = ParseString();
                    SkipWhitespace();
                    if (End || text[index] != ':')
                        throw Error("键 " + key + " 后缺少冒号");

                    index++; // :
                    result[key] = ParseValue();
                    SkipWhitespace();

                    if (End)
                        throw Error("对象未闭合，缺少 }");

                    if (text[index] == ',')
                    {
                        index++;
                        continue;
                    }

                    if (text[index] == '}')
                    {
                        index++;
                        return result;
                    }

                    throw Error("对象成员之间缺少逗号");
                }
            }

            List<object> ParseArray()
            {
                var result = new List<object>();
                index++; // [

                while (true)
                {
                    SkipWhitespace();
                    if (End)
                        throw Error("数组未闭合，缺少 ]");

                    if (text[index] == ']')
                    {
                        index++;
                        return result;
                    }

                    result.Add(ParseValue());
                    SkipWhitespace();

                    if (End)
                        throw Error("数组未闭合，缺少 ]");

                    if (text[index] == ',')
                    {
                        index++;
                        continue;
                    }

                    if (text[index] == ']')
                    {
                        index++;
                        return result;
                    }

                    throw Error("数组元素之间缺少逗号");
                }
            }

            string ParseString()
            {
                index++; // "
                var builder = new StringBuilder();

                while (true)
                {
                    if (End)
                        throw Error("字符串未闭合，缺少 \"");

                    var c = text[index++];
                    if (c == '"')
                        return builder.ToString();

                    if (c != '\\')
                    {
                        builder.Append(c);
                        continue;
                    }

                    if (End)
                        throw Error("转义序列不完整");

                    var escaped = text[index++];
                    switch (escaped)
                    {
                        case '"':
                            builder.Append('"');
                            break;
                        case '\\':
                            builder.Append('\\');
                            break;
                        case '/':
                            builder.Append('/');
                            break;
                        case 'b':
                            builder.Append('\b');
                            break;
                        case 'f':
                            builder.Append('\f');
                            break;
                        case 'n':
                            builder.Append('\n');
                            break;
                        case 'r':
                            builder.Append('\r');
                            break;
                        case 't':
                            builder.Append('\t');
                            break;
                        case 'u':
                            builder.Append(ParseUnicode());
                            break;
                        default:
                            throw Error("不支持的转义字符：\\" + escaped);
                    }
                }
            }

            char ParseUnicode()
            {
                if (index + 4 > text.Length)
                    throw Error("\\u 转义需要 4 位十六进制");

                var hex = text.Substring(index, 4);
                int code;
                if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out code))
                    throw Error("\\u 转义不是合法的十六进制：" + hex);

                index += 4;
                return (char)code;
            }

            object ParseBoolean()
            {
                if (Match("true"))
                    return true;

                if (Match("false"))
                    return false;

                throw Error("期望 true 或 false");
            }

            object ParseNull()
            {
                if (Match("null"))
                    return null;

                throw Error("期望 null");
            }

            object ParseNumber()
            {
                var start = index;
                while (!End)
                {
                    var c = text[index];
                    if ((c >= '0' && c <= '9') || c == '-' || c == '+' || c == '.' || c == 'e' || c == 'E')
                    {
                        index++;
                        continue;
                    }

                    break;
                }

                if (start == index)
                    throw Error("无法识别的值");

                var raw = text.Substring(start, index - start);
                double value;
                if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value))
                    throw Error("数字格式不合法：" + raw);

                return value;
            }

            bool Match(string token)
            {
                if (index + token.Length > text.Length)
                    return false;

                if (string.CompareOrdinal(text, index, token, 0, token.Length) != 0)
                    return false;

                index += token.Length;
                return true;
            }
        }
    }
}
