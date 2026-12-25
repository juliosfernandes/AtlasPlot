using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;

namespace AtlasPlot.Tests
{
    /// <summary>The public types and members of an assembly as text, a line each, in an order that does not change.</summary>
    internal static class PublicApi
    {
        private const BindingFlags Declared = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

        public static string Of(Assembly assembly)
        {
            var lines = new List<string>();
            foreach (Type type in assembly.GetExportedTypes())
            {
                string name = Name(type);
                lines.Add(name + " : " + Kind(type));
                if (typeof(Delegate).IsAssignableFrom(type)) { lines.Add(name + "." + Signature(type.GetMethod("Invoke"))); continue; }
                foreach (MemberInfo m in type.GetMembers(Declared))
                {
                    string text = Member(m);
                    if (text != null) lines.Add(name + "." + text);
                }
            }
            lines.Sort(StringComparer.Ordinal);
            return string.Join("\n", lines) + "\n";
        }

        private static string Kind(Type t)
        {
            string kind = t.IsEnum ? "enum" : t.IsInterface ? "interface" : t.IsValueType ? "struct" : typeof(Delegate).IsAssignableFrom(t) ? "delegate"
                : t.IsAbstract && t.IsSealed ? "static class" : t.IsAbstract ? "abstract class" : t.IsSealed ? "sealed class" : "class";
            if (t.IsEnum || kind == "delegate") return kind;
            IEnumerable<Type> inherited = t.BaseType == null ? Type.EmptyTypes : t.BaseType.GetInterfaces();
            var bases = new List<string>();
            if (t.BaseType != null && t.BaseType != typeof(object) && t.BaseType != typeof(ValueType)) bases.Add(Name(t.BaseType));
            bases.AddRange(t.GetInterfaces().Where(i => IsSeen(i)).Except(inherited).Select(Name).OrderBy(n => n, StringComparer.Ordinal));
            return bases.Count == 0 ? kind : kind + " " + string.Join(", ", bases);
        }

        private static bool IsSeen(Type t) { return t.IsVisible; }

        // public, or seen by a class derived from it
        private static bool IsSeen(MethodBase m) { return m != null && (m.IsPublic || ((m.IsFamily || m.IsFamilyOrAssembly) && !m.DeclaringType.IsSealed)); }

        private static string Member(MemberInfo m)
        {
            var field = m as FieldInfo;
            if (field != null)
            {
                if (!(field.IsPublic || ((field.IsFamily || field.IsFamilyOrAssembly) && !field.DeclaringType.IsSealed)) || field.IsSpecialName) return null;
                if (field.DeclaringType.IsEnum) return field.Name + " = " + Convert.ToInt64(field.GetRawConstantValue());
                return field.Name + " : " + (field.IsStatic ? "static " : "") + (field.IsInitOnly || field.IsLiteral ? "readonly " : "") + Name(field.FieldType);
            }
            var property = m as PropertyInfo;
            if (property != null)
            {
                bool get = IsSeen(property.GetMethod), set = IsSeen(property.SetMethod);
                if (!get && !set) return null;
                MethodInfo accessor = get ? property.GetMethod : property.SetMethod;
                ParameterInfo[] index = property.GetIndexParameters();
                return property.Name + (index.Length == 0 ? "" : "[" + Parameters(index) + "]") + " : " + Modifiers(accessor) + Name(property.PropertyType)
                    + " {" + (get ? " get;" : "") + (set ? " set;" : "") + " }";
            }
            var ev = m as EventInfo;
            if (ev != null) return IsSeen(ev.AddMethod) ? ev.Name + " : " + Modifiers(ev.AddMethod) + "event " + Name(ev.EventHandlerType) : null;
            var constructor = m as ConstructorInfo;
            if (constructor != null) return IsSeen(constructor) && !constructor.IsStatic ? "new(" + Parameters(constructor.GetParameters()) + ")" : null;
            var method = m as MethodInfo;
            if (method == null || !IsSeen(method) || (method.IsSpecialName && !method.Name.StartsWith("op_", StringComparison.Ordinal))) return null;
            return Signature(method);
        }

        private static string Signature(MethodInfo m)
        {
            string generic = m.IsGenericMethodDefinition ? "<" + string.Join(", ", m.GetGenericArguments().Select(a => a.Name)) + ">" : "";
            return m.Name + generic + "(" + Parameters(m.GetParameters()) + ") : " + Modifiers(m) + Name(m.ReturnType);
        }

        private static string Modifiers(MethodInfo m)
        {
            if (m.DeclaringType.IsInterface) return "";
            var text = new StringBuilder();
            if (!m.IsPublic) text.Append("protected ");
            if (m.IsStatic) text.Append("static ");
            else if (m.IsAbstract) text.Append("abstract ");
            else if (m.IsVirtual && !m.IsFinal) text.Append(m.GetBaseDefinition().DeclaringType == m.DeclaringType ? "virtual " : "override ");
            return text.ToString();
        }

        // with their names and defaults: a call may state them
        private static string Parameters(ParameterInfo[] parameters)
        {
            return string.Join(", ", parameters.Select(p => (p.IsOut ? "out " : p.ParameterType.IsByRef ? "ref " : p.IsDefined(typeof(ParamArrayAttribute), false) ? "params " : "")
                + Name(p.ParameterType) + " " + p.Name + (p.HasDefaultValue ? " = " + Default(p.RawDefaultValue) : "")));
        }

        private static string Default(object value)
        {
            var text = value as string;
            return value == null ? "null" : text != null ? "\"" + text + "\"" : Convert.ToString(value, System.Globalization.CultureInfo.InvariantCulture);
        }

        private static string Name(Type t)
        {
            if (t.IsByRef) return Name(t.GetElementType());
            if (t.IsArray) return Name(t.GetElementType()) + "[" + new string(',', t.GetArrayRank() - 1) + "]";
            if (t.IsGenericParameter) return t.Name;
            Type nullable = Nullable.GetUnderlyingType(t);
            if (nullable != null) return Name(nullable) + "?";
            string name = t.IsNested ? Name(t.DeclaringType) + "." + t.Name : t.Namespace == "System" ? t.Name : t.Namespace + "." + t.Name;
            int tick = name.LastIndexOf('`');
            if (tick < 0) return name;
            return name.Substring(0, tick) + "<" + string.Join(", ", t.GetGenericArguments().Select(Name)) + ">";
        }
    }
}
