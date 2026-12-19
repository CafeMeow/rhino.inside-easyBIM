using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>
    /// 扫描 %LOCALAPPDATA%\RhinoInsideEasyBIM\Workflows 下的 *.ghx。
    /// 目录可由 EASYBIM_WORKFLOW_DIR 或调用参数覆盖。
    /// 每个工作流可选同目录的 workflow.json（含 version）；没有元数据也照常列出 .ghx。
    /// JSON 解析使用 WorkflowJson（不依赖 System.Web.Extensions），便于在 harness / net8 驱动中验证。
    /// </summary>
    public static class GhWorkflowCatalog
    {
        public const string DirectoryEnvironmentVariable = "EASYBIM_WORKFLOW_DIR";
        public const string ManifestFileName = "workflow.json";

        public static string ResolveDirectory(string overrideDirectory = null)
        {
            if (!string.IsNullOrEmpty(overrideDirectory))
                return overrideDirectory.Trim().Trim('"');

            var fromEnvironment = Environment.GetEnvironmentVariable(DirectoryEnvironmentVariable);
            if (!string.IsNullOrEmpty(fromEnvironment))
                return fromEnvironment.Trim().Trim('"');

            return Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RhinoInsideEasyBIM",
                "Workflows");
        }

        public static GhWorkflowScanResult Scan(string overrideDirectory = null)
        {
            var directory = ResolveDirectory(overrideDirectory);
            var result = new GhWorkflowScanResult(directory);

            try
            {
                if (!Directory.Exists(directory))
                {
                    result.DirectoryExists = false;
                    result.Warnings.Add(
                        "工作流目录不存在：" + directory +
                        "。请创建该目录并放入 .ghx（可附带 workflow.json），或设置环境变量 " +
                        DirectoryEnvironmentVariable + " 指向其他目录。");
                    return result;
                }

                result.DirectoryExists = true;

                var files = Directory.GetFiles(directory, "*.ghx", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.OrdinalIgnoreCase);

                for (var i = 0; i < files.Length; i++)
                {
                    try
                    {
                        result.Workflows.Add(Load(files[i], result.Warnings));
                    }
                    catch (Exception exception)
                    {
                        result.Warnings.Add("读取工作流失败 " + files[i] + "：" + exception.Message);
                    }
                }

                if (result.Workflows.Count == 0)
                {
                    result.Warnings.Add(
                        "目录中没有 .ghx 工作流：" + directory +
                        "。请放入由 Grasshopper 保存的 .ghx 文件。");
                }
            }
            catch (Exception exception)
            {
                result.Warnings.Add("扫描工作流目录失败：" + exception.Message);
            }

            return result;
        }

        static GhWorkflowInfo Load(string ghxPath, IList<string> warnings)
        {
            var folder = Path.GetDirectoryName(ghxPath) ?? string.Empty;
            var baseName = Path.GetFileNameWithoutExtension(ghxPath);

            var metadataPath = FindMetadata(folder, baseName);
            var name = baseName;
            var description = string.Empty;
            var author = string.Empty;
            var version = string.Empty;
            var inputs = new List<GhWorkflowInput>();
            var outputs = new List<string>();

            if (!string.IsNullOrEmpty(metadataPath))
            {
                try
                {
                    var root = WorkflowJson.Parse(File.ReadAllText(metadataPath))
                               as Dictionary<string, object>;

                    if (root != null)
                    {
                        name = Fallback(GetString(root, "name"), name);
                        description = GetString(root, "description");
                        author = GetString(root, "author");
                        version = GetString(root, "version");
                        inputs = ParseInputs(GetValue(root, "inputs"));
                        outputs = ParseOutputs(GetValue(root, "outputs"));
                    }
                }
                catch (Exception exception)
                {
                    warnings.Add(
                        "workflow.json 解析失败，已按无元数据列出：" + metadataPath +
                        "（" + exception.Message + "）");
                    metadataPath = string.Empty;
                    name = baseName;
                    description = string.Empty;
                    author = string.Empty;
                    version = string.Empty;
                    inputs = new List<GhWorkflowInput>();
                    outputs = new List<string>();
                }
            }

            return new GhWorkflowInfo(
                name,
                description,
                author,
                version,
                ghxPath,
                metadataPath,
                inputs,
                outputs);
        }

        static string FindMetadata(string folder, string baseName)
        {
            var candidates = new[]
            {
                Path.Combine(folder, ManifestFileName),
                Path.Combine(folder, baseName + ".workflow.json"),
                Path.Combine(folder, baseName + ".json")
            };

            for (var i = 0; i < candidates.Length; i++)
            {
                if (File.Exists(candidates[i]))
                    return candidates[i];
            }

            return string.Empty;
        }

        static object GetValue(Dictionary<string, object> root, string key)
        {
            object value;
            return root.TryGetValue(key, out value) ? value : null;
        }

        static string GetString(Dictionary<string, object> root, string key)
        {
            var value = GetValue(root, key);
            if (value == null)
                return string.Empty;

            var text = value as string;
            if (text != null)
                return text;

            return Convert.ToString(value, CultureInfo.InvariantCulture) ?? string.Empty;
        }

        static string Fallback(string value, string fallback)
        {
            return string.IsNullOrEmpty(value) ? fallback : value;
        }

        static List<GhWorkflowInput> ParseInputs(object raw)
        {
            var result = new List<GhWorkflowInput>();
            if (raw == null)
                return result;

            var text = raw as string;
            if (text != null)
            {
                if (!string.IsNullOrEmpty(text))
                    result.Add(new GhWorkflowInput(text, string.Empty, string.Empty));
                return result;
            }

            var single = raw as Dictionary<string, object>;
            if (single != null)
            {
                var singleName = GetString(single, "name");
                if (!string.IsNullOrEmpty(singleName))
                {
                    result.Add(new GhWorkflowInput(
                        singleName,
                        GetString(single, "description"),
                        GetString(single, "default")));
                }

                return result;
            }

            var array = AsArray(raw);
            if (array == null)
                return result;

            for (var i = 0; i < array.Length; i++)
            {
                var itemText = array[i] as string;
                if (itemText != null)
                {
                    if (!string.IsNullOrEmpty(itemText))
                        result.Add(new GhWorkflowInput(itemText, string.Empty, string.Empty));
                    continue;
                }

                var item = array[i] as Dictionary<string, object>;
                if (item == null)
                    continue;

                var name = GetString(item, "name");
                if (string.IsNullOrEmpty(name))
                    continue;

                result.Add(new GhWorkflowInput(
                    name,
                    GetString(item, "description"),
                    GetString(item, "default")));
            }

            return result;
        }

        static List<string> ParseOutputs(object raw)
        {
            var result = new List<string>();
            if (raw == null)
                return result;

            var text = raw as string;
            if (text != null)
            {
                if (!string.IsNullOrEmpty(text))
                    result.Add(text);
                return result;
            }

            var single = raw as Dictionary<string, object>;
            if (single != null)
            {
                var singleName = GetString(single, "name");
                if (!string.IsNullOrEmpty(singleName))
                    result.Add(singleName);
                return result;
            }

            var array = AsArray(raw);
            if (array == null)
                return result;

            for (var i = 0; i < array.Length; i++)
            {
                var itemText = array[i] as string;
                if (itemText != null)
                {
                    if (!string.IsNullOrEmpty(itemText))
                        result.Add(itemText);
                    continue;
                }

                var item = array[i] as Dictionary<string, object>;
                if (item == null)
                    continue;

                var name = GetString(item, "name");
                if (!string.IsNullOrEmpty(name))
                    result.Add(name);
            }

            return result;
        }

        static object[] AsArray(object raw)
        {
            var array = raw as object[];
            if (array != null)
                return array;

            var enumerable = raw as System.Collections.IEnumerable;
            if (enumerable == null || raw is string || raw is System.Collections.IDictionary)
                return null;

            var list = new List<object>();
            foreach (var item in enumerable)
                list.Add(item);

            return list.ToArray();
        }
    }
}
