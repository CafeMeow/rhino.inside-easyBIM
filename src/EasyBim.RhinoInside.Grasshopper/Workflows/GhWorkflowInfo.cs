using System;
using System.Collections.Generic;
using System.IO;

namespace EasyBim.RhinoInside.Grasshopper
{
    /// <summary>工作流 metadata 声明的输入。</summary>
    public sealed class GhWorkflowInput
    {
        public GhWorkflowInput(string name, string description, string defaultValue)
        {
            Name = name ?? string.Empty;
            Description = description ?? string.Empty;
            DefaultValue = defaultValue ?? string.Empty;
        }

        public string Name { get; }

        public string Description { get; }

        public string DefaultValue { get; }
    }

    /// <summary>一个 .ghx 工作流及其可选 workflow.json 元数据。</summary>
    public sealed class GhWorkflowInfo
    {
        public GhWorkflowInfo(
            string name,
            string description,
            string author,
            string ghxPath,
            string metadataPath,
            IEnumerable<GhWorkflowInput> inputs,
            IEnumerable<string> outputs)
            : this(name, description, author, string.Empty, ghxPath, metadataPath, inputs, outputs)
        {
        }

        public GhWorkflowInfo(
            string name,
            string description,
            string author,
            string version,
            string ghxPath,
            string metadataPath,
            IEnumerable<GhWorkflowInput> inputs,
            IEnumerable<string> outputs)
        {
            Name = name ?? string.Empty;
            Description = description ?? string.Empty;
            Author = author ?? string.Empty;
            Version = version ?? string.Empty;
            GhxPath = ghxPath ?? string.Empty;
            MetadataPath = metadataPath ?? string.Empty;

            var inputList = new List<GhWorkflowInput>();
            if (inputs != null)
            {
                foreach (var input in inputs)
                {
                    if (input != null && !string.IsNullOrEmpty(input.Name))
                        inputList.Add(input);
                }
            }

            Inputs = inputList;

            var outputList = new List<string>();
            if (outputs != null)
            {
                foreach (var output in outputs)
                {
                    if (!string.IsNullOrEmpty(output))
                        outputList.Add(output);
                }
            }

            Outputs = outputList;
        }

        public string Name { get; }

        public string Description { get; }

        public string Author { get; }

        /// <summary>workflow.json 中的 version；缺省为空字符串。</summary>
        public string Version { get; }

        public string GhxPath { get; }

        public string MetadataPath { get; }

        public bool HasMetadata
        {
            get { return !string.IsNullOrEmpty(MetadataPath); }
        }

        public IReadOnlyList<GhWorkflowInput> Inputs { get; }

        public IReadOnlyList<string> Outputs { get; }

        public string DisplayName
        {
            get
            {
                var name = !string.IsNullOrEmpty(Name)
                    ? Name
                    : Path.GetFileNameWithoutExtension(GhxPath);

                return string.IsNullOrEmpty(Version) ? name : name + " v" + Version;
            }
        }

        public override string ToString()
        {
            return DisplayName;
        }
    }

    /// <summary>目录扫描结果。</summary>
    public sealed class GhWorkflowScanResult
    {
        public GhWorkflowScanResult(string directory)
        {
            Directory = directory ?? string.Empty;
            Workflows = new List<GhWorkflowInfo>();
            Warnings = new List<string>();
        }

        public string Directory { get; }

        public bool DirectoryExists { get; set; }

        public List<GhWorkflowInfo> Workflows { get; private set; }

        public List<string> Warnings { get; private set; }
    }
}
