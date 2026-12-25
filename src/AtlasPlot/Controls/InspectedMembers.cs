using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace AtlasPlot.Controls
{
    /// <summary>A value a <see cref="FigureInspector"/> shows: a property or a field of an object, or a part of a struct.</summary>
    internal sealed class InspectedValue
    {
        private readonly Func<object> get;
        private readonly Action<object> set;

        private InspectedValue(string name, Type type, int depth, Func<object> get, Action<object> set, string root = null)
        {
            Name = name;
            Root = root ?? name;
            Type = type;
            Depth = depth;
            this.get = get;
            this.set = set;
        }

        public string Name { get; private set; }

        /// <summary>The member of the object this value is (or is a part of).</summary>
        public string Root { get; private set; }
        public Type Type { get; private set; }

        /// <summary>0 for a member of the object, 1 for a part of it, 2 for a part of a part.</summary>
        public int Depth { get; private set; }

        public bool CanWrite { get { return set != null; } }

        /// <summary>The value now; null when its getter throws in this state.</summary>
        public object Get()
        {
            try { return get(); }
            catch (Exception) { return null; }
        }

        public void Set(object value) { set(value); }

        public static InspectedValue Of(object target, MemberInfo member)
        {
            return new InspectedValue(member.Name, InspectedMembers.TypeOf(member), 0, () => InspectedMembers.Get(member, target),
                InspectedMembers.CanWrite(member) ? v => InspectedMembers.Set(member, target, v) : (Action<object>)null);
        }

        /// <summary>
        /// The parts of a struct: its writable members, or those its constructor takes by name (Coordinates3D(x, y, z)).
        /// Setting one makes the struct again and sets that.
        /// </summary>
        public List<InspectedValue> Parts()
        {
            Type type = Nullable.GetUnderlyingType(Type) ?? Type;
            MemberInfo[] members = InspectedMembers.Of(type);
            MemberInfo[] parts = members.Where(InspectedMembers.CanWrite).ToArray();
            ConstructorInfo made = null;
            if (parts.Length == 0)
                foreach (ConstructorInfo ctor in type.GetConstructors().OrderByDescending(c => c.GetParameters().Length))
                {
                    MemberInfo[] taken = ctor.GetParameters().Select(p => members.FirstOrDefault(m =>
                        string.Equals(m.Name, p.Name, StringComparison.OrdinalIgnoreCase) && InspectedMembers.TypeOf(m) == p.ParameterType)).ToArray();
                    if (taken.Length == 0 || taken.Contains(null)) continue;
                    made = ctor;
                    parts = taken;
                    break;
                }
            var list = new List<InspectedValue>();
            foreach (MemberInfo member in parts)
            {
                MemberInfo part = member;
                Action<object> change = v =>
                {
                    object whole = Get() ?? Activator.CreateInstance(type);
                    if (made == null) InspectedMembers.Set(part, whole, v);   // a boxed copy
                    else whole = made.Invoke(parts.Select(p => p == part ? v : InspectedMembers.Get(p, whole)).ToArray());
                    Set(whole);
                };
                list.Add(new InspectedValue(member.Name, InspectedMembers.TypeOf(member), Depth + 1,
                    () => { object whole = Get(); return whole == null ? null : InspectedMembers.Get(part, whole); }, CanWrite ? change : null, Root));
            }
            return list;
        }
    }

    /// <summary>What an inspector finds in an object by reflection, and which members it leaves out.</summary>
    internal static class InspectedMembers
    {
        // machinery, back references and cycles: not properties a user sets
        private static readonly HashSet<string> SkippedNames = new HashSet<string>
        {
            "Parent", "Figure", "Sync", "SyncRoot", "RenderManager", "LastRender", "LastRenderPixelRect", "Benchmark", "PlotControl", "Input", "Host",
            "Owner", "Plottable", "Typeface", "Font", "Image", "Tag", "Add", "SharedX", "SharedY", "SharedView", "PlottableList", "Window", "FrameUpdates",
        };

        private static readonly HashSet<string> SkippedTypes = new HashSet<string>
        {
            "AtlasPlot.Figure", "AtlasPlot.Interactivity.UserInputProcessor", "AtlasPlot.Interactivity.FigureHost",
            "ScottPlot.RenderManager", "ScottPlot.PlottableAdder", "ScottPlot.RenderDetails", "ScottPlot.LayoutManager",
        };

        private static readonly Dictionary<Type, MemberInfo[]> members = new Dictionary<Type, MemberInfo[]>();
        private static readonly Dictionary<Type, List<Type>> implementations = new Dictionary<Type, List<Type>>();

        /// <summary>The public properties and fields of <paramref name="type"/>, by name.</summary>
        public static MemberInfo[] Of(Type type)
        {
            MemberInfo[] found;
            lock (members) if (members.TryGetValue(type, out found)) return found;
            var list = new List<MemberInfo>();
            foreach (PropertyInfo p in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
            {
                if (p.GetIndexParameters().Length > 0 || p.GetGetMethod() == null || Skipped(p, p.PropertyType)) continue;
                if (list.Any(m => m.Name == p.Name)) continue;   // a `new` property hides the base one
                list.Add(p);
            }
            foreach (FieldInfo f in type.GetFields(BindingFlags.Public | BindingFlags.Instance)) if (!Skipped(f, f.FieldType)) list.Add(f);
            found = list.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToArray();
            lock (members) members[type] = found;
            return found;
        }

        private static bool Skipped(MemberInfo m, Type type)
        {
            if (SkippedNames.Contains(m.Name) || SkippedTypes.Contains(type.FullName ?? "")) return true;
            if (m.IsDefined(typeof(ObsoleteAttribute), true) || typeof(Delegate).IsAssignableFrom(type)) return true;
            // not browsable: reading it would make something (an axes' layer of shapes)
            var browsable = (BrowsableAttribute)Attribute.GetCustomAttribute(m, typeof(BrowsableAttribute));
            if (browsable != null && !browsable.Browsable) return true;
            return (type.Namespace ?? "").StartsWith("SkiaSharp", StringComparison.Ordinal) && !type.IsEnum;   // native objects
        }

        public static Type TypeOf(MemberInfo member)
        {
            var p = member as PropertyInfo;
            return p != null ? p.PropertyType : ((FieldInfo)member).FieldType;
        }

        public static bool CanWrite(MemberInfo member)
        {
            var p = member as PropertyInfo;
            if (p != null) return p.GetSetMethod() != null;
            var f = (FieldInfo)member;
            return !f.IsInitOnly && !f.IsLiteral;
        }

        public static object Get(MemberInfo member, object target)
        {
            var p = member as PropertyInfo;
            return p != null ? p.GetValue(target, null) : ((FieldInfo)member).GetValue(target);
        }

        public static void Set(MemberInfo member, object target, object value)
        {
            var p = member as PropertyInfo;
            if (p != null) p.SetValue(target, value, null);
            else ((FieldInfo)member).SetValue(target, value);
        }

        /// <summary>True for the objects of the plotting libraries: a tree opens them; streams and handles stay closed.</summary>
        public static bool IsModel(Type type)
        {
            string ns = type.Namespace ?? "";
            return (ns.StartsWith("AtlasPlot", StringComparison.Ordinal) || ns.StartsWith("ScottPlot", StringComparison.Ordinal)) && !SkippedTypes.Contains(type.FullName ?? "");
        }

        public static bool IsCollection(Type type) { return type != typeof(string) && typeof(IEnumerable).IsAssignableFrom(type); }

        public static bool IsNumber(Type t)
        {
            return t == typeof(int) || t == typeof(float) || t == typeof(double) || t == typeof(long) || t == typeof(short) || t == typeof(byte)
                || t == typeof(uint) || t == typeof(ulong) || t == typeof(ushort) || t == typeof(sbyte) || t == typeof(decimal);
        }

        public static bool IsFontName(string name)
        {
            return name == "FontFamily" || name.EndsWith("FontName", StringComparison.Ordinal);
        }

        /// <summary>Public types with a parameterless constructor that are a <paramref name="type"/>, from the plotting libraries (colormaps, palettes, tick generators...).</summary>
        public static List<Type> Implementations(Type type)
        {
            List<Type> list;
            lock (implementations) if (implementations.TryGetValue(type, out list)) return list;
            list = new List<Type>();
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (!name.StartsWith("AtlasPlot", StringComparison.Ordinal) && !name.StartsWith("ScottPlot", StringComparison.Ordinal)) continue;
                Type[] types;
                try { types = assembly.GetExportedTypes(); }
                catch (Exception) { continue; }
                list.AddRange(types.Where(t => !t.IsAbstract && !t.IsInterface && !t.ContainsGenericParameters && type.IsAssignableFrom(t) && t.GetConstructor(Type.EmptyTypes) != null));
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            lock (implementations) implementations[type] = list;
            return list;
        }

        /// <summary>A short text for an object: its type and its label (legend text, title, name).</summary>
        public static string Describe(object value)
        {
            Type type = value.GetType();
            foreach (string name in new[] { "LegendText", "Label", "Title", "Header", "Content", "Text", "Name" })
            {
                PropertyInfo p = null;
                try { p = type.GetProperty(name, BindingFlags.Public | BindingFlags.Instance); }
                catch (AmbiguousMatchException) { }
                if (p == null || p.PropertyType != typeof(string) || p.GetIndexParameters().Length > 0) continue;
                string text;
                try { text = p.GetValue(value, null) as string; }
                catch (Exception) { continue; }
                if (string.IsNullOrWhiteSpace(text)) continue;
                text = text.Replace('\n', ' ');
                return type.Name + " \"" + (text.Length > 40 ? text.Substring(0, 40) + "…" : text) + "\"";
            }
            return type.Name;
        }

        /// <summary>A value as text: numbers as code writes them, line ends as \n.</summary>
        public static string Format(object value)
        {
            if (value == null) return "";
            var text = value as string;
            if (text != null) return text.Replace("\\", "\\\\").Replace("\r", "").Replace("\n", "\\n");
            var f = value as IFormattable;
            return f != null && !(value is Enum) ? f.ToString(null, CultureInfo.InvariantCulture) : value.ToString();
        }

        /// <summary>Reads what <see cref="Format"/> writes; throws when <paramref name="text"/> is no <paramref name="type"/>.</summary>
        public static object Parse(string text, Type type)
        {
            if (type == typeof(string)) return Unescape(text);
            if (type.IsEnum) return Enum.Parse(type, text, true);
            string t = text.Trim();
            if (type == typeof(float) || type == typeof(double))
            {
                double d = t == "∞" ? double.PositiveInfinity : t == "-∞" ? double.NegativeInfinity : double.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture);
                return type == typeof(float) ? (object)(float)d : d;
            }
            return Convert.ChangeType(decimal.Parse(t, NumberStyles.Float, CultureInfo.InvariantCulture), type, CultureInfo.InvariantCulture);
        }

        private static string Unescape(string text)
        {
            var s = new System.Text.StringBuilder();
            for (int i = 0; i < text.Length; i++)
            {
                bool escape = text[i] == '\\' && i + 1 < text.Length && (text[i + 1] == 'n' || text[i + 1] == '\\');
                s.Append(!escape ? text[i] : text[i + 1] == 'n' ? '\n' : '\\');
                if (escape) i++;
            }
            return s.ToString();
        }
    }
}
