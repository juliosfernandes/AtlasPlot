using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;
using SkiaSharp;

namespace AtlasPlot.Designer.Code
{
    /// <summary>The C# code of a value the designer writes: literals, enums, colors, margins, sizes of rows, and structs.</summary>
    public static class CodeValues
    {
        /// <summary>
        /// The code of <paramref name="value"/> as a <paramref name="type"/>, or null when the designer cannot write it
        /// (an object of its own, a delegate): then the property keeps the code it had.
        /// </summary>
        public static string ToCode(object value, Type type, TypeResolver names)
        {
            if (value == null) return type.IsValueType && Nullable.GetUnderlyingType(type) == null ? null : "null";
            Type bare = Nullable.GetUnderlyingType(type) ?? type;
            if (bare == typeof(object)) bare = value.GetType();
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (value is string) return CSharpText.Quote((string)value);
            if (value is bool) return (bool)value ? "true" : "false";
            if (value is char) return "'" + CSharpText.Quote(value.ToString()).Trim('"').Replace("'", "\\'") + "'";
            if (value is float) return Real((float)value, "f", "R");
            if (value is double) return Real((double)value, "d", "R");
            if (value is decimal) return ((decimal)value).ToString(inv) + "m";
            if (value is int || value is short || value is byte || value is sbyte || value is ushort) return System.Convert.ToInt64(value, inv).ToString(inv);
            if (value is long) return ((long)value).ToString(inv) + "L";
            if (value is uint) return ((uint)value).ToString(inv) + "u";
            if (value is ulong) return ((ulong)value).ToString(inv) + "ul";
            if (value is Enum) return EnumCode((Enum)value, names);
            if (value is ScottPlot.Color)
            {
                SKColor c = ((ScottPlot.Color)value).ToSKColor();
                string hex = "#" + c.Red.ToString("X2") + c.Green.ToString("X2") + c.Blue.ToString("X2") + (c.Alpha == 255 ? "" : c.Alpha.ToString("X2"));
                return "new " + names.NameOf(typeof(ScottPlot.Color)) + "(\"" + hex + "\")";
            }
            if (value is Thickness)
            {
                var t = (Thickness)value;
                string name = names.NameOf(typeof(Thickness));
                if (t.Left == t.Top && t.Top == t.Right && t.Right == t.Bottom) return "new " + name + "(" + Real(t.Left, "f", "R") + ")";
                if (t.Left == t.Right && t.Top == t.Bottom) return "new " + name + "(" + Real(t.Left, "f", "R") + ", " + Real(t.Top, "f", "R") + ")";
                return "new " + name + "(" + string.Join(", ", new[] { t.Left, t.Top, t.Right, t.Bottom }.Select(v => Real(v, "f", "R"))) + ")";
            }
            if (value is GridLength) return GridLengthCode((GridLength)value, names);
            var inlines = value as AtlasPlot.Controls.Documents.InlineCollection;
            if (inlines != null)
            {
                bool beyond;
                return InlineCode.Write(InlineCode.Read(inlines, out beyond), names) ?? "null";
            }
            if (value is Uri)
            {
                var uri = (Uri)value;
                string made = "new " + names.NameOf(typeof(Uri)) + "(" + CSharpText.Quote(uri.OriginalString);
                return made + (uri.IsAbsoluteUri ? ")" : ", " + names.NameOf(typeof(UriKind)) + ".Relative)");
            }
            if (value is RowDefinitions) return "new " + names.NameOf(typeof(RowDefinitions)) + "(\"" + string.Join(",", ((RowDefinitions)value).Select(r => GridText(r.Height))) + "\")";
            if (value is ColumnDefinitions) return "new " + names.NameOf(typeof(ColumnDefinitions)) + "(\"" + string.Join(",", ((ColumnDefinitions)value).Select(c => GridText(c.Width))) + "\")";
            if (bare.IsValueType) return StructCode(value, bare, names);
            return null;
        }

        private static string Real(double v, string suffix, string format)
        {
            CultureInfo inv = CultureInfo.InvariantCulture;
            if (double.IsNaN(v)) return suffix == "f" ? "float.NaN" : "double.NaN";
            if (double.IsPositiveInfinity(v)) return suffix == "f" ? "float.PositiveInfinity" : "double.PositiveInfinity";
            if (double.IsNegativeInfinity(v)) return suffix == "f" ? "float.NegativeInfinity" : "double.NegativeInfinity";
            string s = suffix == "f" ? ((float)v).ToString(format, inv) : v.ToString(format, inv);
            if (suffix == "d") return s.IndexOfAny(new[] { '.', 'E', 'e' }) >= 0 ? s : s + "d";
            return s + suffix;
        }

        private static string EnumCode(Enum value, TypeResolver names)
        {
            Type t = value.GetType();
            string name = names.NameOf(t);
            if (Enum.IsDefined(t, value)) return name + "." + value;
            if (t.IsDefined(typeof(FlagsAttribute), false))
            {
                long bits = System.Convert.ToInt64(value, CultureInfo.InvariantCulture);
                var parts = new List<string>();
                foreach (object v in Enum.GetValues(t))
                {
                    long b = System.Convert.ToInt64(v, CultureInfo.InvariantCulture);
                    if (b != 0 && (bits & b) == b && (b & (b - 1)) == 0) { parts.Add(name + "." + v); bits &= ~b; }
                }
                if (bits == 0 && parts.Count > 0) return string.Join(" | ", parts);
            }
            return "(" + name + ")" + System.Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);
        }

        private static string GridLengthCode(GridLength g, TypeResolver names)
        {
            string name = names.NameOf(typeof(GridLength));
            if (g.GridUnitType == GridUnitType.Auto) return name + ".Auto";
            if (g.GridUnitType == GridUnitType.Star && g.Value == 1) return name + ".Star";
            string v = Real(g.Value, "d", "R");
            return g.GridUnitType == GridUnitType.Star ? "new " + name + "(" + v + ", " + names.NameOf(typeof(GridUnitType)) + ".Star)" : "new " + name + "(" + v + ")";
        }

        /// <summary>A size of a row or column as the text of Grid definitions: "Auto", "120", "*", "2*".</summary>
        public static string GridText(GridLength g)
        {
            string v = g.Value.ToString("R", CultureInfo.InvariantCulture);
            if (g.GridUnitType == GridUnitType.Auto) return "Auto";
            if (g.GridUnitType == GridUnitType.Star) return g.Value == 1 ? "*" : v + "*";
            return v;
        }

        // a struct by the constructor whose parameters are named as its properties: new Pixel(10f, 20f)
        private static string StructCode(object value, Type type, TypeResolver names)
        {
            foreach (ConstructorInfo ctor in type.GetConstructors().OrderByDescending(c => c.GetParameters().Length))
            {
                ParameterInfo[] ps = ctor.GetParameters();
                if (ps.Length == 0) continue;
                var args = new List<string>();
                foreach (ParameterInfo p in ps)
                {
                    PropertyInfo prop = type.GetProperty(p.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                    FieldInfo field = prop == null ? type.GetField(p.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase) : null;
                    Type pt = prop != null ? prop.PropertyType : field != null ? field.FieldType : null;
                    if (pt != p.ParameterType) { args = null; break; }
                    object part = prop != null ? prop.GetValue(value) : field.GetValue(value);
                    string code = ToCode(part, pt, names);
                    if (code == null) { args = null; break; }
                    args.Add(code);
                }
                if (args == null) continue;
                // made again from these, it is the same
                try
                {
                    object again = ctor.Invoke(ps.Select((p, i) => p.ParameterType.IsInstanceOfType(Parts(value, type, ps)[i]) ? Parts(value, type, ps)[i] : null).ToArray());
                    if (!Equals(again, value)) continue;
                }
                catch (Exception) { continue; }
                return "new " + names.NameOf(type) + "(" + string.Join(", ", args) + ")";
            }
            return null;
        }

        private static object[] Parts(object value, Type type, ParameterInfo[] ps)
        {
            return ps.Select(p =>
            {
                PropertyInfo prop = type.GetProperty(p.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                if (prop != null) return prop.GetValue(value);
                FieldInfo field = type.GetField(p.Name, BindingFlags.Public | BindingFlags.Instance | BindingFlags.IgnoreCase);
                return field != null ? field.GetValue(value) : null;
            }).ToArray();
        }

        /// <summary>True when the two values are the same for the designer (lists of rows compared by their sizes).</summary>
        public static bool Same(object a, object b)
        {
            if (Equals(a, b)) return true;
            if (a == null || b == null) return false;
            if (a is RowDefinitions && b is RowDefinitions)
                return ((RowDefinitions)a).Select(r => GridText(r.Height)).SequenceEqual(((RowDefinitions)b).Select(r => GridText(r.Height)));
            if (a is ColumnDefinitions && b is ColumnDefinitions)
                return ((ColumnDefinitions)a).Select(r => GridText(r.Width)).SequenceEqual(((ColumnDefinitions)b).Select(r => GridText(r.Width)));
            return false;
        }
    }
}
