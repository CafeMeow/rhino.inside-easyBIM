using System;

namespace EasyBim.RhinoInside.Contracts
{
    /// <summary>
    /// EasyBIM 当前项目文档的只读快照。
    /// DocumentId 对应 EasyBIM 项目 UniqueId，是 Rhino 文档与 EasyBIM 项目之间的稳定绑定键。
    /// </summary>
    public sealed class EasyBimDocumentInfo
    {
        public EasyBimDocumentInfo(string documentId, string title, string projectPath, string hostVersion)
        {
            DocumentId = documentId ?? string.Empty;
            Title = title ?? string.Empty;
            ProjectPath = projectPath ?? string.Empty;
            HostVersion = hostVersion ?? string.Empty;
        }

        /// <summary>EasyBIM 项目 UniqueId。</summary>
        public string DocumentId { get; }

        /// <summary>项目标题（仅用于显示与日志，不作同步键）。</summary>
        public string Title { get; }

        /// <summary>项目文件路径（仅用于显示与日志）。</summary>
        public string ProjectPath { get; }

        /// <summary>EasyBIM 宿主版本原文；无法读取时为空。</summary>
        public string HostVersion { get; }

        public bool IsValid
        {
            get { return !string.IsNullOrEmpty(DocumentId); }
        }

        public override string ToString()
        {
            if (!IsValid)
                return "EasyBIM 文档（无 DocumentId）";

            return string.IsNullOrEmpty(Title)
                ? DocumentId
                : Title + " [" + DocumentId + "]";
        }
    }
}
