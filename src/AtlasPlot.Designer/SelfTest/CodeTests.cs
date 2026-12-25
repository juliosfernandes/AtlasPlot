using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;

namespace AtlasPlot.Designer.SelfTest
{
    /// <summary>
    /// Tests of the designer's reading and writing of code, run by <c>AtlasPlot.Designer.exe --selftest</c>: a new view in a
    /// project made for the test, controls added, set, renamed and undone, icons from files and resources, and files
    /// written by hand read and written again without losing what the designer does not understand.
    /// </summary>
    public sealed class CodeTests
    {
        private readonly List<string> lines = new List<string>();
        private int failed;
        private bool native = true;

        /// <summary>The report, a line per check.</summary>
        public IReadOnlyList<string> Lines { get { return lines; } }

        /// <summary>The number of checks failed.</summary>
        public int Failed { get { return failed; } }

        /// <summary>False where Skia's native library is missing: icons are not made then.</summary>
        public bool WithNativeSkia { get { return native; } set { native = value; } }

        /// <summary>Each line of the report as it is made (null: none).</summary>
        public Action<string> Echo { get; set; }

        private void Check(bool ok, string what)
        {
            lines.Add((ok ? "ok    " : "FAIL  ") + what);
            if (Echo != null) Echo(lines[lines.Count - 1]);
            if (!ok) failed++;
        }

        private void Test(string name, Action test)
        {
            try { test(); }
            catch (Exception e)
            {
                lines.Add("FAIL  " + name + ": " + LiveTree.Message(e) + "\n" + e);
                failed++;
            }
        }

        /// <summary>Runs every test in a new folder under <paramref name="root"/>.</summary>
        public void Run(string root)
        {
            Test("literals and names", Literals);
            Test("evaluation", Evaluation);
            Test("a file written by hand", HandWritten);
            Test("a new view in a project", () => NewView(Path.Combine(root, "project")));
            Test("a view in another, drawn from its designer file", () => NestedView(Path.Combine(root, "project"), Path.Combine(root, "nested")));
            Test("the tree of the project", () => Tree(Path.Combine(root, "project")));
            Test("attributes that guide the designer", () => Attributes(Path.Combine(root, "attributes")));
            Test("the libraries a project refers to", () => References(Path.Combine(root, "references")));
            Test("icons of the toolbox from a folder", () => ToolboxIcons(Path.Combine(root, "icons"), Path.Combine(root, "project")));
        }

        private void Tree(string folder)
        {
            ProjectInfo project = ProjectInfo.Load(Path.Combine(folder, "Demo.csproj"));
            ProjectNode root = ProjectTree.Build(project);
            Check(root.Kind == ProjectNodeKind.Project && root.Name == "Demo.csproj", "the project at the top");
            ProjectNode views = root.Children.FirstOrDefault(c => c.Name == "Views");
            Check(views != null && views.Kind == ProjectNodeKind.Folder && root.Children.First(c => c.Kind != ProjectNodeKind.References).Kind == ProjectNodeKind.Folder, "its folders first");
            ProjectNode view = views != null ? views.Children.FirstOrDefault(c => c.Name == "MainView.cs") : null;
            Check(view != null && view.Kind == ProjectNodeKind.View && view.Children.Count == 1 && view.Children[0].Kind == ProjectNodeKind.Designer, "a view, its designer file under it");
            Check(root.SelfAndDescendants().Any(n => n.Kind == ProjectNodeKind.Image && n.Name == "open.svg"), "the images");
            project.AddFolder("Dialogs");
            Check(File.ReadAllText(project.Path).Contains(@"<Folder Include=""Dialogs\"" />") && Directory.Exists(Path.Combine(folder, "Dialogs")), "a new folder, listed in the project while it is empty");
            project.Reload();
            Check(ProjectTree.Build(project).Children.Any(c => c.Name == "Dialogs" && c.Kind == ProjectNodeKind.Folder), "and in the tree");
        }

        private void NestedView(string project, string folder)
        {
            // a copy of the project of the new view, never built, with a second view
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            foreach (string f in Directory.GetFiles(project, "*", SearchOption.AllDirectories))
            {
                string to = Path.Combine(folder, f.Substring(project.Length).TrimStart(Path.DirectorySeparatorChar));
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.Copy(f, to);
            }
            File.WriteAllText(Path.Combine(folder, "Views", "PartView.cs"), "using AtlasPlot.Controls;\nnamespace Demo.Views { public partial class PartView : UserControl { public PartView() { InitializeComponent(); } public string Title { get; set; } } }");
            File.WriteAllText(Path.Combine(folder, "Views", "PartView.Designer.cs"), @"using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo.Views
{
    partial class PartView
    {
        private StackPanel root;
        private Button inner;

        private void InitializeComponent()
        {
            this.root = new StackPanel();
            this.inner = new Button();

            // root
            this.root.Children.Add(this.inner);

            // inner
            this.inner.Content = ""Inside"";

            // PartView
            this.Padding = new Thickness(10f);
            this.Width = 200f;
            this.Content = this.root;
        }
    }
}");
            ProjectInfo info = ProjectInfo.Load(Path.Combine(folder, "Demo.csproj"));
            info.AddCompile(Path.Combine(folder, "Views", "PartView.cs"));
            info.AddCompile(Path.Combine(folder, "Views", "PartView.Designer.cs"), "PartView.cs");
            Check(info.Views().Any(v => v.FullName == "Demo.Views.PartView") && info.Views().Any(v => v.ClassName == "MainView"), "the views of the project, from their designer files");

            var s = new DesignSession();
            s.Open(Path.Combine(folder, "Views", "MainView.Designer.cs"));
            ToolboxEntry entry = s.Host.Toolbox(DesignerFile.Write(s.Doc), s.FilePath).FirstOrDefault(e => e.Name == "PartView");
            Check(entry != null && entry.IsProjectView && entry.Group == "Demo" && entry.Slot == null, "the toolbox offers the other view, not built");
            Check(!s.Host.Toolbox(DesignerFile.Write(s.Doc), s.FilePath).Any(e => e.Name == "MainView"), "not the view itself");
            if (entry == null) return;
            DesignNode part = s.Insert(entry, s.Doc.Root);
            NodeInfo found = s.Last.Node(part.Field);
            Check(s.Last.Error == null && found != null && found.IsProjectView && found.TypeName == "PartView" && found.Slot == null, "drawn from its designer file, though the project is not built: " + s.Last.Error + " " + string.Join("; ", part.Problems));
            Check(!DesignTypes.CanTake(part.Slot, 0), "nothing is dropped into it");
            Check(s.Describe(part, "Padding").ValueText == "10, 10, 10, 10" && s.Describe(part, "Width").ValueText == "200", "what it sets on itself, from its own file");
            s.SetValue(part, "Width", 260f);
            s.SetValue(part, "Margin", new Thickness(4));
            Check(s.Describe(part, "Width").ValueText == "260" && s.Describe(part, "Margin").ValueText == "4, 4, 4, 4" && s.Describe(part, "Padding").ValueText == "10, 10, 10, 10", "what this view sets on it, over what it sets on itself");
            s.SetCode(part, "Title", "\"Part\"");
            Check(part.Problems.Any(x => x.StartsWith("Title: a property of the code", StringComparison.Ordinal)) && s.Last.Error == null, "a property of its code: kept, not shown");
            Check(s.Last.Node(part.Field).Shown, "on the page");
            Check(s.Last.ViewFiles.Length == 1 && !s.ViewFilesChanged(), "the designer file of the view in it is watched");
            string partFile = Path.Combine(folder, "Views", "PartView.Designer.cs");
            File.WriteAllText(partFile, File.ReadAllText(partFile).Replace("new Thickness(10f)", "new Thickness(20f)"));
            File.SetLastWriteTimeUtc(partFile, DateTime.UtcNow.AddSeconds(5));
            Check(s.ViewFilesChanged(), "a change of it is seen");
            s.Rebuild();
            Check(!s.ViewFilesChanged() && s.Describe(part, "Padding").ValueText == "20, 20, 20, 20", "and drawn again");
        }

        private void Attributes(string folder)
        {
            ToolboxEntry entry = PreviewWorker.Entry(typeof(GuidedControl), new TypeResolver(new[] { "AtlasPlot.Controls" }, null));
            Check(entry.Group == "Guided" && entry.Caption == "Word" && entry.Description == "A control with attributes", "[ToolboxGroup], [DesignerCaption], [Description] of the class");
            Check(!DesignTypes.Toolbox(new[] { typeof(GuidedControl).Assembly }).Contains(typeof(HiddenControl)), "[ToolboxItem(false)]: not in the toolbox");
            Check(DesignTypes.Toolbox(new[] { typeof(GuidedControl).Assembly }).Contains(typeof(GuidedControl)), "the other is");

            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, "GuidedView.Designer.cs");
            File.WriteAllText(file, @"using AtlasPlot.Controls;
using AtlasPlot.Designer.SelfTest;

namespace Demo
{
    partial class GuidedView
    {
        private GuidedControl guided;

        private void InitializeComponent()
        {
            this.guided = new GuidedControl();

            // GuidedView
            this.Content = this.guided;
        }
    }
}");
            var s = new DesignSession();
            s.Open(file);
            DesignNode node = s.Doc.Find("guided");
            s.Selected = node;
            Func<string, PropertyDescription> p = name => s.Last.Properties.FirstOrDefault(x => x.Name == name);
            Check(p("Secret") == null && p("Internal") == null, "[Browsable(false)] and [DesignerSerializationVisibility(Hidden)]: not in the inspector");
            Check(p("Word") != null && p("Word").Category == "Words" && p("Word").Description == "What it says" && p("Word").DisplayName == "Shown word", "[Category], [Description], [DisplayName]");
            Check(p("Level") != null && p("Level").DefaultCode == "3", "[DefaultValue]: the default without making one: " + (p("Level") != null ? p("Level").DefaultCode : ""));
            Check(p("Notes") != null && p("Notes").Editor == "MultilineText" && p("DataFile") != null && p("DataFile").Editor == "FilePath" && p("DataFile").Filter == "CSV|*.csv", "[DesignerEditor]");
            Check(p("Width") != null && p("Width").Category == "Layout" && p("Background").Category == "Appearance", "the groups of AtlasPlot's own properties");
            Check(!s.Last.Events.Any(e => e.Name == "Hidden") && s.Last.Events.Any(e => e.Name == "Shown" && e.Description == "Raised when shown"), "events: [Browsable(false)] hidden, [Description] kept");
            s.SetCode(node, "Margin", "new Thickness(16f, 0f, 16f, 0f)");
            PropertyDescription margin = s.Describe(node, "Margin");
            Check(margin.FileCode == "new Thickness(16f, 0f, 16f, 0f)" && margin.ValueCode == "new Thickness(16f, 0f)" && !margin.IsOwnCode, "code written otherwise but meaning the same value: edited as a margin");
            s.SetCode(node, "Width", "this.guided.Height");
            Check(s.Describe(node, "Width").IsOwnCode, "code of its own (a member): edited as code");
            s.SetValue(node, "Level", 3);
            Check(node.Get("Level") == null, "the [DefaultValue] is not written");
            s.SetValue(node, "Level", 5);
            Check(node.Get("Level") == "5", "another value is");
        }

        private void References(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(Path.Combine(folder, "App", "libs"));
            Directory.CreateDirectory(Path.Combine(folder, "Lib"));
            File.WriteAllText(Path.Combine(folder, "Lib", "Lib.csproj"), @"<Project ToolsVersion=""15.0"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <PropertyGroup><AssemblyName>Lib</AssemblyName><OutputPath>bin\Debug\</OutputPath></PropertyGroup>
</Project>");
            File.WriteAllText(Path.Combine(folder, "App", "App.csproj"), @"<Project ToolsVersion=""15.0"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <PropertyGroup><AssemblyName>App</AssemblyName></PropertyGroup>
  <ItemGroup>
    <Reference Include=""Fake, Version=1.0.0.0, Culture=neutral"">
      <HintPath>libs\Fake.dll</HintPath>
    </Reference>
    <Reference Include=""Missing"">
      <HintPath>libs\Missing.dll</HintPath>
    </Reference>
    <Reference Include=""System.Drawing"" />
    <PackageReference Include=""Some.Package"" Version=""1.0.0"" />
  </ItemGroup>
  <ItemGroup>
    <ProjectReference Include=""..\Lib\Lib.csproj"">
      <Name>Lib</Name>
    </ProjectReference>
  </ItemGroup>
</Project>");
            byte[] uses = System.Text.Encoding.ASCII.GetBytes("MZ\0mscorlib\0AtlasPlot\0System\0");
            File.WriteAllBytes(Path.Combine(folder, "App", "libs", "Fake.dll"), uses);
            ProjectInfo app = ProjectInfo.Load(Path.Combine(folder, "App", "App.csproj"));
            List<ProjectReference> refs = app.References();
            Func<string, ProjectReference> named = n => refs.FirstOrDefault(r => r.Name == n);
            Check(refs.Count == 5, "five references read: " + string.Join(", ", refs.Select(r => r.Name)));
            Check(named("Fake") != null && named("Fake").Kind == ReferenceKind.Assembly && named("Fake").Path == Path.Combine(folder, "App", "libs", "Fake.dll"), "a DLL by its HintPath, its version cut off the name");
            Check(named("Missing") != null && named("Missing").Path == null && named("Missing").Problem.StartsWith("not found", StringComparison.Ordinal), "a DLL not there: " + (named("Missing") != null ? named("Missing").Problem : ""));
            Check(named("System.Drawing") != null && named("System.Drawing").Kind == ReferenceKind.Framework && named("System.Drawing").Path == null, "a library of .NET, not loaded");
            Check(named("Some.Package") != null && named("Some.Package").Kind == ReferenceKind.Package && named("Some.Package").Problem != null, "a package not in the build folder");
            Check(named("Lib") != null && named("Lib").Kind == ReferenceKind.Project && named("Lib").Problem == "not built", "a project not built");
            Directory.CreateDirectory(Path.Combine(folder, "Lib", "bin", "Debug"));
            File.WriteAllBytes(Path.Combine(folder, "Lib", "bin", "Debug", "Lib.dll"), uses);
            ProjectReference lib = app.References().First(r => r.Name == "Lib");
            Check(lib.Path == Path.Combine(folder, "Lib", "bin", "Debug", "Lib.dll") && lib.Problem == null, "once built, its build: " + lib.Path);
            List<string> files = app.BuildFiles();
            Check(files.Count == 2 && files.Contains(lib.Path) && files.Contains(named("Fake").Path), "the files the preview loads, to tell when one changed");
            Check(UserAssemblies.UsesAtlasPlot(uses) && !UserAssemblies.UsesAtlasPlot(System.Text.Encoding.ASCII.GetBytes("\0AtlasPlotX\0")), "a library that uses AtlasPlot, told without loading it");
            ProjectNode tree = ProjectTree.Build(app);
            ProjectNode node = tree.Children.FirstOrDefault();
            Check(node != null && node.Kind == ProjectNodeKind.References && node.Children.Count == 5 && node.Children.Any(c => c.Name == "Missing" && c.Detail.StartsWith("not found", StringComparison.Ordinal)), "the references first in the tree, with what is wrong");
            var host = new PreviewHost();
            Check(!host.IsStale(files), "the files noted");
            Check(!host.IsStale(files), "nothing changed");
            File.SetLastWriteTimeUtc(lib.Path, DateTime.UtcNow.AddSeconds(5));
            Check(host.IsStale(files), "a library written again: the preview is made again");
            Check(!host.IsStale(files), "once");
        }

        private void ToolboxIcons(string folder, string project)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(Path.Combine(folder, "Controls"));
            const string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect width='16' height='16'/></svg>";
            File.WriteAllText(Path.Combine(folder, "Controls", "Button_16x.svg"), svg);
            File.WriteAllText(Path.Combine(folder, "Controls", "Button_32x.png"), "");
            File.WriteAllText(Path.Combine(folder, "Label.svg"), svg);
            File.WriteAllText(Path.Combine(folder, "StackPanel.16.16.svg"), svg);
            var icons = new Ui.ToolboxIcons(folder);
            Check(icons.FileFor("Button") != null && icons.FileFor("Button").EndsWith("Button_16x.svg", StringComparison.Ordinal), "an icon by the name of its control, SVG first: " + icons.FileFor("Button"));
            Check(icons.FileFor("TextBlock") != null && icons.FileFor("TextBlock").EndsWith("Label.svg", StringComparison.Ordinal), "a control under another name in the library");
            Check(icons.FileFor("StackPanel") != null, "sizes in the name of the file");
            Check(icons.FileFor("Knob") == null, "none: the designer's own glyph");

            // the zip as downloaded, with a zip inside it
            string zip = Path.Combine(folder, "VS2026 Image Library.zip");
            using (var file = File.Create(zip))
            using (var outer = new System.IO.Compression.ZipArchive(file, System.IO.Compression.ZipArchiveMode.Create))
            {
                var inner = new MemoryStream();
                using (var z = new System.IO.Compression.ZipArchive(inner, System.IO.Compression.ZipArchiveMode.Create, true))
                    using (var w = new StreamWriter(z.CreateEntry("vector/ComboBox.svg").Open())) w.Write(svg);
                using (Stream e = outer.CreateEntry("Images/Controls.zip").Open()) e.Write(inner.ToArray(), 0, (int)inner.Length);
                using (var w = new StreamWriter(outer.CreateEntry("Images/Slider_16x.svg").Open())) w.Write(svg);
            }
            var fromZip = new Ui.ToolboxIcons(zip);
            Check(fromZip.FileFor("Slider") != null && fromZip.FileFor("ComboBox") != null, "icons read from the zip of the library, and from a zip inside it");
            if (native) Check(fromZip.For(typeof(Slider)) != null, "an icon made from the zip");

            // an icon of the library put in the project: copied to its Icons folder, embedded, and set
            List<Ui.LibraryIcon> found = fromZip.Search("slider");
            Check(found.Count == 1 && found[0].FileName == "Slider_16x.svg", "the library searched by name");
            Check(fromZip.Search("").Count == 2, "one icon per name");
            var s = new DesignSession();
            s.Open(Path.Combine(project, "Views", "MainView.Designer.cs"));
            DesignNode button = s.Doc.Find("openButton");
            string code = s.ImportIcon(button, "Icon", found[0].FileName, fromZip.Read(found[0].Key));
            Check(code == "IconSource.FromResource(typeof(MainView).Assembly, \"Demo.Icons.Slider_16x.svg\")" && File.Exists(Path.Combine(project, "Icons", "Slider_16x.svg")), "an icon of the library copied into the project: " + code);
            Check(File.ReadAllText(Path.Combine(project, "Demo.csproj")).Contains(@"<EmbeddedResource Include=""Icons\Slider_16x.svg"" />"), "and embedded");
            s.ImportIcon(button, "Icon", "Slider_16x.svg", fromZip.Read(found[0].Key));
            Check(!File.Exists(Path.Combine(project, "Icons", "Slider_16x2.svg")), "the same icon again: the same file");
            code = s.ImportIcon(button, "Icon", "Slider_16x.svg", System.Text.Encoding.UTF8.GetBytes(svg.Replace("16", "24")));
            Check(code.Contains("Slider_16x2.svg") && File.Exists(Path.Combine(project, "Icons", "Slider_16x2.svg")), "another icon of the same name: a new file");
        }

        private void Literals()
        {
            Check(CSharpText.Quote("a\"b\\c") == "@\"a\"\"b\\c\"", "a path is written verbatim");
            Check(CSharpText.Unquote("\"a\\n\\\"b\"") == "a\n\"b", "a literal is read with its escapes");
            Check(CSharpText.Unquote("@\"C:\\x\"\"y\"") == "C:\\x\"y", "a verbatim literal is read");
            List<string> s = CSharpText.Statements("a = \"x;y\"; // c;\n b(1, (2; 3)); /* ; */ c = 'x';");
            Check(s.Count == 3 && s[0] == "a = \"x;y\"" && s[2] == "c = 'x'", "statements are split outside strings, comments and parentheses: " + string.Join(" | ", s));
            Check(CSharpText.RenameIdentifier("this.b1.X = b1x + \"b1\"; // b1", "b1", "ok") == "this.ok.X = b1x + \"b1\"; // b1", "a rename leaves strings, comments and longer names");
        }

        private void Evaluation()
        {
            var names = new TypeResolver(new[] { "AtlasPlot", "AtlasPlot.Controls" }, new Dictionary<string, string> { { "Color", "ScottPlot.Color" } });
            var e = new CodeEvaluator(names);
            Check(Equals(e.Evaluate("1.5f * 2", typeof(float)), 3f), "arithmetic and conversions");
            Check(Equals(e.Evaluate("Orientation.Horizontal"), Orientation.Horizontal), "an enum value");
            Check(Equals(e.Evaluate("new Thickness(1, 2)"), new Thickness(1, 2, 1, 2)), "a struct made with arguments");
            var rows = (RowDefinitions)e.Evaluate("new RowDefinitions(\"Auto,*,120\")");
            Check(rows.Count == 3 && rows[2].Height.Value == 120, "rows of a grid");
            var c = (ScottPlot.Color)e.Evaluate("new Color(\"#2563EB\")");
            Check(CodeValues.ToCode(c, typeof(ScottPlot.Color), names) == "new Color(\"#2563EB\")", "a color through its alias, both ways");
            var b = (Button)e.Evaluate("new Button { Width = 80, IsEnabled = !true }");
            Check(b.Width == 80 && !b.IsEnabled, "an object initializer");
            Check(Equals(e.Evaluate("HorizontalAlignment.Left | HorizontalAlignment.Left"), HorizontalAlignment.Left), "| on enums");
            string err;
            object v;
            Check(!e.TryEvaluate("(s, a) => s.ToString()", null, out v, out err) && err.Contains("lambda"), "a lambda is refused, not run");
            Check(CodeValues.ToCode(new Thickness(4), typeof(Thickness), names) == "new Thickness(4f)", "a margin written short");
            Check(CodeValues.ToCode(2.5, typeof(double), names) == "2.5" && CodeValues.ToCode(3.0, typeof(double), names) == "3d", "doubles");
            Check(CodeValues.ToCode(GridLength.Auto, typeof(GridLength), names) == "GridLength.Auto", "a size of a row");
            var item = e.Evaluate("new ListBoxItem(\"Run 1\")") as ListBoxItem;
            Check(item != null && item.Text == "Run 1", "a constructor with params left empty");
            var arr = e.Evaluate("new[] { \"a\", \"b\" }") as string[];
            Check(arr != null && arr.Length == 2, "an array of the type of its items");

            // the statements kept run in the preview, in their order among the properties
            DesignDocument d = DesignerFile.Read("using AtlasPlot.Controls;\nnamespace N { partial class V { private ComboBox box; private void InitializeComponent() { this.box = new ComboBox(); this.box.Items.AddRange(new[] { \"x\", \"y\" }); this.box.SelectedIndex = 1; this.Content = this.box; } } }");
            new LiveTree(d, null).Build();
            var box = (ComboBox)d.Root.Live;
            Check(box.Items.Count == 2 && box.SelectedIndex == 1, "Items.AddRange runs before SelectedIndex in the preview");
        }

        private const string ByHand = @"// a file changed by hand
using AtlasPlot;
using AtlasPlot.Controls;
using Color = ScottPlot.Color;

namespace Demo.Views
{
    partial class Settings
    {
        private Grid grid;
        private TextBox name;
        private Button ok;
        internal CheckBox remember;
        private int counter = 3;

        private void InitializeComponent()
        {
            this.grid = new Grid();
            this.name = new TextBox { PlaceholderText = ""Your name"", Width = 200 };
            ok = new Button();
            this.remember = new CheckBox();
            // the grid
            this.grid.ColumnDefinitions = new ColumnDefinitions(""Auto,*"");
            this.grid.Children.Add(this.name);
            this.grid.Children.Add(ok);
            this.grid.Children.Add(this.remember);
            Grid.SetColumn(this.ok, 1);
            ok.Text = ""OK; really"";
            this.ok.Click += new System.EventHandler(this.OnOk);
            this.name.Bind(TextBox.TextProperty, ""Name"");
            this.remember.IsChecked = true;
            this.name.Items.AddRange(new[] { ""a"", ""b"" });
            this.name.SelectedIndex = 1;
            System.Diagnostics.Debug.WriteLine(""made"");
            this.Padding = new Thickness(12f);
            this.Content = this.grid;
        }

        private void Helper() { counter++; }
    }
}
";

        private void HandWritten()
        {
            DesignDocument doc = DesignerFile.Read(ByHand);
            Check(doc.ClassName == "Settings" && doc.Namespace == "Demo.Views", "the class and its namespace");
            Check(doc.Root != null && doc.Root.Field == "grid" && doc.Root.Children.Select(n => n.Field).SequenceEqual(new[] { "name", "ok", "remember" }), "the tree, from Children.Add in order");
            DesignNode name = doc.Find("name"), ok = doc.Find("ok"), remember = doc.Find("remember");
            Check(name.Get("PlaceholderText") == "\"Your name\"" && name.Get("Width") == "200", "an object initializer read as properties");
            Check(ok.Get("Text") == "\"OK; really\"" && ok.GetAttached("Column") == "1", "fields without this., and a ';' in a string");
            Check(ok.Events.Count == 1 && ok.Events[0].Handler == "OnOk", "a handler written with new EventHandler(...)");
            Check(name.Extra.Count == 2 && name.Extra[0].Contains("Bind"), "a binding kept as written");
            Check(doc.Extra.Count == 1 && doc.Extra[0].Contains("Debug.WriteLine"), "a statement about no control kept");
            Check(remember.Modifiers == "internal", "the modifiers of a field");
            Check(doc.View.Get("Padding") == "new Thickness(12f)", "a property of the view itself (this.Padding)");
            Check(doc.OtherMembers.Any(m => m.Contains("counter = 3")) && doc.OtherMembers.Any(m => m.Contains("Helper")), "other members kept");
            string once = DesignerFile.Write(doc);
            string twice = DesignerFile.Write(DesignerFile.Read(once));
            Check(once == twice, "written, read and written again: the same text");
            Check(once.Contains("this.name.Bind(TextBox.TextProperty, \"Name\");") && once.Contains("private void Helper()"), "what the designer does not understand is still there");
            Check(once.IndexOf("Items.AddRange", StringComparison.Ordinal) < once.IndexOf("this.name.SelectedIndex", StringComparison.Ordinal), "statements kept in their order among the properties (the items before the one selected)");
        }

        private void NewView(string folder)
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            Directory.CreateDirectory(Path.Combine(folder, "Views"));
            Directory.CreateDirectory(Path.Combine(folder, "Icons"));
            File.WriteAllText(Path.Combine(folder, "Demo.csproj"), @"<?xml version=""1.0"" encoding=""utf-8""?>
<Project ToolsVersion=""15.0"" xmlns=""http://schemas.microsoft.com/developer/msbuild/2003"">
  <PropertyGroup>
    <RootNamespace>Demo</RootNamespace>
    <AssemblyName>Demo</AssemblyName>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include=""Program.cs"" />
  </ItemGroup>
  <ItemGroup>
    <None Include=""Icons\open.svg"" />
  </ItemGroup>
</Project>
");
            File.WriteAllText(Path.Combine(folder, "Icons", "open.svg"), "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect x='2' y='2' width='12' height='12' fill='#2563EB'/></svg>");

            var s = new DesignSession();
            string file = Path.Combine(folder, "Views", "MainView.Designer.cs");
            s.New(file);
            Check(s.Doc.Namespace == "Demo.Views" && s.Doc.ClassName == "MainView", "a new view takes the namespace of its folder: " + s.Doc.Namespace);
            Check(File.Exists(Path.Combine(folder, "Views", "MainView.cs")) && File.ReadAllText(Path.Combine(folder, "Views", "MainView.cs")).Contains("InitializeComponent();"), "its code-behind is made");
            string csproj = File.ReadAllText(Path.Combine(folder, "Demo.csproj"));
            Check(csproj.Contains(@"<Compile Include=""Views\MainView.cs"" />") && csproj.Contains("<DependentUpon>MainView.cs</DependentUpon>"), "both files are added to the project, the designer file under the other");

            DesignNode stack = s.Insert(typeof(StackPanel), s.Doc.Root);
            DesignNode button = s.Insert(typeof(Button), stack);
            DesignNode label = s.Insert(typeof(TextBlock), stack, 0);
            Check(stack.Children[0] == label && stack.Children[1] == button, "a control put first");
            Check(button.Field == "button1" && button.Get("Content") == "\"button1\"", "a new button shows its name");
            Check(s.Last.Error == null && s.Last.Node(stack.Field) != null && s.Last.Node(stack.Field).Slot == "Children", "the preview follows: " + s.Last.Error);
            Check(s.SetValue(button, "Width", 120f) && button.Get("Width") == "120f", "a number set from the inspector");
            Check(s.SetValue(button, "Margin", new Thickness(4, 8)) && button.Get("Margin") == "new Thickness(4f, 8f)", "a margin");
            Check(s.SetValue(button, "Width", float.NaN) && button.Get("Width") == null, "back to its default: not written");
            Check(s.SetValue(s.Doc.View, "Padding", new Thickness(16)) && s.Doc.View.Get("Padding") == "new Thickness(16f)" && s.Describe(s.Doc.View, "Padding").ValueText == "16, 16, 16, 16", "the padding of the view itself, set from the inspector");
            Check(s.Last.Node("this") != null && s.Last.Node(s.Doc.Root.Field) != null, "the view holds the root");
            s.SetAttached(stack, s.Host.Describe(stack.Field, s.FilePath).Attached.First(a => a.Name == "Row"), "1");
            Check(stack.GetAttached("Row") == "1" && s.Host.Describe(stack.Field, s.FilePath).Attached.First(a => a.Name == "Row").ValueText == "1", "a row of the grid");
            int generation = s.Host.Generation;
            s.Host.Recycle();
            s.Rebuild();
            Check(s.Host.Generation == generation + 1 && s.Last.Node(stack.Field) != null, "the preview made again in a new domain");

            ProjectImage svg = s.Project.Images().FirstOrDefault(i => i.RelativePath == @"Icons\open.svg");
            Check(svg != null && svg.ResourceName == null, "an image of the project not embedded yet");
            string code = s.SetIcon(button, "Icon", svg);
            Check(code == "IconSource.FromResource(typeof(MainView).Assembly, \"Demo.Icons.open.svg\")", "an icon from a resource: " + code);
            csproj = File.ReadAllText(Path.Combine(folder, "Demo.csproj"));
            Check(csproj.Contains(@"<EmbeddedResource Include=""Icons\open.svg"" />") && !csproj.Contains(@"<None Include=""Icons\open.svg"""), "the image is embedded in the project");
            Check(s.Doc.Usings.Contains("using AtlasPlot.Icons;"), "the using of IconSource is added");
            if (native) Check(s.Describe(button, "Icon").ValueText == "(icon)", "the icon is shown before the project is built: " + string.Join("; ", button.Problems));

            int line = s.SetHandler(button, "Click", DesignSession.HandlerName(button, "Click"));
            string behind = File.ReadAllText(Path.Combine(folder, "Views", "MainView.cs"));
            Check(line > 0 && behind.Contains("private void button1_Click(object sender, ItemPointerEventArgs e)"), "a handler is added to the code-behind");
            Check(behind.Split('\n')[line - 1].Contains("button1_Click"), "at the line said");
            s.Rename(button, "openButton");
            behind = File.ReadAllText(Path.Combine(folder, "Views", "MainView.cs"));
            Check(s.Doc.Find("openButton") == button && button.Events[0].Handler == "button1_Click" && behind.Contains("button1_Click"), "a rename keeps the name of the handler");

            s.Delete(label);
            Check(stack.Children.Count == 1, "a control deleted");
            s.Undo();
            Check(s.Doc.Find("textBlock1") != null && s.Doc.Find("stackPanel1").Children.Count == 2, "and undone");
            s.Redo();
            Check(s.Doc.Find("textBlock1") == null, "and done again");
            s.Shift(s.Doc.Find("openButton"), -1);
            s.Save();

            string text = File.ReadAllText(file);
            DesignDocument again = DesignerFile.Read(text);
            Check(DesignerFile.Write(again) == text, "the saved file read and written again is the same");
            Check(text.Contains("this.openButton.Click += this.button1_Click;") && text.Contains("Grid.SetRow(this.stackPanel1, 1);"), "the saved file has the handler and the row");
            Check(text.Contains("this.Padding = new Thickness(16f);"), "and the padding of the view");
            var reopened = new DesignSession();
            reopened.Open(Path.Combine(folder, "Views", "MainView.cs"));
            Check(reopened.FilePath == file && reopened.Doc.Find("openButton") != null, "the code-behind opens its designer file");
            Check(!reopened.ChangedOnDisk(), "not changed on disk");
            File.AppendAllText(file, "\r\n// changed\r\n");
            Check(reopened.ChangedOnDisk(), "a change by another program is seen");
            if (native) Check(reopened.Doc.Nodes.All(n => n.Problems.Count == 0), "no problems: " + string.Join("; ", reopened.Doc.Nodes.SelectMany(n => n.Problems)));
        }
    }

    /// <summary>A control with the attributes the designer reads, for its self-test.</summary>
    [AtlasPlot.Design.ToolboxGroup("Guided")]
    [System.ComponentModel.Description("A control with attributes")]
    public class GuidedControl : Border
    {
        /// <summary>A text.</summary>
        [AtlasPlot.Design.DesignerCaption, System.ComponentModel.Category("Words"), System.ComponentModel.Description("What it says"), System.ComponentModel.DisplayName("Shown word")]
        public string Word { get; set; }

        /// <summary>A number whose default is said.</summary>
        [System.ComponentModel.DefaultValue(3)]
        public int Level { get; set; } = 3;

        /// <summary>Lines.</summary>
        [AtlasPlot.Design.DesignerEditor(AtlasPlot.Design.DesignerEditorKind.MultilineText)]
        public string Notes { get; set; }

        /// <summary>A file.</summary>
        [AtlasPlot.Design.DesignerEditor(AtlasPlot.Design.DesignerEditorKind.FilePath, Filter = "CSV|*.csv")]
        public string DataFile { get; set; }

        /// <summary>Hidden.</summary>
        [System.ComponentModel.Browsable(false)]
        public string Secret { get; set; }

        /// <summary>Never written.</summary>
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public string Internal { get; set; }

        /// <summary>Shown.</summary>
        [System.ComponentModel.Description("Raised when shown")]
        public event EventHandler Shown;

        /// <summary>Hidden.</summary>
        [System.ComponentModel.Browsable(false)]
        public event EventHandler Hidden;

        /// <summary>Raises both, so they are used.</summary>
        public void Raise() { if (Shown != null) Shown(this, EventArgs.Empty); if (Hidden != null) Hidden(this, EventArgs.Empty); }
    }

    /// <summary>A control kept out of the toolbox.</summary>
    [System.ComponentModel.ToolboxItem(false)]
    public class HiddenControl : Border
    {
    }
}
