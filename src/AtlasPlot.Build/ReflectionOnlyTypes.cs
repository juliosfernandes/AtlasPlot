// The types of the project's references, loaded for reflection only: nothing of them runs, reference assemblies work,
// and the build process keeps no lock on them (the task runs in a process of its own).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using AtlasPlot.Xml;

namespace AtlasPlot.Build
{
    internal sealed class ReflectionOnlyTypes : IAxmlTypes, IDisposable
    {
        private readonly Dictionary<string, List<KeyValuePair<Assembly, string>>> map =
            new Dictionary<string, List<KeyValuePair<Assembly, string>>>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> paths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly List<string> directories;

        /// <summary>
        /// Reads the [XmlnsDefinition] of <paramref name="scanned"/>; the assemblies they need are found among
        /// <paramref name="references"/>, then in <paramref name="directories"/> and the framework.
        /// </summary>
        public ReflectionOnlyTypes(IEnumerable<string> scanned, IEnumerable<string> references, IEnumerable<string> directories)
        {
            foreach (string path in references)
            {
                string name = Path.GetFileNameWithoutExtension(path);
                if (!paths.ContainsKey(name)) paths[name] = path;
            }
            this.directories = directories.Where(Directory.Exists).ToList();
            this.directories.Add(RuntimeEnvironment.GetRuntimeDirectory());
            AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve += Resolve;
            foreach (string path in scanned)
            {
                Assembly assembly = Load(path);
                if (assembly == null) continue;
                IList<CustomAttributeData> attributes;
                try { attributes = CustomAttributeData.GetCustomAttributes(assembly); }
                catch (Exception) { continue; }
                foreach (CustomAttributeData a in attributes)
                    if (a.AttributeType.Name == "XmlnsDefinitionAttribute" && a.ConstructorArguments.Count == 2)
                        Map((string)a.ConstructorArguments[0].Value, assembly, (string)a.ConstructorArguments[1].Value);
            }
        }

        public IEnumerable<Assembly> Assemblies { get { return map.Values.SelectMany(l => l.Select(p => p.Key)).Distinct().ToList(); } }

        public IList<KeyValuePair<Assembly, string>> Namespaces(string xmlNamespace)
        {
            List<KeyValuePair<Assembly, string>> list;
            if (map.TryGetValue(xmlNamespace, out list)) return list;
            list = new List<KeyValuePair<Assembly, string>>();
            const string prefix = "clr-namespace:";
            if (xmlNamespace.StartsWith(prefix, StringComparison.Ordinal))
            {
                string rest = xmlNamespace.Substring(prefix.Length);
                int semi = rest.IndexOf(';');
                if (semi > 0)
                {
                    string assemblyName = rest.Substring(semi + 1).Replace("assembly=", "").Trim();
                    string path;
                    Assembly assembly = paths.TryGetValue(assemblyName, out path) ? Load(path) : null;
                    if (assembly != null) list.Add(new KeyValuePair<Assembly, string>(assembly, rest.Substring(0, semi)));
                }
            }
            map[xmlNamespace] = list;
            return list;
        }

        private void Map(string xml, Assembly assembly, string clr)
        {
            List<KeyValuePair<Assembly, string>> list;
            if (!map.TryGetValue(xml, out list)) map[xml] = list = new List<KeyValuePair<Assembly, string>>();
            if (!list.Any(p => p.Key == assembly && p.Value == clr)) list.Add(new KeyValuePair<Assembly, string>(assembly, clr));
        }

        private static Assembly Load(string path)
        {
            try { return Assembly.ReflectionOnlyLoadFrom(path); }
            catch (FileLoadException)
            {
                // already loaded from elsewhere: the same one
                try
                {
                    string name = AssemblyName.GetAssemblyName(path).Name;
                    return AppDomain.CurrentDomain.ReflectionOnlyGetAssemblies().FirstOrDefault(a => a.GetName().Name == name);
                }
                catch (Exception) { return null; }
            }
            catch (Exception) { return null; }
        }

        private Assembly Resolve(object sender, ResolveEventArgs args)
        {
            var name = new AssemblyName(args.Name);
            foreach (Assembly loaded in AppDomain.CurrentDomain.ReflectionOnlyGetAssemblies())
                if (string.Equals(loaded.GetName().Name, name.Name, StringComparison.OrdinalIgnoreCase)) return loaded;
            string path;
            if (paths.TryGetValue(name.Name, out path)) { Assembly a = Load(path); if (a != null) return a; }
            try { return Assembly.ReflectionOnlyLoad(args.Name); }   // the GAC
            catch (Exception) { }
            foreach (string directory in directories)
            {
                foreach (string candidate in new[] { Path.Combine(directory, name.Name + ".dll"), Path.Combine(directory, "Facades", name.Name + ".dll") })
                    if (File.Exists(candidate)) { Assembly a = Load(candidate); if (a != null) return a; }
            }
            return null;
        }

        public void Dispose() { AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve -= Resolve; }
    }
}
