using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace AtlasPlot.Designer.Code
{
    /// <summary>What a node of the tree of the project is, for its icon and what a double click does.</summary>
    public enum ProjectNodeKind
    {
        /// <summary>The project itself.</summary>
        Project,
        /// <summary>A folder.</summary>
        Folder,
        /// <summary>A view: a .cs with a .Designer.cs.</summary>
        View,
        /// <summary>The designer file of a view.</summary>
        Designer,
        /// <summary>A file of C#.</summary>
        CSharp,
        /// <summary>A .resx.</summary>
        Resources,
        /// <summary>An image an icon can come from.</summary>
        Image,
        /// <summary>A .config, .settings, .json or .xml.</summary>
        Settings,
        /// <summary>Any other file.</summary>
        File,
        /// <summary>The libraries the project refers to.</summary>
        References,
        /// <summary>A library the project refers to.</summary>
        Reference,
    }

    /// <summary>A node of the tree of the project: a folder or a file, and the files under it.</summary>
    public sealed class ProjectNode
    {
        /// <summary>The name shown.</summary>
        public string Name { get; set; }

        /// <summary>The path relative to the project ("" for the project).</summary>
        public string RelativePath { get; set; }

        /// <summary>The full path.</summary>
        public string FullPath { get; set; }

        /// <summary>What it is.</summary>
        public ProjectNodeKind Kind { get; set; }

        /// <summary>The folders and files under it (a view has its designer file).</summary>
        public List<ProjectNode> Children { get; } = new List<ProjectNode>();

        /// <summary>What to show beside the name: of a reference, what the designer did with it.</summary>
        public string Detail { get; set; }

        /// <summary>A library the project refers to (of a <see cref="ProjectNodeKind.Reference"/>).</summary>
        public ProjectReference Reference { get; set; }

        /// <summary>True for the project and its folders: where new files go.</summary>
        public bool IsContainer { get { return Kind == ProjectNodeKind.Project || Kind == ProjectNodeKind.Folder; } }

        /// <summary>It and every node under it.</summary>
        public IEnumerable<ProjectNode> SelfAndDescendants()
        {
            yield return this;
            foreach (ProjectNode c in Children)
                foreach (ProjectNode d in c.SelfAndDescendants()) yield return d;
        }

        /// <inheritdoc/>
        public override string ToString() { return RelativePath; }
    }

    /// <summary>The tree of a project, as Visual Studio's Solution Explorer shows it: folders first, a designer file under its view.</summary>
    public static class ProjectTree
    {
        /// <summary>The tree of <paramref name="project"/>.</summary>
        public static ProjectNode Build(ProjectInfo project)
        {
            var root = new ProjectNode { Name = Path.GetFileName(project.Path), RelativePath = "", FullPath = project.Folder, Kind = ProjectNodeKind.Project };
            List<KeyValuePair<string, string>> files = project.Files();
            var folders = new Dictionary<string, ProjectNode>(StringComparer.OrdinalIgnoreCase) { { "", root } };
            Func<string, ProjectNode> folder = null;
            folder = rel =>
            {
                ProjectNode f;
                if (folders.TryGetValue(rel, out f)) return f;
                int cut = rel.LastIndexOf('\\');
                ProjectNode parent = folder(cut < 0 ? "" : rel.Substring(0, cut));
                f = new ProjectNode { Name = cut < 0 ? rel : rel.Substring(cut + 1), RelativePath = rel, FullPath = Full(project, rel), Kind = ProjectNodeKind.Folder };
                parent.Children.Add(f);
                folders[rel] = f;
                return f;
            };
            var byPath = new Dictionary<string, ProjectNode>(StringComparer.OrdinalIgnoreCase);
            foreach (KeyValuePair<string, string> kv in files)
            {
                string rel = kv.Key;
                if (rel.EndsWith("\\", StringComparison.Ordinal)) { folder(rel.TrimEnd('\\')); continue; }
                int cut = rel.LastIndexOf('\\');
                string name = cut < 0 ? rel : rel.Substring(cut + 1);
                var node = new ProjectNode { Name = name, RelativePath = rel, FullPath = Full(project, rel), Kind = KindOf(name) };
                byPath[rel] = node;
            }
            // a file goes under the one it depends on (a designer file under its view), else in its folder
            foreach (KeyValuePair<string, string> kv in files)
            {
                ProjectNode node;
                if (!byPath.TryGetValue(kv.Key, out node)) continue;
                int cut = kv.Key.LastIndexOf('\\');
                string dir = cut < 0 ? "" : kv.Key.Substring(0, cut);
                string upon = kv.Value;
                if (upon == null && node.Name.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase))
                    upon = node.Name.Substring(0, node.Name.Length - ".Designer.cs".Length) + ".cs";
                ProjectNode owner;
                if (upon != null && byPath.TryGetValue(dir.Length > 0 ? dir + "\\" + upon : upon, out owner) && owner != node)
                {
                    owner.Children.Add(node);
                    if (node.Kind == ProjectNodeKind.Designer && owner.Kind == ProjectNodeKind.CSharp) owner.Kind = ProjectNodeKind.View;
                }
                else folder(dir).Children.Add(node);
            }
            Sort(root);
            // the libraries it refers to, first, as in Visual Studio
            var refs = new ProjectNode { Name = "References", RelativePath = "", FullPath = "", Kind = ProjectNodeKind.References };
            foreach (ProjectReference r in project.References().OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase))
                refs.Children.Add(new ProjectNode
                {
                    Name = r.Name,
                    RelativePath = "",
                    FullPath = r.Path ?? r.ProjectPath ?? "",
                    Kind = ProjectNodeKind.Reference,
                    Reference = r,
                    Detail = r.Kind == ReferenceKind.Framework ? null : r.Problem ?? (r.Kind == ReferenceKind.Project ? "project" : r.Kind == ReferenceKind.Package ? "package" : null),
                });
            if (refs.Children.Count > 0) root.Children.Insert(0, refs);
            return root;
        }

        private static string Full(ProjectInfo project, string rel)
        {
            return Path.Combine(project.Folder, rel.Replace('\\', Path.DirectorySeparatorChar));
        }

        private static void Sort(ProjectNode node)
        {
            List<ProjectNode> sorted = node.Children.OrderBy(c => c.Kind == ProjectNodeKind.Folder ? 0 : 1).ThenBy(c => c.Name, StringComparer.OrdinalIgnoreCase).ToList();
            node.Children.Clear();
            node.Children.AddRange(sorted);
            foreach (ProjectNode c in node.Children) Sort(c);
        }

        /// <summary>What a file is, by its name.</summary>
        public static ProjectNodeKind KindOf(string name)
        {
            string ext = Path.GetExtension(name).ToLowerInvariant();
            if (name.EndsWith(".Designer.cs", StringComparison.OrdinalIgnoreCase)) return ProjectNodeKind.Designer;
            if (ext == ".cs") return ProjectNodeKind.CSharp;
            if (ext == ".resx") return ProjectNodeKind.Resources;
            if (ProjectInfo.IsImage(name)) return ProjectNodeKind.Image;
            if (ext == ".config" || ext == ".settings" || ext == ".json" || ext == ".xml") return ProjectNodeKind.Settings;
            return ProjectNodeKind.File;
        }
    }
}
