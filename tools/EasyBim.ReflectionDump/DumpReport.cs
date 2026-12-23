using System.Collections.Generic;

namespace EasyBim.ReflectionDump
{
    /// <summary>导出结果根对象；JSON 与 Markdown 共用这一份内存模型。</summary>
    internal sealed class DumpReport
    {
        public string Tool { get; set; }

        public string ToolVersion { get; set; }

        public string SchemaVersion { get; set; }

        public string GeneratedAtUtc { get; set; }

        public string GeneratedAtLocal { get; set; }

        public string Mode { get; set; }

        public string EasyBimHome { get; set; }

        public string AssemblyDir { get; set; }

        public string TypeFilter { get; set; }

        public List<string> ProbeDirectories { get; private set; }

        public List<AssemblyReport> Assemblies { get; private set; }

        public List<LoadIssue> Issues { get; private set; }

        public List<DependencyResolution> DependencyResolutions { get; private set; }

        public DumpStatistics Stats { get; private set; }

        public DumpReport()
        {
            ProbeDirectories = new List<string>();
            Assemblies = new List<AssemblyReport>();
            Issues = new List<LoadIssue>();
            DependencyResolutions = new List<DependencyResolution>();
            Stats = new DumpStatistics();
        }
    }

    internal sealed class DumpStatistics
    {
        public int TypeCount { get; set; }

        public int FilteredOutTypeCount { get; set; }

        public int ConstructorCount { get; set; }

        public int MethodCount { get; set; }

        public int PropertyCount { get; set; }

        public int FieldCount { get; set; }

        public int EventCount { get; set; }

        public int AttributeCount { get; set; }

        public int ObsoleteCount { get; set; }

        public int ErrorCount { get; set; }

        public int WarningCount { get; set; }

        public long DurationMs { get; set; }
    }

    /// <summary>加载/读取元数据过程中的失败项，按“记录但不中断”处理。</summary>
    internal sealed class LoadIssue
    {
        public string Severity { get; set; }

        public string Stage { get; set; }

        public string Target { get; set; }

        public string Message { get; set; }

        public string ExceptionType { get; set; }
    }

    internal sealed class DependencyResolution
    {
        public string Requested { get; set; }

        public string ResolvedPath { get; set; }

        public string RequestedBy { get; set; }

        public string Failure { get; set; }
    }

    internal sealed class AssemblyReport
    {
        public string RequestedPath { get; set; }

        public string SimpleName { get; set; }

        public string FullName { get; set; }

        public string AssemblyVersion { get; set; }

        public string FileVersion { get; set; }

        public string ProductVersion { get; set; }

        public string InformationalVersion { get; set; }

        public string Sha256 { get; set; }

        public long SizeBytes { get; set; }

        public string ImageRuntimeVersion { get; set; }

        public string TargetFramework { get; set; }

        public string EntryPoint { get; set; }

        public bool AlreadyLoaded { get; set; }

        public long LoadDurationMs { get; set; }

        public List<AssemblyReferenceInfo> References { get; private set; }

        public List<TypeReport> Types { get; private set; }

        public List<string> Warnings { get; private set; }

        public AssemblyReport()
        {
            References = new List<AssemblyReferenceInfo>();
            Types = new List<TypeReport>();
            Warnings = new List<string>();
        }
    }

    internal sealed class AssemblyReferenceInfo
    {
        public string Name { get; set; }

        public string Version { get; set; }

        public string Culture { get; set; }
    }

    internal sealed class TypeReport
    {
        public string FullName { get; set; }

        public string Namespace { get; set; }

        public string Name { get; set; }

        public string Kind { get; set; }

        public string Visibility { get; set; }

        public string BaseType { get; set; }

        public string DeclaringType { get; set; }

        public bool IsAbstract { get; set; }

        public bool IsSealed { get; set; }

        public bool IsStaticClass { get; set; }

        public bool IsGeneric { get; set; }

        public List<string> GenericParameters { get; private set; }

        public List<string> Interfaces { get; private set; }

        public bool IsObsolete { get; set; }

        public string ObsoleteMessage { get; set; }

        public bool ObsoleteIsError { get; set; }

        public List<AttributeReport> Attributes { get; private set; }

        public List<MethodReport> Constructors { get; private set; }

        public List<MethodReport> Methods { get; private set; }

        public List<PropertyReport> Properties { get; private set; }

        public List<FieldReport> Fields { get; private set; }

        public List<EventReport> Events { get; private set; }

        public List<string> Warnings { get; private set; }

        public TypeReport()
        {
            GenericParameters = new List<string>();
            Interfaces = new List<string>();
            Attributes = new List<AttributeReport>();
            Constructors = new List<MethodReport>();
            Methods = new List<MethodReport>();
            Properties = new List<PropertyReport>();
            Fields = new List<FieldReport>();
            Events = new List<EventReport>();
            Warnings = new List<string>();
        }
    }

    internal sealed class MethodReport
    {
        public string Name { get; set; }

        public string Signature { get; set; }

        public string ReturnType { get; set; }

        public bool IsStatic { get; set; }

        public bool IsAbstract { get; set; }

        public bool IsVirtual { get; set; }

        public bool IsFinal { get; set; }

        public bool IsGenericMethod { get; set; }

        public List<string> GenericParameters { get; private set; }

        public List<ParameterReport> Parameters { get; private set; }

        public bool IsObsolete { get; set; }

        public string ObsoleteMessage { get; set; }

        public bool ObsoleteIsError { get; set; }

        public List<AttributeReport> Attributes { get; private set; }

        public MethodReport()
        {
            GenericParameters = new List<string>();
            Parameters = new List<ParameterReport>();
            Attributes = new List<AttributeReport>();
        }
    }

    internal sealed class ParameterReport
    {
        public string Name { get; set; }

        public string Type { get; set; }

        /// <summary>空串 / ref / out / params。</summary>
        public string Modifier { get; set; }

        public bool IsOptional { get; set; }

        public string DefaultValue { get; set; }

        public string Signature { get; set; }
    }

    internal sealed class PropertyReport
    {
        public string Name { get; set; }

        public string Signature { get; set; }

        public string Type { get; set; }

        public bool IsStatic { get; set; }

        public bool IsIndexer { get; set; }

        public string GetterAccessibility { get; set; }

        public string SetterAccessibility { get; set; }

        public List<ParameterReport> Parameters { get; private set; }

        public bool IsObsolete { get; set; }

        public string ObsoleteMessage { get; set; }

        public bool ObsoleteIsError { get; set; }

        public List<AttributeReport> Attributes { get; private set; }

        public PropertyReport()
        {
            Parameters = new List<ParameterReport>();
            Attributes = new List<AttributeReport>();
        }
    }

    internal sealed class FieldReport
    {
        public string Name { get; set; }

        public string Signature { get; set; }

        public string Type { get; set; }

        public bool IsStatic { get; set; }

        public bool IsReadOnly { get; set; }

        public bool IsLiteral { get; set; }

        public string ConstantValue { get; set; }

        public bool IsObsolete { get; set; }

        public string ObsoleteMessage { get; set; }

        public bool ObsoleteIsError { get; set; }

        public List<AttributeReport> Attributes { get; private set; }

        public FieldReport()
        {
            Attributes = new List<AttributeReport>();
        }
    }

    internal sealed class EventReport
    {
        public string Name { get; set; }

        public string Signature { get; set; }

        public string HandlerType { get; set; }

        public bool IsStatic { get; set; }

        public string AddAccessibility { get; set; }

        public string RemoveAccessibility { get; set; }

        public bool IsObsolete { get; set; }

        public string ObsoleteMessage { get; set; }

        public bool ObsoleteIsError { get; set; }

        public List<AttributeReport> Attributes { get; private set; }

        public EventReport()
        {
            Attributes = new List<AttributeReport>();
        }
    }

    internal sealed class AttributeReport
    {
        public string Name { get; set; }

        public List<string> ConstructorArguments { get; private set; }

        public List<NamedArgumentReport> NamedArguments { get; private set; }

        /// <summary>Markdown 用的单行展示文本。</summary>
        public string Display { get; set; }

        public AttributeReport()
        {
            ConstructorArguments = new List<string>();
            NamedArguments = new List<NamedArgumentReport>();
        }
    }

    internal sealed class NamedArgumentReport
    {
        public string Name { get; set; }

        public string Value { get; set; }
    }
}
