using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace EasyBim.ReflectionDump
{
    /// <summary>把已加载的程序集元数据整理成导出模型；任何元数据读取异常都记录后继续。</summary>
    internal sealed class ApiDumper
    {
        private const int MaxWarningsPerScope = 50;

        private readonly DumpOptions options;
        private readonly AssemblyCatalog catalog;
        private readonly TypeNameFilter filter;

        public ApiDumper(DumpOptions options, AssemblyCatalog catalog)
        {
            this.options = options;
            this.catalog = catalog;
            filter = new TypeNameFilter(options.TypeFilter);
        }

        public DumpReport Dump(ApiTargetLocator locator)
        {
            DumpReport report = new DumpReport
            {
                Tool = "EasyBim.ReflectionDump",
                ToolVersion = typeof(ApiDumper).Assembly.GetName().Version.ToString(),
                SchemaVersion = "1",
                GeneratedAtUtc = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture),
                GeneratedAtLocal = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                Mode = options.Mode == LoadMode.ReflectionOnly ? "ReflectionOnly" : "LoadFrom",
                EasyBimHome = locator.EasyBimHome,
                AssemblyDir = options.AssemblyDir,
                TypeFilter = filter.Raw
            };

            report.ProbeDirectories.AddRange(locator.ProbeDirectories);
            report.Issues.AddRange(locator.Issues);

            Stopwatch stopwatch = Stopwatch.StartNew();
            foreach (string path in locator.TargetAssemblies)
            {
                report.Assemblies.Add(DumpAssembly(path, report));
            }

            stopwatch.Stop();
            report.DependencyResolutions.AddRange(catalog.Resolutions);
            RecordDependencyFailures(report);
            report.Stats.DurationMs = stopwatch.ElapsedMilliseconds;
            AccumulateStatistics(report);
            return report;
        }

        private static void RecordDependencyFailures(DumpReport report)
        {
            HashSet<string> recorded = new HashSet<string>(StringComparer.Ordinal);
            foreach (DependencyResolution resolution in report.DependencyResolutions)
            {
                if (resolution.Failure == null)
                {
                    continue;
                }

                string key = resolution.Requested + "|" + resolution.Failure;
                if (!recorded.Add(key))
                {
                    continue;
                }

                string message = resolution.Failure;
                if (!string.IsNullOrEmpty(resolution.RequestedBy))
                {
                    message += "（请求方：" + resolution.RequestedBy + "）";
                }

                report.Issues.Add(new LoadIssue
                {
                    Severity = "warning",
                    Stage = "resolve",
                    Target = resolution.Requested,
                    Message = message
                });
            }
        }

        private AssemblyReport DumpAssembly(string path, DumpReport report)
        {
            AssemblyReport assemblyReport = new AssemblyReport { RequestedPath = path };
            Stopwatch stopwatch = Stopwatch.StartNew();

            Assembly assembly;
            try
            {
                bool alreadyLoaded;
                assembly = catalog.LoadTarget(path, out alreadyLoaded);
                assemblyReport.AlreadyLoaded = alreadyLoaded;
            }
            catch (Exception ex)
            {
                report.Issues.Add(Issue("error", "load", path, ex));
                assemblyReport.Warnings.Add("程序集加载失败：" + ex.GetType().Name + " - " + ex.Message);
                stopwatch.Stop();
                assemblyReport.LoadDurationMs = stopwatch.ElapsedMilliseconds;
                return assemblyReport;
            }

            stopwatch.Stop();
            assemblyReport.LoadDurationMs = stopwatch.ElapsedMilliseconds;

            FillAssemblyMetadata(assembly, path, assemblyReport);

            Type[] types;
            try
            {
                types = assembly.GetExportedTypes();
            }
            catch (ReflectionTypeLoadException ex)
            {
                types = FilterLoadedTypes(ex.Types);
                RecordLoaderExceptions(ex, assemblyReport.SimpleName ?? path, report);
            }
            catch (Exception ex)
            {
                report.Issues.Add(Issue("error", "metadata", path, ex));
                assemblyReport.Warnings.Add("读取类型列表失败：" + ex.GetType().Name + " - " + ex.Message);
                types = new Type[0];
            }

            Array.Sort(types, CompareTypes);

            foreach (Type type in types)
            {
                if (type == null)
                {
                    continue;
                }

                if (!filter.IsMatch(type))
                {
                    report.Stats.FilteredOutTypeCount++;
                    continue;
                }

                assemblyReport.Types.Add(DumpType(type, assemblyReport));
            }

            return assemblyReport;
        }

        private void FillAssemblyMetadata(Assembly assembly, string path, AssemblyReport report)
        {
            try
            {
                AssemblyName name = assembly.GetName();
                report.SimpleName = name.Name;
                report.FullName = assembly.FullName;
                report.AssemblyVersion = name.Version == null ? null : name.Version.ToString();
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "程序集标识读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                FileVersionInfo versionInfo = FileVersionInfo.GetVersionInfo(path);
                report.FileVersion = versionInfo.FileVersion;
                report.ProductVersion = versionInfo.ProductVersion;
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "文件版本读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                report.Sha256 = ComputeSha256(path);
                report.SizeBytes = new FileInfo(path).Length;
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "文件哈希读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                report.ImageRuntimeVersion = assembly.ImageRuntimeVersion;
            }
            catch (Exception)
            {
                // 只读上下文下可能不可用，忽略。
            }

            report.TargetFramework = ReadTargetFramework(assembly);

            try
            {
                MethodInfo entryPoint = assembly.EntryPoint;
                report.EntryPoint = entryPoint == null ? null : entryPoint.Name;
            }
            catch (Exception)
            {
                // 入口点不可读时忽略。
            }

            try
            {
                foreach (AssemblyName reference in assembly.GetReferencedAssemblies())
                {
                    report.References.Add(new AssemblyReferenceInfo
                    {
                        Name = reference.Name,
                        Version = reference.Version == null ? null : reference.Version.ToString(),
                        Culture = reference.CultureName
                    });
                }
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "引用程序集列表读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            report.InformationalVersion = ReadInformationalVersion(assembly);
        }

        private TypeReport DumpType(Type type, AssemblyReport assemblyReport)
        {
            TypeReport report = new TypeReport
            {
                FullName = SafeFullName(type),
                Name = type.Name,
                Namespace = type.Namespace,
                Kind = SafeTypeKind(type),
                Visibility = type.IsNested ? "public nested" : "public",
                IsAbstract = type.IsAbstract,
                IsSealed = type.IsSealed,
                IsStaticClass = type.IsAbstract && type.IsSealed && !type.IsValueType && !type.IsInterface,
                IsGeneric = type.IsGenericType
            };

            try
            {
                report.DeclaringType = type.DeclaringType == null ? null : SafeFullName(type.DeclaringType);
            }
            catch (Exception)
            {
                report.DeclaringType = null;
            }

            try
            {
                Type baseType = type.BaseType;
                report.BaseType = baseType == null ? null : SignatureFormatter.TypeName(baseType);
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "基类读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            if (type.IsGenericType)
            {
                try
                {
                    foreach (Type argument in type.GetGenericArguments())
                    {
                        report.GenericParameters.Add(argument.Name);
                    }
                }
                catch (Exception)
                {
                    // 泛型参数不可读时忽略。
                }
            }

            try
            {
                foreach (Type contract in type.GetInterfaces())
                {
                    report.Interfaces.Add(SignatureFormatter.TypeName(contract));
                }

                report.Interfaces.Sort(StringComparer.Ordinal);
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "接口列表读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            AttributeSet typeAttributes = ReadAttributes(type, report.Warnings);
            report.Attributes.AddRange(typeAttributes.Items);
            report.IsObsolete = typeAttributes.IsObsolete;
            report.ObsoleteMessage = typeAttributes.ObsoleteMessage;
            report.ObsoleteIsError = typeAttributes.ObsoleteIsError;

            BindingFlags flags = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

            try
            {
                foreach (ConstructorInfo constructor in type.GetConstructors(flags))
                {
                    MethodReport constructorReport = DumpMethod(constructor, report.Warnings);
                    if (constructorReport != null)
                    {
                        report.Constructors.Add(constructorReport);
                    }
                }

                report.Constructors.Sort(CompareMethodReports);
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "构造函数读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                foreach (MethodInfo method in type.GetMethods(flags))
                {
                    if (method.IsSpecialName)
                    {
                        continue;
                    }

                    MethodReport methodReport = DumpMethod(method, report.Warnings);
                    if (methodReport != null)
                    {
                        report.Methods.Add(methodReport);
                    }
                }

                report.Methods.Sort(CompareMethodReports);
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "方法读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                foreach (PropertyInfo property in type.GetProperties(flags))
                {
                    PropertyReport propertyReport = DumpProperty(property, report.Warnings);
                    if (propertyReport != null)
                    {
                        report.Properties.Add(propertyReport);
                    }
                }

                report.Properties.Sort(delegate(PropertyReport left, PropertyReport right)
                {
                    return string.CompareOrdinal(left.Signature, right.Signature);
                });
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "属性读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                foreach (FieldInfo field in type.GetFields(flags))
                {
                    // 枚举的 value__ 属于编译器实现细节，不进入导出结果。
                    if (field.IsSpecialName)
                    {
                        continue;
                    }

                    FieldReport fieldReport = DumpField(field, report.Warnings);
                    if (fieldReport != null)
                    {
                        report.Fields.Add(fieldReport);
                    }
                }

                report.Fields.Sort(delegate(FieldReport left, FieldReport right)
                {
                    return string.CompareOrdinal(left.Signature, right.Signature);
                });
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "字段读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                foreach (EventInfo targetEvent in type.GetEvents(flags))
                {
                    EventReport eventReport = DumpEvent(targetEvent, report.Warnings);
                    if (eventReport != null)
                    {
                        report.Events.Add(eventReport);
                    }
                }

                report.Events.Sort(delegate(EventReport left, EventReport right)
                {
                    return string.CompareOrdinal(left.Signature, right.Signature);
                });
            }
            catch (Exception ex)
            {
                AddWarning(report.Warnings, "事件读取失败：" + ex.GetType().Name + " - " + ex.Message);
            }

            if (report.Warnings.Count > 0)
            {
                assemblyReport.Warnings.AddRange(report.Warnings);
            }

            return report;
        }

        private MethodReport DumpMethod(MethodBase method, List<string> warnings)
        {
            MethodReport report = new MethodReport
            {
                Name = method is ConstructorInfo ? SafeFullName(method.DeclaringType) : method.Name,
                IsStatic = method.IsStatic
            };

            MethodInfo info = method as MethodInfo;
            if (info != null)
            {
                report.IsAbstract = info.IsAbstract;
                report.IsVirtual = info.IsVirtual;
                report.IsFinal = info.IsFinal;
                report.IsGenericMethod = info.IsGenericMethod;

                try
                {
                    report.ReturnType = SignatureFormatter.TypeName(info.ReturnType);
                }
                catch (Exception ex)
                {
                    AddWarning(warnings, "返回类型读取失败（" + info.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
                }

                if (info.IsGenericMethodDefinition)
                {
                    try
                    {
                        foreach (Type argument in info.GetGenericArguments())
                        {
                            report.GenericParameters.Add(argument.Name);
                        }
                    }
                    catch (Exception)
                    {
                        // 泛型参数不可读时忽略。
                    }
                }
            }

            try
            {
                report.Signature = SignatureFormatter.Method(method);
            }
            catch (Exception ex)
            {
                report.Signature = report.Name + "(?)";
                AddWarning(warnings, "方法签名读取失败（" + report.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            ParameterInfo[] parameters;
            try
            {
                parameters = method.GetParameters();
            }
            catch (Exception ex)
            {
                parameters = new ParameterInfo[0];
                AddWarning(warnings, "参数列表读取失败（" + report.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            foreach (ParameterInfo parameter in parameters)
            {
                report.Parameters.Add(DumpParameter(parameter, warnings));
            }

            AttributeSet attributes = ReadAttributes(method, warnings);
            report.Attributes.AddRange(attributes.Items);
            report.IsObsolete = attributes.IsObsolete;
            report.ObsoleteMessage = attributes.ObsoleteMessage;
            report.ObsoleteIsError = attributes.ObsoleteIsError;
            return report;
        }

        private ParameterReport DumpParameter(ParameterInfo parameter, List<string> warnings)
        {
            ParameterReport report = new ParameterReport { Name = parameter.Name };

            try
            {
                Type parameterType = parameter.ParameterType;
                if (parameterType.IsByRef && parameterType.GetElementType() != null)
                {
                    parameterType = parameterType.GetElementType();
                }

                report.Type = SignatureFormatter.TypeName(parameterType);
            }
            catch (Exception ex)
            {
                AddWarning(warnings, "参数类型读取失败（" + parameter.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                report.Modifier = SignatureFormatter.ParameterModifier(parameter);
            }
            catch (Exception)
            {
                report.Modifier = string.Empty;
            }

            try
            {
                report.IsOptional = parameter.IsOptional;
            }
            catch (Exception)
            {
                report.IsOptional = false;
            }

            try
            {
                report.DefaultValue = SignatureFormatter.ParameterDefault(parameter);
            }
            catch (Exception)
            {
                report.DefaultValue = null;
            }

            try
            {
                report.Signature = SignatureFormatter.Parameter(parameter);
            }
            catch (Exception ex)
            {
                AddWarning(warnings, "参数签名读取失败（" + parameter.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            return report;
        }

        private PropertyReport DumpProperty(PropertyInfo property, List<string> warnings)
        {
            PropertyReport report = new PropertyReport { Name = property.Name };

            try
            {
                report.Type = SignatureFormatter.TypeName(property.PropertyType);
            }
            catch (Exception ex)
            {
                AddWarning(warnings, "属性类型读取失败（" + property.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                MethodInfo getter = property.GetGetMethod(true);
                MethodInfo setter = property.GetSetMethod(true);
                report.GetterAccessibility = SignatureFormatter.Accessibility(getter);
                report.SetterAccessibility = SignatureFormatter.Accessibility(setter);
                report.IsStatic = (getter != null && getter.IsStatic) || (setter != null && setter.IsStatic);

                ParameterInfo[] indexParameters = property.GetIndexParameters();
                report.IsIndexer = indexParameters.Length > 0;
                foreach (ParameterInfo parameter in indexParameters)
                {
                    report.Parameters.Add(DumpParameter(parameter, warnings));
                }
            }
            catch (Exception ex)
            {
                AddWarning(warnings, "属性访问器读取失败（" + property.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                report.Signature = SignatureFormatter.Property(property);
            }
            catch (Exception ex)
            {
                report.Signature = report.Name;
                AddWarning(warnings, "属性签名读取失败（" + property.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            AttributeSet attributes = ReadAttributes(property, warnings);
            report.Attributes.AddRange(attributes.Items);
            report.IsObsolete = attributes.IsObsolete;
            report.ObsoleteMessage = attributes.ObsoleteMessage;
            report.ObsoleteIsError = attributes.ObsoleteIsError;
            return report;
        }

        private FieldReport DumpField(FieldInfo field, List<string> warnings)
        {
            FieldReport report = new FieldReport
            {
                Name = field.Name,
                IsStatic = field.IsStatic,
                IsReadOnly = field.IsInitOnly,
                IsLiteral = field.IsLiteral
            };

            try
            {
                report.Type = SignatureFormatter.TypeName(field.FieldType);
            }
            catch (Exception ex)
            {
                AddWarning(warnings, "字段类型读取失败（" + field.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            if (field.IsLiteral)
            {
                try
                {
                    bool isEnumMember = field.DeclaringType != null && field.DeclaringType.IsEnum;
                    report.ConstantValue = isEnumMember
                        ? Convert.ToString(field.GetRawConstantValue(), CultureInfo.InvariantCulture)
                        : SignatureFormatter.Value(field.GetRawConstantValue(), field.FieldType);
                }
                catch (Exception)
                {
                    report.ConstantValue = null;
                }
            }

            try
            {
                report.Signature = SignatureFormatter.Field(field);
            }
            catch (Exception ex)
            {
                report.Signature = report.Name;
                AddWarning(warnings, "字段签名读取失败（" + field.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            AttributeSet attributes = ReadAttributes(field, warnings);
            report.Attributes.AddRange(attributes.Items);
            report.IsObsolete = attributes.IsObsolete;
            report.ObsoleteMessage = attributes.ObsoleteMessage;
            report.ObsoleteIsError = attributes.ObsoleteIsError;
            return report;
        }

        private EventReport DumpEvent(EventInfo targetEvent, List<string> warnings)
        {
            EventReport report = new EventReport { Name = targetEvent.Name };

            try
            {
                report.HandlerType = SignatureFormatter.TypeName(targetEvent.EventHandlerType);
            }
            catch (Exception ex)
            {
                AddWarning(warnings, "事件类型读取失败（" + targetEvent.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                MethodInfo add = targetEvent.GetAddMethod(true);
                MethodInfo remove = targetEvent.GetRemoveMethod(true);
                report.AddAccessibility = SignatureFormatter.Accessibility(add);
                report.RemoveAccessibility = SignatureFormatter.Accessibility(remove);
                report.IsStatic = (add != null && add.IsStatic) || (remove != null && remove.IsStatic);
            }
            catch (Exception ex)
            {
                AddWarning(warnings, "事件访问器读取失败（" + targetEvent.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            try
            {
                report.Signature = SignatureFormatter.Event(targetEvent);
            }
            catch (Exception ex)
            {
                report.Signature = report.Name;
                AddWarning(warnings, "事件签名读取失败（" + targetEvent.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
            }

            AttributeSet attributes = ReadAttributes(targetEvent, warnings);
            report.Attributes.AddRange(attributes.Items);
            report.IsObsolete = attributes.IsObsolete;
            report.ObsoleteMessage = attributes.ObsoleteMessage;
            report.ObsoleteIsError = attributes.ObsoleteIsError;
            return report;
        }

        private AttributeSet ReadAttributes(MemberInfo member, List<string> warnings)
        {
            AttributeSet set = new AttributeSet();
            IList<CustomAttributeData> attributes;
            try
            {
                attributes = CustomAttributeData.GetCustomAttributes(member);
            }
            catch (Exception ex)
            {
                AddWarning(warnings, "自定义特性读取失败（" + member.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
                return set;
            }

            foreach (CustomAttributeData data in attributes)
            {
                AttributeReport attribute = new AttributeReport();

                try
                {
                    attribute.Name = SignatureFormatter.TypeName(data.AttributeType);
                }
                catch (Exception)
                {
                    attribute.Name = data.AttributeType.Name;
                }

                try
                {
                    foreach (CustomAttributeTypedArgument argument in data.ConstructorArguments)
                    {
                        attribute.ConstructorArguments.Add(SignatureFormatter.AttributeArgument(argument));
                    }

                    foreach (CustomAttributeNamedArgument argument in data.NamedArguments)
                    {
                        attribute.NamedArguments.Add(new NamedArgumentReport
                        {
                            Name = argument.MemberName,
                            Value = SignatureFormatter.AttributeArgument(argument.TypedValue)
                        });
                    }
                }
                catch (Exception ex)
                {
                    AddWarning(warnings, "特性参数读取失败（" + attribute.Name + "）：" + ex.GetType().Name + " - " + ex.Message);
                }

                attribute.Display = BuildAttributeDisplay(attribute);
                set.Items.Add(attribute);

                if (attribute.Name == "System.ObsoleteAttribute")
                {
                    set.IsObsolete = true;
                    set.ObsoleteMessage = attribute.ConstructorArguments.Count > 0
                        ? TrimQuotes(attribute.ConstructorArguments[0])
                        : null;
                    set.ObsoleteIsError = ReadObsoleteIsError(data);
                }
            }

            return set;
        }

        private static bool ReadObsoleteIsError(CustomAttributeData data)
        {
            try
            {
                if (data.ConstructorArguments.Count > 1)
                {
                    return Convert.ToBoolean(data.ConstructorArguments[1].Value, CultureInfo.InvariantCulture);
                }

                foreach (CustomAttributeNamedArgument argument in data.NamedArguments)
                {
                    if (argument.MemberName == "IsError")
                    {
                        return Convert.ToBoolean(argument.TypedValue.Value, CultureInfo.InvariantCulture);
                    }
                }
            }
            catch (Exception)
            {
                // 解析失败按 false 处理。
            }

            return false;
        }

        private static string BuildAttributeDisplay(AttributeReport attribute)
        {
            StringBuilder builder = new StringBuilder("[");
            string name = attribute.Name ?? string.Empty;
            int separator = name.LastIndexOf('.');
            string shortName = separator >= 0 ? name.Substring(separator + 1) : name;
            if (shortName.EndsWith("Attribute", StringComparison.Ordinal))
            {
                shortName = shortName.Substring(0, shortName.Length - "Attribute".Length);
            }

            builder.Append(shortName);

            List<string> arguments = new List<string>(attribute.ConstructorArguments);
            foreach (NamedArgumentReport named in attribute.NamedArguments)
            {
                arguments.Add(named.Name + " = " + named.Value);
            }

            if (arguments.Count > 0)
            {
                builder.Append('(').Append(string.Join(", ", arguments.ToArray())).Append(')');
            }

            builder.Append(']');
            return builder.ToString();
        }

        private static string TrimQuotes(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return text;
            }

            if (text.Length >= 2 && text[0] == '"' && text[text.Length - 1] == '"')
            {
                return text.Substring(1, text.Length - 2);
            }

            return text;
        }

        private static string ReadTargetFramework(Assembly assembly)
        {
            try
            {
                foreach (CustomAttributeData data in CustomAttributeData.GetCustomAttributes(assembly))
                {
                    if (data.AttributeType.FullName == "System.Runtime.Versioning.TargetFrameworkAttribute"
                        && data.ConstructorArguments.Count > 0)
                    {
                        return data.ConstructorArguments[0].Value as string;
                    }
                }
            }
            catch (Exception)
            {
                // 目标框架特性不可读时留空。
            }

            return null;
        }

        private static string ReadInformationalVersion(Assembly assembly)
        {
            try
            {
                foreach (CustomAttributeData data in CustomAttributeData.GetCustomAttributes(assembly))
                {
                    if (data.AttributeType.FullName == "System.Reflection.AssemblyInformationalVersionAttribute"
                        && data.ConstructorArguments.Count > 0)
                    {
                        return data.ConstructorArguments[0].Value as string;
                    }
                }
            }
            catch (Exception)
            {
                // 信息版本特性不可读时留空。
            }

            return null;
        }

        private static string ComputeSha256(string path)
        {
            using (FileStream stream = File.OpenRead(path))
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(stream);
                StringBuilder builder = new StringBuilder(hash.Length * 2);
                foreach (byte value in hash)
                {
                    builder.Append(value.ToString("X2", CultureInfo.InvariantCulture));
                }

                return builder.ToString();
            }
        }

        private static Type[] FilterLoadedTypes(Type[] types)
        {
            if (types == null)
            {
                return new Type[0];
            }

            List<Type> loaded = new List<Type>(types.Length);
            foreach (Type type in types)
            {
                if (type != null)
                {
                    loaded.Add(type);
                }
            }

            return loaded.ToArray();
        }

        private static void RecordLoaderExceptions(ReflectionTypeLoadException exception, string target, DumpReport report)
        {
            HashSet<string> seen = new HashSet<string>(StringComparer.Ordinal);
            int count = 0;
            foreach (Exception loaderException in exception.LoaderExceptions)
            {
                if (loaderException == null)
                {
                    continue;
                }

                string key = loaderException.GetType().FullName + "|" + loaderException.Message;
                if (!seen.Add(key))
                {
                    continue;
                }

                if (count >= 20)
                {
                    report.Issues.Add(new LoadIssue
                    {
                        Severity = "warning",
                        Stage = "metadata",
                        Target = target,
                        Message = "类型加载异常过多，其余同类记录已省略。"
                    });
                    break;
                }

                report.Issues.Add(Issue("warning", "metadata", target, loaderException));
                count++;
            }
        }

        private static int CompareTypes(Type left, Type right)
        {
            return string.CompareOrdinal(SafeFullName(left), SafeFullName(right));
        }

        private static int CompareMethodReports(MethodReport left, MethodReport right)
        {
            return string.CompareOrdinal(left.Signature, right.Signature);
        }

        private static string SafeFullName(Type type)
        {
            if (type == null)
            {
                return null;
            }

            try
            {
                return type.FullName ?? type.Name;
            }
            catch (Exception)
            {
                return type.Name;
            }
        }

        private static string SafeTypeKind(Type type)
        {
            try
            {
                return SignatureFormatter.TypeKind(type);
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        private static void AddWarning(List<string> warnings, string message)
        {
            if (warnings.Count >= MaxWarningsPerScope)
            {
                if (warnings.Count == MaxWarningsPerScope)
                {
                    warnings.Add("……更多警告已省略（上限 " + MaxWarningsPerScope + " 条）。");
                }

                return;
            }

            warnings.Add(message);
        }

        private static LoadIssue Issue(string severity, string stage, string target, Exception exception)
        {
            return new LoadIssue
            {
                Severity = severity,
                Stage = stage,
                Target = target,
                Message = exception.Message,
                ExceptionType = exception.GetType().FullName
            };
        }

        private static void AccumulateStatistics(DumpReport report)
        {
            foreach (AssemblyReport assembly in report.Assemblies)
            {
                report.Stats.TypeCount += assembly.Types.Count;

                foreach (TypeReport type in assembly.Types)
                {
                    report.Stats.ConstructorCount += type.Constructors.Count;
                    report.Stats.MethodCount += type.Methods.Count;
                    report.Stats.PropertyCount += type.Properties.Count;
                    report.Stats.FieldCount += type.Fields.Count;
                    report.Stats.EventCount += type.Events.Count;
                    report.Stats.AttributeCount += type.Attributes.Count;

                    if (type.IsObsolete)
                    {
                        report.Stats.ObsoleteCount++;
                    }

                    foreach (MethodReport constructor in type.Constructors)
                    {
                        report.Stats.AttributeCount += constructor.Attributes.Count;
                        if (constructor.IsObsolete)
                        {
                            report.Stats.ObsoleteCount++;
                        }
                    }

                    foreach (MethodReport method in type.Methods)
                    {
                        report.Stats.AttributeCount += method.Attributes.Count;
                        if (method.IsObsolete)
                        {
                            report.Stats.ObsoleteCount++;
                        }
                    }

                    foreach (PropertyReport property in type.Properties)
                    {
                        report.Stats.AttributeCount += property.Attributes.Count;
                        if (property.IsObsolete)
                        {
                            report.Stats.ObsoleteCount++;
                        }
                    }

                    foreach (FieldReport field in type.Fields)
                    {
                        report.Stats.AttributeCount += field.Attributes.Count;
                        if (field.IsObsolete)
                        {
                            report.Stats.ObsoleteCount++;
                        }
                    }

                    foreach (EventReport targetEvent in type.Events)
                    {
                        report.Stats.AttributeCount += targetEvent.Attributes.Count;
                        if (targetEvent.IsObsolete)
                        {
                            report.Stats.ObsoleteCount++;
                        }
                    }
                }
            }

            foreach (LoadIssue issue in report.Issues)
            {
                if (issue.Severity == "error")
                {
                    report.Stats.ErrorCount++;
                }
                else
                {
                    report.Stats.WarningCount++;
                }
            }
        }

        private sealed class AttributeSet
        {
            public List<AttributeReport> Items { get; private set; }

            public bool IsObsolete { get; set; }

            public string ObsoleteMessage { get; set; }

            public bool ObsoleteIsError { get; set; }

            public AttributeSet()
            {
                Items = new List<AttributeReport>();
            }
        }
    }
}
