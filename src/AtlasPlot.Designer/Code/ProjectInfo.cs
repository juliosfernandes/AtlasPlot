using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace AtlasPlot.Designer.Code
{
    /// <summary>A resource or an image file of the project an icon can come from.</summary>
    public sealed class ProjectImage
    {
        /// <summary>The path of the file, relative to the project.</summary>
        public string RelativePath { get; set; }

        /// <summary>The full path of the file.</summary>
        public string FullPath { get; set; }

        /// <summary>Its name in the assembly when embedded (null when it is not).</summary>
        public string ResourceName { get; set; }

        /// <summary>The name of an image of Properties\Resources.resx (null for a file).</summary>
        public string ResxName { get; set; }

        /// <inheritdoc/>
        public override string ToString() { return ResxName ?? ResourceName ?? RelativePath; }
    }

    /// <summary>
    /// The project a view belongs to, read from its .csproj (old style or SDK style): its namespace, where it is built,
    /// its embedded resources and the images of its .resx, and the items the designer adds to it.
    /// </summary>
    public sealed class ProjectInfo
    {
        private static readonly string[] ImageExtensions = { ".svg", ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".ico" };
        private XDocument xml;
        private XNamespace ns;

        private ProjectInfo() { }

        /// <summary>The path of the .csproj.</summary>
        public string Path { get; private set; }

        /// <summary>Its folder.</summary>
        public string Folder { get { return System.IO.Path.GetDirectoryName(Path); } }

        /// <summary>Its root namespace.</summary>
        public string RootNamespace { get; private set; }

        /// <summary>The name of the assembly built.</summary>
        public string AssemblyName { get; private set; }

        /// <summary>True for a project in the SDK style, whose files are found by themselves.</summary>
        public bool IsSdkStyle { get; private set; }

        /// <summary>The embedded resources: their name in the assembly → their file.</summary>
        public Dictionary<string, string> Resources { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

        /// <summary>The .csproj above <paramref name="file"/>, or null.</summary>
        public static ProjectInfo Find(string file)
        {
            string dir = System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file));
            while (!string.IsNullOrEmpty(dir))
            {
                string[] found = Directory.GetFiles(dir, "*.csproj");
                if (found.Length > 0) return Load(found[0]);
                dir = System.IO.Path.GetDirectoryName(dir);
            }
            return null;
        }

        /// <summary>Reads a .csproj.</summary>
        public static ProjectInfo Load(string path)
        {
            var p = new ProjectInfo { Path = System.IO.Path.GetFullPath(path) };
            p.Reload();
            return p;
        }

        /// <summary>Reads the .csproj again.</summary>
        public void Reload()
        {
            xml = XDocument.Load(Path, LoadOptions.PreserveWhitespace);
            ns = xml.Root.Name.Namespace;
            IsSdkStyle = xml.Root.Attribute("Sdk") != null;
            string name = System.IO.Path.GetFileNameWithoutExtension(Path);
            RootNamespace = Property("RootNamespace") ?? name;
            AssemblyName = Property("AssemblyName") ?? name;
            Resources.Clear();
            foreach (XElement e in Items("EmbeddedResource"))
            {
                string include = (string)e.Attribute("Include");
                if (string.IsNullOrEmpty(include) || include.Contains("*")) continue;
                string logical = (string)e.Element(ns + "LogicalName") ?? (string)e.Attribute("LogicalName");
                string full = System.IO.Path.Combine(Folder, include.Replace('\\', System.IO.Path.DirectorySeparatorChar));
                if (include.EndsWith(".resx", StringComparison.OrdinalIgnoreCase)) continue;
                Resources[logical ?? ManifestName(include)] = full;
            }
            if (IsSdkStyle)
                foreach (string file in Directory.GetFiles(Folder, "*", SearchOption.AllDirectories))
                {
                    // the SDK embeds what an EmbeddedResource glob names; the usual Include="Icons\**" is read here
                    foreach (XElement e in Items("EmbeddedResource"))
                    {
                        string include = (string)e.Attribute("Include");
                        if (include == null || !include.Contains("*")) continue;
                        string rel = Relative(file);
                        if (Glob(include).IsMatch(rel)) Resources[ManifestName(rel)] = file;
                    }
                }
        }

        private static Regex Glob(string pattern)
        {
            string re = Regex.Escape(pattern.Replace('/', '\\')).Replace(@"\*\*\\", "(.*\\\\)?").Replace(@"\*\*", ".*").Replace(@"\*", @"[^\\]*").Replace(@"\?", ".");
            return new Regex("^" + re + "$", RegexOptions.IgnoreCase);
        }

        private string Property(string name)
        {
            XElement e = xml.Root.Elements(ns + "PropertyGroup").Elements(ns + name).FirstOrDefault(x => x.Parent.Attribute("Condition") == null) ?? xml.Root.Elements(ns + "PropertyGroup").Elements(ns + name).FirstOrDefault();
            return e != null && e.Value.Trim().Length > 0 ? e.Value.Trim() : null;
        }

        private IEnumerable<XElement> Items(string kind) { return xml.Root.Elements(ns + "ItemGroup").Elements(ns + kind); }

        /// <summary>The name MSBuild gives a file embedded as a resource: the root namespace, the folders and the file, joined by dots.</summary>
        public string ManifestName(string relativePath)
        {
            string rel = relativePath.Replace('/', '\\');
            int cut = rel.LastIndexOf('\\');
            string dir = cut < 0 ? "" : rel.Substring(0, cut);
            string file = cut < 0 ? rel : rel.Substring(cut + 1);
            var parts = new List<string> { RootNamespace };
            foreach (string folder in dir.Split(new[] { '\\' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string f = Regex.Replace(folder, @"[^\w.]", "_");
                if (f.Length > 0 && char.IsDigit(f[0])) f = "_" + f;
                parts.Add(f);
            }
            parts.Add(file);
            return string.Join(".", parts);
        }

        /// <summary>A path relative to the project's folder.</summary>
        public string Relative(string fullPath)
        {
            string folder = Folder.TrimEnd('\\', '/') + System.IO.Path.DirectorySeparatorChar;
            string full = System.IO.Path.GetFullPath(fullPath);
            return full.StartsWith(folder, StringComparison.OrdinalIgnoreCase) ? full.Substring(folder.Length).Replace('/', '\\') : full;
        }

        /// <summary>The folders a build is written to, newest first.</summary>
        public IEnumerable<string> OutputFolders()
        {
            var found = new List<string>();
            foreach (XElement e in xml.Root.Elements(ns + "PropertyGroup").Elements(ns + "OutputPath"))
            {
                string dir = System.IO.Path.Combine(Folder, e.Value.Trim().Replace('\\', System.IO.Path.DirectorySeparatorChar));
                if (Directory.Exists(dir)) found.Add(dir);
            }
            foreach (string c in new[] { "Debug", "Release" })
            {
                string bin = System.IO.Path.Combine(Folder, "bin", c);
                if (!Directory.Exists(bin)) continue;
                found.Add(bin);
                found.AddRange(Directory.GetDirectories(bin));   // SDK style: bin\Debug\net48
            }
            return found.Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(d => File.Exists(AssemblyIn(d)) ? File.GetLastWriteTimeUtc(AssemblyIn(d)) : DateTime.MinValue);
        }

        private string AssemblyIn(string folder)
        {
            string exe = System.IO.Path.Combine(folder, AssemblyName + ".exe");
            return File.Exists(exe) ? exe : System.IO.Path.Combine(folder, AssemblyName + ".dll");
        }

        /// <summary>The assembly built last, or null.</summary>
        public string OutputAssembly()
        {
            foreach (string d in OutputFolders())
            {
                string a = AssemblyIn(d);
                if (File.Exists(a)) return a;
            }
            return null;
        }

        /// <summary>
        /// A path of the code made absolute as the program would find it: next to the built program, else in the project.
        /// </summary>
        public string ResolvePath(string path)
        {
            if (System.IO.Path.IsPathRooted(path)) return path;
            foreach (string d in OutputFolders().Concat(new[] { Folder }))
            {
                string full = System.IO.Path.Combine(d, path);
                if (File.Exists(full)) return full;
            }
            return System.IO.Path.Combine(Folder, path);
        }

        /// <summary>The file of an embedded resource by its name or the end of it, opened, or null.</summary>
        public Stream OpenResource(string name)
        {
            string file = null;
            if (!Resources.TryGetValue(name, out file))
                file = Resources.Where(r => r.Key.EndsWith("." + name, StringComparison.OrdinalIgnoreCase) || r.Key.EndsWith(name, StringComparison.OrdinalIgnoreCase)).Select(r => r.Value).FirstOrDefault();
            return file != null && File.Exists(file) ? File.OpenRead(file) : null;
        }

        /// <summary>The files of Properties\Resources.resx by name: images, icons and text files it points to.</summary>
        public Dictionary<string, string> ResxFiles()
        {
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            string resx = System.IO.Path.Combine(Folder, "Properties", "Resources.resx");
            if (!File.Exists(resx)) return map;
            XDocument doc;
            try { doc = XDocument.Load(resx); }
            catch (Exception) { return map; }
            foreach (XElement data in doc.Root.Elements("data"))
            {
                string type = (string)data.Attribute("type") ?? "";
                string value = (string)data.Element("value") ?? "";
                if (!type.StartsWith("System.Resources.ResXFileRef", StringComparison.Ordinal)) continue;
                string file = value.Split(';')[0].Replace('\\', System.IO.Path.DirectorySeparatorChar);
                map[(string)data.Attribute("name")] = System.IO.Path.GetFullPath(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(resx), file));
            }
            return map;
        }

        /// <summary>The images an icon can come from: embedded resources, images of the .resx, and image files of the project not embedded yet.</summary>
        public List<ProjectImage> Images()
        {
            var list = new List<ProjectImage>();
            var embedded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> r in Resources.OrderBy(r => r.Key, StringComparer.OrdinalIgnoreCase))
            {
                if (!IsImage(r.Value)) continue;
                embedded.Add(System.IO.Path.GetFullPath(r.Value));
                list.Add(new ProjectImage { RelativePath = Relative(r.Value), FullPath = r.Value, ResourceName = r.Key });
            }
            foreach (KeyValuePair<string, string> r in ResxFiles().OrderBy(r => r.Key, StringComparer.OrdinalIgnoreCase))
                if (IsImage(r.Value)) list.Add(new ProjectImage { RelativePath = Relative(r.Value), FullPath = r.Value, ResxName = r.Key });
            foreach (string file in Directory.GetFiles(Folder, "*", SearchOption.AllDirectories).OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
            {
                string rel = Relative(file);
                if (!IsImage(file) || embedded.Contains(System.IO.Path.GetFullPath(file)) || rel.StartsWith("bin\\", StringComparison.OrdinalIgnoreCase) || rel.StartsWith("obj\\", StringComparison.OrdinalIgnoreCase)) continue;
                if (list.Any(i => string.Equals(i.FullPath, file, StringComparison.OrdinalIgnoreCase))) continue;
                list.Add(new ProjectImage { RelativePath = rel, FullPath = file });
            }
            return list;
        }

        /// <summary>True for a file an icon can be made of.</summary>
        public static bool IsImage(string path)
        {
            string ext = System.IO.Path.GetExtension(path).ToLowerInvariant();
            return ImageExtensions.Contains(ext);
        }

        /// <summary>Embeds a file of the project as a resource (Build Action = Embedded Resource) and returns its name in the assembly.</summary>
        public string Embed(string fullPath)
        {
            string rel = Relative(fullPath);
            string name = ManifestName(rel);
            if (Resources.ContainsKey(name)) return name;
            // it may be listed as None or Content: it moves
            foreach (XElement e in Items("None").Concat(Items("Content")).ToList())
                if (string.Equals((string)e.Attribute("Include"), rel, StringComparison.OrdinalIgnoreCase)) e.Remove();
            AddItem("EmbeddedResource", rel, null);
            Resources[name] = fullPath;
            return name;
        }

        /// <summary>Adds a file of code to an old-style project (an SDK-style project finds it by itself).</summary>
        public void AddCompile(string fullPath, string dependentUpon = null)
        {
            if (IsSdkStyle && dependentUpon == null) return;
            string rel = Relative(fullPath);
            if (Items("Compile").Any(e => string.Equals((string)e.Attribute("Include"), rel, StringComparison.OrdinalIgnoreCase) || string.Equals((string)e.Attribute("Update"), rel, StringComparison.OrdinalIgnoreCase))) return;
            AddItem("Compile", rel, dependentUpon == null ? null : System.IO.Path.GetFileName(dependentUpon), IsSdkStyle ? "Update" : "Include");
        }

        private void AddItem(string kind, string include, string dependentUpon, string attribute = "Include")
        {
            XElement group = xml.Root.Elements(ns + "ItemGroup").FirstOrDefault(g => g.Elements(ns + kind).Any());
            if (group == null)
            {
                group = new XElement(ns + "ItemGroup");
                XElement last = xml.Root.Elements(ns + "ItemGroup").LastOrDefault();
                if (last != null) last.AddAfterSelf(new XText("\n  "), group);
                else xml.Root.Add(new XText("  "), group, new XText("\n"));
                group.Add(new XText("\n  "));
            }
            var item = new XElement(ns + kind, new XAttribute(attribute, include));
            if (dependentUpon != null) item.Add(new XText("\n      "), new XElement(ns + "DependentUpon", dependentUpon), new XText("\n    "));
            XNode lastItem = group.Elements().LastOrDefault();
            if (lastItem != null) lastItem.AddAfterSelf(new XText("\n    "), item);
            else group.AddFirst(new XText("\n    "), item);
            xml.Save(Path, SaveOptions.DisableFormatting);
        }
    }
}
