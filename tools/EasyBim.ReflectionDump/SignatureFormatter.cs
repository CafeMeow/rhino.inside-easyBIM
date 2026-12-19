using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;

namespace EasyBim.ReflectionDump
{
    /// <summary>把反射元数据渲染成接近 C# 的可读签名；只读元数据，不实例化任何目标类型。</summary>
    internal static class SignatureFormatter
    {
        public static string TypeName(Type type)
        {
            if (type == null)
            {
                return "?";
            }

            if (type.IsByRef)
            {
                return TypeName(type.GetElementType()) + "&";
            }

            if (type.IsPointer)
            {
                return TypeName(type.GetElementType()) + "*";
            }

            if (type.IsArray)
            {
                int rank = type.GetArrayRank();
                return TypeName(type.GetElementType()) + (rank <= 1 ? "[]" : "[" + new string(',', rank - 1) + "]");
            }

            if (type.IsGenericParameter)
            {
                return type.Name;
            }

            if (type.IsGenericType)
            {
                Type definition = type.GetGenericTypeDefinition();
                if (definition.FullName == "System.Nullable`1")
                {
                    return TypeName(type.GetGenericArguments()[0]) + "?";
                }

                StringBuilder builder = new StringBuilder(GenericBaseName(type));
                Type[] arguments = type.GetGenericArguments();
                builder.Append('<');
                for (int i = 0; i < arguments.Length; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(", ");
                    }

                    builder.Append(TypeName(arguments[i]));
                }

                builder.Append('>');
                return builder.ToString();
            }

            string fullName = type.FullName;
            if (!string.IsNullOrEmpty(fullName))
            {
                return fullName.Replace('+', '.');
            }

            return string.IsNullOrEmpty(type.Namespace) ? type.Name : type.Namespace + "." + type.Name;
        }

        public static string ShortName(Type type)
        {
            if (type == null)
            {
                return "?";
            }

            string name = StripArity(type.Name);
            return name.Length == 0 ? type.Name : name;
        }

        /// <summary>class / struct / interface / enum / delegate。</summary>
        public static string TypeKind(Type type)
        {
            if (type.IsEnum)
            {
                return "enum";
            }

            if (type.IsInterface)
            {
                return "interface";
            }

            Type baseType = type.BaseType;
            if (baseType != null && baseType.FullName == "System.MulticastDelegate")
            {
                return "delegate";
            }

            if (type.IsValueType)
            {
                return "struct";
            }

            return "class";
        }

        public static string Accessibility(MethodBase method)
        {
            if (method == null)
            {
                return "none";
            }

            if (method.IsPublic)
            {
                return "public";
            }

            if (method.IsFamilyOrAssembly)
            {
                return "protected internal";
            }

            if (method.IsFamilyAndAssembly)
            {
                return "private protected";
            }

            if (method.IsFamily)
            {
                return "protected";
            }

            if (method.IsAssembly)
            {
                return "internal";
            }

            return "private";
        }

        public static string Method(MethodBase method)
        {
            StringBuilder builder = new StringBuilder("public ");
            if (method.IsStatic)
            {
                builder.Append("static ");
            }

            MethodInfo info = method as MethodInfo;
            Type[] genericArguments = Type.EmptyTypes;
            if (info != null)
            {
                AppendMethodModifiers(builder, info);
                builder.Append(TypeName(info.ReturnType)).Append(' ');
                builder.Append(info.Name);
                if (info.IsGenericMethodDefinition)
                {
                    genericArguments = info.GetGenericArguments();
                }
            }
            else
            {
                builder.Append(ShortName(method.DeclaringType));
            }

            AppendGenericParameterList(builder, genericArguments);
            AppendParameters(builder, SafeParameters(method));
            AppendConstraints(builder, genericArguments);
            return builder.ToString();
        }

        public static string Property(PropertyInfo property)
        {
            StringBuilder builder = new StringBuilder("public ");
            MethodInfo getter = TryGetAccessor(property.GetGetMethod, true);
            MethodInfo setter = TryGetAccessor(property.GetSetMethod, true);
            if ((getter != null && getter.IsStatic) || (setter != null && setter.IsStatic))
            {
                builder.Append("static ");
            }

            builder.Append(TypeName(property.PropertyType)).Append(' ');

            ParameterInfo[] indexParameters = SafeParameters(property.GetIndexParameters);
            if (indexParameters.Length > 0)
            {
                builder.Append("this[");
                for (int i = 0; i < indexParameters.Length; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(", ");
                    }

                    builder.Append(Parameter(indexParameters[i]));
                }

                builder.Append(']');
            }
            else
            {
                builder.Append(property.Name);
            }

            builder.Append(" { ");
            AppendAccessor(builder, getter, "get");
            AppendAccessor(builder, setter, "set");
            builder.Append('}');
            return builder.ToString();
        }

        public static string Field(FieldInfo field)
        {
            StringBuilder builder = new StringBuilder("public ");
            if (field.IsLiteral)
            {
                builder.Append("const ");
            }
            else
            {
                if (field.IsStatic)
                {
                    builder.Append("static ");
                }

                if (field.IsInitOnly)
                {
                    builder.Append("readonly ");
                }
            }

            builder.Append(TypeName(field.FieldType)).Append(' ').Append(field.Name);
            if (field.IsLiteral)
            {
                try
                {
                    builder.Append(" = ").Append(Value(field.GetRawConstantValue(), field.FieldType));
                }
                catch (Exception)
                {
                    // 常量值不可读时保持签名不带取值。
                }
            }

            return builder.ToString();
        }

        public static string Event(EventInfo target)
        {
            StringBuilder builder = new StringBuilder("public ");
            MethodInfo add = TryGetAccessor(target.GetAddMethod, true);
            MethodInfo remove = TryGetAccessor(target.GetRemoveMethod, true);
            if ((add != null && add.IsStatic) || (remove != null && remove.IsStatic))
            {
                builder.Append("static ");
            }

            builder.Append("event ").Append(TypeName(target.EventHandlerType)).Append(' ').Append(target.Name);

            bool hideAccessors = (add != null && !add.IsPublic) || (remove != null && !remove.IsPublic);
            if (hideAccessors)
            {
                builder.Append(" { ");
                if (add != null)
                {
                    builder.Append(Accessibility(add)).Append(" add; ");
                }

                if (remove != null)
                {
                    builder.Append(Accessibility(remove)).Append(" remove; ");
                }

                builder.Append('}');
            }

            return builder.ToString();
        }

        public static string Parameter(ParameterInfo parameter)
        {
            StringBuilder builder = new StringBuilder();
            Type type = parameter.ParameterType;
            bool byRef = type.IsByRef;
            bool isOut = byRef && parameter.IsOut;
            bool isParams = HasAttribute(parameter, "System.ParamArrayAttribute");
            Type displayType = byRef && type.GetElementType() != null ? type.GetElementType() : type;

            if (isParams)
            {
                builder.Append("params ");
            }
            else if (isOut)
            {
                builder.Append("out ");
            }
            else if (byRef)
            {
                builder.Append("ref ");
            }

            builder.Append(TypeName(displayType));
            if (!string.IsNullOrEmpty(parameter.Name))
            {
                builder.Append(' ').Append(parameter.Name);
            }

            string defaultValue;
            if (TryGetDefaultValue(parameter, out defaultValue))
            {
                builder.Append(" = ").Append(defaultValue);
            }

            return builder.ToString();
        }

        public static string ParameterModifier(ParameterInfo parameter)
        {
            Type type = parameter.ParameterType;
            if (HasAttribute(parameter, "System.ParamArrayAttribute"))
            {
                return "params";
            }

            if (type.IsByRef)
            {
                return parameter.IsOut ? "out" : "ref";
            }

            return string.Empty;
        }

        public static string ParameterDefault(ParameterInfo parameter)
        {
            string text;
            return TryGetDefaultValue(parameter, out text) ? text : null;
        }

        public static string AttributeArgument(CustomAttributeTypedArgument argument)
        {
            if (argument.Value == null)
            {
                return "null";
            }

            Type argumentType = argument.ArgumentType;
            if (argumentType.IsArray)
            {
                IList items = argument.Value as IList;
                if (items == null)
                {
                    return Value(argument.Value, argumentType);
                }

                StringBuilder builder = new StringBuilder("new ").Append(TypeName(argumentType)).Append(" { ");
                for (int i = 0; i < items.Count; i++)
                {
                    if (i > 0)
                    {
                        builder.Append(", ");
                    }

                    builder.Append(AttributeArgument((CustomAttributeTypedArgument)items[i]));
                }

                builder.Append(" }");
                return builder.ToString();
            }

            Type typeValue = argument.Value as Type;
            if (typeValue != null)
            {
                return "typeof(" + TypeName(typeValue) + ")";
            }

            if (argumentType.IsEnum)
            {
                try
                {
                    string name = Enum.GetName(argumentType, argument.Value);
                    if (!string.IsNullOrEmpty(name))
                    {
                        return TypeName(argumentType) + "." + name;
                    }
                }
                catch (Exception)
                {
                    // 枚举名不可解析时退回数值。
                }
            }

            return Value(argument.Value, argumentType);
        }

        public static string Value(object value, Type declaredType)
        {
            if (value == null)
            {
                return "null";
            }

            if (value == DBNull.Value || value == Missing.Value)
            {
                return "default";
            }

            Type valueType = value as Type;
            if (valueType != null)
            {
                return "typeof(" + TypeName(valueType) + ")";
            }

            string text = value as string;
            if (text != null)
            {
                return Quote(text);
            }

            if (value is char)
            {
                return "'" + Escape(value.ToString()) + "'";
            }

            if (value is bool)
            {
                return (bool)value ? "true" : "false";
            }

            if (declaredType != null && declaredType.IsEnum)
            {
                try
                {
                    string name = Enum.GetName(declaredType, value);
                    if (!string.IsNullOrEmpty(name))
                    {
                        return TypeName(declaredType) + "." + name;
                    }
                }
                catch (Exception)
                {
                    // 枚举名不可解析时退回数值。
                }

                try
                {
                    Type underlying = Enum.GetUnderlyingType(declaredType);
                    object numeric = Convert.ChangeType(value, underlying, CultureInfo.InvariantCulture);
                    return "(" + TypeName(declaredType) + ")" + Convert.ToString(numeric, CultureInfo.InvariantCulture);
                }
                catch (Exception)
                {
                    // 数值转换失败时按原值输出。
                }
            }

            if (value is float)
            {
                return ((float)value).ToString("R", CultureInfo.InvariantCulture);
            }

            if (value is double)
            {
                return ((double)value).ToString("R", CultureInfo.InvariantCulture);
            }

            IFormattable formattable = value as IFormattable;
            if (formattable != null)
            {
                return formattable.ToString(null, CultureInfo.InvariantCulture);
            }

            return value.ToString();
        }

        public static string StripArity(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return string.Empty;
            }

            int index = name.IndexOf('`');
            return index < 0 ? name : name.Substring(0, index);
        }

        public static bool HasAttribute(MemberInfo member, string attributeFullName)
        {
            try
            {
                IList<CustomAttributeData> attributes = CustomAttributeData.GetCustomAttributes(member);
                for (int i = 0; i < attributes.Count; i++)
                {
                    if (attributes[i].AttributeType.FullName == attributeFullName)
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                // 特性元数据不可读时按“没有该特性”处理。
            }

            return false;
        }

        private static bool HasAttribute(ParameterInfo parameter, string attributeFullName)
        {
            try
            {
                IList<CustomAttributeData> attributes = CustomAttributeData.GetCustomAttributes(parameter);
                for (int i = 0; i < attributes.Count; i++)
                {
                    if (attributes[i].AttributeType.FullName == attributeFullName)
                    {
                        return true;
                    }
                }
            }
            catch (Exception)
            {
                // 参数特性不可读时按“没有该特性”处理。
            }

            return false;
        }

        private static string GenericBaseName(Type type)
        {
            Type definition = type.IsGenericType && !type.IsGenericTypeDefinition ? type.GetGenericTypeDefinition() : type;
            string fullName = definition.FullName;
            if (string.IsNullOrEmpty(fullName))
            {
                return StripArity(definition.Name);
            }

            StringBuilder builder = new StringBuilder(fullName.Length);
            for (int i = 0; i < fullName.Length; i++)
            {
                char current = fullName[i];
                if (current == '`')
                {
                    while (i + 1 < fullName.Length && char.IsDigit(fullName[i + 1]))
                    {
                        i++;
                    }

                    continue;
                }

                builder.Append(current == '+' ? '.' : current);
            }

            return builder.ToString();
        }

        private static void AppendMethodModifiers(StringBuilder builder, MethodInfo info)
        {
            // 接口成员在反射里带 Abstract，但签名上不需要再标注。
            if (info.DeclaringType != null && info.DeclaringType.IsInterface)
            {
                return;
            }

            bool isOverride = false;
            try
            {
                isOverride = info.IsVirtual && info.GetBaseDefinition() != info;
            }
            catch (Exception)
            {
                // 基类不可解析时按非重写处理。
            }

            if (isOverride)
            {
                builder.Append(info.IsFinal ? "sealed override " : "override ");
            }
            else if (info.IsAbstract)
            {
                builder.Append("abstract ");
            }
            else if (info.IsVirtual && !info.IsFinal)
            {
                builder.Append("virtual ");
            }
        }

        private static void AppendGenericParameterList(StringBuilder builder, Type[] genericArguments)
        {
            if (genericArguments == null || genericArguments.Length == 0)
            {
                return;
            }

            builder.Append('<');
            for (int i = 0; i < genericArguments.Length; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append(genericArguments[i].Name);
            }

            builder.Append('>');
        }

        private static void AppendConstraints(StringBuilder builder, Type[] genericArguments)
        {
            if (genericArguments == null)
            {
                return;
            }

            for (int i = 0; i < genericArguments.Length; i++)
            {
                Type genericArgument = genericArguments[i];
                if (!genericArgument.IsGenericParameter)
                {
                    continue;
                }

                List<string> constraints = new List<string>();
                try
                {
                    GenericParameterAttributes attributes = genericArgument.GenericParameterAttributes;
                    if ((attributes & GenericParameterAttributes.ReferenceTypeConstraint) != 0)
                    {
                        constraints.Add("class");
                    }

                    if ((attributes & GenericParameterAttributes.NotNullableValueTypeConstraint) != 0)
                    {
                        constraints.Add("struct");
                    }

                    Type[] types = genericArgument.GetGenericParameterConstraints();
                    for (int j = 0; j < types.Length; j++)
                    {
                        if (types[j].FullName == "System.ValueType")
                        {
                            continue;
                        }

                        constraints.Add(TypeName(types[j]));
                    }

                    if ((attributes & GenericParameterAttributes.DefaultConstructorConstraint) != 0
                        && (attributes & GenericParameterAttributes.NotNullableValueTypeConstraint) == 0)
                    {
                        constraints.Add("new()");
                    }
                }
                catch (Exception)
                {
                    continue;
                }

                if (constraints.Count == 0)
                {
                    continue;
                }

                builder.Append(" where ").Append(genericArgument.Name).Append(" : ");
                builder.Append(string.Join(", ", constraints.ToArray()));
            }
        }

        private static void AppendParameters(StringBuilder builder, ParameterInfo[] parameters)
        {
            builder.Append('(');
            for (int i = 0; i < parameters.Length; i++)
            {
                if (i > 0)
                {
                    builder.Append(", ");
                }

                builder.Append(Parameter(parameters[i]));
            }

            builder.Append(')');
        }

        private static void AppendAccessor(StringBuilder builder, MethodInfo accessor, string keyword)
        {
            if (accessor == null)
            {
                return;
            }

            string accessibility = Accessibility(accessor);
            if (accessibility != "public")
            {
                builder.Append(accessibility).Append(' ');
            }

            builder.Append(keyword).Append("; ");
        }

        private static MethodInfo TryGetAccessor(Func<bool, MethodInfo> getter, bool nonPublic)
        {
            try
            {
                return getter(nonPublic);
            }
            catch (Exception)
            {
                return null;
            }
        }

        private static ParameterInfo[] SafeParameters(MethodBase method)
        {
            try
            {
                return method.GetParameters();
            }
            catch (Exception)
            {
                return new ParameterInfo[0];
            }
        }

        private static ParameterInfo[] SafeParameters(Func<ParameterInfo[]> getter)
        {
            try
            {
                return getter();
            }
            catch (Exception)
            {
                return new ParameterInfo[0];
            }
        }

        private static bool TryGetDefaultValue(ParameterInfo parameter, out string text)
        {
            text = null;
            try
            {
                if (!parameter.HasDefaultValue)
                {
                    return false;
                }

                text = Value(parameter.RawDefaultValue, parameter.ParameterType);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private static string Quote(string text)
        {
            return "\"" + Escape(text) + "\"";
        }

        private static string Escape(string text)
        {
            if (text == null)
            {
                return string.Empty;
            }

            StringBuilder builder = new StringBuilder(text.Length + 8);
            foreach (char current in text)
            {
                switch (current)
                {
                    case '\\':
                        builder.Append("\\\\");
                        break;
                    case '"':
                        builder.Append("\\\"");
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
                        builder.Append(current);
                        break;
                }
            }

            return builder.ToString();
        }
    }
}
