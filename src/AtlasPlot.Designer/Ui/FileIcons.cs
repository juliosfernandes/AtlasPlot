using System;
using System.Collections.Generic;
using System.IO;
using AtlasPlot.Designer.Code;
using AtlasPlot.Icons;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// The icons of the tree of the project: those of Visual Studio (its Image Library) for the project, its folders and its
    /// files of code, views and resources; those of Windows for the other files; the designer's glyphs when neither is there.
    /// </summary>
    public sealed class FileIcons
    {
        // the names the Visual Studio Image Library may give each kind
        private static readonly Dictionary<ProjectNodeKind, string[]> Names = new Dictionary<ProjectNodeKind, string[]>
        {
            { ProjectNodeKind.Project, new[] { "CSProjectNode", "CSharpProject", "CSApplication", "CSProject", "Application" } },
            { ProjectNodeKind.Folder, new[] { "FolderClosed", "Folder", "FolderClose" } },
            { ProjectNodeKind.View, new[] { "UserControl", "WindowsForm", "Form", "WPFUserControl", "Window" } },
            { ProjectNodeKind.Designer, new[] { "CSFileDesigner", "DesignerFile", "CSFile", "CSSourceFile", "CSharpFile" } },
            { ProjectNodeKind.CSharp, new[] { "CSFile", "CSSourceFile", "CSharpFile", "CSClassFile", "CSClass", "Class" } },
            { ProjectNodeKind.Resources, new[] { "ResourceFile", "ResX", "Resource", "ResourcesFile" } },
            { ProjectNodeKind.References, new[] { "ReferenceGroup", "References", "Reference" } },
            { ProjectNodeKind.Reference, new[] { "Reference", "AssemblyReference", "Assembly" } },
        };

        private const string FolderGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><path d='M1.5 3.5h4.5l1.5 1.5h7v8h-13z' fill='#E8B64C' stroke='#B8862A'/></svg>";
        private const string FileGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16' fill='none' stroke='currentColor'><path d='M3.5 1.5h6l3 3v10h-9z M9.5 1.5v3h3'/></svg>";
        private const string CodeGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><path d='M3.5 1.5h6l3 3v10h-9z' fill='#fff' stroke='#5C5C5C'/><text x='8' y='12' font-size='6' font-family='Segoe UI,Arial' font-weight='bold' text-anchor='middle' fill='#388A34'>C#</text></svg>";
        private const string ViewGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect x='1.5' y='2.5' width='13' height='11' fill='#fff' stroke='#1E6FC9'/><path d='M1.5 5.5h13' stroke='#1E6FC9'/><rect x='3.5' y='7.5' width='5' height='2' fill='#1E6FC9'/></svg>";
        private const string ReferenceGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect x='2.5' y='4.5' width='7' height='7' fill='#fff' stroke='#5C5C5C'/><path d='M9.5 8h4M11.5 6l2 2-2 2' fill='none' stroke='#1E6FC9'/></svg>";
        private const string ReferencesGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect x='1.5' y='2.5' width='6' height='6' fill='#fff' stroke='#5C5C5C'/><rect x='4.5' y='7.5' width='6' height='6' fill='#fff' stroke='#5C5C5C'/><path d='M10.5 5h4M12.5 3l2 2-2 2' fill='none' stroke='#1E6FC9'/></svg>";
        private const string ProjectGlyph = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect x='1.5' y='1.5' width='13' height='13' rx='2' fill='#388A34'/><text x='8' y='11' font-size='7' font-family='Segoe UI,Arial' font-weight='bold' text-anchor='middle' fill='#fff'>C#</text></svg>";

        private readonly ToolboxIcons library;
        private IconSource view;
        private readonly Func<string, bool, IconSource> shell;
        private readonly Dictionary<string, IconSource> cache = new Dictionary<string, IconSource>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Icons from <paramref name="library"/> (the Visual Studio Image Library) and <paramref name="shell"/> (Windows's icon
        /// of a path, a folder when its argument is true; null where there is no Windows).
        /// </summary>
        public FileIcons(ToolboxIcons library, Func<string, bool, IconSource> shell)
        {
            this.library = library;
            this.shell = shell;
        }

        /// <summary>The icon of a node of the tree.</summary>
        public IconSource For(ProjectNode node)
        {
            if (node.Kind == ProjectNodeKind.View) return view ?? (view = Fluent.AtlasView);   // a view of AtlasPlot has its own
            string[] names;
            if (Names.TryGetValue(node.Kind, out names))
            {
                IconSource vs = library != null ? library.IconOf(names) : null;
                if (vs != null) return vs;
            }
            // Windows's icon of the kind of file (by its extension: one per kind)
            if (node.Kind == ProjectNodeKind.References || node.Kind == ProjectNodeKind.Reference)
            {
                string k = node.Kind == ProjectNodeKind.References ? "<references>" : "<reference>";
                IconSource glyph;
                if (!cache.TryGetValue(k, out glyph)) cache[k] = glyph = IconSource.FromSvg(Glyph(node.Kind));
                return glyph;
            }
            string key = node.Kind == ProjectNodeKind.Folder ? "<folder>" : node.Kind == ProjectNodeKind.Project ? "<project>" : node.Kind == ProjectNodeKind.View ? "<view>" : Path.GetExtension(node.Name).ToLowerInvariant();
            IconSource icon;
            if (cache.TryGetValue(key, out icon)) return icon;
            icon = null;
            if (shell != null && node.Kind != ProjectNodeKind.View)
            {
                try { icon = shell(node.FullPath, node.Kind == ProjectNodeKind.Folder); }
                catch (Exception) { icon = null; }
            }
            if (icon == null) icon = IconSource.FromSvg(Glyph(node.Kind));
            cache[key] = icon;
            return icon;
        }

        private static string Glyph(ProjectNodeKind kind)
        {
            switch (kind)
            {
                case ProjectNodeKind.Project: return ProjectGlyph;
                case ProjectNodeKind.Folder: return FolderGlyph;
                case ProjectNodeKind.View: return ViewGlyph;
                case ProjectNodeKind.CSharp:
                case ProjectNodeKind.Designer: return CodeGlyph;
                case ProjectNodeKind.References: return ReferencesGlyph;
                case ProjectNodeKind.Reference: return ReferenceGlyph;
                default: return FileGlyph;
            }
        }
    }
}
