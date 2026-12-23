using System;
using System.Globalization;
using System.Reflection;
using Color = ScottPlot.Color;

namespace AtlasPlot.Xml
{
    /// <summary>Reads the values of a page that have no <c>Parse(string)</c> of their own.</summary>
    public static class ValueParsers
    {
        /// <summary>A color: "#RRGGBB", "#RRGGBBAA", or the name of one of ScottPlot's <c>Colors</c> ("Orange").</summary>
        [ValueParser]
        public static Color ParseColor(string text)
        {
            string t = (text ?? "").Trim();
            if (t.StartsWith("#", StringComparison.Ordinal)) return Color.FromHex(t);
            PropertyInfo named = typeof(ScottPlot.Colors).GetProperty(t, BindingFlags.Public | BindingFlags.Static | BindingFlags.IgnoreCase);
            if (named != null && named.PropertyType == typeof(Color)) return (Color)named.GetValue(null, null);
            FieldInfo field = typeof(ScottPlot.Colors).GetField(t, BindingFlags.Public | BindingFlags.Static | BindingFlags.IgnoreCase);
            if (field != null && field.FieldType == typeof(Color)) return (Color)field.GetValue(null);
            throw new FormatException("Not a color: \"" + text + "\" (write #RRGGBB or a name such as Orange).");
        }
    }
}
