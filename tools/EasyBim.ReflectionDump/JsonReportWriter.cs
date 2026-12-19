using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace EasyBim.ReflectionDump
{
    /// <summary>把导出模型写成 UTF-8 JSON；手写序列化以保证字段顺序稳定、便于 diff。</summary>
    internal sealed class JsonReportWriter
    {
        public string Write(DumpReport report)
        {
            JsonOut json = new JsonOut();
            WriteReport(json, report);
            return json.ToString() + "\n";
        }

        private static void WriteReport(JsonOut json, DumpReport report)
        {
            json.BeginObject();
            json.Name("schemaVersion");
            json.String(report.SchemaVersion);
            json.Name("tool");
            json.String(report.Tool);
            json.Name("toolVersion");
            json.String(report.ToolVersion);
            json.Name("generatedAtUtc");
            json.String(report.GeneratedAtUtc);
            json.Name("generatedAtLocal");
            json.String(report.GeneratedAtLocal);
            json.Name("mode");
            json.String(report.Mode);

            json.Name("inputs");
            json.BeginObject();
            json.Name("easyBimHome");
            json.String(report.EasyBimHome);
            json.Name("assemblyDir");
            json.String(report.AssemblyDir);
            json.Name("typeFilter");
            json.String(report.TypeFilter);
            json.EndObject();

            json.Name("probeDirectories");
            WriteStringArray(json, report.ProbeDirectories);

            json.Name("stats");
            WriteStatistics(json, report.Stats);

            json.Name("assemblies");
            json.BeginArray();
            foreach (AssemblyReport assembly in report.Assemblies)
            {
                WriteAssembly(json, assembly);
            }

            json.EndArray();

            json.Name("issues");
            json.BeginArray();
            foreach (LoadIssue issue in report.Issues)
            {
                WriteIssue(json, issue);
            }

            json.EndArray();

            json.Name("dependencies");
            json.BeginArray();
            foreach (DependencyResolution resolution in report.DependencyResolutions)
            {
                WriteDependency(json, resolution);
            }

            json.EndArray();

            json.EndObject();
        }

        private static void WriteStatistics(JsonOut json, DumpStatistics stats)
        {
            json.BeginObject();
            json.Name("typeCount");
            json.Number(stats.TypeCount);
            json.Name("filteredOutTypeCount");
            json.Number(stats.FilteredOutTypeCount);
            json.Name("constructorCount");
            json.Number(stats.ConstructorCount);
            json.Name("methodCount");
            json.Number(stats.MethodCount);
            json.Name("propertyCount");
            json.Number(stats.PropertyCount);
            json.Name("fieldCount");
            json.Number(stats.FieldCount);
            json.Name("eventCount");
            json.Number(stats.EventCount);
            json.Name("attributeCount");
            json.Number(stats.AttributeCount);
            json.Name("obsoleteCount");
            json.Number(stats.ObsoleteCount);
            json.Name("errorCount");
            json.Number(stats.ErrorCount);
            json.Name("warningCount");
            json.Number(stats.WarningCount);
            json.Name("durationMs");
            json.Number(stats.DurationMs);
            json.EndObject();
        }

        private static void WriteIssue(JsonOut json, LoadIssue issue)
        {
            json.BeginObject();
            json.Name("severity");
            json.String(issue.Severity);
            json.Name("stage");
            json.String(issue.Stage);
            json.Name("target");
            json.String(issue.Target);
            json.Name("message");
            json.String(issue.Message);
            json.Name("exceptionType");
            json.String(issue.ExceptionType);
            json.EndObject();
        }

        private static void WriteDependency(JsonOut json, DependencyResolution resolution)
        {
            json.BeginObject();
            json.Name("requested");
            json.String(resolution.Requested);
            json.Name("resolvedPath");
            json.String(resolution.ResolvedPath);
            json.Name("requestedBy");
            json.String(resolution.RequestedBy);
            json.Name("failure");
            json.String(resolution.Failure);
            json.EndObject();
        }

        private static void WriteAssembly(JsonOut json, AssemblyReport assembly)
        {
            json.BeginObject();
            json.Name("requestedPath");
            json.String(assembly.RequestedPath);
            json.Name("simpleName");
            json.String(assembly.SimpleName);
            json.Name("fullName");
            json.String(assembly.FullName);
            json.Name("assemblyVersion");
            json.String(assembly.AssemblyVersion);
            json.Name("fileVersion");
            json.String(assembly.FileVersion);
            json.Name("productVersion");
            json.String(assembly.ProductVersion);
            json.Name("informationalVersion");
            json.String(assembly.InformationalVersion);
            json.Name("sha256");
            json.String(assembly.Sha256);
            json.Name("sizeBytes");
            json.Number(assembly.SizeBytes);
            json.Name("imageRuntimeVersion");
            json.String(assembly.ImageRuntimeVersion);
            json.Name("targetFramework");
            json.String(assembly.TargetFramework);
            json.Name("entryPoint");
            json.String(assembly.EntryPoint);
            json.Name("alreadyLoaded");
            json.Bool(assembly.AlreadyLoaded);
            json.Name("loadDurationMs");
            json.Number(assembly.LoadDurationMs);
            json.Name("typeCount");
            json.Number(assembly.Types.Count);

            json.Name("references");
            json.BeginArray();
            foreach (AssemblyReferenceInfo reference in assembly.References)
            {
                json.BeginObject();
                json.Name("name");
                json.String(reference.Name);
                json.Name("version");
                json.String(reference.Version);
                json.Name("culture");
                json.String(reference.Culture);
                json.EndObject();
            }

            json.EndArray();

            json.Name("warnings");
            WriteStringArray(json, assembly.Warnings);

            json.Name("types");
            json.BeginArray();
            foreach (TypeReport type in assembly.Types)
            {
                WriteType(json, type);
            }

            json.EndArray();
            json.EndObject();
        }

        private static void WriteType(JsonOut json, TypeReport type)
        {
            json.BeginObject();
            json.Name("fullName");
            json.String(type.FullName);
            json.Name("namespace");
            json.String(type.Namespace);
            json.Name("name");
            json.String(type.Name);
            json.Name("kind");
            json.String(type.Kind);
            json.Name("visibility");
            json.String(type.Visibility);
            json.Name("declaringType");
            json.String(type.DeclaringType);
            json.Name("baseType");
            json.String(type.BaseType);
            json.Name("isAbstract");
            json.Bool(type.IsAbstract);
            json.Name("isSealed");
            json.Bool(type.IsSealed);
            json.Name("isStaticClass");
            json.Bool(type.IsStaticClass);
            json.Name("isGeneric");
            json.Bool(type.IsGeneric);
            json.Name("genericParameters");
            WriteStringArray(json, type.GenericParameters);
            json.Name("interfaces");
            WriteStringArray(json, type.Interfaces);

            WriteObsolete(json, type.IsObsolete, type.ObsoleteMessage, type.ObsoleteIsError);

            json.Name("attributes");
            WriteAttributes(json, type.Attributes);

            json.Name("constructors");
            json.BeginArray();
            foreach (MethodReport constructor in type.Constructors)
            {
                WriteMethod(json, constructor);
            }

            json.EndArray();

            json.Name("methods");
            json.BeginArray();
            foreach (MethodReport method in type.Methods)
            {
                WriteMethod(json, method);
            }

            json.EndArray();

            json.Name("properties");
            json.BeginArray();
            foreach (PropertyReport property in type.Properties)
            {
                WriteProperty(json, property);
            }

            json.EndArray();

            json.Name("fields");
            json.BeginArray();
            foreach (FieldReport field in type.Fields)
            {
                WriteField(json, field);
            }

            json.EndArray();

            json.Name("events");
            json.BeginArray();
            foreach (EventReport targetEvent in type.Events)
            {
                WriteEvent(json, targetEvent);
            }

            json.EndArray();

            json.Name("warnings");
            WriteStringArray(json, type.Warnings);
            json.EndObject();
        }

        private static void WriteMethod(JsonOut json, MethodReport method)
        {
            json.BeginObject();
            json.Name("name");
            json.String(method.Name);
            json.Name("signature");
            json.String(method.Signature);
            json.Name("returnType");
            json.String(method.ReturnType);
            json.Name("isStatic");
            json.Bool(method.IsStatic);
            json.Name("isAbstract");
            json.Bool(method.IsAbstract);
            json.Name("isVirtual");
            json.Bool(method.IsVirtual);
            json.Name("isFinal");
            json.Bool(method.IsFinal);
            json.Name("isGenericMethod");
            json.Bool(method.IsGenericMethod);
            json.Name("genericParameters");
            WriteStringArray(json, method.GenericParameters);

            WriteObsolete(json, method.IsObsolete, method.ObsoleteMessage, method.ObsoleteIsError);

            json.Name("attributes");
            WriteAttributes(json, method.Attributes);

            json.Name("parameters");
            json.BeginArray();
            foreach (ParameterReport parameter in method.Parameters)
            {
                WriteParameter(json, parameter);
            }

            json.EndArray();
            json.EndObject();
        }

        private static void WriteProperty(JsonOut json, PropertyReport property)
        {
            json.BeginObject();
            json.Name("name");
            json.String(property.Name);
            json.Name("signature");
            json.String(property.Signature);
            json.Name("type");
            json.String(property.Type);
            json.Name("isStatic");
            json.Bool(property.IsStatic);
            json.Name("isIndexer");
            json.Bool(property.IsIndexer);
            json.Name("getterAccessibility");
            json.String(property.GetterAccessibility);
            json.Name("setterAccessibility");
            json.String(property.SetterAccessibility);

            WriteObsolete(json, property.IsObsolete, property.ObsoleteMessage, property.ObsoleteIsError);

            json.Name("attributes");
            WriteAttributes(json, property.Attributes);

            json.Name("parameters");
            json.BeginArray();
            foreach (ParameterReport parameter in property.Parameters)
            {
                WriteParameter(json, parameter);
            }

            json.EndArray();
            json.EndObject();
        }

        private static void WriteField(JsonOut json, FieldReport field)
        {
            json.BeginObject();
            json.Name("name");
            json.String(field.Name);
            json.Name("signature");
            json.String(field.Signature);
            json.Name("type");
            json.String(field.Type);
            json.Name("isStatic");
            json.Bool(field.IsStatic);
            json.Name("isReadOnly");
            json.Bool(field.IsReadOnly);
            json.Name("isLiteral");
            json.Bool(field.IsLiteral);
            json.Name("constantValue");
            json.String(field.ConstantValue);

            WriteObsolete(json, field.IsObsolete, field.ObsoleteMessage, field.ObsoleteIsError);

            json.Name("attributes");
            WriteAttributes(json, field.Attributes);
            json.EndObject();
        }

        private static void WriteEvent(JsonOut json, EventReport targetEvent)
        {
            json.BeginObject();
            json.Name("name");
            json.String(targetEvent.Name);
            json.Name("signature");
            json.String(targetEvent.Signature);
            json.Name("handlerType");
            json.String(targetEvent.HandlerType);
            json.Name("isStatic");
            json.Bool(targetEvent.IsStatic);
            json.Name("addAccessibility");
            json.String(targetEvent.AddAccessibility);
            json.Name("removeAccessibility");
            json.String(targetEvent.RemoveAccessibility);

            WriteObsolete(json, targetEvent.IsObsolete, targetEvent.ObsoleteMessage, targetEvent.ObsoleteIsError);

            json.Name("attributes");
            WriteAttributes(json, targetEvent.Attributes);
            json.EndObject();
        }

        private static void WriteParameter(JsonOut json, ParameterReport parameter)
        {
            json.BeginObject();
            json.Name("name");
            json.String(parameter.Name);
            json.Name("type");
            json.String(parameter.Type);
            json.Name("modifier");
            json.String(parameter.Modifier);
            json.Name("isOptional");
            json.Bool(parameter.IsOptional);
            json.Name("defaultValue");
            json.String(parameter.DefaultValue);
            json.Name("signature");
            json.String(parameter.Signature);
            json.EndObject();
        }

        private static void WriteAttributes(JsonOut json, List<AttributeReport> attributes)
        {
            json.BeginArray();
            foreach (AttributeReport attribute in attributes)
            {
                json.BeginObject();
                json.Name("name");
                json.String(attribute.Name);
                json.Name("constructorArguments");
                WriteStringArray(json, attribute.ConstructorArguments);
                json.Name("namedArguments");
                json.BeginArray();
                foreach (NamedArgumentReport named in attribute.NamedArguments)
                {
                    json.BeginObject();
                    json.Name("name");
                    json.String(named.Name);
                    json.Name("value");
                    json.String(named.Value);
                    json.EndObject();
                }

                json.EndArray();
                json.EndObject();
            }

            json.EndArray();
        }

        private static void WriteObsolete(JsonOut json, bool isObsolete, string message, bool isError)
        {
            json.Name("isObsolete");
            json.Bool(isObsolete);
            json.Name("obsoleteMessage");
            json.String(message);
            json.Name("obsoleteIsError");
            json.Bool(isError);
        }

        private static void WriteStringArray(JsonOut json, IEnumerable<string> values)
        {
            json.BeginArray();
            foreach (string value in values)
            {
                json.String(value);
            }

            json.EndArray();
        }

        /// <summary>最小 JSON 输出器：只支持对象、数组、字符串、整数、布尔与 null。</summary>
        private sealed class JsonOut
        {
            private readonly StringBuilder builder = new StringBuilder();
            private readonly Stack<Scope> scopes = new Stack<Scope>();
            private bool pendingValue;

            public void BeginObject()
            {
                BeforeValue();
                builder.Append('{');
                scopes.Push(new Scope());
            }

            public void EndObject()
            {
                CloseScope('}');
            }

            public void BeginArray()
            {
                BeforeValue();
                builder.Append('[');
                scopes.Push(new Scope());
            }

            public void EndArray()
            {
                CloseScope(']');
            }

            public void Name(string name)
            {
                BeforeValue();
                AppendQuoted(name);
                builder.Append(": ");
                pendingValue = true;
            }

            public void String(string value)
            {
                BeforeValue();
                if (value == null)
                {
                    builder.Append("null");
                    return;
                }

                AppendQuoted(value);
            }

            public void Number(long value)
            {
                BeforeValue();
                builder.Append(value.ToString(CultureInfo.InvariantCulture));
            }

            public void Bool(bool value)
            {
                BeforeValue();
                builder.Append(value ? "true" : "false");
            }

            public override string ToString()
            {
                return builder.ToString();
            }

            private void CloseScope(char closing)
            {
                Scope scope = scopes.Pop();
                if (scope.Count > 0)
                {
                    NewLine();
                }

                builder.Append(closing);
            }

            private void BeforeValue()
            {
                if (pendingValue)
                {
                    pendingValue = false;
                    return;
                }

                if (scopes.Count == 0)
                {
                    return;
                }

                Scope scope = scopes.Peek();
                if (scope.Count > 0)
                {
                    builder.Append(',');
                }

                scope.Count++;
                NewLine();
            }

            private void NewLine()
            {
                builder.Append('\n');
                builder.Append(' ', scopes.Count * 2);
            }

            private void AppendQuoted(string value)
            {
                builder.Append('"');
                foreach (char current in value)
                {
                    switch (current)
                    {
                        case '"':
                            builder.Append("\\\"");
                            break;
                        case '\\':
                            builder.Append("\\\\");
                            break;
                        case '\b':
                            builder.Append("\\b");
                            break;
                        case '\f':
                            builder.Append("\\f");
                            break;
                        case '\n':
                            builder.Append("\\n");
                            break;
                        case '\r':
                            builder.Append("\\r");
                            break;
                        case '\t':
                            builder.Append("\\t");
                            break;
                        default:
                            if (current < ' ')
                            {
                                builder.Append("\\u").Append(((int)current).ToString("x4", CultureInfo.InvariantCulture));
                            }
                            else
                            {
                                builder.Append(current);
                            }

                            break;
                    }
                }

                builder.Append('"');
            }

            private sealed class Scope
            {
                public int Count { get; set; }
            }
        }
    }
}
