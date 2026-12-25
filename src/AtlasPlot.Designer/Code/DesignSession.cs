using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// A view open in the designer: its document, its project, the live controls of the preview, the selection, and every
    /// change as an operation that can be undone. The window and the self-test both drive it.
    /// </summary>
    public sealed class DesignSession
    {
        private readonly List<string[]> undo = new List<string[]>();   // the file and the selected field before each change
        private readonly List<string[]> redo = new List<string[]>();
        private DesignNode selected;

        /// <summary>The designer file.</summary>
        public string FilePath { get; private set; }

        /// <summary>The document.</summary>
        public DesignDocument Doc { get; private set; }

        /// <summary>The project of the file, or null.</summary>
        public ProjectInfo Project { get; private set; }

        /// <summary>The code-behind.</summary>
        public CodeBehind Behind { get; private set; }

        /// <summary>The preview: the live controls are made in the AppDomain of the project, never in the designer's.</summary>
        public PreviewHost Host { get; private set; }

        /// <summary>What the preview made last: the picture, where each node is, the node selected described.</summary>
        public PreviewResult Last { get; private set; } = new PreviewResult();

        /// <summary>Pixels of the picture for each pixel of the view (the zoom of the page).</summary>
        public float Scale { get; set; } = 1;

        /// <summary>The page in the dark theme.</summary>
        public bool DarkPage { get; set; }

        /// <summary>A session whose preview runs in <paramref name="host"/> (null: in an AppDomain of its own when possible).</summary>
        public DesignSession(PreviewHost host = null) { Host = host ?? new PreviewHost(); }

        /// <summary>True when there are changes not saved.</summary>
        public bool IsDirty { get; private set; }

        /// <summary>The text written last, or read: to tell a change of the file by another program.</summary>
        public string SavedText { get; private set; }

        /// <summary>The last message for the status bar: what was done, or what went wrong.</summary>
        public string Status { get; set; }

        /// <summary>Raised after the document changed: the preview, the outline and the inspector are made again.</summary>
        public event EventHandler Changed;

        /// <summary>Raised after the selection changed.</summary>
        public event EventHandler SelectionChanged;

        /// <summary>The node selected (null: none); the preview describes it.</summary>
        public DesignNode Selected
        {
            get { return selected; }
            set
            {
                if (selected == value) return;
                selected = value;
                DescribeSelected();
                if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            }
        }

        // the properties, events and panel values of the node selected, from the controls the preview made last
        private void DescribeSelected()
        {
            if (Doc == null) return;
            PreviewResult d = selected != null ? Host.Describe(selected.Field, FilePath) : new PreviewResult();
            Last.Properties = d.Properties;
            Last.Events = d.Events;
            Last.Attached = d.Attached;
        }

        /// <summary>True when there is something to undo.</summary>
        public bool CanUndo { get { return undo.Count > 0; } }

        /// <summary>True when there is something to redo.</summary>
        public bool CanRedo { get { return redo.Count > 0; } }

        #region Files

        /// <summary>Opens a designer file (or the designer file of a code-behind).</summary>
        public void Open(string path)
        {
            path = Path.GetFullPath(CodeBehind.DesignerPathOf(path));
            string text = File.ReadAllText(path);
            FilePath = path;
            Project = ProjectInfo.Find(path);
            Behind = new CodeBehind(path);
            Doc = DesignerFile.Read(text);
            SavedText = text;
            undo.Clear();
            redo.Clear();
            IsDirty = false;
            selected = null;
            Rebuild();
            Status = "Opened " + Path.GetFileName(path);
        }

        /// <summary>
        /// Starts a new view at <paramref name="path"/> (MainView.Designer.cs), in the namespace of its folder in the
        /// project; saves it, makes its code-behind, and adds both to an old-style project.
        /// </summary>
        public void New(string path)
        {
            path = Path.GetFullPath(CodeBehind.DesignerPathOf(path));
            FilePath = path;
            Project = ProjectInfo.Find(path);
            Behind = new CodeBehind(path);
            string className = Path.GetFileName(Behind.Path);
            className = className.Substring(0, className.Length - 3);
            Doc = DesignerFile.New(NamespaceFor(path), className);
            undo.Clear();
            redo.Clear();
            selected = null;
            Rebuild();
            Save();
            Behind.CreateIfMissing(Doc);
            if (Project != null)
            {
                Project.AddCompile(Behind.Path);
                Project.AddCompile(path, Behind.Path);
            }
            Status = "New view " + className + (Project != null ? " in " + Path.GetFileName(Project.Path) : "");
        }

        private string NamespaceFor(string path)
        {
            if (Project == null) return "MyApp";
            string rel = Project.Relative(Path.GetDirectoryName(path) + Path.DirectorySeparatorChar);
            var parts = new List<string> { Project.RootNamespace };
            foreach (string folder in rel.Split(new[] { '\\', '/' }, StringSplitOptions.RemoveEmptyEntries))
                if (CSharpText.IsIdentifier(folder)) parts.Add(folder);
            return string.Join(".", parts);
        }

        /// <summary>Reads the .csproj again (after the designer or another program changed it).</summary>
        public void CurrentProjectReload() { if (Project != null) Project.Reload(); }

        /// <summary>Writes the designer file.</summary>
        public void Save()
        {
            string text = DesignerFile.Write(Doc);
            File.WriteAllText(FilePath, text, new UTF8Encoding(true));
            SavedText = text;
            IsDirty = false;
            Status = "Saved " + Path.GetFileName(FilePath);
        }

        /// <summary>True when the file on disk is not what the designer read or wrote last.</summary>
        public bool ChangedOnDisk()
        {
            if (FilePath == null || !File.Exists(FilePath)) return false;
            string now;
            try { now = File.ReadAllText(FilePath); }
            catch (IOException) { return false; }   // being written
            return now.Replace("\r\n", "\n") != (SavedText ?? "").Replace("\r\n", "\n");
        }

        /// <summary>Reads the file again (after another program changed it), keeping the selection.</summary>
        public void Reload()
        {
            string field = Selected != null ? Selected.Field : null;
            Open(FilePath);
            Selected = field == "this" ? Doc.View : field != null ? Doc.Find(field) : null;
        }

        /// <summary>
        /// True when the project was built again since its build was loaded: the AppDomain of the preview is then unloaded and
        /// made again, with the new build, and the preview made again.
        /// </summary>
        public bool LoadProjectBuild()
        {
            if (Project == null || !Host.IsStale(Project.BuildFiles())) return false;
            Host.Recycle();
            if (Doc != null) Rebuild();
            return true;
        }

        #endregion

        #region Preview

        /// <summary>Makes the live controls again and tells the views.</summary>
        public void Rebuild()
        {
            if (selected != null && selected != Doc.View && !Doc.Nodes.Contains(selected)) selected = selected.Field == "this" ? Doc.View : Doc.Find(selected.Field);
            // a build changed since the domain was made (or the domain is new: its files noted)
            if (Project != null && Host.IsStale(Project.BuildFiles())) Host.Recycle();
            Last = Host.Render(new PreviewRequest
            {
                DesignerText = DesignerFile.Write(Doc),
                DesignerPath = FilePath,
                Width = Doc.DesignWidth,
                Height = Doc.DesignHeight,
                Scale = Scale,
                Dark = DarkPage,
                Selected = selected != null ? selected.Field : null,
            });
            viewStamps = Stamps(Last.ViewFiles);
            if (Last.BuildProblem != null) Status = Last.BuildProblem;
            if (Last.Error != null) Status = "The preview failed: " + Last.Error;
            // what the preview found of each node: how it holds children, its problems
            foreach (NodeInfo info in Last.Nodes)
            {
                DesignNode n = info.Field == "this" ? Doc.View : Doc.Find(info.Field);
                if (n == null) continue;
                n.Slot = info.Slot;
                n.Info = info;
                n.Problems.Clear();
                n.Problems.AddRange(info.Problems);
            }
            if (Changed != null) Changed(this, EventArgs.Empty);
        }

        private string viewStamps;

        // the designer files of the views drawn in the page, with when each was written
        private static string Stamps(IEnumerable<string> files)
        {
            return string.Join(";", files.Select(f => f + "|" + (File.Exists(f) ? File.GetLastWriteTimeUtc(f).Ticks : 0)));
        }

        /// <summary>
        /// True when the designer file of a view drawn in this one (a SettingsView in the MainView, nested ones too) was
        /// written since the page was drawn: it is then drawn again.
        /// </summary>
        public bool ViewFilesChanged()
        {
            return viewStamps != null && Last != null && Stamps(Last.ViewFiles) != viewStamps;
        }

        /// <summary>The page drawn again at another scale (the zoom changed), without telling the views.</summary>
        public void Redraw(float scale)
        {
            Scale = scale;
            if (Doc != null) Rebuild();
        }

        #endregion

        #region Changes

        // every change: what to undo to, the change, the preview made again
        private void Edit(string what, Action change)
        {
            string before = DesignerFile.Write(Doc);
            undo.Add(new[] { before, Selected != null ? Selected.Field : null });
            if (undo.Count > 200) undo.RemoveAt(0);
            redo.Clear();
            change();
            IsDirty = true;
            Status = what;
            Rebuild();
        }

        /// <summary>Goes back before the last change.</summary>
        public void Undo() { Step(undo, redo, "Undone"); }

        /// <summary>Does again the change undone last.</summary>
        public void Redo() { Step(redo, undo, "Redone"); }

        private void Step(List<string[]> from, List<string[]> to, string what)
        {
            if (from.Count == 0) return;
            string[] state = from[from.Count - 1];
            from.RemoveAt(from.Count - 1);
            to.Add(new[] { DesignerFile.Write(Doc), Selected != null ? Selected.Field : null });
            Doc = DesignerFile.Read(state[0]);
            IsDirty = true;
            selected = state[1] == "this" ? Doc.View : state[1] != null ? Doc.Find(state[1]) : null;
            Status = what;
            Rebuild();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        private TypeResolver Names()
        {
            return Doc.Resolver();   // the types of AtlasPlot and of .NET: those of the project are named by the preview
        }

        // the usings a name or a value of code needed
        private void AddUsings(TypeResolver names)
        {
            foreach (string ns in names.Added)
            {
                string line = "using " + ns + ";";
                if (!Doc.Usings.Contains(line)) Doc.Usings.Add(line);
            }
            names.Added.Clear();
            names.Namespaces.Clear();
            names.Namespaces.AddRange(Doc.Namespaces);
        }

        private void AddUsings(IEnumerable<string> namespaces)
        {
            foreach (string ns in namespaces ?? new string[0])
            {
                string line = "using " + ns + ";";
                if (!Doc.Usings.Contains(line)) Doc.Usings.Add(line);
            }
        }

        /// <summary>Puts a new control of <paramref name="type"/> (of AtlasPlot) in <paramref name="parent"/>: see the other Insert.</summary>
        public DesignNode Insert(Type type, DesignNode parent, int index = -1, int row = -1, int column = -1)
        {
            return Insert(PreviewWorker.Entry(type, Names()), parent, index, row, column);
        }

        /// <summary>
        /// Puts a new control of the toolbox in <paramref name="parent"/> at <paramref name="index"/> (-1: at the end), in a
        /// cell of a grid when <paramref name="row"/> and <paramref name="column"/> are given. Returns it, selected.
        /// </summary>
        public DesignNode Insert(ToolboxEntry entry, DesignNode parent, int index = -1, int row = -1, int column = -1)
        {
            if (parent == null || !DesignTypes.CanTake(parent.Slot, parent.Children.Count)) throw new InvalidOperationException((parent != null ? parent.Field : "nothing") + " cannot hold one more control");
            DesignNode node = null;
            Edit("Added a " + entry.Name, () =>
            {
                node = new DesignNode { Field = Doc.NewFieldName(entry.Name), TypeName = entry.TypeCode, Slot = entry.Slot };
                if (entry.Caption != null) node.Set(entry.Caption, CSharpText.Quote(node.Field));
                if (row >= 0 && parent.Info != null && parent.Info.GridRows != null)
                {
                    string grid = parent.Info.ChildAttachedOwners.FirstOrDefault(o => o == "Grid" || o.EndsWith(".Grid", StringComparison.Ordinal)) ?? "Grid";
                    if (row > 0) node.SetAttached(grid, "Row", row.ToString(System.Globalization.CultureInfo.InvariantCulture));
                    if (column > 0) node.SetAttached(grid, "Column", column.ToString(System.Globalization.CultureInfo.InvariantCulture));
                }
                if (entry.Namespace != null) AddUsings(new[] { entry.Namespace });
                node.Parent = parent;
                if (index < 0 || index > parent.Children.Count) parent.Children.Add(node);
                else parent.Children.Insert(index, node);
                selected = node;
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
            return node;
        }

        /// <summary>Moves <paramref name="node"/> into <paramref name="parent"/> at <paramref name="index"/> (-1: at the end).</summary>
        public void Move(DesignNode node, DesignNode parent, int index = -1)
        {
            if (node == null || parent == null || node == Doc.Root || node == Doc.View) return;
            for (DesignNode p = parent; p != null; p = p.Parent) if (p == node) throw new InvalidOperationException("a control cannot go into itself");
            bool same = node.Parent == parent;
            if (!same && !DesignTypes.CanTake(parent.Slot, parent.Children.Count)) throw new InvalidOperationException(parent.Field + " cannot hold one more control");
            Edit("Moved " + node.Field, () =>
            {
                int old = node.Parent != null ? node.Parent.Children.IndexOf(node) : -1;
                if (node.Parent != null) node.Parent.Children.Remove(node);
                else Doc.Components.Remove(node);
                if (same && old >= 0 && index > old) index--;
                // what the old panel kept for it means nothing in another kind of panel
                if (!same) node.Attached.RemoveAll(a => parent.Info == null || !parent.Info.ChildAttachedOwners.Contains(a.Owner));
                node.Parent = parent;
                if (index < 0 || index > parent.Children.Count) parent.Children.Add(node);
                else parent.Children.Insert(index, node);
            });
        }

        /// <summary>Moves a node one place up (-1) or down (+1) among its siblings.</summary>
        public void Shift(DesignNode node, int by)
        {
            if (node == null || node.Parent == null) return;
            List<DesignNode> list = node.Parent.Children;
            int i = list.IndexOf(node), j = i + by;
            if (j < 0 || j >= list.Count) return;
            Edit("Moved " + node.Field, () =>
            {
                list.RemoveAt(i);
                list.Insert(j, node);
            });
        }

        /// <summary>Deletes a node and what is in it (not the root).</summary>
        public void Delete(DesignNode node)
        {
            if (node == null || node == Doc.Root || node == Doc.View) return;
            DesignNode parent = node.Parent;
            Edit("Deleted " + node.Field, () =>
            {
                if (parent != null) parent.Children.Remove(node);
                else Doc.Components.Remove(node);
                // statements of others that named it would not compile: they go too
                var gone = new HashSet<string>(node.SelfAndDescendants().Select(n => n.Field));
                foreach (DesignNode n in Doc.Nodes)
                {
                    n.Properties.RemoveAll(p => gone.Any(g => Mentions(p.Code, g)));
                    n.Extra.RemoveAll(x => gone.Any(g => Mentions(x, g)));
                }
                Doc.Extra.RemoveAll(x => gone.Any(g => Mentions(x, g)));
                selected = parent;
            });
            DescribeSelected();
            if (SelectionChanged != null) SelectionChanged(this, EventArgs.Empty);
        }

        private static bool Mentions(string code, string field)
        {
            return CSharpText.RenameIdentifier(code, field, field + "\u0001") != code;
        }

        /// <summary>The description of a property of a node, by the preview (null if it has none).</summary>
        public PropertyDescription Describe(DesignNode node, string property)
        {
            PreviewResult d = Host.Describe(node.Field, FilePath);
            return d.Properties.FirstOrDefault(p => p.Name == property);
        }

        /// <summary>
        /// Sets a property of a node to a value of AtlasPlot or of .NET (a number, a margin, a color): written as code, or
        /// removed when it is the default. False when the node has no such property or the value cannot be written as code.
        /// </summary>
        public bool SetValue(DesignNode node, string property, object value)
        {
            PropertyDescription p = Describe(node, property);
            if (p == null) { Status = node.Field + " has no property " + property + " the designer sets"; return false; }
            TypeResolver names = Names();
            string code = value == null ? "null" : CodeValues.ToCode(value, value.GetType(), names);
            if (code == null) { Status = property + " is not written: the designer cannot write a " + value.GetType().Name + " as code"; return false; }
            SetProperty(node, p, code, names.Added.ToArray());
            return true;
        }

        /// <summary>Sets a property from the code an editor of the inspector made: removed when it is the default.</summary>
        public void SetProperty(DesignNode node, PropertyDescription p, string code, IEnumerable<string> usings = null)
        {
            bool isDefault = code == p.DefaultCode;
            if (isDefault && node.Get(p.Name) == null) return;
            Edit(node.Field + "." + p.Name + (isDefault ? " back to its default" : " = " + code), () =>
            {
                node.Set(p.Name, isDefault ? null : code);
                if (!isDefault) { AddUsings(p.Usings); AddUsings(usings); }
            });
        }

        /// <summary>Sets the code of a property as written by the user (null removes it).</summary>
        public void SetCode(DesignNode node, string property, string code, string what = null)
        {
            Edit(what ?? node.Field + "." + property + (code == null ? " removed" : " = " + code), () => node.Set(property, code));
        }

        /// <summary>Sets a value the panel keeps for a node (Grid.Row, DockPanel.Dock) as code; null or the default removes it.</summary>
        public void SetAttached(DesignNode node, string owner, string name, string code, string defaultCode = null)
        {
            bool isDefault = code == null || code == defaultCode || (defaultCode == null && code == "0" && (name == "Row" || name == "Column"));
            Edit(node.Field + "." + name + " = " + (isDefault ? "default" : code), () => node.SetAttached(owner, name, isDefault ? null : code));
        }

        /// <summary>Sets a value the panel keeps for a node, as the preview describes it.</summary>
        public void SetAttached(DesignNode node, AttachedDescription a, string code)
        {
            SetAttached(node, a.Owner, a.Name, code, a.DefaultCode);
        }

        /// <summary>
        /// Sets the handler of an event (null or "" removes it). A new handler gets an empty method in the code-behind,
        /// made first if missing. Returns the line of the method added, or 0.
        /// </summary>
        public int SetHandler(DesignNode node, string eventName, string handler)
        {
            handler = string.IsNullOrWhiteSpace(handler) ? null : handler.Trim();
            if (handler != null && !CSharpText.IsIdentifier(handler)) throw new ArgumentException(handler + " is not a name of a method");
            EventDescription e = Host.Describe(node.Field, FilePath).Events.FirstOrDefault(x => x.Name == eventName);
            if (handler != null && e == null) throw new ArgumentException(node.Field + " has no event " + eventName);
            int line = 0;
            Edit(node.Field + "." + eventName + (handler == null ? " has no handler" : " → " + handler), () =>
            {
                node.Events.RemoveAll(x => x.Name == eventName);
                if (handler == null) return;
                node.Events.Add(new DesignEvent { Name = eventName, Handler = handler });
                Behind.CreateIfMissing(Doc);
                if (Project != null) Project.AddCompile(Behind.Path);
                line = Behind.AddHandler(Doc.ClassName, handler, e.HandlerParameters);
                if (line > 0) line += Behind.AddUsings(e.Usings);
            });
            if (line > 0) Status = "Added " + handler + " to " + Path.GetFileName(Behind.Path) + " (line " + line + ")";
            return line;
        }

        /// <summary>The name a new handler of an event gets: button1_Click.</summary>
        public static string HandlerName(DesignNode node, string eventName) { return (node.Field == "this" ? "View" : node.Field) + "_" + eventName; }

        /// <summary>Renames the field of a node, in the designer file and in the code-behind.</summary>
        public void Rename(DesignNode node, string name)
        {
            if (node == Doc.View) throw new ArgumentException("the view is renamed with its class, in Visual Studio");
            name = (name ?? "").Trim();
            if (name == node.Field) return;
            if (!CSharpText.IsIdentifier(name)) throw new ArgumentException(name + " is not a name for a field");
            if (Doc.Find(name) != null) throw new ArgumentException("there is already a " + name);
            string old = node.Field;
            Edit("Renamed " + old + " to " + name, () =>
            {
                foreach (DesignNode n in Doc.Nodes)
                {
                    foreach (DesignProperty p in n.Properties) p.Code = CSharpText.RenameIdentifier(p.Code, old, name);
                    for (int i = 0; i < n.Extra.Count; i++)
                    {
                        string was = n.Extra[i], now = CSharpText.RenameIdentifier(was, old, name);
                        if (now == was) continue;
                        n.Extra[i] = now;
                        int order;
                        if (n.ExtraOrder.TryGetValue(was, out order)) { n.ExtraOrder.Remove(was); n.ExtraOrder[now] = order; }
                    }
                }
                for (int i = 0; i < Doc.Extra.Count; i++) Doc.Extra[i] = CSharpText.RenameIdentifier(Doc.Extra[i], old, name);
                node.Field = name;
                Behind.Rename(old, name);
            });
        }

        /// <summary>Sets the size the view is shown at.</summary>
        public void SetDesignSize(int width, int height)
        {
            width = Math.Max(100, Math.Min(8000, width));
            height = Math.Max(100, Math.Min(8000, height));
            if (width == Doc.DesignWidth && height == Doc.DesignHeight) return;
            Edit("Design size " + width + " x " + height, () => { Doc.DesignWidth = width; Doc.DesignHeight = height; });
        }

        /// <summary>
        /// Puts an image from outside the project (an icon of the Visual Studio Image Library, a file) in its Icons folder,
        /// embeds it, and sets the icon property from it. A file of the same name and content is used again; one of the same
        /// name and another content gets a number. Returns the code written.
        /// </summary>
        public string ImportIcon(DesignNode node, string property, string fileName, byte[] bytes)
        {
            if (Project == null) throw new InvalidOperationException("no project above the file: the image cannot be embedded");
            string dir = Path.Combine(Project.Folder, "Icons");
            Directory.CreateDirectory(dir);
            string stem = Path.GetFileNameWithoutExtension(fileName), ext = Path.GetExtension(fileName);
            string full = Path.Combine(dir, fileName);
            for (int i = 2; File.Exists(full) && !File.ReadAllBytes(full).SequenceEqual(bytes); i++) full = Path.Combine(dir, stem + i + ext);
            if (!File.Exists(full)) File.WriteAllBytes(full, bytes);
            return SetIcon(node, property, new ProjectImage { FullPath = full, RelativePath = Project.Relative(full) });
        }

        /// <summary>
        /// Sets an icon property from an image of the project: an embedded resource (embedded now if it was not), an image
        /// of the .resx, or a file. Returns the code written.
        /// </summary>
        public string SetIcon(DesignNode node, string property, ProjectImage image)
        {
            string code;
            TypeResolver names = Names();
            string icons = names.NameOf(typeof(AtlasPlot.Icons.IconSource));
            if (image == null) code = null;
            else if (image.ResxName != null)
            {
                string resources = (Project != null ? Project.RootNamespace + "." : "") + "Properties.Resources." + image.ResxName;
                if (!Doc.Usings.Contains("using AtlasPlot.WinForms;")) names.Added.Add("AtlasPlot.WinForms");
                code = resources + ".ToIconSource()";
            }
            else
            {
                string name = image.ResourceName;
                if (name == null && Project != null) name = Project.Embed(image.FullPath);
                code = name != null
                    ? icons + ".FromResource(typeof(" + Doc.ClassName + ").Assembly, " + CSharpText.Quote(name) + ")"
                    : image.FullPath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
                        ? icons + ".FromSvgFile(" + CSharpText.Quote(image.RelativePath) + ")"
                        : icons + ".FromImage(SkiaSharp.SKImage.FromEncodedData(" + CSharpText.Quote(image.RelativePath) + "))";
            }
            Edit(node.Field + "." + property + (code == null ? " has no icon" : " = " + image), () =>
            {
                node.Set(property, code);
                AddUsings(names);
            });
            return code;
        }

        #endregion
    }
}
