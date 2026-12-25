using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// The assemblies of the project, loaded from their bytes so the build is never locked: the project's own (its
    /// controls, its icons, its styles) and what it references. A newer build is loaded again; the libraries the designer
    /// already has (AtlasPlot, ScottPlot, SkiaSharp) are its own, whatever version the project has.
    /// </summary>
    public static class UserAssemblies
    {
        private static readonly Dictionary<string, Assembly> Loaded = new Dictionary<string, Assembly>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, DateTime> Stamps = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<string> Folders = new List<string>();
        private static bool hooked;

        /// <summary>The project's own assembly loaded last, or null.</summary>
        public static Assembly Project { get; private set; }

        /// <summary>
        /// Loads the assembly built at <paramref name="path"/> if it is newer than the one loaded; true if it loaded one.
        /// Problems go to <paramref name="problem"/>.
        /// </summary>
        public static bool LoadProject(string path, out string problem)
        {
            problem = null;
            if (path == null || !File.Exists(path)) return false;
            Hook();
            string folder = Path.GetDirectoryName(path);
            if (!Folders.Contains(folder, StringComparer.OrdinalIgnoreCase)) Folders.Insert(0, folder);
            DateTime stamp = File.GetLastWriteTimeUtc(path);
            DateTime had;
            if (Project != null && Stamps.TryGetValue(path, out had) && had == stamp) return false;
            try
            {
                Assembly a = LoadBytes(path);
                Stamps[path] = stamp;
                Project = a;
                CodeEvaluator.ResetExtensions();
                return true;
            }
            catch (Exception e)
            {
                problem = "the build " + Path.GetFileName(path) + " is not loaded: " + LiveTree.Message(e);
                return false;
            }
        }

        private static Assembly LoadBytes(string path)
        {
            byte[] bytes = File.ReadAllBytes(path);
            string pdb = Path.ChangeExtension(path, ".pdb");
            Assembly a = File.Exists(pdb) ? Assembly.Load(bytes, File.ReadAllBytes(pdb)) : Assembly.Load(bytes);
            Loaded[a.GetName().Name] = a;
            return a;
        }

        private static void Hook()
        {
            if (hooked) return;
            hooked = true;
            AppDomain.CurrentDomain.AssemblyResolve += (sender, e) =>
            {
                string name = new AssemblyName(e.Name).Name;
                // what the designer has: its own version
                Assembly own = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => !a.IsDynamic && a.GetName().Name == name && !Loaded.ContainsValue(a));
                if (own != null) return own;
                Assembly loaded;
                if (Loaded.TryGetValue(name, out loaded)) return loaded;
                foreach (string folder in Folders)
                    foreach (string ext in new[] { ".dll", ".exe" })
                    {
                        string file = Path.Combine(folder, name + ext);
                        if (!File.Exists(file)) continue;
                        try { return LoadBytes(file); }
                        catch (Exception) { }
                    }
                return null;
            };
        }
    }
}
