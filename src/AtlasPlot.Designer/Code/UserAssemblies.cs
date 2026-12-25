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
            // the designer open on its own project: its build is the designer itself, already here (a second copy of an
            // assembly of the same name would make every type of it twice)
            string name = Path.GetFileNameWithoutExtension(path);
            Assembly running = AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(a => !a.IsDynamic && string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase) && !Loaded.ContainsValue(a));
            if (running != null)
            {
                if (Project == running) return false;
                Project = running;
                CodeEvaluator.ResetExtensions();
                return true;
            }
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

        /// <summary>The libraries loaded for the project (those it refers to that use AtlasPlot), by name.</summary>
        public static IEnumerable<Assembly> Libraries { get { return libraries; } }
        private static readonly List<Assembly> libraries = new List<Assembly>();

        /// <summary>
        /// Loads a library the project refers to, from its bytes, when it uses AtlasPlot (so it may hold controls); one the
        /// designer has (AtlasPlot, SkiaSharp...) is never loaded again. Returns what happened, for the tree of the project.
        /// </summary>
        public static string LoadLibrary(string path)
        {
            if (path == null || !File.Exists(path)) return "not found";
            Hook();
            string folder = Path.GetDirectoryName(path);
            if (!Folders.Contains(folder, StringComparer.OrdinalIgnoreCase)) Folders.Add(folder);
            string name = Path.GetFileNameWithoutExtension(path);
            if (IsDesigners(name)) return "the designer's own";
            Assembly had;
            if (Loaded.TryGetValue(name, out had)) return libraries.Contains(had) ? "loaded" : "found when needed";
            byte[] bytes;
            try { bytes = File.ReadAllBytes(path); }
            catch (Exception e) { return "not read: " + e.Message; }
            if (!UsesAtlasPlot(bytes)) return "no controls (it does not use AtlasPlot): loaded when needed";
            try
            {
                Assembly a = LoadBytes(path);
                libraries.Add(a);
                CodeEvaluator.ResetExtensions();
                return "loaded";
            }
            catch (Exception e) { return "not loaded: " + LiveTree.Message(e); }
        }

        // an assembly the designer has: loaded, or next to the designer
        private static bool IsDesigners(string name)
        {
            if (AppDomain.CurrentDomain.GetAssemblies().Any(a => !a.IsDynamic && string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase) && !Loaded.ContainsValue(a))) return true;
            string bas = AppDomain.CurrentDomain.BaseDirectory;
            return File.Exists(Path.Combine(bas, name + ".dll")) || File.Exists(Path.Combine(bas, name + ".exe"));
        }

        /// <summary>
        /// True when an assembly refers to AtlasPlot: its metadata holds the name "AtlasPlot" between two zeros (the strings
        /// of the names it refers to), found without loading it.
        /// </summary>
        public static bool UsesAtlasPlot(byte[] bytes)
        {
            byte[] key = System.Text.Encoding.ASCII.GetBytes("\0AtlasPlot\0");
            for (int i = 0; i + key.Length <= bytes.Length; i++)
            {
                int k = 0;
                while (k < key.Length && bytes[i + k] == key[k]) k++;
                if (k == key.Length) return true;
            }
            return false;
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
