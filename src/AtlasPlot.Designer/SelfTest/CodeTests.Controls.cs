using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;

namespace AtlasPlot.Designer.SelfTest
{
    // the controls added to the library: what the designer does with them
    public sealed partial class CodeTests
    {
        // a view of a grid in a file that also uses System.Drawing (a project of Windows Forms), where Image is two types
        private static string DrawingView(string folder, string name)
        {
            ProjectFiles(folder);   // the folder of a project of its own
            string file = Path.Combine(folder, name + ".Designer.cs");
            File.WriteAllText(file, @"using System.Drawing;
using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class " + name + @"
    {
        private StackPanel root;
        private Button ok;

        private void InitializeComponent()
        {
            this.root = new StackPanel();
            this.ok = new Button();

            // root
            this.root.Children.Add(this.ok);

            // ok
            this.ok.Content = ""OK"";

            // " + name + @"
            this.Content = this.root;
        }
    }
}
");
            return file;
        }

        private void ItemsSources(string folder)
        {
            string file = ProjectFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            s.SetDataType(typeof(SampleRunsModel).FullName);
            Check(s.DataProperties().Contains("Runs|ObservableCollection`1|false|" + typeof(SampleRunItem).FullName), "a collection of the data and what it holds: " + string.Join(", ", s.DataProperties()));
            DesignNode grid = s.Insert(typeof(AtlasPlot.Controls.DataGrid), s.Doc.Root);
            s.SetColumns(grid, new List<ColumnSpec> { new ColumnSpec { Header = "Name" }, new ColumnSpec { Header = "Steps" } });
            s.Bind(grid, "ItemsSource", "Runs");
            s.Bind(grid, "SelectedValue", "Chosen");
            Check(s.ElementTypeOf(grid) == typeof(SampleRunItem).FullName && s.ElementProperties(grid).Any(x => x.StartsWith("Steps|Int32", StringComparison.Ordinal)), "the properties of what it holds, for its columns");
            s.SetColumnBinding(grid, 0, "Name");
            s.SetColumnBinding(grid, 1, "Steps");
            string text = DesignerFile.Write(s.Doc);
            Check(text.Contains("this.dataGrid1.Columns.Add(new DataGridColumn(\"Steps\") { Binding = new Binding(\"Steps\") });")
                && text.Contains("this.dataGrid1.Bind(\"ItemsSource\", new Binding(\"Runs\"));") && !text.Contains("Sample "), "written: the columns' bindings and the source, no sample rows: " + text);
            Check(s.ColumnsOf(grid)[1].BindingPath == "Steps" && DesignerFile.Write(DesignerFile.Read(text)) == text, "read back the same");
            Check(!s.FindProblems().Any(p => p.Field == grid.Field), "no problem: " + string.Join(" | ", s.FindProblems().Select(p => p.Text)));
            s.SetColumnBinding(grid, 1, "Missing");
            Check(s.FindProblems().Any(p => p.Field == grid.Field && p.Text.Contains("Missing")), "a column showing a property the objects do not have is a problem");
            DesignNode tree = s.Insert(typeof(AtlasPlot.Controls.TreeView), s.Doc.Root);
            s.Bind(tree, "ItemsSource", "Runs");
            s.SetValue(tree, "ChildrenPath", "Kids");
            Check(s.FindProblems().Any(p => p.Field == tree.Field && p.Text.Contains("ChildrenPath") && p.Text.Contains("Kids")), "children at a path the objects do not have: a problem");
            s.SetValue(tree, "ChildrenPath", "Children");
            Check(!s.FindProblems().Any(p => p.Field == tree.Field), "the right path: none");
            DesignNode studies = s.Insert(typeof(AtlasPlot.Controls.TreeView), s.Doc.Root);
            s.SetColumns(studies, new List<ColumnSpec> { new ColumnSpec { Header = "Title", BindingPath = "Title" }, new ColumnSpec { Header = "Steps", BindingPath = "Steps" } });
            s.Bind(studies, "ItemsSource", "Studies");
            s.SetValue(studies, "ChildrenPath", "Children");
            Check(s.ItemProperties(studies).Any(x => x.StartsWith("Steps|", StringComparison.Ordinal)) && s.ItemProperties(studies).Any(x => x.StartsWith("Title|", StringComparison.Ordinal)),
                "a tree of two classes offers what both have: " + string.Join(", ", s.ItemProperties(studies)));
            Check(!s.FindProblems().Any(p => p.Field == studies.Field), "a column of the children's class is no problem: " + string.Join(" | ", s.FindProblems().Select(p => p.Text)));
            DesignNode combo = s.Insert(typeof(AtlasPlot.Controls.ComboBox), s.Doc.Root);
            s.Bind(combo, "ItemsSource", "Runs");
            s.SetDisplayMember(combo, "Name");
            Check(DesignerFile.Write(s.Doc).Contains("this." + combo.Field + ".DisplayMemberBinding = new Binding(\"Name\");") && s.DisplayMemberOf(combo) == "Name", "what the options show, written and read");
            s.SetDisplayMember(combo, "Nope");
            Check(s.FindProblems().Any(p => p.Field == combo.Field && p.Text.Contains("Nope")), "showing a property the objects do not have is a problem");
            s.SetDisplayMember(combo, null);
            Check(s.DisplayMemberOf(combo) == null, "back to ToString()");
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc), "saved and read again");
        }

        private void TypedColumns(string folder)
        {
            var specs = new[]
            {
                new ColumnSpec { Header = "Name", Kind = "Text", BindingPath = "Name" },
                new ColumnSpec { Header = "Done", Kind = "CheckBox", Width = 70, BindingPath = "Reviewed", IsThreeState = true },
                new ColumnSpec { Header = "Speed", Kind = "ComboBox", BindingPath = "Speed", Options = new[] { "Slow", "Fast" }, DisplayPath = "Name" },
                new ColumnSpec { Header = "Steps", Kind = "Numeric", AlignRight = true, BindingPath = "Steps", Minimum = 0, Maximum = 500, Increment = 5, DecimalPlaces = 1, Unit = "st" },
                new ColumnSpec { Header = "Started", Kind = "Date", BindingPath = "Started", ShowTime = true, DateFormat = "yyyy-MM-dd HH:mm" },
                new ColumnSpec { Header = "Left", Kind = "Numeric", AlignRight = false },
                new ColumnSpec { Header = "None yet", Kind = "ComboBox", Options = new string[0] },
            };
            foreach (ColumnSpec c in specs)
            {
                string written = c.Write("grid");
                ColumnSpec back = ColumnSpec.Read(written);
                Check(back != null && back.Write("grid") == written, "a " + (c.Kind.Length > 0 ? c.Kind : "text") + " column written and read back: " + written);
            }
            Check(specs[6].Write("grid").Contains("ItemsSource = new string[0]"), "no options: code that compiles");
            Check(ColumnSpec.Read("this.grid.Columns.Add(new DataGridNumericColumn(\"A\", 80f, true))") == null, "a typed column with a third argument: not understood, kept as written");
            Check(specs[3].Write("grid") == "this.grid.Columns.Add(new DataGridNumericColumn(\"Steps\") { Binding = new Binding(\"Steps\"), Minimum = 0, Maximum = 500, Increment = 5, DecimalPlaces = 1, Unit = \"st\" })",
                "a number column: its options, and no alignment of its own: " + specs[3].Write("grid"));
            string file = ProjectFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            s.SetDataType(typeof(SampleRunsModel).FullName);
            DesignNode grid = s.Insert(typeof(AtlasPlot.Controls.DataGrid), s.Doc.Root);
            s.Bind(grid, "ItemsSource", "Runs");
            List<ColumnSpec> made = s.ColumnsFromData(grid);
            Func<string, string> kindOf = name => made.Where(c => c.BindingPath == name).Select(c => c.Kind + (c.IsThreeState ? "3" : "")).FirstOrDefault();
            Check(kindOf("Name") == "" && kindOf("Steps") == "Numeric" && kindOf("Done") == "CheckBox" && kindOf("Reviewed") == "CheckBox3" && kindOf("Speed") == "ComboBox" && kindOf("Started") == "Date" && kindOf("Children") == null,
                "Add from data: a column of the right type per property: " + string.Join(", ", made.Select(c => c.BindingPath + ":" + c.Kind)));
            s.SetColumns(grid, made);
            string first = DesignerFile.Write(s.Doc);
            Check(DesignerFile.Write(DesignerFile.Read(first)) == first && s.ColumnsAreSimple(grid), "the columns from data read back the same, all of them in the editor");
        }

        private void TypedColumnsEditor(string folder)
        {
            string file = ProjectFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            s.SetDataType(typeof(SampleRunsModel).FullName);
            DesignNode grid = s.Insert(typeof(AtlasPlot.Controls.DataGrid), s.Doc.Root);
            s.Bind(grid, "ItemsSource", "Runs");
            List<ColumnSpec> made = s.ColumnsFromData(grid);
            // the editor: Add from data, a column's type and property changed, OK
            var figure = new Figure();
            figure.Input.SetSize(900, 700);
            List<ColumnSpec> edited = null;
            ListEditor editor = ListEditor.ShowColumns(figure, null, new ColumnSpec[0], l => edited = l, new[] { "Name", "Steps" }, have => s.ColumnsFromData(grid, have));
            editor.PressFromData();
            editor.SelectAt(0);
            editor.SetColumnKind("Numeric", "Steps");
            editor.SetNumberOptions("0", "", 2, 0, "x");
            editor.Dialog.Close("OK");
            Check(edited != null && edited.Count == made.Count && edited[0].Kind == "Numeric" && edited[0].BindingPath == "Steps" && edited[0].AlignRight && edited[0].Minimum == 0 && !edited[0].Maximum.HasValue && edited[0].Increment == 2 && edited[0].DecimalPlaces == 0 && edited[0].Unit == "x",
                "the editor of columns: from data, then a type, a property and its options");
            s.SetColumns(grid, edited);
            string text = DesignerFile.Write(s.Doc);
            Check(text.Contains("new DataGridCheckBoxColumn(\"Reviewed\", 70f) { Binding = new Binding(\"Reviewed\"), IsThreeState = true }") && text.Contains("new DataGridDateColumn(\"Started\""), "written: " + text);
            Check(DesignerFile.Write(DesignerFile.Read(text)) == text && s.ColumnsAreSimple(grid), "read back the same, all of it in the editor");
        }

        private void ExtractedMenus(string folder)
        {
            string file = ProjectFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            DesignNode okMenu = s.AddContextMenu(s.Doc.Find("ok"));
            s.SetHandler(okMenu.Children[0], "Click", "copy_Click");
            DesignNode shared = s.AddContextMenu(s.Doc.Find("cancel"));
            s.SetCode(s.Doc.Root, "ContextMenu", "this." + shared.Field);   // the panel that stays has it too
            s.Save();
            List<string> report = s.ExtractView(new[] { s.Doc.Find("ok"), s.Doc.Find("cancel") }, Path.Combine(folder, "MenusView.cs"));
            string made = Path.Combine(folder, "MenusView.Designer.cs"), madeBehind = Path.Combine(folder, "MenusView.cs");
            DesignDocument view = DesignerFile.Read(File.ReadAllText(made));
            Check(view.Components.Any(c => c.Field == okMenu.Field) && view.Components.Any(c => c.Field == shared.Field)
                && view.Find("ok").Get("ContextMenu") == "this." + okMenu.Field && view.Find(okMenu.Children[0].Field).Events.Any(e => e.Handler == "copy_Click"),
                "the new view has both menus, with their items and handlers");
            Check(File.ReadAllText(madeBehind).Contains("void copy_Click("), "the item's handler copied to the new code-behind");
            Check(s.Doc.Find(okMenu.Field) == null && s.Doc.Find(shared.Field) != null && s.Doc.Root.Get("ContextMenu") == "this." + shared.Field,
                "here: the menu only the moved control had is gone, the shared one stays");
            Check(!report.Any(r => r.Contains(shared.Field)), "nothing to do by hand for the menus: " + string.Join(" | ", report));
            string errors = Compile(made, madeBehind);
            Check(errors == null || errors.Length == 0, "the new view compiles: " + errors);
        }

        // the errors of compiling a view and its code-behind against the library, "" when none; null where no compiler is at hand
        private static string Compile(params string[] files)
        {
#if NETCORE
            return null;
#else
            using (var provider = new Microsoft.CSharp.CSharpCodeProvider())
            {
                var options = new System.CodeDom.Compiler.CompilerParameters { GenerateInMemory = true, GenerateExecutable = false };
                foreach (System.Reflection.Assembly a in new[] { typeof(AtlasPlot.FigureElement).Assembly, typeof(ScottPlot.Plot).Assembly, typeof(SkiaSharp.SKCanvas).Assembly, typeof(object).Assembly, typeof(System.Linq.Enumerable).Assembly, typeof(System.ComponentModel.INotifyPropertyChanged).Assembly })
                    options.ReferencedAssemblies.Add(a.Location);
                string facade = Path.Combine(System.Runtime.InteropServices.RuntimeEnvironment.GetRuntimeDirectory(), "Facades", "netstandard.dll");
                if (File.Exists(facade)) options.ReferencedAssemblies.Add(facade);
                System.CodeDom.Compiler.CompilerResults r = provider.CompileAssemblyFromFile(options, files);
                return string.Join(" | ", r.Errors.Cast<System.CodeDom.Compiler.CompilerError>().Where(e => !e.IsWarning).Select(e => Path.GetFileName(e.FileName) + "(" + e.Line + "): " + e.ErrorText));
            }
#endif
        }

        private void PolarAxes(string folder)
        {
            List<Type> toolbox = DesignTypes.Toolbox(new[] { typeof(AtlasPlot.FigureElement).Assembly });
            Check(toolbox.Contains(typeof(AtlasPlot.AxesPolar)) && DesignTypes.ToolboxGroupOf(typeof(AtlasPlot.AxesPolar)) == "Plots", "AxesPolar in the toolbox, with the plots");
            string file = DrawingView(folder, "PolarView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode polar = s.Insert(typeof(AtlasPlot.AxesPolar), s.Doc.Root);
            s.SetPlotCall(polar, "Title", "Wind");
            s.SetPlotCall(polar, "ShowLegend", "", true);
            string text = DesignerFile.Write(s.Doc);
            Check(polar.Field == "axesPolar1" && text.Contains("this.axesPolar1 = new AxesPolar();") && text.Contains("this.axesPolar1.Plot.Title(\"Wind\");")
                && text.Contains("this.axesPolar1.Plot.ShowLegend();") && !text.Contains("sample"), "inserted with a title and a legend, no sample written");
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc) && again.PlotText(again.Doc.Find("axesPolar1"), "Title") == "Wind", "saved and read again");
        }

        private void ContextMenus(string folder)
        {
            string file = DrawingView(folder, "MenuView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode ok = s.Doc.Find("ok");
            DesignNode menu = s.AddContextMenu(ok);
            Check(menu.Field == "contextMenu1" && s.Doc.Components.Contains(menu) && ok.Get("ContextMenu") == "this.contextMenu1"
                && menu.Children.Count == 1 && menu.Children[0].TypeName == "MenuItem" && s.Selected == menu.Children[0], "a context menu added: a component, one item selected");
            Check(s.ContextMenuOf(ok) == menu && s.OwnerOfMenu(menu) == ok && !s.Doc.Root.SelfAndDescendants().Contains(menu), "its control's, in no layout");
            DesignNode second = s.Insert(typeof(AtlasPlot.Controls.MenuItem), menu);
            s.SetValue(second, "Header", "Delete");
            string text = DesignerFile.Write(s.Doc);
            Check(text.Contains("this.ok.ContextMenu = this.contextMenu1;") && text.Contains("this.contextMenu1.Items.Add(this.menuItem2);"), "written as code: " + text.Length);
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc) && again.ContextMenuOf(again.Doc.Find("ok")) != null
                && again.ContextMenuOf(again.Doc.Find("ok")).Children.Count == 2, "saved and read again with its menu");
            s.Undo();
            s.Undo();
            Check(s.Doc.Find("menuItem2") == null && s.Doc.Find("contextMenu1") != null, "the item undone, the menu kept");
            s.Undo();
            Check(s.Doc.Find("contextMenu1") == null && s.Doc.Find("ok").Get("ContextMenu") == null, "the menu undone");
            s.Redo();
            List<DesignNode> pasted = s.Paste(s.Copy(new[] { s.Doc.Find("ok") }), s.Doc.Root);
            DesignNode copy = pasted.Single();
            DesignNode copyMenu = s.ContextMenuOf(copy);
            Check(copyMenu != null && copyMenu.Field != "contextMenu1" && copyMenu.Children.Count == 1 && s.ContextMenuOf(s.Doc.Find("ok")).Field == "contextMenu1",
                "copied and pasted with a menu of its own: " + (copyMenu == null ? "none" : copyMenu.Field + " " + copyMenu.Children.Count + " " + s.ContextMenuOf(s.Doc.Find("ok"))));
            s.Rename(copyMenu, "copyMenu");
            Check(copy.Get("ContextMenu") == "this.copyMenu" && s.OwnerOfMenu(s.Doc.Find("copyMenu")) == copy, "the menu renamed: its control names it");
            s.Rename(copy, "okCopy");
            Check(s.ContextMenuOf(s.Doc.Find("okCopy")) == s.Doc.Find("copyMenu"), "the control renamed: still its menu");
            s.Delete(s.Doc.Find("okCopy"));
            Check(s.Doc.Find("copyMenu") == null && s.Doc.Find("contextMenu1") != null, "deleted: its menu with it, the other kept");
            s.Undo();
            Check(s.Doc.Find("copyMenu") != null && s.ContextMenuOf(s.Doc.Find("okCopy")) != null, "the delete undone: the menu back");
            s.Delete(s.Doc.Find("copyMenu"));
            Check(s.Doc.Find("okCopy").Get("ContextMenu") == null, "the menu deleted: the control has none");

            // copied alone, a menu is pasted as a component, never into a panel
            DesignNode first = s.Doc.Find("contextMenu1");
            List<DesignNode> alone = s.Paste(s.Copy(new[] { first }), s.Doc.Root);
            Check(alone.Count == 1 && alone[0].Parent == null && s.Doc.Components.Contains(alone[0]) && alone[0].Field != "contextMenu1"
                && !s.Doc.Root.SelfAndDescendants().Any(n => n.TypeName == "ContextMenu"), "a menu copied alone: pasted as a component " + alone[0].Field);
            bool refused = false;
            try { s.Move(new[] { alone[0] }, s.Doc.Root); } catch (InvalidOperationException) { refused = true; }
            Check(refused && alone[0].Parent == null, "a menu is not moved into a panel");

            // the view's own menu: renamed and deleted with the view's statement
            DesignNode viewMenu = s.AddContextMenu(s.Doc.View);
            Check(s.Doc.View.Get("ContextMenu") == "this." + viewMenu.Field && s.OwnerOfMenu(viewMenu) == s.Doc.View, "the view's own menu");
            s.Rename(viewMenu, "viewMenu");
            Check(s.Doc.View.Get("ContextMenu") == "this.viewMenu" && DesignerFile.Write(s.Doc).Contains("this.ContextMenu = this.viewMenu;"), "renamed: the view names it");
            s.Delete(s.Doc.Find("viewMenu"));
            Check(s.Doc.View.Get("ContextMenu") == null && !DesignerFile.Write(s.Doc).Contains("viewMenu"), "deleted: the view's statement too");
        }

        private void Pictures(string folder)
        {
            string file = DrawingView(folder, "PictureView");
            string svg = Path.Combine(folder, "sun.svg");
            File.WriteAllText(svg, "<svg xmlns='http://www.w3.org/2000/svg' width='32' height='24' viewBox='0 0 32 24'><circle cx='16' cy='12' r='8' fill='orange'/></svg>");
            var s = new DesignSession();
            s.Open(file);
            DesignNode picture = s.Insert(typeof(AtlasPlot.Controls.Image), s.Doc.Root);
            bool drawingLoaded = Type.GetType("System.Drawing.Image, System.Drawing") != null || AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType("System.Drawing.Image") != null);
            Check(picture.Field == "image1" && (!drawingLoaded || picture.TypeName == "AtlasPlot.Controls.Image"),
                "an image inserted, its type written so as not to be System.Drawing.Image: " + picture.TypeName + (drawingLoaded ? "" : " (System.Drawing not loaded here)"));
            PropertyDescription source = s.Host.Describe(picture.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "Source");
            Check(source != null && source.Kind == PropertyKind.Icon && (source.ValueCode == null || source.ValueCode == "null") && source.FileCode == null,
                "with no picture: Source in the inspector, with the icon picker, and empty (the outline of the page is not its value): " + (source == null ? "none" : source.ValueCode));

            s.SetIcon(picture, "Source", new ProjectImage { FullPath = svg, RelativePath = "sun.svg" });
            s.SetValue(picture, "Stretch", AtlasPlot.Icons.Stretch.Fill);
            string code = picture.Get("Source");
            Check(code != null && code.Contains("sun.svg") && picture.Get("Stretch") != null && picture.Get("Stretch").EndsWith("Stretch.Fill", StringComparison.Ordinal), "its picture and its Stretch set: " + code);
            source = s.Host.Describe(picture.Field, s.FilePath).Properties.First(p => p.Name == "Source");
            Check(source.FileCode == code, "the picture chosen is its Source in the inspector");

            s.Save();
            string saved = File.ReadAllText(file);
            var again = new DesignSession();
            again.Open(file);
            DesignNode read = again.Doc.Find("image1");
            Check(read != null && read.Get("Source") == code && read.Get("Stretch") == picture.Get("Stretch") && DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc),
                "saved and read again, nothing lost");

            string copied = s.Copy(new[] { picture });
            List<DesignNode> pasted = s.Paste(copied, s.Doc.Root);
            Check(pasted.Count == 1 && pasted[0].Field == "image2" && pasted[0].Get("Source") == code && pasted[0].Get("Stretch") == picture.Get("Stretch"), "copied and pasted with its picture and its Stretch");
            s.Undo();
            Check(s.Doc.Find("image2") == null && s.Doc.Find("image1") != null, "the paste undone");
            s.Undo();
            s.Undo();
            Check(s.Doc.Find("image1") != null && s.Doc.Find("image1").Get("Source") == null, "its picture undone");
            s.Undo();
            Check(s.Doc.Find("image1") == null && File.ReadAllText(file) == saved, "the image undone (the file as saved until saved again)");
        }

        private void Wraps(string folder)
        {
            string file = DrawingView(folder, "WrapView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode wrap = s.Insert(typeof(AtlasPlot.Controls.WrapPanel), s.Doc.Root);
            DesignNode a = s.Insert(typeof(AtlasPlot.Controls.Button), wrap), b = s.Insert(typeof(AtlasPlot.Controls.Button), wrap);
            s.SetValue(wrap, "ItemSpacing", 8f);
            s.SetValue(wrap, "Orientation", AtlasPlot.Controls.Orientation.Vertical);
            Check(wrap.Field == "wrapPanel1" && wrap.Slot == "Children" && wrap.Children.Count == 2 && wrap.Get("ItemSpacing") == "8f", "a WrapPanel takes controls: " + wrap.Slot);
            Check(s.Host.Describe(wrap.Field, s.FilePath).Properties.Select(p => p.Name).Intersect(new[] { "Orientation", "ItemWidth", "ItemHeight", "ItemSpacing", "LineSpacing" }).Count() == 5,
                "its properties in the inspector");
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc) && again.Doc.Find("wrapPanel1").Children.Count == 2, "saved and read again with its controls");
            List<DesignNode> pasted = s.Paste(s.Copy(new[] { wrap }), s.Doc.Root);
            Check(pasted.Count == 1 && pasted[0].TypeName == "WrapPanel" && pasted[0].Children.Count == 2 && pasted[0].Get("ItemSpacing") == "8f", "copied and pasted with its controls");
            s.Undo();
            Check(s.Doc.Find("wrapPanel2") == null, "the paste undone");

            DesignNode stack = s.Insert(typeof(AtlasPlot.Controls.StackPanel), s.Doc.Root);
            s.Insert(typeof(AtlasPlot.Controls.Button), stack);
            s.SetValue(stack, "Spacing", 12f);
            s.ChangeType(stack, typeof(AtlasPlot.Controls.WrapPanel));
            Check(stack.TypeName == "WrapPanel" && stack.Get("ItemSpacing") == "12f" && stack.Get("Spacing") == null && stack.Children.Count == 1, "a StackPanel changed to a WrapPanel: its spacing that of the items");
            s.ChangeType(stack, typeof(AtlasPlot.Controls.StackPanel));
            Check(stack.TypeName == "StackPanel" && stack.Get("Spacing") == "12f", "and back");
            s.Undo();
            s.Undo();
            Check(stack.TypeName == "StackPanel" && stack.Get("Spacing") == "12f", "both undone");
            DesignNode put = s.Wrap(new[] { s.Doc.Find("ok") }, typeof(AtlasPlot.Controls.WrapPanel));
            Check(put.TypeName == "WrapPanel" && put.Children.Count == 1 && put.Children[0].Field == "ok", "a control put in a WrapPanel");
            s.Undo();
            Check(s.Doc.Find("ok").Parent == s.Doc.Root, "undone");
        }

        private void Passwords(string folder)
        {
            string file = DrawingView(folder, "PasswordView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode box = s.Insert(typeof(AtlasPlot.Controls.TextBox), s.Doc.Root);
            s.SetValue(box, "PasswordChar", '*');
            Check(box.Get("PasswordChar") == "'*'", "PasswordChar written as a char: " + box.Get("PasswordChar"));
            Check(s.Host.Describe(box.Field, s.FilePath).Properties.Select(p => p.Name).Intersect(new[] { "PasswordChar", "RevealPassword" }).Count() == 2,
                "its properties in the inspector");
            Check(!s.FindProblems().Any(x => x.Text.Contains("password")), "an empty password field is no problem");
            s.SetValue(box, "Text", "hunter2");
            Check(s.FindProblems().Any(x => x.Field == box.Field && x.Text.Contains("password field with a Text")), "a Text on a password field: a problem");
            s.Undo();
            Check(!s.FindProblems().Any(x => x.Text.Contains("password")), "undone, no problem");
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc) && again.Doc.Find(box.Field).Get("PasswordChar") == "'*'", "saved and read again");
            List<DesignNode> pasted = s.Paste(s.Copy(new[] { s.Doc.Find(box.Field) }), s.Doc.Root);   // an undo made the nodes again
            Check(pasted.Count == 1 && pasted[0].Get("PasswordChar") == "'*'", "copied and pasted");
            s.Undo();
            Check(s.Doc.Nodes.Count(n => n.TypeName == "TextBox") == 1, "the paste undone");
        }

        private void Links(string folder)
        {
            string file = DrawingView(folder, "LinkView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode link = s.Insert(typeof(AtlasPlot.Controls.HyperlinkButton), s.Doc.Root);
            s.SetValue(link, "Content", "Docs");
            s.SetValue(link, "NavigateUri", new Uri("https://example.org/docs"));
            string code = link.Get("NavigateUri") ?? "";
            Check(code.Contains("Uri(\"https://example.org/docs\")"), "the address written as a Uri: " + code);
            PropertyDescription uri = s.Host.Describe(link.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "NavigateUri");
            Check(uri != null && uri.Kind == PropertyKind.Uri && uri.ValueText == "https://example.org/docs", "the inspector edits it as an address: " + (uri == null ? "none" : uri.Kind + " " + uri.ValueText));
            s.SetValue(link, "NavigateUri", new Uri("help/start.html", UriKind.Relative));
            Check((link.Get("NavigateUri") ?? "").Contains("UriKind.Relative"), "a relative address keeps its kind: " + link.Get("NavigateUri"));
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc), "saved and read again unchanged");
        }

        private void Commands(string folder)
        {
            string file = DrawingView(folder, "CommandView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode save = s.AddCommand("Save");
            Check(DesignSession.IsCommand(save) && s.Commands().Count == 1 && s.Selected == save, "a command added to the view, selected");
            s.SetValue(save, "Shortcut", "Ctrl+S");
            s.SetHandler(save, "Execute", "OnSave");
            string behind = File.ReadAllText(s.Behind.Path);
            Check(behind.Contains("private void OnSave()"), "its method in the code-behind, with no parameters");
            DesignNode button = s.Insert(typeof(AtlasPlot.Controls.Button), s.Doc.Root);
            s.UseCommand(button, save);
            DesignNode menu = s.AddContextMenu(button);
            DesignNode item = menu.Children[0];
            item.Set("Header", null);
            s.UseCommand(item, save);
            Check(s.CommandOf(button) == save && s.UsersOf(save).Count == 2, "a button and a menu item run it");
            PropertyDescription row = s.Host.Describe(button.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "Command");
            Check(row != null && row.FileCode == "this." + save.Field, "the row Command of the button names it: " + (row == null ? "none" : row.FileCode));
            Check(!s.FindProblems().Any(p => p.Field == button.Field), "a button with no text of its own that runs a command is no problem: " + string.Join(" | ", s.FindProblems().Select(p => p.Text)));
            string written = DesignerFile.Write(s.Doc);
            Check(written.Contains("this." + button.Field + ".Command = this." + save.Field + ";") && written.Contains("this." + save.Field + ".Execute += this.OnSave;")
                && written.Contains("this." + save.Field + ".Shortcut = \"Ctrl+S\";"), "written: the command, its shortcut and method, and who runs it");
            Check(DesignerFile.Write(DesignerFile.Read(written)) == written, "the code read again writes the same");

            DesignNode other = s.AddCommand("Save as");
            s.SetValue(other, "Shortcut", "S + Control");
            Check(!s.FindProblems().Any(p => p.Text.Contains("shortcut")), "no modifier, another key: none");
            s.SetValue(other, "Shortcut", "control + s");
            Check(s.FindProblems().Any(p => p.Field == other.Field && p.Text.Contains("shortcut")), "a shortcut twice: a problem");
            s.SetValue(other, "Shortcut", "Ctrl+Shift+S");
            Check(!s.FindProblems().Any(p => p.Text.Contains("shortcut")), "another: none");

            List<DesignNode> copied = s.Paste(s.Copy(new[] { button }), s.Doc.Root);
            Check(copied.Count == 1 && copied[0].Get("Command") == "this." + save.Field, "a copy of the button still runs the command: " + (copied.Count == 1 ? copied[0].Get("Command") : "none"));
            s.Undo();
            DesignNode mvvm = s.Insert(typeof(AtlasPlot.Controls.Button), s.Doc.Root);
            s.SetCode(mvvm, "Command", "this.SaveCommand");
            Check(!s.FindProblems().Any(p => p.Field == mvvm.Field && p.Text.Contains("not in the view")), "a command of the code-behind is no problem");
            PropertyDescription own = s.Host.Describe(mvvm.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "Command");
            Check(own != null && own.FileCode == "this.SaveCommand", "and its code is kept as written");
            s.Undo();
            s.Undo();
            save = s.Doc.Find(save.Field);   // an undo made the nodes again
            button = s.Doc.Find(button.Field);
            s.Rename(save, "saveCommand");
            Check(button.Get("Command") == "this.saveCommand" && s.Doc.Find(item.Field).Get("Command") == "this.saveCommand", "renamed: those that run it follow");
            s.Delete(new[] { save });
            Check(button.Get("Command") == "this.saveCommand" && s.FindProblems().Any(p => p.Field == button.Field && p.Text.Contains("not in the view")),
                "deleted while in use: those that ran it are in Problems: " + string.Join(" | ", s.FindProblems().Select(p => p.Text)));
            s.Undo();
            Check(s.Doc.Find("saveCommand") != null && !s.FindProblems().Any(p => p.Text.Contains("not in the view")), "undone: back, no problem");
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc) && again.Commands().Count == 2, "saved and read again unchanged, with its two commands");
        }

        private void CombosOfSeveral(string folder)
        {
            string file = DrawingView(folder, "SeveralView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode combo = s.Insert(typeof(AtlasPlot.Controls.ComboBox), s.Doc.Root);
            PropertyDescription mode = s.Host.Describe(combo.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "SelectionMode");
            PropertyDescription all = s.Host.Describe(combo.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "ShowsSelectAll");
            Check(mode != null && mode.Kind == PropertyKind.Enum && all != null && all.Kind == PropertyKind.Bool, "SelectionMode and ShowsSelectAll in the inspector");
            s.SetValue(combo, "SelectionMode", AtlasPlot.Controls.SelectionMode.Multiple);
            s.SetValue(combo, "ShowsSelectAll", true);
            string written = DesignerFile.Write(s.Doc);
            Check(written.Contains(".SelectionMode = AtlasPlot.Controls.SelectionMode.Multiple;") || written.Contains(".SelectionMode = SelectionMode.Multiple;"), "written: several to choose");
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc), "saved and read again unchanged");
        }

        private static string Probe(DesignSession s, string field)
        {
            PreviewResult r = s.Host.Describe(field, s.FilePath);
            NodeInfo node = r.Nodes.FirstOrDefault(x => x.Field == field);
            DesignNode d = s.Doc.Nodes.FirstOrDefault(x => x.Field == field);
            return (s.Last == null ? "" : s.Last.Error) + " " + (d == null ? "no node" : string.Join(" | ", d.Problems));
        }

        private void FormattedText(string folder)
        {
            string file = DrawingView(folder, "TextView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode block = s.Insert(typeof(AtlasPlot.Controls.TextBlock), s.Doc.Root);
            var pieces = new List<InlinePiece>
            {
                new InlinePiece { Text = "Read the " },
                new InlinePiece { Text = "guide", Bold = true, Link = "https://example.org/guide" },
                new InlinePiece { Text = " now", Link = "https://example.org/guide", Color = new byte[] { 200, 0, 0, 255 } },
                new InlinePiece { IsBreak = true },
                new InlinePiece { Text = "or not", Italic = true, Underline = true },
            };
            // as the inspector sends it: the code and the usings it needs
            TypeResolver names = s.Doc.Resolver();
            string code = InlineCode.Write(pieces, names);
            Check(names.Added.Contains("AtlasPlot.Controls.Documents"), "the code needs the namespace of the pieces: " + string.Join(" ", names.Added));
            foreach (string ns in names.Added) if (!s.Doc.Usings.Contains("using " + ns + ";")) s.Doc.Usings.Add("using " + ns + ";");
            s.SetCode(block, "Inlines", code, "the text");
            PropertyDescription row = s.Host.Describe(block.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "Inlines");
            if (WithNativeSkia) Check(row != null && row.Kind == PropertyKind.Inlines && !row.IsOwnCode && !row.PiecesBeyondEditor, "the inspector edits the pieces: " + (row == null ? "none" : row.Kind + " own " + row.IsOwnCode) + " " + Probe(s, block.Field));
            if (WithNativeSkia) Check(row != null && row.Pieces != null && row.Pieces.Length == pieces.Count && row.Pieces.Zip(pieces, (a, b) => a.SameAs(b)).All(x => x),
                "the pieces read back as written: " + (row == null || row.Pieces == null ? "none" : string.Join(" | ", row.Pieces.Select(p => p.Text + (p.Bold ? " b" : "") + (p.Link != null ? " @" + p.Link : "")))));
            if (WithNativeSkia) Check(row != null && row.ValueText == "Read the guide now\nor not", "its text: " + (row == null ? "" : row.ValueText));
            Check(code.Contains("Hyperlink(new Run(\"guide\")") && code.Split(new[] { "Hyperlink(" }, StringSplitOptions.None).Length == 2, "one link of two pieces: " + code);
            string written = DesignerFile.Write(s.Doc);
            Check(DesignerFile.Write(DesignerFile.Read(written)) == written, "the code read again writes the same");
            Check(!s.FindProblems().Any(p => p.Field == block.Field), "no problem: " + string.Join(" | ", s.FindProblems().Select(p => p.Text)));
            pieces[1].Link = pieces[2].Link = "example.org/guide";
            s.SetCode(block, "Inlines", InlineCode.Write(pieces, s.Doc.Resolver()), "the text");
            Check(s.FindProblems().Any(p => p.Field == block.Field && p.Text.Contains("no address")), "an address that is none: in Problems");
            s.SetCode(block, "Inlines", code, "the text");
            // an address no Uri holds is refused (the view would throw when made); one in a verbatim string is still checked
            bool refused = false;
            try { InlineCode.Write(new[] { new InlinePiece { Text = "x", Link = "https://" } }, s.Doc.Resolver()); } catch (ArgumentException) { refused = true; }
            Check(refused, "an address no Uri can hold is not written");
            Check(InlineCode.Addresses("new Hyperlink() { NavigateUri = new System.Uri(@\"C:\\notes.txt\") }").SequenceEqual(new[] { "C:\\notes.txt" }), "an address in a verbatim string");
            // a text from the code (a constant, a member) keeps its code: the editor would write the literal
            var titled = new[] { new InlinePiece { Text = "Report" } };
            Check(InlineCode.RefersToCode(titled, "new InlineCollection { new Run(Strings.Title) }") && !InlineCode.RefersToCode(titled, "new InlineCollection { new Run(\"Report\") }"),
                "a text from the code is kept as code");
            // two links side by side to one address: kept as code, since the editor would make them one
            bool twice;
            InlineCode.Read(new AtlasPlot.Controls.Documents.InlineCollection { new AtlasPlot.Controls.Documents.Hyperlink(new AtlasPlot.Controls.Documents.Run("a")) { NavigateUri = new Uri("https://example.org") }, new AtlasPlot.Controls.Documents.Hyperlink(new AtlasPlot.Controls.Documents.Run("b")) { NavigateUri = new Uri("https://example.org") } }, out twice);
            Check(twice, "two links to one address: beyond the editor");
            // the editor: the pieces it shows, the text as it will look
            InlineEditor editor = InlineEditor.Make(pieces);
            Check(editor.Pieces.Count == pieces.Count && editor.Result.PlainText == "Read the guide now\nor not", "the editor of pieces and its preview: " + editor.Result.PlainText);
            // formatting the editor does not edit: kept as code
            s.SetCode(block, "Inlines", "new AtlasPlot.Controls.Documents.InlineCollection { new AtlasPlot.Controls.Documents.Run(\"big\") { FontSize = 30f } }", "the text");
            row = s.Host.Describe(block.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "Inlines");
            if (WithNativeSkia) Check(row != null && row.PiecesBeyondEditor && row.IsOwnCode, "a size the editor does not edit: the code is kept as written");
            s.Undo();
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc), "saved and read again unchanged");
        }

        private void LinkLabelImported()
        {
            string form = NewControlsForm(
                @"            this.help = new System.Windows.Forms.LinkLabel();",
                @"        private System.Windows.Forms.LinkLabel help;",
                @"            this.help.Location = new System.Drawing.Point(10, 10);
            this.help.Name = ""help"";
            this.help.Text = ""Help"";
            this.help.LinkVisited = true;
            this.help.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.help_LinkClicked);
            this.Controls.Add(this.help);");
            WinFormsImportResult r = WinFormsImport.Convert(form, "Demo", "LinkView");
            DesignNode help = r.Document.Find("help");
            Check(help != null && help.TypeName == "HyperlinkButton" && help.Get("Content") == "\"Help\"" && help.Get("IsVisited") == "true",
                "a LinkLabel: a HyperlinkButton with its text, visited: " + (help == null ? "none" : help.TypeName + " " + help.Get("Content")));
            Check(r.Events.Any(e => e[0] == "help" && e[1] == "Click" && e[2] == "help_LinkClicked"), "its LinkClicked: Click: " + string.Join(" | ", r.Events.Select(e => string.Join(",", e))));
        }

        private void PartialLinkLabelImported()
        {
            string form = NewControlsForm(
                @"            this.terms = new System.Windows.Forms.LinkLabel();
            this.whole = new System.Windows.Forms.LinkLabel();
            this.notes = new System.Windows.Forms.RichTextBox();",
                @"        private System.Windows.Forms.LinkLabel terms;
        private System.Windows.Forms.LinkLabel whole;
        private System.Windows.Forms.RichTextBox notes;",
                @"            this.terms.Location = new System.Drawing.Point(10, 10);
            this.terms.Name = ""terms"";
            this.terms.Text = ""Read the &terms first."";
            this.terms.LinkArea = new System.Windows.Forms.LinkArea(9, 6);
            this.terms.LinkClicked += new System.Windows.Forms.LinkLabelLinkClickedEventHandler(this.terms_LinkClicked);
            this.whole.Location = new System.Drawing.Point(10, 40);
            this.whole.Name = ""whole"";
            this.whole.Text = ""Help"";
            this.whole.LinkArea = new System.Windows.Forms.LinkArea(0, 4);
            this.notes.Location = new System.Drawing.Point(10, 70);
            this.notes.Name = ""notes"";
            this.notes.Text = ""Notes"";
            this.Controls.Add(this.terms);
            this.Controls.Add(this.whole);
            this.Controls.Add(this.notes);");
            WinFormsImportResult r = WinFormsImport.Convert(form, "Demo", "LinkView");
            DesignNode terms = r.Document.Find("terms"), whole = r.Document.Find("whole"), notes = r.Document.Find("notes");
            string inlines = terms == null ? null : terms.Get("Inlines");
            Check(terms != null && terms.TypeName == "TextBlock" && inlines == "new InlineCollection { new Run(\"Read the \"), new Hyperlink(new Run(\"terms\")), new Run(\" first.\") }",
                "a LinkLabel with a part of its text as link: a TextBlock with a Hyperlink: " + (terms == null ? "none" : terms.TypeName + " " + inlines));
            Check(r.Document.Usings.Contains("using AtlasPlot.Controls.Documents;"), "the namespace of its pieces: " + string.Join(" ", r.Document.Usings));
            Check(r.Events.Any(e => e[0] == "terms" && e[1] == "LinkClicked" && e[2] == "terms_LinkClicked") && r.Report.Any(x => x.StartsWith("terms.LinkClicked", StringComparison.Ordinal) && x.Contains("LinkClickedEventArgs")),
                "its LinkClicked: the TextBlock's, with a note on its handler: " + string.Join(" | ", r.Events.Select(e => string.Join(",", e))));
            Check(whole != null && whole.TypeName == "HyperlinkButton" && whole.Get("Content") == "\"Help\"", "the whole text as link: a HyperlinkButton");
            Check(notes != null && notes.TypeName == "TextArea" && r.Report.Any(x => x.StartsWith("notes: a RichTextBox has no equivalent", StringComparison.Ordinal)), "a RichTextBox: in the report, no equivalent");
            string written = DesignerFile.Write(r.Document);
            Check(DesignerFile.Write(DesignerFile.Read(written)) == written, "the view written reads again the same");
        }

        // a form with the controls of Windows Forms that became new controls
        private static string NewControlsForm(string controls, string fields, string settings)
        {
            return @"namespace LegacyApp
{
    partial class Form2
    {
        private void InitializeComponent()
        {
" + controls + @"
            this.SuspendLayout();
" + settings + @"
            this.ClientSize = new System.Drawing.Size(400, 300);
            this.Text = ""New"";
            this.ResumeLayout(false);
        }

" + fields + @"
    }
}
";
        }

        private void PatternsInDesigner(string folder)
        {
            foreach (string[] preset in PropertyGrid.PatternPresets)
            {
                System.Text.RegularExpressions.Regex regex = AtlasPlot.Controls.TextBox.MakePattern(preset[1]);
                int at = preset[2].LastIndexOf(" as ", StringComparison.Ordinal);
                string example = at < 0 ? null : preset[2].Substring(at + 4);
                Check(example == null || AtlasPlot.Controls.TextBox.PatternError(regex, example, null) == null, "the pattern ready " + preset[0] + " matches its example " + example);
            }
            foreach (string[] preset in PropertyGrid.AllowedPresets)
            {
                Func<char, bool> test = AtlasPlot.Controls.TextBox.AllowedTest(preset[1]);
                // each character written in the set (other than a range's dash) is let in
                bool all = preset[1].Where((c, i) => !(c == '-' && i > 0 && i < preset[1].Length - 1)).All(test);
                Check(all && test('0') == preset[1].Contains("0-9"), "the set ready " + preset[0] + " reads as written: " + preset[1]);
            }
            Check(AtlasPlot.Controls.TextBox.AllowedTest("0-9() +-")('-') && AtlasPlot.Controls.TextBox.AllowedTest("0-9() +-")(' '), "the phone's dash and space can be typed");
            string file = ProjectFiles(folder);
            var s = new DesignSession();
            s.Open(file);
            DesignNode box = s.Insert(typeof(AtlasPlot.Controls.TextBox), s.Doc.Root);
            s.SetValue(box, "Pattern", "(unclosed");
            Check(s.FindProblems().Any(p => p.Field == box.Field && p.Text.Contains("Pattern is not a regular expression")), "a pattern that is no regular expression: a problem: " + string.Join(" | ", s.FindProblems().Select(p => p.Text)));
            s.SetValue(box, "Pattern", @"\d{5}-\d{3}");
            s.SetCode(box, "IsRequired", "true", box.Field + " is required");
            Check(!s.FindProblems().Any(p => p.Field == box.Field) && DesignerFile.Write(s.Doc).Contains("this." + box.Field + ".IsRequired = true;"), "a good one: none, and the switches written: " + string.Join(" | ", s.FindProblems().Select(p => p.Text)) + " " + DesignerFile.Write(s.Doc));
        }

        private void MaskImported()
        {
            string form = NewControlsForm(
                @"            this.cep = new System.Windows.Forms.MaskedTextBox();
            this.plate = new System.Windows.Forms.MaskedTextBox();",
                @"        private System.Windows.Forms.MaskedTextBox cep;
        private System.Windows.Forms.MaskedTextBox plate;",
                @"            this.cep.Location = new System.Drawing.Point(10, 10);
            this.cep.Mask = ""00000-000"";
            this.cep.Name = ""cep"";
            this.plate.Location = new System.Drawing.Point(10, 40);
            this.plate.Mask = "">LLL-0A00"";
            this.plate.Name = ""plate"";
            this.Controls.Add(this.cep);
            this.Controls.Add(this.plate);");
            WinFormsImportResult r = WinFormsImport.Convert(form, "Demo", "MaskView");
            DesignNode cep = r.Document.Find("cep"), plate = r.Document.Find("plate");
            string pattern = cep == null ? null : CSharpText.Unquote(cep.Get("Pattern"));
            Check(cep != null && cep.TypeName == "TextBox" && pattern != null, "a MaskedTextBox: a TextBox with a Pattern");
            if (pattern == null) return;
            System.Text.RegularExpressions.Regex regex = AtlasPlot.Controls.TextBox.MakePattern(pattern);
            Check(AtlasPlot.Controls.TextBox.PatternError(regex, "12345-678", null) == null && AtlasPlot.Controls.TextBox.PatternError(regex, "1234-5678", null) != null, "its pattern takes the form of the mask: " + pattern);
            Check(cep.Get("PatternMessage") == "\"Write it as 00000-000\"" && cep.Get("AllowedCharacters") == "\"0-9-\"", "its message, and digits and the dash to type: " + cep.Get("PatternMessage") + " " + cep.Get("AllowedCharacters"));
            string platePattern = CSharpText.Unquote(plate.Get("Pattern"));
            Check(AtlasPlot.Controls.TextBox.PatternError(AtlasPlot.Controls.TextBox.MakePattern(platePattern), "ABC-1D23", null) == null && plate.Get("AllowedCharacters") == null, "letters and digits: a pattern, any character to type");
            Check(r.Report.Any(x => x.Contains("plate") && x.Contains("capitals")) && !r.Report.Any(x => x.Contains("Mask left out")), "the change to capitals reported, the mask understood: " + string.Join(" | ", r.Report));
        }

        private void GridColumnsImported()
        {
            string form = NewControlsForm(
                @"            this.runs = new System.Windows.Forms.DataGridView();
            this.colName = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colDone = new System.Windows.Forms.DataGridViewCheckBoxColumn();
            this.colSpeed = new System.Windows.Forms.DataGridViewComboBoxColumn();
            this.colSteps = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colStarted = new System.Windows.Forms.DataGridViewTextBoxColumn();
            this.colGo = new System.Windows.Forms.DataGridViewButtonColumn();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle1 = new System.Windows.Forms.DataGridViewCellStyle();
            System.Windows.Forms.DataGridViewCellStyle dataGridViewCellStyle2 = new System.Windows.Forms.DataGridViewCellStyle();",
                @"        private System.Windows.Forms.DataGridView runs;
        private System.Windows.Forms.DataGridViewTextBoxColumn colName;
        private System.Windows.Forms.DataGridViewCheckBoxColumn colDone;
        private System.Windows.Forms.DataGridViewComboBoxColumn colSpeed;
        private System.Windows.Forms.DataGridViewTextBoxColumn colSteps;
        private System.Windows.Forms.DataGridViewTextBoxColumn colStarted;
        private System.Windows.Forms.DataGridViewButtonColumn colGo;",
                @"            dataGridViewCellStyle1.Alignment = System.Windows.Forms.DataGridViewContentAlignment.MiddleRight;
            dataGridViewCellStyle1.Format = ""N2"";
            dataGridViewCellStyle2.Format = ""d"";
            this.runs.Columns.AddRange(new System.Windows.Forms.DataGridViewColumn[] { this.colName, this.colDone, this.colSpeed, this.colSteps, this.colStarted, this.colGo });
            this.runs.Location = new System.Drawing.Point(10, 10);
            this.runs.Name = ""runs"";
            this.runs.Size = new System.Drawing.Size(380, 200);
            this.colName.HeaderText = ""Name"";
            this.colName.DataPropertyName = ""Name"";
            this.colName.Name = ""colName"";
            this.colName.AutoSizeMode = System.Windows.Forms.DataGridViewAutoSizeColumnMode.Fill;
            this.colName.ReadOnly = true;
            this.colDone.HeaderText = ""Done"";
            this.colDone.DataPropertyName = ""Done"";
            this.colDone.ThreeState = true;
            this.colDone.Width = 60;
            this.colSpeed.HeaderText = ""Speed"";
            this.colSpeed.Items.AddRange(new object[] { ""Slow"", ""Fast"" });
            this.colSpeed.Resizable = System.Windows.Forms.DataGridViewTriState.False;
            this.colSteps.DefaultCellStyle = dataGridViewCellStyle1;
            this.colSteps.HeaderText = ""Steps"";
            this.colSteps.MinimumWidth = 50;
            this.colStarted.DefaultCellStyle = dataGridViewCellStyle2;
            this.colStarted.HeaderText = ""Started"";
            this.colStarted.Visible = false;
            this.colGo.HeaderText = ""Go"";
            this.runs.Columns.Add(""colNote"", ""Note"");
            this.Controls.Add(this.runs);");
            WinFormsImportResult r = WinFormsImport.Convert(form, "Demo", "GridView");
            DesignNode grid = r.Document.Find("runs");
            Check(grid != null && grid.TypeName == "DataGrid", "a DataGridView: a DataGrid");
            List<ColumnSpec> columns = grid == null ? new List<ColumnSpec>() : grid.Extra.Select(ColumnSpec.Read).Where(c => c != null).ToList();
            Check(columns.Count == 7 && columns[6].Header == "Note", "its seven columns (one added by its header): " + (grid == null ? "" : string.Join(" | ", grid.Extra)));
            if (columns.Count != 7) return;
            Check(columns[0].Kind == "" && columns[0].BindingPath == "Name" && columns[0].Width == 0 && columns[0].IsReadOnly, "a text column: its property, filling, read-only");
            Check(columns[1].Kind == "CheckBox" && columns[1].IsThreeState && columns[1].Width == 60 && columns[1].BindingPath == "Done", "a check box column, three states");
            Check(columns[2].Kind == "ComboBox" && columns[2].Options != null && columns[2].Options.SequenceEqual(new[] { "Slow", "Fast" }) && !columns[2].CanUserResize, "a combo box column: its options");
            Check(columns[3].Kind == "Numeric" && columns[3].DecimalPlaces == 2 && columns[3].AlignRight && columns[3].MinWidth == 50, "N2: a number column, two decimals");
            Check(columns[4].Kind == "Date" && !columns[4].IsVisible, "d: a date column, hidden as it was");
            Check(columns[5].Kind == "" && r.Report.Any(x => x.Contains("colGo") && x.Contains("text column")), "a button column: a text column, reported");
            Check(!r.Report.Any(x => x.Contains("dataGridViewCellStyle") || x.Contains("colName")), "the cell styles and columns understood: " + string.Join(" | ", r.Report));
        }

        private void NewControlsImported()
        {
            string form = NewControlsForm(
                @"            this.logo = new System.Windows.Forms.PictureBox();
            this.photo = new System.Windows.Forms.PictureBox();
            this.thumb = new System.Windows.Forms.PictureBox();
            this.icon = new System.Windows.Forms.PictureBox();
            this.tiles = new System.Windows.Forms.FlowLayoutPanel();
            this.row = new System.Windows.Forms.FlowLayoutPanel();
            this.column = new System.Windows.Forms.FlowLayoutPanel();
            this.first = new System.Windows.Forms.Button();
            this.pin = new System.Windows.Forms.TextBox();
            this.secret = new System.Windows.Forms.TextBox();
            this.plain = new System.Windows.Forms.TextBox();
            this.rowMenu = new System.Windows.Forms.ContextMenuStrip(this.components);
            this.copyItem = new System.Windows.Forms.ToolStripMenuItem();
            this.pasteItem = new System.Windows.Forms.ToolStripMenuItem();",
                @"        private System.Windows.Forms.PictureBox logo;
        private System.Windows.Forms.PictureBox photo;
        private System.Windows.Forms.PictureBox thumb;
        private System.Windows.Forms.PictureBox icon;
        private System.Windows.Forms.FlowLayoutPanel tiles;
        private System.Windows.Forms.FlowLayoutPanel row;
        private System.Windows.Forms.FlowLayoutPanel column;
        private System.Windows.Forms.Button first;
        private System.Windows.Forms.TextBox pin;
        private System.Windows.Forms.TextBox secret;
        private System.Windows.Forms.TextBox plain;
        private System.Windows.Forms.ContextMenuStrip rowMenu;
        private System.Windows.Forms.ToolStripMenuItem copyItem;
        private System.Windows.Forms.ToolStripMenuItem pasteItem;",
                @"            this.logo.Image = ((System.Drawing.Image)(resources.GetObject(""logo.Image"")));
            this.logo.Location = new System.Drawing.Point(10, 10);
            this.logo.Name = ""logo"";
            this.logo.Size = new System.Drawing.Size(100, 50);
            this.logo.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
            this.photo.Location = new System.Drawing.Point(10, 70);
            this.photo.Name = ""photo"";
            this.photo.Size = new System.Drawing.Size(100, 50);
            this.photo.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            this.thumb.Location = new System.Drawing.Point(10, 130);
            this.thumb.Name = ""thumb"";
            this.thumb.Size = new System.Drawing.Size(100, 50);
            this.icon.Location = new System.Drawing.Point(10, 190);
            this.icon.Name = ""icon"";
            this.icon.Size = new System.Drawing.Size(100, 50);
            this.icon.SizeMode = System.Windows.Forms.PictureBoxSizeMode.AutoSize;
            this.Controls.Add(this.logo);
            this.Controls.Add(this.photo);
            this.Controls.Add(this.thumb);
            this.tiles.Controls.Add(this.first);
            this.tiles.Location = new System.Drawing.Point(120, 10);
            this.tiles.Name = ""tiles"";
            this.tiles.Size = new System.Drawing.Size(200, 100);
            this.first.Name = ""first"";
            this.first.Text = ""First"";
            this.row.Location = new System.Drawing.Point(120, 120);
            this.row.Name = ""row"";
            this.row.Size = new System.Drawing.Size(200, 40);
            this.row.WrapContents = false;
            this.column.FlowDirection = System.Windows.Forms.FlowDirection.TopDown;
            this.column.Location = new System.Drawing.Point(120, 170);
            this.column.Name = ""column"";
            this.column.Size = new System.Drawing.Size(200, 100);
            this.Controls.Add(this.icon);
            this.Controls.Add(this.tiles);
            this.Controls.Add(this.row);
            this.Controls.Add(this.column);
            this.pin.Location = new System.Drawing.Point(330, 10);
            this.pin.Name = ""pin"";
            this.pin.PasswordChar = '*';
            this.pin.Text = ""1234"";
            this.secret.Location = new System.Drawing.Point(330, 40);
            this.secret.Name = ""secret"";
            this.secret.UseSystemPasswordChar = true;
            this.plain.Location = new System.Drawing.Point(330, 70);
            this.plain.Name = ""plain"";
            this.plain.Text = ""hello"";
            this.Controls.Add(this.pin);
            this.Controls.Add(this.secret);
            this.Controls.Add(this.plain);
            this.rowMenu.Items.AddRange(new System.Windows.Forms.ToolStripItem[] { this.copyItem, this.pasteItem });
            this.rowMenu.Name = ""rowMenu"";
            this.copyItem.Name = ""copyItem"";
            this.copyItem.Text = ""&Copy"";
            this.copyItem.Click += new System.EventHandler(this.copyItem_Click);
            this.pasteItem.Name = ""pasteItem"";
            this.pasteItem.Text = ""Paste"";
            this.plain.ContextMenuStrip = this.rowMenu;
            this.secret.ContextMenuStrip = this.rowMenu;
            this.ContextMenuStrip = this.rowMenu;");
            WinFormsImportResult r = WinFormsImport.Convert(form, "Demo", "NewView");
            DesignDocument d = r.Document;
            Func<string, DesignNode> f = name => d.Find(name);
            Check(f("logo") != null && f("logo").TypeName == "Image" && f("logo").Get("Stretch") == null && f("logo").Get("Width") == "100f",
                "a PictureBox in Zoom: an Image, Uniform (the default), its size kept");
            Check(f("photo").TypeName == "Image" && f("photo").Get("Stretch") == "AtlasPlot.Icons.Stretch.Fill", "StretchImage: Fill");
            Check(f("thumb").TypeName == "Image" && f("thumb").Get("Stretch") == "AtlasPlot.Icons.Stretch.None", "Normal: None, at its own size");
            Check(f("icon").TypeName == "Image" && f("icon").Get("Stretch") == "AtlasPlot.Icons.Stretch.None" && f("icon").Get("Width") == null, "AutoSize: None, the size of its picture");
            Check(f("tiles").TypeName == "WrapPanel" && f("tiles").Get("Orientation") == null && f("tiles").Children.Count == 1 && f("tiles").Children[0].Field == "first",
                "a FlowLayoutPanel that wraps (by default): a WrapPanel, across, with its controls");
            Check(f("row").TypeName == "StackPanel" && f("row").Get("Orientation") == "Orientation.Horizontal", "one that does not wrap: a StackPanel across");
            Check(f("column").TypeName == "WrapPanel" && f("column").Get("Orientation") == "Orientation.Vertical", "TopDown: a WrapPanel down");
            Check(r.Report.Any(x => x.Contains("logo") && x.Contains("resources")) && !r.Report.Any(x => x.Contains("SizeMode left out") || x.Contains("WrapContents left out")),
                "its picture in the resources reported, SizeMode understood: " + string.Join(" | ", r.Report));
            Check(f("pin").TypeName == "TextBox" && f("pin").Get("PasswordChar") == "'*'" && f("pin").Get("Text") == null, "PasswordChar: a password field, its Text left out");
            Check(f("secret").Get("PasswordChar") == "'\\u25CF'", "UseSystemPasswordChar: a dot: " + f("secret").Get("PasswordChar"));
            Check(f("plain").Get("PasswordChar") == null && f("plain").Get("Text") == "\"hello\"", "a plain TextBox keeps its text");
            Check(r.Report.Any(x => x.Contains("pin") && x.Contains("password")) && !r.Report.Any(x => x.Contains("PasswordChar left out") || x.Contains("UseSystemPasswordChar left out")),
                "the password's Text reported: " + string.Join(" | ", r.Report));
            DesignNode rowMenu = d.Components.FirstOrDefault(c => c.TypeName == "ContextMenu");
            Check(rowMenu != null && d.Components.Count(c => c.TypeName == "ContextMenu") == 1 && rowMenu.Children.Count == 2 && rowMenu.Children[0].Get("Header") == "\"Copy\""
                && r.Events.Any(e => e[0] == rowMenu.Children[0].Field && e[1] == "Click" && e[2] == "copyItem_Click"), "a ContextMenuStrip: one ContextMenu with its items and handlers: " + (rowMenu == null ? "none" : string.Join(" / ", rowMenu.Children.Select(x => x.Field + " " + x.Get("Header") + " " + string.Join(",", x.Events.Select(e => e.Name + ":" + e.Handler))))));
            Check(f("plain").Get("ContextMenu") == "this." + rowMenu.Field && f("secret").Get("ContextMenu") == "this." + rowMenu.Field && d.View.Get("ContextMenu") == "this." + rowMenu.Field,
                "the controls and the form that had it have it");
            Check(!r.Report.Any(x => x.Contains("ContextMenuStrip left out")), "ContextMenuStrip understood: " + string.Join(" | ", r.Report));
            string text = DesignerFile.Write(d);
            Check(text == DesignerFile.Write(DesignerFile.Read(text)), "a designer file read back the same");
        }
    }
}
