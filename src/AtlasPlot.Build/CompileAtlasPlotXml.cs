// The MSBuild task: each AtlasPlotXml page of the project becomes $(IntermediateOutputPath)Page.axml.g.cs, and the
// schema of the elements is written beside the project. AtlasPlot.Xml.targets runs it with TaskHostFactory, in a
// process of its own, so Visual Studio keeps no lock on this DLL or on the assemblies it reads.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using AtlasPlot.Xml;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;

namespace AtlasPlot.Build
{
    /// <summary>Compiles the pages of XML of a project into C# (see AtlasPlot.Xml.targets).</summary>
    public class CompileAtlasPlotXml : Task
    {
        /// <summary>The pages (@(AtlasPlotXml)).</summary>
        [Required]
        public ITaskItem[] Pages { get; set; }

        /// <summary>The resolved references (@(ReferencePath)).</summary>
        public ITaskItem[] References { get; set; }

        /// <summary>Folders where the assemblies the references need are looked for (the netstandard facade...).</summary>
        public string[] ReferenceDirectories { get; set; }

        /// <summary>The name of the project's assembly: clr-namespace:X;assembly=it is the project itself.</summary>
        public string AssemblyName { get; set; }

        /// <summary>Where the .g.cs files go ($(IntermediateOutputPath)).</summary>
        [Required]
        public string OutputDirectory { get; set; }

        /// <summary>The schema to write for the XML editor; none when empty.</summary>
        public string SchemaFile { get; set; }

        /// <summary>The .g.cs files written.</summary>
        [Output]
        public ITaskItem[] Generated { get; set; }

        /// <summary>Compiles every page; false when one has errors (they are in the error list, at their place in the page).</summary>
        public override bool Execute()
        {
            ITaskItem[] references = References ?? new ITaskItem[0];
            // every reference but the framework's (which maps no XML namespace): a DLL referenced with Copy Local off counts
            IEnumerable<string> scanned = references
                .Where(r => r.GetMetadata("ResolvedFrom") != "{TargetFrameworkDirectory}" && !string.Equals(r.GetMetadata("FrameworkFile"), "true", StringComparison.OrdinalIgnoreCase))
                .Select(r => r.GetMetadata("FullPath"));
            bool ok = true;
            var generated = new List<ITaskItem>();
            using (var types = new ReflectionOnlyTypes(scanned, references.Select(r => r.GetMetadata("FullPath")), ReferenceDirectories ?? new string[0]))
            {
                Directory.CreateDirectory(OutputDirectory);
                var pages = new List<KeyValuePair<string, XDocument>>();
                foreach (ITaskItem page in Pages)
                {
                    string source = page.GetMetadata("FullPath");
                    try { pages.Add(new KeyValuePair<string, XDocument>(source, XDocument.Load(source, LoadOptions.SetLineInfo))); }
                    catch (XmlException ex)
                    {
                        Log.LogError(null, "AXML001", null, source, ex.LineNumber, ex.LinePosition, 0, 0, ex.Message);
                        ok = false;
                        Delete(Output(source));
                    }
                }
                Dictionary<string, AxmlLocalType> local = LocalTypes(types, pages);

                foreach (KeyValuePair<string, XDocument> page in pages)
                {
                    string source = page.Key, output = Output(source);
                    var binder = new AxmlBinder(types, source);
                    foreach (KeyValuePair<string, AxmlLocalType> l in local) binder.LocalTypes[l.Key] = l.Value;
                    AxmlDocument document = binder.Bind(page.Value.Root, true);
                    foreach (AxmlDiagnostic d in binder.Diagnostics)
                    {
                        if (d.IsWarning) Log.LogWarning(null, d.Code, null, d.File, d.Line, d.Column, 0, 0, d.Message);
                        else Log.LogError(null, d.Code, null, d.File, d.Line, d.Column, 0, 0, d.Message);
                    }
                    if (binder.HasErrors || document.Root == null)
                    {
                        ok = false;
                        Delete(output);   // nothing up to date is left: the next build tries again
                        continue;
                    }
                    string code = new CSharpWriter(document).Write(Path.GetFileName(source));
                    if (WriteIfChanged(output, code)) Log.LogMessage(MessageImportance.Normal, "AtlasPlot.Build: " + Path.GetFileName(source) + " -> " + output);
                    generated.Add(new TaskItem(output));
                }

                if (!string.IsNullOrEmpty(SchemaFile))
                {
                    XDocument schema = SchemaWriter.Write(types, AxmlBinder.AtlasPlotNamespace);
                    if (schema == null) Log.LogWarning(null, "AXML100", null, SchemaFile, 0, 0, 0, 0, "AtlasPlot.dll is not among the references: no schema written.");
                    else if (WriteIfChanged(SchemaFile, schema.Declaration + Environment.NewLine + schema.ToString()))
                        Log.LogMessage(MessageImportance.Normal, "AtlasPlot.Build: schema written to " + SchemaFile);
                }
            }
            Generated = generated.ToArray();
            return ok;
        }

        private string Output(string source) { return Path.Combine(OutputDirectory, Path.GetFileName(source) + ".g.cs"); }

        // the pages of this project as elements of the others: x:Class MyApp.Card is Card in clr-namespace:MyApp
        private Dictionary<string, AxmlLocalType> LocalTypes(ReflectionOnlyTypes types, List<KeyValuePair<string, XDocument>> pages)
        {
            var local = new Dictionary<string, AxmlLocalType>(StringComparer.Ordinal);
            var pending = new List<KeyValuePair<string, XElement>>();
            foreach (KeyValuePair<string, XDocument> page in pages)
            {
                XAttribute cls = page.Value.Root.Attribute(AxmlBinder.X + "Class");
                if (cls != null && cls.Value.Length > 0) pending.Add(new KeyValuePair<string, XElement>(cls.Value, page.Value.Root));
            }
            var probe = new AxmlBinder(types, null);
            // a page can derive from another page: resolve until nothing more is found
            for (bool progress = true; progress && pending.Count > 0;)
            {
                progress = false;
                foreach (KeyValuePair<string, XElement> p in pending.ToList())
                {
                    XElement root = p.Value;
                    Type baseType = probe.FindType(root.Name);
                    AxmlLocalType parent;
                    if (baseType == null && local.TryGetValue(root.Name.NamespaceName + "|" + root.Name.LocalName, out parent)) baseType = parent.BaseType;
                    if (baseType == null) continue;
                    int dot = p.Key.LastIndexOf('.');
                    string ns = dot < 0 ? "" : p.Key.Substring(0, dot), name = p.Key.Substring(dot + 1);
                    var type = new AxmlLocalType { ClassName = p.Key, BaseType = baseType };
                    local["clr-namespace:" + ns + "|" + name] = type;
                    if (!string.IsNullOrEmpty(AssemblyName)) local["clr-namespace:" + ns + ";assembly=" + AssemblyName + "|" + name] = type;
                    pending.Remove(p);
                    progress = true;
                }
            }
            return local;
        }

        private static void Delete(string path)
        {
            if (File.Exists(path)) File.Delete(path);
        }

        // an unchanged file keeps its date: Visual Studio does not reload it
        private static bool WriteIfChanged(string path, string text)
        {
            if (File.Exists(path) && File.ReadAllText(path) == text) return false;
            File.WriteAllText(path, text, new UTF8Encoding(false));
            return true;
        }
    }
}
