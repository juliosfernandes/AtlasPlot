using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;
using AtlasPlot.Icons;
using AtlasPlot.Skia;
using SkiaSharp;

namespace AtlasPlot.Designer.Code
{
    /// <summary>
    /// The preview, in the AppDomain of the project: it loads the build of the project and the libraries it references, makes
    /// the live controls of the designer file, draws the page and describes the node selected. Only copies of plain data go
    /// back to the designer (<see cref="PreviewResult"/>); the domain is unloaded when the project is built again.
    /// </summary>
    public sealed class PreviewWorker : MarshalByRefObject
    {
        private DesignDocument doc;
        private LiveTree tree;
        private ProjectInfo project;
        private string projectPath;
        private string build, buildProblem;
        private ReferenceStatus[] references = new ReferenceStatus[0];

        /// <summary>The worker lives as long as its domain.</summary>
        public override object InitializeLifetimeService() { return null; }

        /// <summary>A worker; the native Skia of the designer is set up first in this domain, as in the designer's.</summary>
        public PreviewWorker()
        {
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(IconSource).TypeHandle);
        }

        // the project of a designer file, and its build loaded once in this domain
        private void LoadProject(string designerPath)
        {
            ProjectInfo found = designerPath != null ? ProjectInfo.Find(designerPath) : null;
            string path = found != null ? found.Path : null;
            if (path != null && path == projectPath) { project.Reload(); return; }
            project = found;
            projectPath = path;
            if (project == null || build != null) return;
            LoadReferences();
            string assembly = project.OutputAssembly();
            if (assembly != null && UserAssemblies.LoadProject(assembly, out buildProblem)) build = assembly;
            LiveTree.ResxValue = ResxValue;
        }

        // the libraries the project refers to: those that use AtlasPlot are loaded (their controls go in the toolbox), the
        // others are found when the code needs them
        private void LoadReferences()
        {
            var list = new List<ReferenceStatus>();
            foreach (ProjectReference r in project.References())
            {
                var status = new ReferenceStatus { Name = r.Name, Path = r.Path };
                if (r.Kind == ReferenceKind.Framework) status.Status = "of .NET";
                else if (r.Problem != null) status.Status = r.Problem;
                else status.Status = UserAssemblies.LoadLibrary(r.Path);
                list.Add(status);
            }
            references = list.ToArray();
        }

        // the controls the toolbox offers from each library loaded
        private void CountControls()
        {
            foreach (ReferenceStatus r in references)
            {
                if (r.Status != "loaded" || r.Path == null) continue;
                string name = Path.GetFileNameWithoutExtension(r.Path);
                Assembly a = UserAssemblies.Libraries.FirstOrDefault(x => string.Equals(x.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
                r.Controls = a == null ? 0 : DesignTypes.Toolbox(new[] { a }).Count;
            }
        }

        // Properties.Resources.Name of the .resx, read from its file: an image (System.Drawing, found by name, so the code
        // of the designer needs no reference to it), an icon or a text
        private object ResxValue(string name)
        {
            string file;
            if (project == null || !project.ResxFiles().TryGetValue(name, out file) || !File.Exists(file)) return null;
            string ext = Path.GetExtension(file).ToLowerInvariant();
            const string Drawing = "System.Drawing, Version=4.0.0.0, Culture=neutral, PublicKeyToken=b03f5f7f11d50a3a";
            try
            {
                if (ext == ".ico")
                {
                    Type icon = Type.GetType("System.Drawing.Icon, " + Drawing);
                    if (icon != null) return Activator.CreateInstance(icon, file);
                }
                else if (ProjectInfo.IsImage(file))
                {
                    Type bitmap = Type.GetType("System.Drawing.Bitmap, " + Drawing);
                    if (bitmap != null) return Activator.CreateInstance(bitmap, new MemoryStream(File.ReadAllBytes(file)));
                }
            }
            catch (Exception) { return null; }
            return TextFile.Read(file);
        }

        /// <summary>Makes the live controls of the designer file, draws the page and describes the node selected.</summary>
        public PreviewResult Render(PreviewRequest request)
        {
            var result = new PreviewResult { Scale = request.Scale };
            try
            {
                LoadProject(request.DesignerPath);
                result.Build = build;
                result.BuildProblem = buildProblem;
                CountControls();
                result.References = references;
                doc = DesignerFile.Read(request.DesignerText);
                tree = new LiveTree(doc, project);
                tree.Build();
                result.ViewFiles = tree.ViewFiles.ToArray();
                var figure = new Figure { Padding = 0, Theme = request.Dark ? Theme.Dark() : Theme.Light() };
                figure.Content = doc.View.Live as FigureElement;
                // the groups with nothing in them yet are shown, to drop items in
                foreach (DesignNode n in doc.Nodes) { var ribbon = n.Live as Ribbon; if (ribbon != null) ribbon.ShowsEmptyGroups = true; }
                sampled.Clear();
                foreach (DesignNode n in doc.Nodes) SampleData(n.Live, n.Field);
                foreach (DesignNode n in doc.Nodes) SampleRows(n);
                foreach (string shown in request.ShownTabs ?? new string[0]) ShowTabOf(shown);
                ShowTabOf(request.Selected);
                OpenMenuOf(request.Selected, figure, request);
                Draw(figure, request, result);
                result.Nodes = new[] { doc.View }.Concat(doc.Nodes).Select(n => Info(n, figure)).ToArray();
                Describe(request.Selected, request.DesignerPath, result);
            }
            catch (Exception e)
            {
                result.Error = LiveTree.Message(e);
            }
            return result;
        }

#if !NETCORE
        private readonly List<System.Windows.Forms.Form> windows = new List<System.Windows.Forms.Form>();
#endif

        /// <summary>
        /// Shows the view in a window, to be tried: the class of the build, its code-behind running, when the build is
        /// newer than the view and its code-behind and the view is saved; else the controls made from the designer file
        /// (no code-behind). A TitleBar of the view replaces the window's. Windows only.
        /// </summary>
        public RunResult Run(PreviewRequest request)
        {
            var result = new RunResult();
            try
            {
                LoadProject(request.DesignerPath);
                DesignDocument runDoc = DesignerFile.Read(request.DesignerText);
                string why;
                Type compiled = CompiledView(runDoc, request, out why);
                FigureElement view;
                if (compiled != null)
                {
                    view = (FigureElement)Activator.CreateInstance(compiled);
                    result.FromBuild = true;
                }
                else
                {
                    var runTree = new LiveTree(runDoc, project);
                    runTree.Build();
                    view = runDoc.View.Live as FigureElement;
                    result.Message = why;
                }
                if (view == null) { result.Message = "The view makes no control to show"; return result; }
#if NETCORE
                result.Message = "A view is tried in a window on Windows";
#else
                var form = new System.Windows.Forms.Form
                {
                    Text = runDoc.ClassName + (result.FromBuild ? "" : " (the designer file: no code-behind)"),
                    ClientSize = new System.Drawing.Size(Math.Max(200, (int)request.Width), Math.Max(120, (int)request.Height)),
                    StartPosition = System.Windows.Forms.FormStartPosition.CenterScreen,
                    ShowInTaskbar = true,
                };
                var control = new AtlasPlot.WinForms.FigureControl { Dock = System.Windows.Forms.DockStyle.Fill };
                control.Figure.Padding = 0;
                control.Figure.Theme = request.Dark ? Theme.Dark() : Theme.Light();
                control.Figure.Content = view;
                form.Controls.Add(control);
                // a title bar of the view replaces the window's: it moves it, maximizes it, closes it
                TitleBar bar = FirstTitleBar(view, runDoc, result.FromBuild);
                if (bar != null) control.ReplaceTitleBar(bar);
                form.FormClosed += (s, e) => windows.Remove(form);
                windows.Add(form);
                form.Show();
                WindowFront.Bring(form.Handle);   // in front of the editor that asked for it, with the keyboard
                form.Activate();
                result.Shown = true;
#endif
            }
            catch (Exception e)
            {
                result.Message = LiveTree.Message(e);
            }
            return result;
        }

        /// <summary>How many windows of <see cref="Run"/> are open.</summary>
        public int RunWindows
        {
#if NETCORE
            get { return 0; }
#else
            get { return windows.Count; }
#endif
        }

        /// <summary>Closes the windows of <see cref="Run"/> (before the domain is unloaded, or on Shift+F5).</summary>
        public void CloseRunWindows()
        {
#if !NETCORE
            foreach (System.Windows.Forms.Form f in windows.ToArray()) f.Close();
            windows.Clear();
#endif
        }

        /// <summary>For the self-test: the last window of <see cref="Run"/> drawn into a PNG file; false when there is none.</summary>
        public bool SaveRunWindow(string path)
        {
#if NETCORE
            return false;
#else
            if (windows.Count == 0) return false;
            System.Windows.Forms.Form f = windows[windows.Count - 1];
            using (var bitmap = new System.Drawing.Bitmap(f.Width, f.Height))
            {
                f.DrawToBitmap(bitmap, new System.Drawing.Rectangle(0, 0, f.Width, f.Height));
                bitmap.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
            return true;
#endif
        }

        // the title bar of the view: a field of the class of the build, or a node made from the file
        private static TitleBar FirstTitleBar(FigureElement view, DesignDocument d, bool fromBuild)
        {
            if (!fromBuild) return d.Nodes.Select(n => n.Live).OfType<TitleBar>().FirstOrDefault();
            foreach (FieldInfo f in view.GetType().GetFields(BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public))
                if (typeof(TitleBar).IsAssignableFrom(f.FieldType)) { var bar = f.GetValue(view) as TitleBar; if (bar != null) return bar; }
            return null;
        }

        // the class of the view in the build loaded, when it is newer than the view and its code-behind; else why not
        private Type CompiledView(DesignDocument d, PreviewRequest request, out string why)
        {
            why = null;
            if (build == null) { why = "The project has no build"; return null; }
            if (request.Unsaved) { why = "The view has changes not saved"; return null; }
            string full = string.IsNullOrEmpty(d.Namespace) ? d.ClassName : d.Namespace + "." + d.ClassName;
            Type type = null;
            foreach (Assembly a in AppDomain.CurrentDomain.GetAssemblies())
            {
                if (a.IsDynamic) continue;
                try { type = a.GetType(full, false); } catch (Exception) { type = null; }
                if (type != null) break;
            }
            if (type == null || !typeof(FigureElement).IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) == null)
            {
                why = "The build has no view " + full;
                return null;
            }
            DateTime built = File.GetLastWriteTimeUtc(build);
            string behind = request.DesignerPath == null ? null : request.DesignerPath.Replace(".Designer.cs", ".cs");
            if ((request.DesignerPath != null && File.Exists(request.DesignerPath) && File.GetLastWriteTimeUtc(request.DesignerPath) > built)
                || (behind != null && File.Exists(behind) && File.GetLastWriteTimeUtc(behind) > built))
            {
                why = "The build is older than the view: build the project to run its code-behind";
                return null;
            }
            return type;
        }

        /// <summary>Describes another node of the controls made last, with no new picture.</summary>
        public PreviewResult Describe(string selected, string designerPath)
        {
            var result = new PreviewResult();
            try { if (doc != null) Describe(selected, designerPath, result); }
            catch (Exception e) { result.Error = LiveTree.Message(e); }
            return result;
        }

        private static void Draw(Figure figure, PreviewRequest request, PreviewResult result)
        {
            int w = Math.Max(1, request.Width), h = Math.Max(1, request.Height);
            float scale = request.Scale > 0 ? request.Scale : 1;
            int pw = Math.Max(1, (int)Math.Ceiling(w * scale)), ph = Math.Max(1, (int)Math.Ceiling(h * scale));
            var info = new SKImageInfo(pw, ph, SKColorType.Bgra8888, SKAlphaType.Premul);
            using (var bitmap = new SKBitmap(info))
            using (var canvas = new SKCanvas(bitmap))
            {
                canvas.Clear(SKColors.White);
                canvas.Scale(scale);
                SkiaBackend.Render(figure, canvas, w, h);
                canvas.Flush();
                result.Pixels = bitmap.Bytes;
                result.PixelWidth = pw;
                result.PixelHeight = ph;
            }
        }

        // axes with nothing in them show data made up for the page (never written in the file): what the plot will look like
        // the controls given samples to be seen: their items are not theirs
        private readonly HashSet<object> sampled = new HashSet<object>();

        private void SampleData(object live, string field)
        {
            try
            {
                // an image with no picture: an outline with its name, to see it, select it and drop on it (never written)
                var image = live as AtlasPlot.Controls.Image;
                if (image != null && image.Source == null)
                {
                    string name = field ?? "image";
                    image.Source = IconSource.FromDrawing((c, r, color) =>
                    {
                        using (var line = new SkiaSharp.SKPaint { IsAntialias = true, Style = SkiaSharp.SKPaintStyle.Stroke, StrokeWidth = 1, Color = new SkiaSharp.SKColor(128, 128, 128), PathEffect = SkiaSharp.SKPathEffect.CreateDash(new[] { 4f, 3f }, 0) })
                            c.DrawRect(new SkiaSharp.SKRect(r.Left + 0.5f, r.Top + 0.5f, r.Right - 0.5f, r.Bottom - 0.5f), line);
                        using (var text = new SkiaSharp.SKPaint { IsAntialias = true, Color = new SkiaSharp.SKColor(128, 128, 128), TextSize = Math.Min(12, r.Height / 3), TextAlign = SkiaSharp.SKTextAlign.Center })
                            c.DrawText(name, r.MidX, r.MidY + text.TextSize / 3, text);
                    }, 1.5f);
                    sampled.Add(live);
                    return;
                }
                // a polar axes holds its polar axis only: a rose, at a radius of 1
                var polar = live as AxesPolar;
                if (polar != null && polar.Plot.GetPlottables().All(p => p == polar.PolarAxis))
                {
                    double[] degrees = Enumerable.Range(0, 361).Select(i => (double)i).ToArray();
                    double[] radii = degrees.Select(d => 0.5 + 0.5 * Math.Cos(3 * d * Math.PI / 180)).ToArray();
                    // as large as its circles (a radius the file set is kept)
                    double outer = polar.PolarAxis.Circles.Count > 0 ? polar.PolarAxis.Circles.Max(c => c.Radius) : 1;
                    if (!(outer > 0)) outer = 1;
                    polar.Plot.Add.ScatterLine(polar.ToCoordinates(radii.Select(r => r * outer).ToArray(), degrees)).LegendText = "sample: rose";
                    polar.AutoScale();
                    return;
                }
                var axes2 = live as Axes2D;
                if (axes2 != null && !axes2.Plot.GetPlottables().Any())
                {
                    double[] xs = Enumerable.Range(0, 101).Select(i => i / 10.0).ToArray();
                    axes2.AddScatter2D(xs, xs.Select(x => Math.Sin(x)).ToArray()).LegendText = "sample: sin";
                    axes2.AddScatter2D(xs, xs.Select(x => 0.6 * Math.Cos(x * 1.3)).ToArray()).LegendText = "sample: cos";
                    axes2.AutoScale();
                    return;
                }
                var axes3 = live as Axes3D;
                if (axes3 != null && !axes3.Plot.GetPlottables().Any())
                {
                    double[] g = Enumerable.Range(0, 31).Select(i => -3 + i * 0.2).ToArray();
                    var zs = new double[g.Length, g.Length];
                    for (int i = 0; i < g.Length; i++) for (int j = 0; j < g.Length; j++) zs[i, j] = Math.Sin(g[i]) * Math.Cos(g[j]);
                    axes3.Plot.Add.Surface(g, g, zs);
                    axes3.AutoScale();
                    return;
                }
                // a list of choices with none yet would be drawn as nothing at all: two to see it, select it and drop by it
                var segments = live as SegmentedControl;
                if (segments != null && segments.Items.Count == 0) { segments.Items.AddRange(new[] { "Sample 1", "Sample 2" }); segments.Invalidate(); sampled.Add(live); return; }
                var chips = live as ChipGroup;
                if (chips != null && chips.Chips.Count == 0) { chips.Chips.Add(new Chip("Sample 1", true)); chips.Chips.Add(new Chip("Sample 2")); chips.Invalidate(); sampled.Add(live); }
            }
            catch (Exception) { }   // no sample: the axes as they are
        }

        // a list, a tree, a grid or a choice bound to an ItemsSource has no data on the page: rows made up to see it (never
        // written), the column's property in each of its cells
        private void SampleRows(DesignNode n)
        {
            try
            {
                if (!n.Extra.Any(x => x.Contains(".Bind(\"ItemsSource\"") || x.Contains(".Bind(@\"ItemsSource\""))) return;
                var list = n.Live as ItemsControl;
                if (list != null && list.ItemsSource == null && list.Items.Count == 0)
                {
                    Type[] element = SampleTypes(n);
                    for (int i = 1; i <= 3; i++)
                    {
                        int k = i;
                        string[] values = list.Columns.Skip(1).Select(c => SampleCell(c, element, k)).ToArray();
                        ViewItem item = list is TreeView ? (ViewItem)new TreeViewItem("Sample " + i, values) : new ListBoxItem("Sample " + i, values);
                        if (list is TreeView && i == 1) item.Add(new TreeViewItem("Sample 1.1", values));
                        list.Items.Add(item);
                    }
                    sampled.Add(list);
                    return;
                }
                var combo = n.Live as ComboBox;
                if (combo != null && combo.ItemsSource == null && combo.Items.Count == 0) { combo.Items.AddRange(new[] { "Sample 1", "Sample 2" }); combo.SelectedIndex = 0; sampled.Add(combo); return; }
                var segments = n.Live as SegmentedControl;
                if (segments != null && segments.ItemsSource == null && segments.Items.Count == 0) { segments.Items.AddRange(new[] { "Sample 1", "Sample 2" }); sampled.Add(segments); return; }
                var radios = n.Live as RadioGroup;
                if (radios != null && radios.ItemsSource == null && radios.Items.Count == 0) { radios.Items.AddRange(new[] { "Sample 1", "Sample 2" }); sampled.Add(radios); }
            }
            catch (Exception) { }   // no sample: as it is
        }

        // the types of the objects of a bound ItemsSource, as the type of data of the view says: the element, then the
        // children's elements down a tree (empty when it is not known)
        private Type[] SampleTypes(DesignNode n)
        {
            var types = new List<Type>();
            try
            {
                string bound = n.Extra.Select(x => System.Text.RegularExpressions.Regex.Match(x, @"\.Bind\(@?""ItemsSource"",\s*new\s+Binding\(@?""([^""]*)""")).Where(m => m.Success).Select(m => m.Groups[1].Value).FirstOrDefault();
                Type data = doc.DataType != null ? FindType(doc.DataType) : null;
                Type t = data == null || bound == null ? null : ElementType(PathType(data, bound));
                string children = n.Get("ChildrenPath") != null ? CSharpText.Unquote(n.Get("ChildrenPath")) : null;
                while (t != null && !types.Contains(t))
                {
                    types.Add(t);
                    t = children == null ? null : ElementType(PathType(t, children));
                }
            }
            catch (Exception) { }
            return types.ToArray();
        }

        private Type FindType(string name)
        {
            return (UserAssemblies.Project != null ? UserAssemblies.Project.GetType(name) : null)
                ?? AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).Select(a => a.GetType(name)).FirstOrDefault(x => x != null);
        }

        // the type at the end of a path of properties, or null
        private static Type PathType(Type t, string path)
        {
            foreach (string part in path.Split('.'))
            {
                if (t == null) return null;
                System.Reflection.PropertyInfo p = t.GetProperty(part.Trim());
                t = p == null ? null : p.PropertyType;
            }
            return t;
        }

        private static Type ElementType(Type t)
        {
            if (t == null || t == typeof(string)) return null;
            Type generic = t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? t
                : t.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            return generic != null ? generic.GetGenericArguments()[0] : null;
        }

        // a cell of sample row i, as the column's type shows it: a check box, a number with its unit, a date, an option
        private static string SampleCell(DataGridColumn c, Type[] element, int i)
        {
            var check = c as DataGridCheckBoxColumn;
            if (check != null) return check.IsThreeState && i == 3 ? "" : i % 2 == 1 ? "True" : "False";
            var number = c as DataGridNumericColumn;
            if (number != null) return number.Format(number.Limit(i * 10));
            var date = c as DataGridDateColumn;
            if (date != null) return date.Format(DateTime.Today.AddDays(i) + (date.ShowTime ? TimeSpan.FromHours(8 + i) : TimeSpan.Zero));
            var choice = c as DataGridComboBoxColumn;
            if (choice != null && choice.ItemsSource != null)
            {
                List<object> options = choice.ItemsSource.Cast<object>().ToList();
                return options.Count > 0 ? choice.Display(options[(i - 1) % options.Count]) : "";
            }
            return c.Binding != null && c.Binding.Path.Length > 0 ? SampleValue(element, c.Binding.Path, i) : "…";
        }

        // a value of sample row i for a column: of the type of its property (empty when no level has it, as the list shows it)
        private static string SampleValue(Type[] levels, string path, int i)
        {
            if (levels.Length == 0) return path + " " + i;
            Type t = levels.Select(l => PathType(l, path)).FirstOrDefault(x => x != null);
            if (t == null) return "";
            t = Nullable.GetUnderlyingType(t) ?? t;
            if (t == typeof(bool)) return (i % 2 == 1).ToString();
            if (t == typeof(DateTime) || t == typeof(DateTimeOffset)) return DateTime.Today.AddDays(i).ToString("d");
            if (t == typeof(TimeSpan)) return TimeSpan.FromMinutes(i * 5).ToString();
            if (t.IsEnum) { Array values = Enum.GetValues(t); return values.Length > 0 ? values.GetValue((i - 1) % values.Length).ToString() : ""; }
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Byte: case TypeCode.SByte: case TypeCode.Int16: case TypeCode.UInt16:
                case TypeCode.Int32: case TypeCode.UInt32: case TypeCode.Int64: case TypeCode.UInt64:
                    return (i * 10).ToString(System.Globalization.CultureInfo.CurrentCulture);
                case TypeCode.Single: case TypeCode.Double: case TypeCode.Decimal:
                    return (i * 0.25).ToString("0.00", System.Globalization.CultureInfo.CurrentCulture);
                case TypeCode.String: case TypeCode.Char:
                    return path + " " + i;
            }
            return "…";
        }

        // a part of a tab selected (the tab, a group, an item), or a page of a TabControl, or what is in it: that tab is shown;
        // an Expander selected, or what is in it, is shown open (on the page only: the file keeps its IsExpanded)
        private void ShowTabOf(string selected)
        {
            for (DesignNode e = selected != null && selected != "this" ? doc.Find(selected) : null; e != null; e = e.Parent)
            {
                var expander = e.Live as Expander;
                if (expander != null) expander.IsExpanded = true;
            }
            DesignNode n = selected != null && selected != "this" ? doc.Find(selected) : null;
            for (; n != null; n = n.Parent)
            {
                var tab = n.Live as RibbonTab;
                var ribbon = n.Parent != null ? n.Parent.Live as Ribbon : null;
                if (tab != null && ribbon != null) { ribbon.SelectedTab = tab; return; }
                var page = n.Live as TabItem;
                var pages = n.Parent != null ? n.Parent.Live as TabControl : null;
                if (page != null && pages != null) { pages.SelectedItem = page; return; }
            }
        }

        // a context menu selected, or one of its items: shown open below the control it belongs to, to see and edit its items
        // (on the page only)
        private void OpenMenuOf(string selected, Figure figure, PreviewRequest request)
        {
            DesignNode n = selected != null && selected != "this" ? doc.Find(selected) : null;
            while (n != null && n.Parent != null) n = n.Parent;
            var menu = n != null && doc.Components.Contains(n) ? n.Live as ContextMenu : null;
            if (menu == null) return;
            string code = "this." + n.Field;
            DesignNode owner = new[] { doc.View }.Concat(doc.Nodes).FirstOrDefault(o => o != n && o.Get("ContextMenu") == code);
            var element = owner != null ? owner.Live as FigureElement : null;
            if (element == null || element.Figure != figure) return;
            int w = Math.Max(1, request.Width), h = Math.Max(1, request.Height);
            figure.Input.SetSize(w, h);
            figure.Layout(w, h);
            // the view's own menu: at its top left, as a right click there (below the whole view it would not be seen)
            if (owner == doc.View) menu.Open(element, new ScottPlot.Pixel(element.LastRect.Left + 16, element.LastRect.Top + 16), false);
            else menu.Open(element, default(ScottPlot.Pixel), true);
        }

        // the ribbon or the menu bar a part is drawn by, from the nodes above it
        private static FigureElement OwnerOfPart(DesignNode n)
        {
            for (DesignNode up = n.Parent; up != null; up = up.Parent)
                if (up.Live is FigureElement) return (FigureElement)up.Live;
            return null;
        }

        private NodeInfo Info(DesignNode n, Figure figure)
        {
            Type t = n == doc.View ? typeof(UserControl) : n.Type;
            var info = new NodeInfo
            {
                Field = n.Field,
                TypeFullName = n.ViewFile != null ? n.TypeName : t != null ? t.FullName : n.TypeName,
                TypeName = n.ViewFile != null ? n.TypeName.Substring(n.TypeName.LastIndexOf('.') + 1) : t != null ? t.Name : n.TypeName,
                TypeFound = t != null && t.IsInstanceOfType(n.Live),
                IsProjectView = n.ViewFile != null || (t != null && typeof(UserControl).IsAssignableFrom(t) && t.Assembly != typeof(UserControl).Assembly),
                // a view of the project holds its own controls, not the ones dropped on it here
                Slot = n == doc.View || n.ViewFile != null ? null : DesignTypes.SlotOf(t),
                Problems = n.Problems.ToArray(),
            };
            info.Kind = n == doc.View ? "Element" : DesignTypes.KindOf(t);
            info.Accepts = n.ViewFile != null ? null : DesignTypes.AcceptsOf(n == doc.View ? null : t);
            TypeResolver names = tree.Resolver;
            if (t != null) info.ChildAttachedOwners = DesignTypes.AttachedOf(t).Select(a => names.NameOf(a.Owner)).Distinct().ToArray();
            names.Added.Clear();
            // a part of a ribbon or a menu bar: where its owner draws it
            if (!(n.Live is FigureElement) && n.Live != null)
            {
                FigureElement owner = OwnerOfPart(n);
                ScottPlot.PixelRect pr = default(ScottPlot.PixelRect);
                if (owner is Ribbon) pr = ((Ribbon)owner).PartRect(n.Live);
                else if (owner is Menu && n.Live is MenuItem) pr = ((Menu)owner).ItemRect((MenuItem)n.Live);
                else if (owner is ContextMenu && n.Live is MenuItem) pr = ((ContextMenu)owner).ItemRect((MenuItem)n.Live);
                info.Shown = owner != null && owner.Figure == figure && pr.Width > 0;
                info.Left = pr.Left; info.Top = pr.Top; info.Right = pr.Right; info.Bottom = pr.Bottom;
                if (n.Live is RibbonTab || n.Live is RibbonGroup) info.StackOrientation = 1;   // their parts go left to right
                return info;
            }
            if (n.Live is Ribbon || n.Live is Menu) info.StackOrientation = 1;
            var e = n.Live as FigureElement;
            bool shown = e != null && e.Figure == figure;
            for (FigureElement up = e; shown && up != null; up = up.Parent) if (!up.IsVisible) shown = false;
            // what is on a page of a TabControl not shown is not seen (it keeps the place it had when it was)
            for (FigureElement up = e.Parent, below = e; shown && up != null; below = up, up = up.Parent)
                if (up is TabControl && below is TabItem && below != e && ((TabControl)up).SelectedItem != below) shown = false;
            if (shown)
            {
                ScottPlot.PixelRect r = e is ContextMenu ? ((ContextMenu)e).PanelRect : e.LastRect;   // an open menu: its panel
                info.Shown = r.Width > 0 || r.Height > 0;
                info.Left = r.Left;
                info.Top = r.Top;
                info.Right = r.Right;
                info.Bottom = r.Bottom;
            }
            // a page of a TabControl not shown: its tab, where a click selects it (and shows it) and a drop goes into it
            var page = e as TabItem;
            var pages = page != null ? page.Parent as TabControl : null;
            if (pages != null && pages.SelectedItem != page && pages.Figure == figure && pages.IsVisible)
            {
                ScottPlot.PixelRect tab = pages.TabRect(page);
                info.Shown = tab.Width > 0;
                info.Left = tab.Left; info.Top = tab.Top; info.Right = tab.Right; info.Bottom = tab.Bottom;
            }
            var stack = e as StackPanel;
            if (stack != null) info.StackOrientation = stack.Orientation == Orientation.Horizontal ? 1 : 0;
            var wrap = e as WrapPanel;
            if (wrap != null) info.WrapOrientation = wrap.Orientation == Orientation.Horizontal ? 1 : 0;
            var wrapping = e.Parent as WrapPanel;
            if (wrapping != null) info.WrapLine = wrapping.LineOf(e);
            info.TabStop = e.Focusable && e.IsTabStop && !(e is Panel) && !(e is UserControl);
            info.TabIndex = e.TabIndex;
            var items = e as ItemsControl;
            if (items != null && info.Shown && items.Columns.Count > 0)
            {
                info.ColumnHeaders = items.Columns.SelectMany(c =>
                {
                    ScottPlot.PixelRect h = items.ColumnHeaderRect(c);
                    return h.Width > 0 ? new[] { h.Left, h.Right } : new[] { float.NaN, float.NaN };
                }).ToArray();
                ScottPlot.PixelRect first = items.ColumnHeaderRect(items.Columns[0]);
                info.HeaderTop = first.Top;
                info.HeaderBottom = first.Bottom;
            }
            var grid = e as Grid;
            if (grid != null && info.Shown)
            {
                ScottPlot.PixelRect g = grid.LastRect;
                info.GridColumns = Bounds(g.Left, g.Width, grid.ColumnDefinitions.Select(c => (float)c.ActualWidth).ToArray(), grid.ColumnSpacing);
                info.GridRows = Bounds(g.Top, g.Height, grid.RowDefinitions.Select(c => (float)c.ActualHeight).ToArray(), grid.RowSpacing);
                info.GridColumnLengths = grid.ColumnDefinitions.Select(c => LengthText(c.Width)).ToArray();
                info.GridRowLengths = grid.RowDefinitions.Select(c => LengthText(c.Height)).ToArray();
            }
            return info;
        }

        // a length of a row or column as it is typed: Auto, *, 2*, 120
        private static string LengthText(GridLength g)
        {
            string v = g.Value.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);
            if (g.GridUnitType == GridUnitType.Auto) return "Auto";
            if (g.GridUnitType == GridUnitType.Star) return g.Value == 1 ? "*" : v + "*";
            return v;
        }

        // the start and end of each row or column: [start0, end0, start1, end1...]
        private static float[] Bounds(float start, float size, float[] actual, float spacing)
        {
            if (actual.Length == 0 || actual.Sum() <= 0) return new[] { start, start + size };
            var b = new float[actual.Length * 2];
            float at = start;
            for (int i = 0; i < actual.Length; i++)
            {
                b[2 * i] = at;
                b[2 * i + 1] = at + actual[i];
                at += actual[i] + spacing;
            }
            return b;
        }

        #region The node selected

        private void Describe(string field, string designerPath, PreviewResult result)
        {
            DesignNode n = field == "this" ? doc.View : field != null ? doc.Find(field) : null;
            if (n == null) return;
            Type t = n == doc.View ? typeof(UserControl) : n.Type;
            if (t == null || !t.IsInstanceOfType(n.Live)) return;
            TypeResolver names = tree.Resolver;
            var props = new List<PropertyDescription>();
            foreach (PropertyInfo p in DesignTypes.Settable(t).OrderBy(p => p.Name, StringComparer.Ordinal))
            {
                if (props.Any(x => x.Name == p.Name)) continue;   // a property hidden by a new one
                if (!DesignTypes.IsBrowsable(p)) continue;         // [Browsable(false)], [DesignerSerializationVisibility(Hidden)]
                PropertyDescription d = Property(n, p, names);
                if (d != null) props.Add(d);
            }
            result.Properties = props.ToArray();
            result.Items = ItemsOf(n.Live, names);
            if (result.Items != null && sampled.Contains(n.Live)) { result.Items.Texts = new string[0]; result.Items.Values = new string[0][]; }

            TypeResolver behind = new CodeBehind(designerPath ?? "View.Designer.cs").Resolver(doc.Namespace);
            result.Events = DesignTypes.Events(t).Where(DesignTypes.IsBrowsable).Select(ev =>
            {
                behind.Added.Clear();
                string parameters = DesignTypes.HandlerParameters(ev, behind);
                return new EventDescription { Name = ev.Name, HandlerParameters = parameters, Usings = behind.Added.ToArray(), Description = DesignTypes.DescriptionOf(ev) };
            }).ToArray();
            // a command: the method it runs, written as a handler (Execute += this.OnSave), a method with no parameters
            if (typeof(AtlasPlot.Interactivity.FigureCommand).IsAssignableFrom(t))
                result.Events = result.Events.Concat(new[] { new EventDescription { Name = "Execute", HandlerParameters = "", Usings = new string[0], Description = "The method of the code-behind that runs the command" } }).ToArray();

            var element = n.Live as FigureElement;
            Type panel = n.Parent != null ? n.Parent.Type : null;
            if (element != null && panel != null)
                result.Attached = DesignTypes.AttachedOf(panel).Select(a =>
                {
                    names.Added.Clear();
                    object now = a.Get(element), fresh = a.Get(new Border());
                    var d = new AttachedDescription
                    {
                        Owner = names.NameOf(a.Owner),
                        Name = a.Name,
                        Kind = a.ValueType.IsEnum ? PropertyKind.Enum : a.ValueType == typeof(double) ? PropertyKind.Double : PropertyKind.Integer,
                        ValueText = now is double && double.IsNaN((double)now) ? "" : now is double ? ((double)now).ToString("R", CultureInfo.InvariantCulture) : now != null ? Convert.ToString(now, CultureInfo.InvariantCulture) : "",
                        DefaultCode = CodeValues.ToCode(fresh, a.ValueType, names),
                    };
                    if (a.ValueType.IsEnum)
                    {
                        d.EnumNames = Enum.GetNames(a.ValueType);
                        d.EnumCodes = d.EnumNames.Select(x => CodeValues.ToCode(Enum.Parse(a.ValueType, x), a.ValueType, names)).ToArray();
                    }
                    return d;
                }).ToArray();
            names.Added.Clear();
        }

        // the items of a list the designer edits: a List<string> (ComboBox, SegmentedControl, RadioGroup) or flat rows
        // (ListBox), or a tree (TreeView: its rows with how deep each is); not a DataGrid nor a legend
        private static ItemsDescription ItemsOf(object live, TypeResolver names)
        {
            if (live == null) return null;
            Type t = live.GetType();
            if (live is ItemsControl)
            {
                if (live is DataGrid || live is LegendView) return null;
                if (live is TreeView)
                {
                    var texts = new List<string>();
                    var depths = new List<int>();
                    Action<IEnumerable<ViewItem>, int> walk = null;
                    walk = (level, depth) => { foreach (ViewItem i in level) { texts.Add(i.Text ?? ""); depths.Add(depth); walk(i.Items, depth + 1); } };
                    walk(((ItemsControl)live).Items, 0);
                    names.Added.Clear();
                    var tree = new ItemsDescription { Kind = "Tree", Texts = texts.ToArray(), Depths = depths.ToArray(), ItemTypeCode = names.NameOf(typeof(TreeViewItem)) };
                    names.Added.Clear();
                    return tree;
                }
                var rows = ((ItemsControl)live).Items;
                Type row = rows.Count > 0 ? rows[0].GetType() : typeof(ListBoxItem);
                if (row != typeof(ListBoxItem) && row != typeof(ViewItem)) row = typeof(ListBoxItem);
                names.Added.Clear();
                var d = new ItemsDescription { Kind = "ViewItems", Texts = rows.Select(r => r.Text ?? "").ToArray(), ItemTypeCode = names.NameOf(row) };
                d.Values = rows.Select(r => r.Values.Select(v => v ?? "").ToArray()).ToArray();
                List<DataGridColumn> columns = ((ItemsControl)live).Columns;
                if (columns.Count >= 2) d.Headers = columns.Select(c => c.Header ?? "").ToArray();
                names.Added.Clear();
                return d;
            }
            PropertyInfo items = t.GetProperty("Items", BindingFlags.Public | BindingFlags.Instance);
            if (items != null && items.PropertyType == typeof(List<string>))
            {
                var list = items.GetValue(live) as List<string>;
                return list == null ? null : new ItemsDescription { Kind = "Strings", Texts = list.ToArray() };
            }
            return null;
        }

        private PropertyDescription Property(DesignNode n, PropertyInfo p, TypeResolver names)
        {
            Type type = p.PropertyType, bare = Nullable.GetUnderlyingType(type) ?? type;
            object value;
            try { value = p.GetValue(n.Live); }
            catch (Exception) { return null; }
            // the outline of an image with no picture is the page's, not its Source
            if (p.Name == "Source" && n.Live is AtlasPlot.Controls.Image && sampled.Contains(n.Live)) value = null;
            names.Added.Clear();
            var d = new PropertyDescription
            {
                Name = p.Name,
                TypeName = bare.Name + (bare != type ? "?" : ""),
                FileCode = n.Get(p.Name),
                Kind = KindOf(bare),
            };
            try { d.ValueCode = CodeValues.ToCode(value, type, names); } catch (Exception) { }
            // [DefaultValue] says the default; else the value of a new control
            var given = (System.ComponentModel.DefaultValueAttribute)Attribute.GetCustomAttribute(p, typeof(System.ComponentModel.DefaultValueAttribute), true);
            try { d.DefaultCode = CodeValues.ToCode(given != null ? given.Value : LiveTree.DefaultOf(n.Live.GetType(), p), type, names); } catch (Exception) { }
            d.Category = DesignTypes.CategoryOf(p);
            d.Description = DesignTypes.DescriptionOf(p);
            var display = (System.ComponentModel.DisplayNameAttribute)Attribute.GetCustomAttribute(p, typeof(System.ComponentModel.DisplayNameAttribute), true);
            if (display != null && !string.IsNullOrEmpty(display.DisplayName)) d.DisplayName = display.DisplayName;
            var editor = (AtlasPlot.Design.DesignerEditorAttribute)Attribute.GetCustomAttribute(p, typeof(AtlasPlot.Design.DesignerEditorAttribute), true);
            if (editor != null && editor.Kind != AtlasPlot.Design.DesignerEditorKind.Default)
            {
                d.Editor = editor.Kind.ToString();
                d.Filter = editor.Filter;
            }
            d.ValueText = Text(value, d.Kind);
            if (d.Kind == PropertyKind.Inlines && value != null)
            {
                bool beyond;
                d.Pieces = InlineCode.Read((AtlasPlot.Controls.Documents.InlineCollection)value, out beyond).ToArray();
                d.PiecesBeyondEditor = beyond;
            }
            // the code of the file means the value the designer would write (new Thickness(16f, 0f, 16f, 0f) and
            // new Thickness(16f, 0f)): edited with the editor of its type; else kept as code
            if (d.FileCode != null && d.FileCode != d.ValueCode)
            {
                object a, b;
                string error;
                bool failed = n.Problems.Any(x => x.StartsWith(p.Name + ":", StringComparison.Ordinal));
                // an icon keeps the picker of icons whatever the code that makes it (FromResource, a file)
                if (d.Kind == PropertyKind.Icon) d.IsOwnCode = failed;
                else if (d.Kind == PropertyKind.Inlines) d.IsOwnCode = failed || d.PiecesBeyondEditor || RefersToCode(d.FileCode) || (d.Pieces != null && InlineCode.RefersToCode(d.Pieces, d.FileCode));   // the editor of pieces, unless it would lose some
                else d.IsOwnCode = failed || d.ValueCode == null || RefersToCode(d.FileCode)
                    || !(tree.Evaluator.TryEvaluate(d.FileCode, type, out a, out error) && tree.Evaluator.TryEvaluate(d.ValueCode, type, out b, out error) && CodeValues.Same(a, b));
            }
            if (d.Kind == PropertyKind.Enum)
            {
                d.EnumNames = Enum.GetNames(bare);
                d.EnumCodes = d.EnumNames.Select(x => CodeValues.ToCode(Enum.Parse(bare, x), bare, names)).ToArray();
            }
            d.Usings = names.Added.ToArray();
            names.Added.Clear();
            return d;
        }

        // code that refers to something else (a member of the view, a call): kept as written, even when its value is one
        // the designer could write, so editing it does not lose what it says
        private static bool RefersToCode(string code)
        {
            string bare = System.Text.RegularExpressions.Regex.Replace(code, "\"(?:[^\"\\\\]|\\\\.)*\"", "\"\"");   // strings out
            if (System.Text.RegularExpressions.Regex.IsMatch(bare, @"\bthis\.")) return true;
            bare = System.Text.RegularExpressions.Regex.Replace(bare, @"\bnew\s+[\w.]+(\s*<[^>]*>)?\s*\(", "(");    // constructors out
            return System.Text.RegularExpressions.Regex.IsMatch(bare, @"[A-Za-z_]\w*\s*\(");
        }

        private static PropertyKind KindOf(Type t)
        {
            if (t == typeof(bool)) return PropertyKind.Bool;
            if (t == typeof(int) || t == typeof(long) || t == typeof(short) || t == typeof(byte)) return PropertyKind.Integer;
            if (t == typeof(float)) return PropertyKind.Float;
            if (t == typeof(double)) return PropertyKind.Double;
            if (t == typeof(string)) return PropertyKind.Text;
            if (t.IsEnum && !t.IsDefined(typeof(FlagsAttribute), false)) return PropertyKind.Enum;
            if (t == typeof(ScottPlot.Color)) return PropertyKind.Color;
            if (t == typeof(Thickness)) return PropertyKind.Thickness;
            if (t == typeof(RowDefinitions)) return PropertyKind.Rows;
            if (t == typeof(ColumnDefinitions)) return PropertyKind.Columns;
            if (typeof(IconSource).IsAssignableFrom(t)) return PropertyKind.Icon;
            if (t == typeof(Uri)) return PropertyKind.Uri;
            if (t == typeof(AtlasPlot.Controls.Documents.InlineCollection)) return PropertyKind.Inlines;
            return PropertyKind.Code;
        }

        // the value as the inspector shows it in its editor
        private static string Text(object value, PropertyKind kind)
        {
            if (value == null) return "";
            CultureInfo inv = CultureInfo.InvariantCulture;
            switch (kind)
            {
                case PropertyKind.Float: return ((float)value).ToString("R", inv);
                case PropertyKind.Double: return ((double)value).ToString("R", inv);
                case PropertyKind.Color:
                    SKColor c = ((ScottPlot.Color)value).ToSKColor();
                    if (c.Alpha == 0) return "Transparent";
                    return "#" + c.Red.ToString("X2") + c.Green.ToString("X2") + c.Blue.ToString("X2") + (c.Alpha == 255 ? "" : c.Alpha.ToString("X2"));
                case PropertyKind.Thickness:
                    var t = (Thickness)value;
                    return string.Join(", ", new[] { t.Left, t.Top, t.Right, t.Bottom }.Select(v => v.ToString("R", inv)));
                case PropertyKind.Rows: return string.Join(",", ((RowDefinitions)value).Select(r => CodeValues.GridText(r.Height)));
                case PropertyKind.Columns: return string.Join(",", ((ColumnDefinitions)value).Select(r => CodeValues.GridText(r.Width)));
                case PropertyKind.Icon: return "(icon)";
                case PropertyKind.Uri: return ((Uri)value).OriginalString;
                case PropertyKind.Inlines: return ((AtlasPlot.Controls.Documents.InlineCollection)value).Text;
                default: return Convert.ToString(value, inv);
            }
        }

        #endregion

        /// <summary>The classes of the build of the project that can be the data of a view: public, with public properties, not controls.</summary>
        public string[] DataTypes(string designerPath)
        {
            try
            {
                LoadProject(designerPath);
                if (UserAssemblies.Project == null) return new string[0];
                return UserAssemblies.Project.GetExportedTypes()
                    .Where(t => t.IsClass && !t.IsAbstract && !t.IsGenericTypeDefinition && !typeof(FigureElement).IsAssignableFrom(t) && t.GetProperties().Any(p => p.CanRead))
                    .Select(t => t.FullName).OrderBy(n => n, StringComparer.Ordinal).ToArray();
            }
            catch (Exception) { return new string[0]; }
        }

        /// <summary>
        /// The public properties of a type, each "Name|Type|writable", and "|element" after a collection: the full name of what
        /// it holds (Type: the short name; writable: true or false).
        /// </summary>
        public string[] DataProperties(string typeName, string designerPath)
        {
            try
            {
                LoadProject(designerPath);
                Type t = (UserAssemblies.Project != null ? UserAssemblies.Project.GetType(typeName) : null)
                    ?? AppDomain.CurrentDomain.GetAssemblies().Where(a => !a.IsDynamic).Select(a => a.GetType(typeName)).FirstOrDefault(x => x != null);
                if (t == null) return null;
                // an interface has those of the interfaces it extends; an interface or an abstract class, those of the classes
                // of the project that are one (a list of them shows those where an object has them)
                IEnumerable<System.Reflection.PropertyInfo> all = t.GetProperties();
                if (t.IsInterface) all = all.Concat(t.GetInterfaces().SelectMany(i => i.GetProperties()));
                if ((t.IsInterface || t.IsAbstract) && UserAssemblies.Project != null)
                {
                    Type[] types;
                    try { types = UserAssemblies.Project.GetTypes(); }
                    catch (System.Reflection.ReflectionTypeLoadException e) { types = e.Types.Where(x => x != null).ToArray(); }
                    all = all.Concat(types.Where(x => x != t && !x.IsAbstract && t.IsAssignableFrom(x)).SelectMany(x => x.GetProperties()));
                }
                return all.Where(p => p.CanRead && p.GetIndexParameters().Length == 0).GroupBy(p => p.Name).Select(g => g.First())
                    .Select(p => p.Name + "|" + (Nullable.GetUnderlyingType(p.PropertyType) ?? p.PropertyType).Name + "|" + (p.CanWrite && p.GetSetMethod() != null ? "true" : "false") + (ElementOf(p.PropertyType).Length > 0 ? "|" + ElementOf(p.PropertyType) : "")).ToArray();
            }
            catch (Exception) { return null; }
        }

        /// <summary>
        /// The column each public property of a type makes, "Name|kind|writable": CheckBox (CheckBox3 for a bool?), Numeric, Date,
        /// ComboBox (an enum) or "" (a text); null when the type is not found.
        /// </summary>
        public string[] ColumnKinds(string typeName, string designerPath)
        {
            try
            {
                LoadProject(designerPath);
                Type t = FindType(typeName);
                if (t == null) return null;
                return t.GetProperties().Where(p => p.CanRead && p.GetIndexParameters().Length == 0).GroupBy(p => p.Name).Select(g => g.First())
                    .Select(p => p.Name + "|" + ColumnKindOf(p.PropertyType) + "|" + (p.CanWrite && p.GetSetMethod() != null ? "true" : "false")).ToArray();
            }
            catch (Exception) { return null; }
        }

        private static string ColumnKindOf(Type type)
        {
            if (type == typeof(bool?)) return "CheckBox3";
            Type t = Nullable.GetUnderlyingType(type) ?? type;
            if (t == typeof(bool)) return "CheckBox";
            if (t == typeof(DateTime) || t == typeof(DateTimeOffset)) return "Date";
            if (t.IsEnum) return "ComboBox";
            switch (Type.GetTypeCode(t))
            {
                case TypeCode.Byte: case TypeCode.SByte: case TypeCode.Int16: case TypeCode.UInt16: case TypeCode.Int32: case TypeCode.UInt32:
                case TypeCode.Int64: case TypeCode.UInt64: case TypeCode.Single: case TypeCode.Double: case TypeCode.Decimal:
                    return "Numeric";
            }
            return "";
        }

        // what a collection holds (its IEnumerable<T>), "System.Object" for another collection, "" for anything else
        private static string ElementOf(Type t)
        {
            if (t == typeof(string) || !typeof(System.Collections.IEnumerable).IsAssignableFrom(t)) return "";
            Type generic = t.IsGenericType && t.GetGenericTypeDefinition() == typeof(IEnumerable<>) ? t
                : t.GetInterfaces().FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IEnumerable<>));
            return generic != null ? generic.GetGenericArguments()[0].FullName ?? "System.Object" : "System.Object";
        }

        /// <summary>The controls the toolbox offers: those of AtlasPlot and those of the build of the project.</summary>
        public ToolboxEntry[] Toolbox(string designerText, string designerPath)
        {
            try
            {
                LoadProject(designerPath);
                DesignDocument d = designerText != null ? DesignerFile.Read(designerText) : DesignerFile.New("MyApp", "View");
                TypeResolver names = d.Resolver();
                var assemblies = new List<Assembly> { typeof(FigureElement).Assembly };
                if (UserAssemblies.Project != null) assemblies.Add(UserAssemblies.Project);
                assemblies.AddRange(UserAssemblies.Libraries);
                string own = d.Namespace + "." + d.ClassName;
                // the views of the project, from their designer files (built or not); then the controls of the builds
                var entries = new List<ToolboxEntry>();
                if (project != null)
                    foreach (ProjectView v in project.Views())
                    {
                        if (v.FullName == own) continue;
                        bool seen = v.Namespace.Length == 0 || v.Namespace == d.Namespace || d.Namespaces.Contains(v.Namespace);
                        entries.Add(new ToolboxEntry
                        {
                            FullName = v.FullName,
                            Name = v.ClassName,
                            Group = project.AssemblyName,
                            TypeCode = v.ClassName,
                            Namespace = seen ? null : v.Namespace,
                            IsProjectView = true,
                        });
                    }
                foreach (Type t in DesignTypes.Toolbox(assemblies, t => t.FullName == own))
                    if (!entries.Any(e => e.FullName == t.FullName)) entries.Add(Entry(t, names));
                // the parts of ribbons and menus, which are not controls
                foreach (Type part in new[] { typeof(RibbonTab), typeof(RibbonGroup), typeof(RibbonButton), typeof(MenuItem) })
                {
                    ToolboxEntry e = Entry(part, names);
                    e.Group = "Ribbon and menus";
                    entries.Add(e);
                }
                foreach (ToolboxEntry e in entries.Where(x => x.Name == "Ribbon" || x.Name == "Menu")) e.Group = "Ribbon and menus";
                return entries.ToArray();
            }
            catch (Exception) { return new ToolboxEntry[0]; }
        }

        /// <summary>The entry of the toolbox of a type (of AtlasPlot, or of a build loaded), for the files of <paramref name="names"/>.</summary>
        public static ToolboxEntry Entry(Type t, TypeResolver names)
        {
            names.Added.Clear();
            var e = new ToolboxEntry
            {
                FullName = t.FullName,
                Name = t.Name,
                Group = DesignTypes.ToolboxGroupOf(t),
                Description = DesignTypes.DescriptionOf(t),
                TypeCode = names.NameOf(t),
                Slot = DesignTypes.SlotOf(t),
                Kind = DesignTypes.KindOf(t) ?? "Element",
                IsProjectView = typeof(UserControl).IsAssignableFrom(t) && t.Assembly != typeof(UserControl).Assembly,
            };
            // made for an axes (a ViewCube, a legend): with the plots in the toolbox
            Type axes = DesignTypes.AxesOf(t);
            if (axes != null) { e.LinkedTo = axes.FullName; e.Group = "Plots"; }
            e.Namespace = names.Added.FirstOrDefault();
            names.Added.Clear();
            // its own icon, embedded in its assembly
            var icon = (AtlasPlot.Design.ToolboxIconAttribute)Attribute.GetCustomAttribute(t, typeof(AtlasPlot.Design.ToolboxIconAttribute), false);
            if (icon != null && !string.IsNullOrEmpty(icon.Resource))
                try
                {
                    string[] resources = t.Assembly.GetManifestResourceNames();
                    string resource = resources.FirstOrDefault(r => r == icon.Resource)
                        ?? resources.FirstOrDefault(r => r.EndsWith("." + icon.Resource, StringComparison.OrdinalIgnoreCase) || r.EndsWith(icon.Resource, StringComparison.OrdinalIgnoreCase));
                    if (resource != null)
                        using (Stream st = t.Assembly.GetManifestResourceStream(resource))
                        using (var memory = new MemoryStream())
                        {
                            st.CopyTo(memory);
                            e.IconBytes = memory.ToArray();
                            e.IconName = resource;
                        }
                }
                catch (Exception) { }
            // [DesignerCaption] says which text gets the control's name
            PropertyInfo marked = t.GetProperties(BindingFlags.Public | BindingFlags.Instance).FirstOrDefault(p => p.PropertyType == typeof(string) && p.CanWrite && Attribute.IsDefined(p, typeof(AtlasPlot.Design.DesignerCaptionAttribute), true));
            if (marked != null) { e.Caption = marked.Name; return e; }
            // a part of a ribbon or a menu shows its name until it is set
            if (typeof(RibbonTab).IsAssignableFrom(t) || typeof(RibbonGroup).IsAssignableFrom(t) || typeof(MenuItem).IsAssignableFrom(t) || typeof(TabItem).IsAssignableFrom(t)) { e.Caption = "Header"; return e; }
            if (typeof(RibbonItem).IsAssignableFrom(t)) { e.Caption = "Text"; return e; }
            // a caption shows the control's name, as in Windows Forms, until it is set (not the text a user types)
            bool caption = typeof(Button).IsAssignableFrom(t) || typeof(ToggleSwitch).IsAssignableFrom(t) || typeof(RadioButton).IsAssignableFrom(t)
                || typeof(TextBlock).IsAssignableFrom(t) || typeof(GroupBox).IsAssignableFrom(t);
            if (typeof(ComboBox).IsAssignableFrom(t)) caption = false;   // a ComboBox is a Button whose text is the choice
            if (caption)
                foreach (string text in new[] { "Content", "Text", "Header", "Label" })
                {
                    PropertyInfo p = t.GetProperty(text, BindingFlags.Public | BindingFlags.Instance);
                    if (p == null || p.PropertyType != typeof(string) || !p.CanWrite) continue;
                    if (string.IsNullOrEmpty(LiveTree.DefaultOf(t, p) as string)) e.Caption = text;
                    break;
                }
            return e;
        }
    }
}
