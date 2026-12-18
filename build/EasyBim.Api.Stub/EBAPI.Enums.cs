// 编译占位：真实 EasyBIM 中 Result / CommandTypeAttribute / TextAlignType 均位于 GuiDB 命名空间（GuiDB.dll）。
// 仅复刻 M0 用到的成员，用于无 EasyBIM 环境的编译校验，禁止部署。
using System;

namespace GuiDB
{
    public enum Result
    {
        Failed = -1,
        Succeeded = 0,
        Cancelled = 1
    }

    public enum TextAlignType
    {
        Top,
        Bottom,
        Center
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class CommandTypeAttribute : Attribute
    {
        public CommandTypeAttribute(string typeName, string cmdName, string codeLink = null)
        {
            TypeName = typeName;
            CmdName = cmdName;
            CodeLink = codeLink;
        }

        public string TypeName { get; }

        public string CmdName { get; }

        public string CodeLink { get; }
    }
}
