using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// The types a file of code can name: from its usings (and their aliases) and the assemblies loaded, those of the
    /// designer and those of the project. It also writes the shortest name of a type that the usings allow.
    /// </summary>
    public sealed class TypeResolver
    {
        private static readonly Dictionary<string, Type> Keywords = new Dictionary<string, Type>
        {
            { "bool", typeof(bool) }, { "byte", typeof(byte) }, { "sbyte", typeof(sbyte) }, { "char", typeof(char) },
            { "short", typeof(short) }, { "ushort", typeof(ushort) }, { "int", typeof(int) }, { "uint", typeof(uint) },
            { "long", typeof(long) }, { "ulong", typeof(ulong) }, { "float", typeof(float) }, { "double", typeof(double) },
            { "decimal", typeof(decimal) }, { "string", typeof(string) }, { "object", typeof(object) },
        };

        private readonly Dictionary<string, Type> cache = new Dictionary<string, Type>();
        private Dictionary<string, List<Type>> byFullName;
        private Dictionary<string, List<Type>> byName;

        /// <summary>A resolver for these usings.</summary>
        public TypeResolver(IEnumerable<string> namespaces, IDictionary<string, string> aliases)
        {
            Namespaces = new List<string>(namespaces ?? Enumerable.Empty<string>());
            Aliases = new Dictionary<string, string>(aliases ?? new Dictionary<string, string>());
        }

        /// <summary>The namespaces of the usings.</summary>
        public List<string> Namespaces { get; private set; }

        /// <summary>The aliases of the usings: "Color" → "ScottPlot.Color".</summary>
        public Dictionary<string, string> Aliases { get; private set; }

        /// <summary>Namespaces <see cref="NameOf"/> wanted that are not in the usings yet.</summary>
        public SortedSet<string> Added { get; } = new SortedSet<string>(StringComparer.Ordinal);

        /// <summary>The namespace of the class the file is in: its types and those of the namespaces above it need no using.</summary>
        public string OwnNamespace { get; set; }

        /// <summary>Forgets the types found, after assemblies were loaded.</summary>
        public void Reset()
        {
            cache.Clear();
            byFullName = null;
            byName = null;
        }

        private void Index()
        {
            if (byFullName != null) return;
            byFullName = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
            byName = new Dictionary<string, List<Type>>(StringComparer.Ordinal);
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a.IsDynamic) continue;
                foreach (Type t in TypesOf(a))
                {
                    if (t == null || !(t.IsPublic || t.IsNestedPublic)) continue;
                    string full = (t.FullName ?? t.Name).Replace('+', '.');
                    int tick = full.IndexOf('`');
                    if (tick >= 0) continue;   // generics are not named in the designer's code
                    Add(byFullName, full, t);
                    Add(byName, t.Name, t);
                }
            }
        }

        private static void Add(Dictionary<string, List<Type>> map, string key, Type t)
        {
            List<Type> list;
            if (!map.TryGetValue(key, out list)) map[key] = list = new List<Type>();
            // the last assembly loaded wins: a project loaded again after a build
            list.RemoveAll(x => x.FullName == t.FullName && x.Assembly.GetName().Name == t.Assembly.GetName().Name);
            list.Add(t);
        }

        /// <summary>The types of <paramref name="assembly"/> that can be loaded.</summary>
        public static IEnumerable<Type> TypesOf(Assembly assembly)
        {
            try { return assembly.GetTypes(); }
            catch (ReflectionTypeLoadException e) { return e.Types.Where(t => t != null); }
            catch (Exception) { return Enumerable.Empty<Type>(); }
        }

        /// <summary>The type named <paramref name="name"/> as the file would mean it, or null.</summary>
        public Type Resolve(string name)
        {
            if (string.IsNullOrEmpty(name)) return null;
            name = name.Replace(" ", "");
            if (name.StartsWith("global::", StringComparison.Ordinal)) name = name.Substring(8);
            Type found;
            if (cache.TryGetValue(name, out found)) return found;
            found = Find(name);
            cache[name] = found;
            return found;
        }

        private Type Find(string name)
        {
            Type t;
            if (Keywords.TryGetValue(name, out t)) return t;
            if (name.EndsWith("?", StringComparison.Ordinal))
            {
                Type inner = Resolve(name.Substring(0, name.Length - 1));
                return inner != null && inner.IsValueType ? typeof(Nullable<>).MakeGenericType(inner) : inner;
            }
            Index();
            string alias;
            int dot = name.IndexOf('.');
            string head = dot < 0 ? name : name.Substring(0, dot);
            if (Aliases.TryGetValue(head, out alias))
            {
                string full = dot < 0 ? alias : alias + name.Substring(dot);
                Type viaAlias = Exact(full);
                if (viaAlias != null) return viaAlias;
            }
            Type exact = Exact(name);
            if (exact != null) return exact;
            // the namespace of the class and those above it, then the usings
            if (!string.IsNullOrEmpty(OwnNamespace))
            {
                string ns = OwnNamespace;
                while (true)
                {
                    Type own = Exact(ns + "." + name);
                    if (own != null) return own;
                    int last = ns.LastIndexOf('.');
                    if (last < 0) break;
                    ns = ns.Substring(0, last);
                }
            }
            foreach (string ns in Namespaces)
            {
                Type inNs = Exact(ns + "." + name);
                if (inNs != null) return inNs;
            }
            return null;
        }

        private Type Exact(string full)
        {
            List<Type> list;
            return byFullName.TryGetValue(full, out list) && list.Count > 0 ? list[list.Count - 1] : null;
        }

        /// <summary>True if a namespace of that name exists among the types loaded.</summary>
        public bool IsNamespace(string name)
        {
            Index();
            string prefix = name + ".";
            return byFullName.Keys.Any(k => k.StartsWith(prefix, StringComparison.Ordinal));
        }

        /// <summary>
        /// The name to write for <paramref name="type"/>: its alias, its short name when its namespace is used (or can be
        /// added without making another type of that name ambiguous), else its full name.
        /// </summary>
        public string NameOf(Type type)
        {
            if (type == null) return "object";
            foreach (KeyValuePair<string, Type> k in Keywords) if (k.Value == type) return k.Key;
            Type nullable = Nullable.GetUnderlyingType(type);
            if (nullable != null) return NameOf(nullable) + "?";
            foreach (KeyValuePair<string, string> a in Aliases) if (a.Value == (type.FullName ?? "").Replace('+', '.')) return a.Key;
            if (type.IsNested) return NameOf(type.DeclaringType) + "." + type.Name;
            string ns = type.Namespace ?? "";
            Index();
            List<Type> same;
            byName.TryGetValue(type.Name, out same);
            bool aliased = Aliases.ContainsKey(type.Name);
            Func<string, bool> clashes = n => same != null && same.Any(o => o != type && (o.Namespace ?? "") == n && o.FullName != type.FullName);
            bool used = Namespaces.Contains(ns) || Added.Contains(ns) || IsOwn(ns);
            IEnumerable<string> visible = Namespaces.Concat(Added).Where(n => n != ns);
            if (!aliased && visible.All(n => !clashes(n)))
            {
                if (used) return type.Name;
                // only the namespaces of AtlasPlot are added: others (ScottPlot, System.Drawing) have names that clash
                if (ns.StartsWith("AtlasPlot", StringComparison.Ordinal))
                {
                    Added.Add(ns);
                    return type.Name;
                }
            }
            return (type.FullName ?? type.Name).Replace('+', '.');
        }

        private bool IsOwn(string ns)
        {
            if (string.IsNullOrEmpty(OwnNamespace) || string.IsNullOrEmpty(ns)) return false;
            return OwnNamespace == ns || OwnNamespace.StartsWith(ns + ".", StringComparison.Ordinal);
        }
    }
}
