// 编译占位：仅用于无 EasyBIM 环境的编译校验。
using System;

namespace EBAPI.Enums
{
    public enum Result
    {
        Succeeded,
        Failed,
        Cancelled
    }

    [AttributeUsage(AttributeTargets.Class, AllowMultiple = false, Inherited = false)]
    public sealed class CommandTypeAttribute : Attribute
    {
        public CommandTypeAttribute(string group, string name)
        {
            Group = group;
            Name = name;
        }

        public string Group { get; }

        public string Name { get; }
    }
}
