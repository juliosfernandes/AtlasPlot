using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing.Design;
using System.Globalization;
using System.Linq;
using System.Reflection;

namespace AtlasPlot.WinForms.Inspection
{
    /// <summary>
    /// The converter and the editor an inspector uses for a type: colors (text #RRGGBBAA, a color dialog, a swatch),
    /// font names (installed families), font objects (a font dialog), line patterns and marker shapes (drawn in the
    /// list), colormaps and palettes (drawn), any interface or abstract type (a list of its implementations), structs
    /// (edited part by part), collections (their items) and objects (expanded).
    /// </summary>
    internal static class Adapters
    {
        public static TypeConverter ConverterFor(Type type, string name)
        {
            Type underlying = Nullable.GetUnderlyingType(type);
            if (underlying != null) return new NullableAdapter(underlying, ConverterFor(underlying, name));

            if (type == typeof(ScottPlot.Color)) return new ColorConverter();
            if (type == typeof(ScottPlot.LinePattern)) return new LinePatternConverter();
            if (type == typeof(string) && IsFontName(name)) return new FontNameConverter();
            if (type == typeof(string) || type.IsPrimitive || type == typeof(decimal) || type.IsEnum)
                return TypeDescriptor.GetConverter(type);
            if (type.IsArray || Members.IsCollection(type)) return new CollectionConverter();
            if (type.IsInterface || type.IsAbstract) return new ImplementationConverter(type);
            if (type.IsValueType) return new StructConverter(type);
            if (Browsable(type)) return new ObjectConverter();
            return TypeDescriptor.GetConverter(type);
        }

        public static UITypeEditor EditorFor(Type type, string name)
        {
            Type t = Nullable.GetUnderlyingType(type) ?? type;
            if (t == typeof(ScottPlot.Color)) return new ColorEditor();
            if (t == typeof(ScottPlot.LinePattern)) return new LinePatternEditor();
            if (t == typeof(ScottPlot.MarkerShape)) return new MarkerShapeEditor();
            if (typeof(ScottPlot.IColormap).IsAssignableFrom(t)) return new ColormapEditor();
            if (typeof(ScottPlot.IPalette).IsAssignableFrom(t)) return new PaletteEditor();
            if (!t.IsValueType && FontEditor.Handles(t)) return new FontEditor();
            return null;
        }

        /// <summary>Strings that name a font family.</summary>
        public static bool IsFontName(string name)
        {
            return name == "FontName" || name == "FontFamily" || name == "Typeface" || name.EndsWith("FontName", StringComparison.Ordinal);
        }

        // objects of the plotting libraries (and vectors) expand; others (streams, native handles) do not
        public static bool Browsable(Type type)
        {
            string ns = type.Namespace ?? "";
            return ns.StartsWith("AtlasPlot") || ns.StartsWith("ScottPlot") || ns.StartsWith("System.Numerics");
        }

        /// <summary>Public types with a parameterless constructor that implement <paramref name="type"/>, from the plotting libraries.</summary>
        public static IReadOnlyList<Type> Implementations(Type type)
        {
            List<Type> list;
            lock (implementations)
                if (implementations.TryGetValue(type, out list)) return list;
            list = new List<Type>();
            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                string name = assembly.GetName().Name;
                if (!name.StartsWith("AtlasPlot") && !name.StartsWith("ScottPlot")) continue;
                Type[] types;
                try { types = assembly.GetExportedTypes(); }
                catch (Exception) { continue; }
                foreach (Type t in types)
                    if (!t.IsAbstract && !t.IsInterface && !t.ContainsGenericParameters && type.IsAssignableFrom(t)
                        && t.GetConstructor(Type.EmptyTypes) != null)
                        list.Add(t);
            }
            list.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
            lock (implementations) implementations[type] = list;
            return list;
        }

        private static readonly Dictionary<Type, List<Type>> implementations = new Dictionary<Type, List<Type>>();
    }

    #region converters

    /// <summary>Expands an object into its members.</summary>
    internal class ObjectConverter : TypeConverter
    {
        public override bool GetPropertiesSupported(ITypeDescriptorContext context) { return true; }

        public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext context, object value, Attribute[] attributes)
        {
            return Members.Describe(value);
        }

        public override bool CanConvertTo(ITypeDescriptorContext context, Type destinationType) { return destinationType == typeof(string); }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string)) return value == null ? "(none)" : Members.Describe(value, value.GetType().Name);
            return base.ConvertTo(context, culture, value, destinationType);
        }
    }

    /// <summary>
    /// A struct edited part by part: the grid rebuilds it from its parts, setting the writable ones on a copy or
    /// calling the constructor whose parameters have the parts' names (Coordinates3D(x, y, z), PixelPadding(...)).
    /// </summary>
    internal sealed class StructConverter : ObjectConverter
    {
        private readonly Type type;

        public StructConverter(Type type) { this.type = type; }

        public override bool GetCreateInstanceSupported(ITypeDescriptorContext context) { return true; }

        public override object CreateInstance(ITypeDescriptorContext context, IDictionary values)
        {
            object current = context != null && context.PropertyDescriptor != null && context.Instance != null
                ? context.PropertyDescriptor.GetValue(context.Instance) : null;
            object box = current ?? Activator.CreateInstance(type);
            MemberInfo[] members = Members.Of(type);
            if (members.Where(m => values.Contains(m.Name)).All(Members.CanWrite))
            {
                foreach (MemberInfo m in members)
                    if (values.Contains(m.Name)) Members.Set(m, box, values[m.Name]);
                return box;
            }
            // read-only parts: a constructor that takes them by name
            foreach (ConstructorInfo ctor in type.GetConstructors())
            {
                ParameterInfo[] ps = ctor.GetParameters();
                if (ps.Length == 0) continue;
                var args = new object[ps.Length];
                bool ok = true;
                for (int i = 0; i < ps.Length && ok; i++)
                {
                    string key = values.Keys.Cast<string>().FirstOrDefault(k => string.Equals(k, ps[i].Name, StringComparison.OrdinalIgnoreCase));
                    if (key == null || (values[key] != null && !ps[i].ParameterType.IsInstanceOfType(values[key]))) { ok = false; break; }
                    args[i] = values[key];
                }
                if (ok) return ctor.Invoke(args);
            }
            return box;
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string)) return value == null ? "" : value.ToString();
            return base.ConvertTo(context, culture, value, destinationType);
        }
    }

    /// <summary>ScottPlot colors: #RRGGBB or #RRGGBBAA (or r, g, b[, a]); the parts R, G, B, A expand.</summary>
    internal sealed class ColorConverter : TypeConverter
    {
        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType) { return sourceType == typeof(string); }
        public override bool CanConvertTo(ITypeDescriptorContext context, Type destinationType) { return destinationType == typeof(string); }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            var text = (value as string ?? "").Trim();
            if (text.StartsWith("#")) text = text.Substring(1);
            byte[] parts;
            if (text.Contains(","))
                parts = text.Split(',').Select(s => byte.Parse(s.Trim(), CultureInfo.InvariantCulture)).ToArray();
            else if (text.Length == 6 || text.Length == 8)
                parts = Enumerable.Range(0, text.Length / 2).Select(i => byte.Parse(text.Substring(2 * i, 2), NumberStyles.HexNumber)).ToArray();
            else
            {
                // a known name (Red, SteelBlue...)
                System.Drawing.Color named = System.Drawing.Color.FromName(value as string ?? "");
                if (!named.IsKnownColor) throw new FormatException("A color is #RRGGBB, #RRGGBBAA, r, g, b[, a] or a name.");
                return new ScottPlot.Color(named.R, named.G, named.B, named.A);
            }
            if (parts.Length < 3 || parts.Length > 4) throw new FormatException("A color is #RRGGBB, #RRGGBBAA or r, g, b[, a].");
            return new ScottPlot.Color(parts[0], parts[1], parts[2], parts.Length == 4 ? parts[3] : (byte)255);
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is ScottPlot.Color) return Text((ScottPlot.Color)value);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public static string Text(ScottPlot.Color c)
        {
            return "#" + c.R.ToString("X2") + c.G.ToString("X2") + c.B.ToString("X2") + (c.A == 255 ? "" : c.A.ToString("X2"));
        }

        public override bool GetPropertiesSupported(ITypeDescriptorContext context) { return true; }

        public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext context, object value, Attribute[] attributes)
        {
            return new PropertyDescriptorCollection(new PropertyDescriptor[]
            {
                new PartDescriptor("R", typeof(ScottPlot.Color), typeof(byte), v => ((ScottPlot.Color)v).R),
                new PartDescriptor("G", typeof(ScottPlot.Color), typeof(byte), v => ((ScottPlot.Color)v).G),
                new PartDescriptor("B", typeof(ScottPlot.Color), typeof(byte), v => ((ScottPlot.Color)v).B),
                new PartDescriptor("A", typeof(ScottPlot.Color), typeof(byte), v => ((ScottPlot.Color)v).A),
            }, true);
        }

        public override bool GetCreateInstanceSupported(ITypeDescriptorContext context) { return true; }

        public override object CreateInstance(ITypeDescriptorContext context, IDictionary values)
        {
            return new ScottPlot.Color((byte)values["R"], (byte)values["G"], (byte)values["B"], (byte)values["A"]);
        }
    }

    /// <summary>A part of a value rebuilt by its converter's CreateInstance (the grid never calls SetValue on it).</summary>
    internal sealed class PartDescriptor : PropertyDescriptor
    {
        private readonly Type owner, type;
        private readonly Func<object, object> get;

        public PartDescriptor(string name, Type owner, Type type, Func<object, object> get) : base(name, null)
        {
            this.owner = owner;
            this.type = type;
            this.get = get;
        }

        public override Type ComponentType { get { return owner; } }
        public override Type PropertyType { get { return type; } }
        public override bool IsReadOnly { get { return false; } }
        public override object GetValue(object component) { return component == null ? null : get(component); }
        public override void SetValue(object component, object value) { }
        public override bool CanResetValue(object component) { return false; }
        public override void ResetValue(object component) { }
        public override bool ShouldSerializeValue(object component) { return false; }
    }

    /// <summary>ScottPlot line patterns (a struct with a few named values): a list, drawn by <see cref="LinePatternEditor"/>.</summary>
    internal sealed class LinePatternConverter : TypeConverter
    {
        public static readonly ScottPlot.LinePattern[] Values =
        {
            ScottPlot.LinePattern.Solid, ScottPlot.LinePattern.Dashed, ScottPlot.LinePattern.DenselyDashed, ScottPlot.LinePattern.Dotted,
        };

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return true; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return true; }
        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context) { return new StandardValuesCollection(Values); }
        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType) { return sourceType == typeof(string); }
        public override bool CanConvertTo(ITypeDescriptorContext context, Type destinationType) { return destinationType == typeof(string); }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            string text = (value as string ?? "").Trim();
            foreach (ScottPlot.LinePattern p in Values)
                if (string.Equals(p.Name, text, StringComparison.OrdinalIgnoreCase)) return p;
            throw new FormatException("A line pattern is Solid, Dashed, DenselyDashed or Dotted.");
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is ScottPlot.LinePattern)
            {
                var p = (ScottPlot.LinePattern)value;
                return string.IsNullOrEmpty(p.Name) ? "Custom" : p.Name;
            }
            return base.ConvertTo(context, culture, value, destinationType);
        }
    }

    /// <summary>Font names: the families installed on this computer (any other name can be typed).</summary>
    internal sealed class FontNameConverter : StringConverter
    {
        private static string[] names;

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return true; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return false; }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            if (names == null) names = System.Drawing.FontFamily.Families.Select(f => f.Name).ToArray();
            return new StandardValuesCollection(names);
        }
    }

    /// <summary>
    /// A property typed by an interface or an abstract class (IColormap, IPalette, IMarker, ITickGenerator...): a list
    /// of the implementations with a parameterless constructor, a new one made when picked; the current one expands.
    /// </summary>
    internal sealed class ImplementationConverter : ObjectConverter
    {
        private readonly Type type;

        public ImplementationConverter(Type type) { this.type = type; }

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return Adapters.Implementations(type).Count > 0; }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return true; }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            var values = new List<object>();
            object current = context != null && context.PropertyDescriptor != null && context.Instance != null
                ? context.PropertyDescriptor.GetValue(context.Instance) : null;
            foreach (Type t in Adapters.Implementations(type))
            {
                if (current != null && current.GetType() == t) { values.Add(current); continue; }
                try { values.Add(Activator.CreateInstance(t)); }
                catch (Exception) { }   // a constructor that needs more than it says
            }
            return new StandardValuesCollection(values);
        }

        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType) { return sourceType == typeof(string); }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            string text = (value as string ?? "").Trim();
            foreach (Type t in Adapters.Implementations(type))
                if (Name(t) == text || t.Name == text) return Activator.CreateInstance(t);
            throw new FormatException("No " + type.Name + " named " + text);
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string)) return value == null ? "(none)" : Name(value.GetType());
            return base.ConvertTo(context, culture, value, destinationType);
        }

        // the type's name, with its namespace inside the library when it says something (ScottPlot.Colormaps.Viridis: "Colormaps.Viridis")
        private static string Name(Type t)
        {
            string ns = t.Namespace ?? "";
            int dot = ns.IndexOf('.');
            return dot < 0 ? t.Name : ns.Substring(dot + 1) + "." + t.Name;
        }
    }

    /// <summary>Arrays and lists: "double[400]"; up to 200 items expand, each editable in place.</summary>
    internal sealed class CollectionConverter : TypeConverter
    {
        private const int MaxItems = 200;

        public override bool CanConvertTo(ITypeDescriptorContext context, Type destinationType) { return destinationType == typeof(string); }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType != typeof(string)) return base.ConvertTo(context, culture, value, destinationType);
            if (value == null) return "(none)";
            var array = value as Array;
            if (array != null) return value.GetType().GetElementType().Name + "[" + array.Length + "]";
            var list = value as ICollection;
            return Pretty(value.GetType()) + (list != null ? " (" + list.Count + ")" : "");
        }

        private static string Pretty(Type t)
        {
            if (!t.IsGenericType) return t.Name;
            string name = t.Name.Substring(0, t.Name.IndexOf('`'));
            return name + "<" + string.Join(", ", t.GetGenericArguments().Select(a => a.Name)) + ">";
        }

        public override bool GetPropertiesSupported(ITypeDescriptorContext context) { return true; }

        public override PropertyDescriptorCollection GetProperties(ITypeDescriptorContext context, object value, Attribute[] attributes)
        {
            var list = value as IList;
            if (list == null) return PropertyDescriptorCollection.Empty;
            Type element = value.GetType().IsArray ? value.GetType().GetElementType()
                : value.GetType().IsGenericType ? value.GetType().GetGenericArguments()[0] : typeof(object);
            var items = new List<PropertyDescriptor>();
            for (int i = 0; i < Math.Min(list.Count, MaxItems); i++) items.Add(new ItemDescriptor(i, element, value.GetType()));
            return new PropertyDescriptorCollection(items.ToArray(), true);
        }
    }

    /// <summary>Item i of a list or an array, changed in place.</summary>
    internal sealed class ItemDescriptor : PropertyDescriptor
    {
        private readonly int index;
        private readonly Type type, owner;

        public ItemDescriptor(int index, Type type, Type owner) : base("[" + index + "]", null)
        {
            this.index = index;
            this.type = type;
            this.owner = owner;
        }

        public override Type ComponentType { get { return owner; } }
        public override Type PropertyType { get { return type; } }
        public override bool IsReadOnly { get { return false; } }
        public override TypeConverter Converter { get { return Adapters.ConverterFor(type, ""); } }
        public override object GetEditor(Type editorBaseType) { return Adapters.EditorFor(type, "") ?? base.GetEditor(editorBaseType); }

        public override object GetValue(object component)
        {
            var list = component as IList;
            return list != null && index < list.Count ? list[index] : null;
        }

        public override void SetValue(object component, object value)
        {
            var list = component as IList;
            if (list == null || index >= list.Count) return;
            list[index] = value;
            OnValueChanged(component, EventArgs.Empty);
            InspectorChanges.Raise(component);
        }

        public override bool CanResetValue(object component) { return false; }
        public override void ResetValue(object component) { }
        public override bool ShouldSerializeValue(object component) { return false; }
    }

    /// <summary>A nullable value: empty text is null; otherwise the converter of the underlying type.</summary>
    internal sealed class NullableAdapter : TypeConverter
    {
        private readonly Type type;
        private readonly TypeConverter inner;

        public NullableAdapter(Type type, TypeConverter inner)
        {
            this.type = type;
            this.inner = inner;
        }

        public override bool CanConvertFrom(ITypeDescriptorContext context, Type sourceType) { return sourceType == typeof(string) || inner.CanConvertFrom(context, sourceType); }
        public override bool CanConvertTo(ITypeDescriptorContext context, Type destinationType) { return destinationType == typeof(string) || inner.CanConvertTo(context, destinationType); }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            var text = value as string;
            if (text != null && text.Trim().Length == 0) return null;
            return inner.ConvertFrom(context, culture, value);
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (value == null && destinationType == typeof(string)) return "";
            return inner.ConvertTo(context, culture, value, destinationType);
        }

        public override bool GetStandardValuesSupported(ITypeDescriptorContext context) { return inner.GetStandardValuesSupported(context); }
        public override bool GetStandardValuesExclusive(ITypeDescriptorContext context) { return false; }

        public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext context)
        {
            var values = new List<object> { null };
            StandardValuesCollection v = inner.GetStandardValues(context);
            if (v != null) foreach (object o in v) values.Add(o);
            return new StandardValuesCollection(values);
        }
    }

    #endregion
}
