using System;
using System.Collections.Generic;
using System.Linq;
using Color = ScottPlot.Color;
using Coordinates = ScottPlot.Coordinates;

namespace AtlasPlot.Shapes
{
    /// <summary>
    /// The values a shape of your own keeps besides its box, style and text: written by <see cref="Shape2D.WriteData"/> and
    /// read by <see cref="Shape2D.ReadData"/>. The same values go to JSON, into copies, and into undo and redo. A value that is
    /// missing (a file of an older version) reads as the fallback given.
    /// </summary>
    public sealed class ShapeData
    {
        // double, bool, string, null, List<object>, Dictionary<string, object>: what JSON holds
        private readonly Dictionary<string, object> values;

        /// <summary>No values.</summary>
        public ShapeData() : this(new Dictionary<string, object>()) { }

        internal ShapeData(Dictionary<string, object> values) { this.values = values; }

        /// <summary>How many values there are.</summary>
        public int Count { get { return values.Count; } }

        /// <summary>The names of the values.</summary>
        public IReadOnlyCollection<string> Keys { get { return values.Keys.ToList(); } }

        /// <summary>Whether there is a value named <paramref name="key"/>.</summary>
        public bool Contains(string key) { return values.ContainsKey(key); }

        /// <summary>Takes a value out.</summary>
        public bool Remove(string key) { return values.Remove(key); }

        /// <summary>Sets a number.</summary>
        public void Set(string key, double value) { values[key] = value; }

        /// <summary>Sets a true or false.</summary>
        public void Set(string key, bool value) { values[key] = value; }

        /// <summary>Sets a text, or null.</summary>
        public void Set(string key, string value) { values[key] = value; }

        /// <summary>Sets a color.</summary>
        public void Set(string key, Color value) { values[key] = value.ToHex(); }

        /// <summary>Sets a point.</summary>
        public void Set(string key, Coordinates value) { values[key] = Raw(value); }

        /// <summary>Sets a list of numbers.</summary>
        public void Set(string key, IEnumerable<double> value) { values[key] = value == null ? null : value.Cast<object>().ToList(); }

        /// <summary>Sets a list of texts.</summary>
        public void Set(string key, IEnumerable<string> value) { values[key] = value == null ? null : value.Cast<object>().ToList(); }

        /// <summary>Sets a list of points.</summary>
        public void Set(string key, IEnumerable<Coordinates> value) { values[key] = value == null ? null : value.Select(Raw).ToList(); }

        /// <summary>Sets bytes (a picture, a file), kept as base 64 text.</summary>
        public void Set(string key, byte[] value) { values[key] = value == null ? null : Convert.ToBase64String(value); }

        /// <summary>Sets a group of values.</summary>
        public void Set(string key, ShapeData value) { values[key] = value == null ? null : Copy(value.values); }

        /// <summary>Sets a list of groups of values.</summary>
        public void Set(string key, IEnumerable<ShapeData> value) { values[key] = value == null ? null : value.Select(d => (object)Copy(d.values)).ToList(); }

        /// <summary>Sets the name of a value of an enumeration.</summary>
        public void Set(string key, Enum value) { values[key] = value == null ? null : value.ToString(); }

        /// <summary>A number.</summary>
        public double GetDouble(string key, double fallback = 0) { object v = Get(key); return v is double ? (double)v : fallback; }

        /// <summary>A whole number.</summary>
        public int GetInt(string key, int fallback = 0) { object v = Get(key); return v is double ? (int)Math.Round((double)v) : fallback; }

        /// <summary>A true or false.</summary>
        public bool GetBool(string key, bool fallback = false) { object v = Get(key); return v is bool ? (bool)v : fallback; }

        /// <summary>A text.</summary>
        public string GetString(string key, string fallback = null) { return Get(key) as string ?? fallback; }

        /// <summary>A color.</summary>
        public Color GetColor(string key, Color fallback)
        {
            string s = Get(key) as string;
            return s == null ? fallback : Color.FromHex(s);
        }

        /// <summary>A point.</summary>
        public Coordinates GetCoordinates(string key, Coordinates fallback) { return Point(Get(key)) ?? fallback; }

        /// <summary>A list of numbers; empty when there is none.</summary>
        public double[] GetDoubles(string key) { return List(key).OfType<double>().ToArray(); }

        /// <summary>A list of texts; empty when there is none.</summary>
        public string[] GetStrings(string key) { return List(key).Select(v => v as string).ToArray(); }

        /// <summary>A list of points; empty when there is none.</summary>
        public Coordinates[] GetPoints(string key) { return List(key).Select(Point).Where(p => p.HasValue).Select(p => p.Value).ToArray(); }

        /// <summary>Bytes, or null.</summary>
        public byte[] GetBytes(string key)
        {
            string s = Get(key) as string;
            return s == null ? null : Convert.FromBase64String(s);
        }

        /// <summary>A group of values, or null.</summary>
        public ShapeData GetData(string key)
        {
            var d = Get(key) as Dictionary<string, object>;
            return d == null ? null : new ShapeData(d);
        }

        /// <summary>A list of groups of values; empty when there is none.</summary>
        public ShapeData[] GetList(string key) { return List(key).OfType<Dictionary<string, object>>().Select(d => new ShapeData(d)).ToArray(); }

        /// <summary>A value of an enumeration.</summary>
        public T GetEnum<T>(string key, T fallback) where T : struct
        {
            T value;
            string s = Get(key) as string;
            return s != null && Enum.TryParse(s, out value) ? value : fallback;
        }

        /// <summary>A copy, down to the last list.</summary>
        public ShapeData Clone() { return new ShapeData(Copy(values)); }

        /// <summary>Whether <paramref name="other"/> has the same values.</summary>
        public bool SameAs(ShapeData other) { return other != null && Same(values, other.values); }

        /// <summary>The values for JSON, which has no NaN and no infinity: they are written as null, and read as the fallback.</summary>
        internal Dictionary<string, object> ForJson() { return (Dictionary<string, object>)Finite(values); }

        private object Get(string key)
        {
            object v;
            return values.TryGetValue(key, out v) ? v : null;
        }

        private List<object> List(string key) { return Get(key) as List<object> ?? new List<object>(); }

        private static object Raw(Coordinates p) { return new List<object> { p.X, p.Y }; }

        private static Coordinates? Point(object v)
        {
            var l = v as List<object>;
            return l != null && l.Count == 2 && l[0] is double && l[1] is double ? new Coordinates((double)l[0], (double)l[1]) : (Coordinates?)null;
        }

        private static Dictionary<string, object> Copy(Dictionary<string, object> d) { return d.ToDictionary(kv => kv.Key, kv => CopyOf(kv.Value)); }

        private static object CopyOf(object v)
        {
            var d = v as Dictionary<string, object>;
            if (d != null) return Copy(d);
            var l = v as List<object>;
            return l != null ? l.Select(CopyOf).ToList() : v;
        }

        private static object Finite(object v)
        {
            var d = v as Dictionary<string, object>;
            if (d != null) return d.ToDictionary(kv => kv.Key, kv => Finite(kv.Value));
            var l = v as List<object>;
            if (l != null) return l.Select(Finite).ToList();
            return v is double && (double.IsNaN((double)v) || double.IsInfinity((double)v)) ? null : v;
        }

        private static bool Same(object a, object b)
        {
            var da = a as Dictionary<string, object>;
            var db = b as Dictionary<string, object>;
            if (da != null && db != null)
            {
                object other;
                return da.Count == db.Count && da.All(kv => db.TryGetValue(kv.Key, out other) && Same(kv.Value, other));
            }
            var la = a as List<object>;
            var lb = b as List<object>;
            if (la != null && lb != null) return la.Count == lb.Count && la.Zip(lb, Same).All(x => x);
            return Equals(a, b);
        }
    }
}
