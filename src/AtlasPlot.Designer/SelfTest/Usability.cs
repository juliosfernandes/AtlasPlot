#if !NETCORE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.WinForms;
using TextBox = AtlasPlot.Controls.TextBox;
using NumericUpDown = AtlasPlot.Controls.NumericUpDown;
using Button = AtlasPlot.Controls.Button;
using ComboBox = AtlasPlot.Controls.ComboBox;
using ContextMenu = AtlasPlot.Controls.ContextMenu;
using MenuItem = AtlasPlot.Controls.MenuItem;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Designer.SelfTest
{
    /// <summary>
    /// A test of use: a large view built in the designer with the mouse and the keyboard alone, as a person would, each
    /// step written down with what it took and what got in the way (AtlasPlot.Designer.exe --usability report shots project).
    /// </summary>
    public static class Usability
    {
        private static readonly List<string> Lines = new List<string>();
        private static Figure figure;
        private static DesignerView view;
        private static DesignerForm form;
        private static string shots;
        private static int actions, stepActions, problems, fallbacks;

        private static string reportPath;

        public static int Run(string report, string shotsFolder, string project, string scenario = null)
        {
            reportPath = report;
            shots = shotsFolder;
            Directory.CreateDirectory(shots);
            var total = Stopwatch.StartNew();
            try
            {
                form = new DesignerForm { Width = 1600, Height = 960 };
                form.Show();
                Application.DoEvents();
                view = form.View;
                figure = form.FigureControl.Figure;
                if (scenario == "tour") Tour(project);
                else if (scenario == "edit") Edit(project);
                else if (scenario == "all") { Tour(project); Lines.Add(""); Lines.Add("---- editing what is there ----"); Edit(project); }
                else Scenario(project);
            }
            catch (Exception e) { Lines.Add("CRASH  " + e); problems++; }
            Lines.Add("");
            Lines.Add("usability: " + actions + " actions of mouse and keyboard, " + problems + " problems, " + fallbacks + " steps done by the code under the window, " + total.Elapsed.TotalSeconds.ToString("0.0") + " s");
            File.WriteAllLines(report, Lines);
            TestWindow.End(form);
            return problems > 0 ? 1 : 0;   // the CI fails on a problem
        }

        #region What a person does

        // the step "a control cut in SettingsView and pasted in MainView": what the designer said after Ctrl+X and Ctrl+V,
        // and the names of what was pasted, kept for the report
        private static void CutAndPaste(ref string cutSaid, ref string pasteSaid, List<string> pastedNames)
        {
            SelectInOutline(Node("methodBox"));
            Press(AtlasPlot.Interactivity.Key.Character('X'), KeyModifiers.Control);
            cutSaid = view.StatusText;
            if (Node("methodBox") != null) { Problem("Ctrl+X left methodBox"); return; }
            if (!OpenFromProject("MainView.cs")) return;
            DesignNode target = S.Doc.Root;
            SelectInOutline(target);
            int before = S.Doc.Nodes.Count();
            var had = new HashSet<string>(S.Doc.Nodes.Select(n => n.Field));
            Press(AtlasPlot.Interactivity.Key.Character('V'), KeyModifiers.Control);
            pasteSaid = view.StatusText;
            pastedNames.AddRange(S.Doc.Nodes.Select(n => n.Field).Where(f => !had.Contains(f)));
            DesignNode pasted = S.Doc.Nodes.FirstOrDefault(n => n.Field.StartsWith("methodBox", StringComparison.Ordinal));

            if (pasted == null) Problem("Ctrl+V in MainView pasted no methodBox (" + (S.Doc.Nodes.Count() - before) + " controls more)");
            else Note("pasted in MainView as " + pasted.Field + " into " + pasted.Parent.Field + (pasted.Get("Items") != null || pasted.Extra.Any() ? ", with its items" : ""));
            Press(AtlasPlot.Interactivity.Key.Character('Z'), KeyModifiers.Control);
            if (S.Doc.Nodes.Any(n => n.Field.StartsWith("methodBox", StringComparison.Ordinal))) Problem("Ctrl+Z in MainView left the control pasted");
            Press(new AtlasPlot.Interactivity.Key("Tab"), KeyModifiers.Control);
            if (S.Doc == null || S.Doc.ClassName != "SettingsView") Problem("Ctrl+Tab did not go back to SettingsView (" + (S.Doc != null ? S.Doc.ClassName : "none") + ")");
            Press(AtlasPlot.Interactivity.Key.Character('Z'), KeyModifiers.Control);
            if (Node("methodBox") == null) Problem("Ctrl+Z in SettingsView did not give methodBox back");
        }

        private static void Layout()
        {
            using (Bitmap b = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height)) { }
            for (int i = 0; i < 3; i++) { Application.DoEvents(); System.Threading.Thread.Sleep(15); }
            using (Bitmap b = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height)) { }
        }

        private static void Shot(string name)
        {
            Layout();
            using (Bitmap b = figure.ToBitmap(form.FigureControl.Width, form.FigureControl.Height)) b.Save(Path.Combine(shots, name), ImageFormat.Png);
        }

        private static Pixel Center(PixelRect r) { return new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); }

        private static void Count() { actions++; stepActions++; }

        // an action as the control sends it from Windows: through its host, which also starts the native box of a text field
        private static MethodInfo hostSend;

        private static void Send(IUserAction action)
        {
            object host = form.FigureControl.Host;
            if (hostSend == null) hostSend = host.GetType().GetMethod("Send", BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public, null, new[] { typeof(IUserAction), typeof(bool), typeof(bool), typeof(bool) }, null);
            hostSend.Invoke(host, new object[] { action, held.HasFlag(KeyModifiers.Shift), held.HasFlag(KeyModifiers.Control), held.HasFlag(KeyModifiers.Alt) });
        }

        private static KeyModifiers held = KeyModifiers.None;

        // the text box of Windows that a text field of the figure shows while it is typed in (null: none)
        private static System.Windows.Forms.TextBox Native
        {
            get
            {
                var box = Field<System.Windows.Forms.TextBox>(form.FigureControl, "nativeBox");
                return box != null && !box.IsDisposed && box.Parent != null ? box : null;
            }
        }

        private static void NativeKey(System.Windows.Forms.TextBox box, Keys key)
        {
            typeof(System.Windows.Forms.Control).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(box, new object[] { new KeyEventArgs(key) });
        }

        private static void Move(Pixel p) { Send(new MouseMove(p)); }

        private static void Click(Pixel p, bool right = false, KeyModifiers modifiers = KeyModifiers.None)
        {
            Count();
            Move(p);
            Hold(modifiers, true);
            if (right) { Send(new RightMouseDown(p)); Send(new RightMouseUp(p)); }
            else { Send(new LeftMouseDown(p)); Send(new LeftMouseUp(p)); }
            Hold(modifiers, false);
            Layout();
        }

        private static void DoubleClick(Pixel p)
        {
            Count();
            Move(p);
            for (int i = 0; i < 2; i++) { Send(new LeftMouseDown(p)); Send(new LeftMouseUp(p)); }
            Layout();
        }

        private static void Drag(Pixel from, Pixel to)
        {
            Count();
            Move(from);
            Send(new LeftMouseDown(from));
            for (int i = 1; i <= 6; i++) Move(new Pixel(from.X + (to.X - from.X) * i / 6, from.Y + (to.Y - from.Y) * i / 6));
            Send(new LeftMouseUp(to));
            Layout();
        }

        private static void Hold(KeyModifiers m, bool down)
        {
            held = down ? held | m : held & ~m;
            foreach (var k in new[] { Tuple.Create(KeyModifiers.Control, AtlasPlot.Interactivity.Key.Control), Tuple.Create(KeyModifiers.Shift, AtlasPlot.Interactivity.Key.Shift), Tuple.Create(KeyModifiers.Alt, AtlasPlot.Interactivity.Key.Alt) })
                if ((m & k.Item1) != 0) Send(down ? (IUserAction)new KeyDown(k.Item2) : new KeyUp(k.Item2));
        }

        // a key as the window gets it: the designer's shortcuts first, as ProcessCmdKey does, else the control with the focus
        private static void Press(AtlasPlot.Interactivity.Key key, KeyModifiers modifiers = KeyModifiers.None)
        {
            Count();
            if (view.HandleShortcut(key, modifiers)) { Layout(); return; }
            System.Windows.Forms.TextBox box = Native;
            if (box != null)
            {
                if (modifiers == KeyModifiers.Control && key.Equals(AtlasPlot.Interactivity.Key.Character('A'))) box.SelectAll();
                else if (key.Equals(AtlasPlot.Interactivity.Key.Enter)) NativeKey(box, Keys.Enter);
                else if (key.Equals(AtlasPlot.Interactivity.Key.Escape)) NativeKey(box, Keys.Escape);
                else if (key.Equals(AtlasPlot.Interactivity.Key.Down)) NativeKey(box, Keys.Down);
                else if (key.Equals(AtlasPlot.Interactivity.Key.Up)) NativeKey(box, Keys.Up);
                else if (key.Name == "Tab") NativeKey(box, modifiers == KeyModifiers.Shift ? Keys.Tab | Keys.Shift : Keys.Tab);
                else if (key.Name == "Back") { if (box.SelectionLength == 0 && box.SelectionStart > 0) box.Select(box.SelectionStart - 1, 1); box.SelectedText = ""; }
                else Note("the key " + key.Name + " is not tried in a text box of Windows");
                Layout();
                return;
            }
            Hold(modifiers, true);
            Send(new KeyDown(key));
            Send(new KeyUp(key));
            Hold(modifiers, false);
            Layout();
        }

        private static void Type(string text)
        {
            object focus = figure.Input.KeyboardFocus;
            if (!view.IsTyping && Native == null) Note("typing \"" + text + "\" with the keyboard at " + (focus == null ? "nothing" : focus.GetType().Name) + ", not a field");
            foreach (char c in text)
            {
                Count();
                var key = AtlasPlot.Interactivity.Key.Character(c);
                KeyModifiers m = char.IsUpper(c) ? KeyModifiers.Shift : KeyModifiers.None;
                if (view.HandleShortcut(key, m)) { Note("the key '" + c + "' was taken by a shortcut while typing"); continue; }
                System.Windows.Forms.TextBox box = Native;
                if (box != null) { box.SelectedText = c.ToString(); continue; }
                Send(new KeyDown(key));
                Send(new TextInput(c.ToString()));
                Send(new KeyUp(key));
            }
            Layout();
        }

        private static T Field<T>(object o, string name) where T : class
        {
            FieldInfo f = o.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
            return f == null ? null : f.GetValue(o) as T;
        }

        private static DesignSession S { get { return view.Session; } }

        private static DesignNode Node(string field) { return S.Doc == null ? null : S.Doc.Find(field); }

        private static string TypeOf(DesignNode n) { return n.Type != null ? n.Type.Name : (n.TypeName ?? "").Split('.').Last(); }

        private static DesignNode Last(string type) { return S.Doc.Nodes.LastOrDefault(n => TypeOf(n) == type); }

        private static string Tree(DesignNode n)
        {
            if (n == null) return "";
            string own = n.Field + ":" + TypeOf(n);
            return n.Children.Count == 0 ? own : own + "(" + string.Join(" ", n.Children.Select(Tree)) + ")";
        }

        private static PixelRect On(DesignNode n) { Layout(); return n == null ? default(PixelRect) : view.Canvas.RectOf(n); }

        // a segment of a segmented control clicked (its items share its width)
        private static void Segment(SegmentedControl c, int index)
        {
            PixelRect r = c.LastRect;
            float w = r.Width / Math.Max(1, c.Items.Count);
            Click(new Pixel(r.Left + w * index + w / 2, (r.Top + r.Bottom) / 2));
        }

        // a control picked in the toolbox: its name typed in the search box, then a click on it; the next click places it
        private static bool Pick(string name)
        {
            var tabs = Field<SegmentedControl>(view, "leftTabs");
            if (tabs != null && tabs.SelectedIndex != 0) Segment(tabs, 0);
            var search = Field<TextBox>(view, "toolboxFilter");
            Click(Center(search.LastRect));
            Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
            Type(name);
            if (search.Text != name) Problem("the search box of the toolbox has \"" + search.Text + "\" after typing " + name);
            ViewItem item = view.Toolbox.Items.SelectMany(g => g.Items).FirstOrDefault(i => i.Text == name);
            if (item == null && view.Toolbox.Items.Count > 0)
            {
                item = view.Toolbox.Items.SelectMany(g => g.Items).FirstOrDefault();
                if (item != null) { Note("no " + name + " in the toolbox; \"" + name + "\" shows " + string.Join(", ", view.Toolbox.Items.SelectMany(g => g.Items).Select(i => i.Text)) + ": " + item.Text + " taken"); name = item.Text; }
            }
            if (item == null) { Problem("the toolbox has no " + name); return false; }
            PixelRect r = view.Toolbox.ItemRect(item);
            if (r.Width <= 0) { Problem(name + " is not in sight in the toolbox"); return false; }
            Click(Center(r));
            if (view.Canvas.ArmedTool == null || view.Canvas.ArmedTool.Name != name)
            {
                Problem("a click on " + name + " in the toolbox did not take it as the tool (" + (view.Canvas.ArmedTool != null ? view.Canvas.ArmedTool.Name : "none") + "; selected: " + (view.Toolbox.SelectedItem != null ? view.Toolbox.SelectedItem.Text : "none") + "): clicked again");
                Click(Center(view.Toolbox.ItemRect(item)));
            }
            return true;
        }

        // a control placed where the mouse clicks on the page
        private static DesignNode Place(string type, Pixel at, KeyModifiers modifiers = KeyModifiers.None)
        {
            var before = new HashSet<string>(S.Doc.Nodes.Select(n => n.Field));
            if (!Pick(type)) return null;
            Click(at, false, modifiers);
            DesignNode made = S.Doc.Nodes.FirstOrDefault(n => !before.Contains(n.Field));
            if (made == null) { Problem(type + " was not placed by the click at " + at.X.ToString("0") + "," + at.Y.ToString("0") + " (the tool armed: " + (view.Canvas.ArmedTool != null) + ")"); return null; }
            if (S.Selected != made) Problem(type + " placed as " + made.Field + " but the selection is " + (S.Selected != null ? S.Selected.Field : "none"));
            return made;
        }

        // the arrow of the tasks of the control selected clicked, then an item of its menu with the keyboard
        private static bool Task(string header)
        {
            PixelRect arrow = view.Canvas.TaskArrowRect();
            if (arrow.Width <= 0) { Problem("no arrow of tasks for " + (S.Selected != null ? S.Selected.Field : "nothing")); return false; }
            string before = S.Selected != null ? S.Selected.Field : "none";
            string expected = S.Selected != null ? string.Join(" | ", view.MenuOf(S.Selected, false).Select(i => i.Header ?? "-")) : "";
            PixelRect own = On(S.Selected);
            Click(Center(arrow));
            string after = S.Selected != null ? S.Selected.Field : "none";
            if (after != before) Problem("the click on the arrow of tasks of " + before + " selected " + after);
            ContextMenu opened = view.OpenMenu;
            string shown = opened != null ? string.Join(" | ", opened.Items.Select(i => i.Header ?? "-")) : "none";
            if (shown != expected) Note("the menu of " + before + " (" + own.Left.ToString("0") + "," + own.Top.ToString("0") + " " + own.Width.ToString("0") + "x" + own.Height.ToString("0") + ", arrow at " + arrow.Left.ToString("0") + "," + arrow.Top.ToString("0") + ") should be [" + expected + "], shows [" + shown + "]");
            return MenuItemByKeys(header);
        }

        private static bool MenuItemByKeys(string header)
        {
            ContextMenu menu = view.OpenMenu;
            if (menu == null || !menu.IsOpen) { Problem("no menu opened for \"" + header + "\""); return false; }
            int index = menu.Items.FindIndex(i => i.Header == header);
            if (index < 0) { Problem("the menu has no \"" + header + "\": " + string.Join(" | ", menu.Items.Where(i => i.Header != null).Select(i => i.Header))); menu.Close(); return false; }
            PixelRect at = menu.ItemRect(header);
            if (at.Width <= 0) { Problem("\"" + header + "\" is not in sight in the menu"); menu.Close(); return false; }
            Click(Center(at));
            if (menu.IsOpen)
            {
                Fallback("a click on \"" + header + "\" left the menu open: its item invoked");
                menu.Items[index].Invoke();
                menu.Close();
                Layout();
            }
            return true;
        }

        // a control selected by a click on its line in the outline (the page may have it under others)
        private static bool SelectInOutline(DesignNode n)
        {
            if (n == null) return false;
            string field = n.Field;
            // the outline is made again whenever the page is (an edit, or the poll drawing it sharp at another zoom): its
            // line is looked for again after each layout and before each click, by the name (the node may be new too)
            ViewItem found = Find(view.Outline.Items, field);
            if (found == null) { Problem(field + " is not in the outline"); return false; }
            Func<ViewItem> line = () =>
            {
                ViewItem again = Find(view.Outline.Items, field);
                if (again != null && !ReferenceEquals(again, found)) { Note("the outline was made again between finding " + field + " and clicking it"); found = again; }
                return again;
            };
            view.Outline.ScrollIntoView(found);
            Layout();
            ViewItem item = line();
            PixelRect r = item != null ? view.Outline.ItemRect(item) : default(PixelRect);
            if (r.Width <= 0 && item != null) { view.Outline.ScrollIntoView(item); Layout(); item = line(); r = item != null ? view.Outline.ItemRect(item) : default(PixelRect); }
            if (r.Width <= 0)
            {
                Shot("outline-" + field + ".png");
                // a person clicks it on the page as well: where the control itself is on top, not one inside it
                Note(field + ": its line in the outline not shown (" + (item == null ? "gone from the outline" : "the line there, its place empty") + "), clicked on the page where it is on top");
                DesignNode now = Node(field) ?? n;
                Pixel? spot = OwnSpot(now);
                if (spot == null) { Problem(field + " is not on top anywhere on the page"); return false; }
                Click(spot.Value);
                if (S.Selected == null || S.Selected.Field != field) { Problem("a click on " + field + " on the page selected " + (S.Selected != null ? S.Selected.Field : "nothing")); return false; }
                return true;
            }
            Click(Center(r));
            // a list that was open takes the click that closes it, as everywhere: the line clicked again
            if (S.Selected == null || S.Selected.Field != field)
            {
                Note("the first click on " + field + " in the outline closed what was open");
                Layout();
                item = line();
                if (item != null) Click(Center(view.Outline.ItemRect(item)));
            }
            if (S.Selected == null || S.Selected.Field != field) { Problem("a click on " + field + " in the outline did not select it (" + (S.Selected != null ? S.Selected.Field : "nothing") + ")"); return false; }
            return true;
        }

        // a pixel of the page where the control itself is the one under the mouse (not a control inside or above it)
        private static Pixel? OwnSpot(DesignNode n)
        {
            PixelRect r = On(n);
            if (r.Width <= 0 || r.Height <= 0) return null;
            for (int y = 0; y < 12; y++)
                for (int x = 0; x < 12; x++)
                {
                    var p = new Pixel(r.Left + 2 + (r.Width - 4) * x / 11f, r.Top + 2 + (r.Height - 4) * y / 11f);
                    DesignNode at = view.Canvas.NodeAt(p);
                    if (at != null && at.Field == n.Field) return p;
                }
            return null;
        }

        // a control moved into another panel as a person does without dragging: selected, Ctrl+X, the panel selected, Ctrl+V
        // (a drag in the outline is a drag of Windows, which a test cannot drive)
        private static bool DragInOutline(DesignNode n, DesignNode into)
        {
            if (!SelectInOutline(Node(n.Field))) return false;
            ToPage();
            Press(AtlasPlot.Interactivity.Key.Character('X'), KeyModifiers.Control);
            if (Node(n.Field) != null) { Problem("Ctrl+X did not cut " + n.Field); return false; }
            if (!SelectInOutline(Node(into.Field))) return false;
            ToPage();
            Press(AtlasPlot.Interactivity.Key.Character('V'), KeyModifiers.Control);
            DesignNode now = Node(n.Field) ?? S.Selected;
            if (now == null || now.Parent == null || now.Parent.Field != into.Field) { Problem("Ctrl+X and Ctrl+V on " + into.Field + " left it in " + (now != null && now.Parent != null ? now.Parent.Field : "?")); return false; }
            if (now.Field != n.Field) Note("pasted as " + now.Field + " (was " + n.Field + ")");
            int at = Node(into.Field).Children.IndexOf(now);
            Note(now.Field + " is child " + at + " of " + into.Field + " (" + Node(into.Field).Children.Count + ")");
            return true;
        }

        private static ViewItem Find(IEnumerable<ViewItem> items, DesignNode n) { return Find(items, n.Field); }

        private static ViewItem Find(IEnumerable<ViewItem> items, string field)
        {
            foreach (ViewItem i in items)
            {
                var d = i.Tag as DesignNode;
                if (d != null && d.Field == field) return i;
                ViewItem inner = Find(i.Items, field);
                if (inner != null) return inner;
            }
            return null;
        }

        // the name of the control selected: Shift+F2, the name typed, Enter
        // a value the panel keeps (Grid.Column, DockPanel.Dock): its row among those of the panel, in the inspector
        private static bool PanelValue(string name, string value)
        {
            Click(Center(Field<TextBox>(view.Inspector, "search").LastRect));
            Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
            Press(AtlasPlot.Interactivity.Key.Back);
            var row = view.Inspector.Extras.FirstOrDefault(x => x.Name == name);
            if (row == null) { Problem("the inspector has no " + name + " for " + S.Selected.Field + " (rows of its panel: " + string.Join(", ", view.Inspector.Extras.Select(x => x.Name)) + ")"); return false; }
            FigureElement editor = row.Editor;
            if (editor == null || editor.LastRect.Width <= 0) { Problem(name + " of the panel is not in sight in the inspector"); return false; }
            Click(Center(editor.LastRect));
            var box = editor as ComboBox;
            if (box != null)
            {
                int at = box.Items.IndexOf(value);
                for (int i = 0; i <= box.Items.Count && box.SelectedIndex != at; i++) Press(box.SelectedIndex < at ? AtlasPlot.Interactivity.Key.Down : AtlasPlot.Interactivity.Key.Up);
                Press(AtlasPlot.Interactivity.Key.Enter);
            }
            else
            {
                Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                Type(value);
                Press(AtlasPlot.Interactivity.Key.Enter);
            }
            DesignNode now = Node(S.Selected.Field);
            string code = now != null ? now.GetAttached(name) : null;
            if (code == null || !code.EndsWith(value, StringComparison.Ordinal)) { Problem(name + " typed as " + value + " in the row of the panel did not stay (" + (code ?? "not set") + ")"); return false; }
            return true;
        }

        // F2 and the shortcuts of the page work only with the keyboard on the page: a field that still has it is noted, and
        // the control is clicked on the page, as a person would
        private static void ToPage()
        {
            if (!view.IsTyping || S.Selected == null) return;
            Note("F2 pressed while " + figure.Input.KeyboardFocus.GetType().Name + " has the keyboard");
        }

        private static void Rename(string name)
        {
            ToPage();
            Press(new AtlasPlot.Interactivity.Key("F2"), KeyModifiers.Shift);
            Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
            Type(name);
            var nameBox = Field<TextBox>(view, "nameBox");
            string typed = nameBox != null ? nameBox.Text : "?";
            Press(AtlasPlot.Interactivity.Key.Enter);
            if (Node(name) == null) Problem("Shift+F2 did not rename it " + name + " (now " + (S.Selected != null ? S.Selected.Field : "none") + "; the box of the name had \"" + typed + "\"; says: " + Said() + ")");
        }

        // the text of the control selected: F2, typed on the page, Enter
        private static void Text(string text)
        {
            ToPage();
            Press(new AtlasPlot.Interactivity.Key("F2"));
            if (!view.IsTyping) { Problem("F2 did not open the text of " + S.Selected.Field); return; }
            Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
            Type(text);
            Press(AtlasPlot.Interactivity.Key.Enter);
        }

        // the events of a control by the mouse: its lightning clicked (the name and the bar of the inspector stay in sight, the
        // row Click shown), then the wrench (the properties again)
        private static void EventsByMouse(DesignNode b)
        {
            if (b == null) { Problem("no control for the events"); return; }
            SelectInOutline(b);
            Layout();
            Click(Center(view.Inspector.EventsButton.LastRect));
            Layout();
            if (!view.Inspector.ShowsEvents) { Problem("a click on the lightning did not show the events"); return; }
            if (!view.InspectorInSight) Problem("a click on the lightning hid the name of the control or the bar of the inspector");
            DesignEvent handler = Node(b.Field).Events.FirstOrDefault(e => e.Name == "Click");
            if (view.Inspector.EventRowRect("Click").Height <= 0) Problem("the events shown have no row Click in sight");
            else Note("the row Click: " + (handler != null ? handler.Handler : "no handler"));
            Click(Center(view.Inspector.PropertiesButton.LastRect));
            Layout();
            if (view.Inspector.ShowsEvents || !view.InspectorInSight) Problem("a click on the wrench did not bring the properties back in sight");
            else Note("the properties again, the name " + view.NameBox.Text);
        }

        // a property of the control selected typed in its cell of the inspector: found with the search box, its cell
        // clicked, the text typed, Enter
        private static bool Property(string name, string value)
        {
            if (view.Inspector.ShowsEvents)
            {
                Click(Center(view.Inspector.PropertiesButton.LastRect));   // the wrench
                if (view.Inspector.ShowsEvents) { Problem("a click on the wrench did not bring the properties back"); Count(); view.ShowPage(false); }
            }
            Click(Center(Field<TextBox>(view.Inspector, "search").LastRect));
            Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
            Type(name);
            PropertyDescription p = view.Inspector.Properties.FirstOrDefault(x => x.Name == name);
            if (p == null) return PanelValue(name, value);
            PixelRect row = view.Inspector.RowRect(p);
            if (row.Height <= 0) { Problem(name + " is not in sight in the inspector"); return false; }
            FigureElement editor = view.Inspector.Editor(p);
            Click(new Pixel(row.Right - 30, (row.Top + row.Bottom) / 2));
            if (editor is ComboBox)
            {
                var box = (ComboBox)editor;
                int at = box.Items.IndexOf(value);
                for (int i = 0; i <= box.Items.Count && box.SelectedIndex != at; i++) Press(box.SelectedIndex < at ? AtlasPlot.Interactivity.Key.Down : AtlasPlot.Interactivity.Key.Up);
                Press(AtlasPlot.Interactivity.Key.Enter);
                if (at >= 0 && box.SelectedIndex != at)
                {
                    Fallback(name + ": the list of its cell did not follow Down and Up (" + (box.IsDropDownOpen ? "open" : "closed") + "): chosen by the code (" + value + ")");
                    box.SelectedIndex = at;
                }
            }
            else
            {
                Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                Type(value);
                Press(AtlasPlot.Interactivity.Key.Enter);
            }
            DesignNode now = S.Selected != null ? Node(S.Selected.Field) ?? S.Selected : null;
            string code = now != null ? (now.Get(name) ?? now.GetAttached(name)) : null;
            if (code == null || code.Replace("\"", "").Replace("f", "").IndexOf(value.Split(' ')[0], StringComparison.OrdinalIgnoreCase) < 0)
                Problem(name + " typed as " + value + " in the inspector did not stay (" + (code ?? "not set") + ")");
            Click(Center(Field<TextBox>(view.Inspector, "search").LastRect));
            Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
            Press(AtlasPlot.Interactivity.Key.Back);
            return true;
        }

        #endregion

        #region The notes

        private static string current;
        private static int stepNumber;
        private static Stopwatch stepWatch;

        private static void Step(string name, Action act)
        {
            current = name;
            stepActions = 0;
            File.WriteAllLines(reportPath, Lines.Concat(new[] { "RUNNING " + name }));
            int p0 = problems, f0 = fallbacks;
            stepWatch = Stopwatch.StartNew();
            try { act(); }
            catch (Exception e) { Problem("it threw " + e.GetType().Name + ": " + e.Message); }
            try
            {
                stepNumber++;
                Shot("step-" + stepNumber.ToString("00") + ".png");
                if (S.Doc != null) Note("tree: " + Tree(S.Doc.Root));
            }
            catch (Exception) { }
            Lines.Add((problems > p0 ? "PROBLEM " : fallbacks > f0 ? "HELPED  " : "OK      ") + name + "   (" + stepActions + " actions, " + stepWatch.Elapsed.TotalSeconds.ToString("0.0") + " s)");
            foreach (string n in pending) Lines.Add("        " + n);
            pending.Clear();
        }

        private static readonly List<string> pending = new List<string>();

        private static void Problem(string text) { problems++; pending.Add("- " + text); }

        private static void Fallback(string text) { fallbacks++; pending.Add("~ " + text); }

        private static void Note(string text) { pending.Add("· " + text); File.AppendAllText(reportPath, "        · " + text + Environment.NewLine); }

        #endregion

        private static void Scenario(string project)
        {
            DesignNode root = null, titleBar = null, ribbon = null, content = null, nav = null, tabs = null, form1 = null, status = null;

            Step("open the project (File > Open a project asks with the dialog of Windows: done by the code)", () =>
            {
                Note("Open a project asks for the .csproj with the dialog of Windows, as any program does: done by the code");
                view.OpenProject(project);
                Layout();
            });

            Step("a new view: Ctrl+N, its name typed, its template chosen, Enter", () =>
            {
                Press(AtlasPlot.Interactivity.Key.Character('N'), KeyModifiers.Control);
                Dialog asked = figure.Elements.OfType<Dialog>().LastOrDefault();
                Note("after the click: " + (asked != null ? "a dialog \"" + asked.Title + "\"" : "no dialog") + "; says: " + Said());
                if (asked != null && !view.IsTyping)
                {
                    Problem("the dialog of the name opens without the keyboard in its box: the box clicked");
                    var box = Find<TextBox>(asked);
                    if (box != null) Click(Center(box.LastRect));
                }
                Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                Type("StationView");
                ComboBox templates = asked != null ? Find<ComboBox>(asked) : null;
                if (templates == null) Problem("the dialog offers no template");
                else Note("templates offered: " + string.Join(", ", templates.Items) + " (" + templates.SelectedItem + " chosen)");
                Press(AtlasPlot.Interactivity.Key.Enter);
                if (asked != null && asked.IsOpen) { Problem("Enter in the box of the dialog of the name does not press OK: OK clicked"); ClickDialogButton(asked, "OK"); }
                Application.DoEvents();
                if (S.Doc == null || S.Doc.ClassName != "StationView")
                {
                    Problem("the view StationView is not open (" + (S.Doc == null ? "none" : S.Doc.ClassName) + "); says: " + Said());
                    MethodInfo target = typeof(DesignerView).GetMethod("TargetFolder", BindingFlags.Instance | BindingFlags.NonPublic);
                    object folder = target != null ? target.Invoke(view, null) : null;
                    if (folder != null) { Fallback("made by NewViewIn"); view.NewViewIn((ProjectNode)folder, "StationView"); Application.DoEvents(); Layout(); }
                }
                else Note("made from the template " + view.NewViewTemplate);
                root = S.Doc != null ? S.Doc.Root : null;
                var tree = Field<AtlasPlot.Controls.TreeView>(view, "projectTree");
                Func<IEnumerable<ViewItem>, IEnumerable<string>> all = null;
                all = items => items.SelectMany(i => new[] { i.Text }.Concat(all(i.Items)));
                if (tree != null && !all(tree.Items).Any(t => t == "StationView.cs")) Problem("the project tree does not show StationView.cs after New view");
                Shot("use-01-new.png");
            });
            if (S.Doc == null || S.Doc.ClassName != "StationView") return;

            Step("the page larger: the tab Page of the ribbon, 1280 and 800 typed in its Width and Height", () =>
            {
                var rib = Field<Ribbon>(view, "ribbon");
                RibbonTab page = rib.Tabs.First(t => t.Header == "Page"), home = rib.Tabs.First(t => t.Header == "Home");
                Click(Center(rib.PartRect(page)));
                foreach (var pair in new[] { Tuple.Create("widthBox", 1280), Tuple.Create("heightBox", 800) })
                {
                    var box = Field<NumericUpDown>(view, pair.Item1);
                    if (box.LastRect.Width <= 0) { Problem(pair.Item1 + " is not in sight on the tab Page"); continue; }
                    Click(Center(box.LastRect));
                    Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                    Type(pair.Item2.ToString());
                    Press(AtlasPlot.Interactivity.Key.Enter);
                }
                if (S.Doc.DesignWidth != 1280 || S.Doc.DesignHeight != 800) Problem("the page is " + S.Doc.DesignWidth + " x " + S.Doc.DesignHeight + " after typing 1280 x 800");
                Note("the inspector of the view also has Width and Height, which are not the size of the page");
                Click(Center(rib.PartRect(home)));
            });

            Step("a title bar: the root selected, its arrow of tasks, Add title bar", () =>
            {
                root = S.Doc.Root;
                if (!SelectInOutline(root)) return;
                Task("Add title bar");
                titleBar = Last("TitleBar");
                if (titleBar == null) Problem("no title bar");
                content = root;
            });

            Step("a ribbon under it: picked in the toolbox, a click just inside the top edge of the grid under the bar", () =>
            {
                PixelRect page = On(S.Doc.View), fill = On(Node(content.Field));
                ribbon = Place("Ribbon", new Pixel((page.Left + page.Right) / 2, fill.Top + 3));
                if (ribbon == null) return;
                DockedAs(ribbon, "Top");
            });

            Step("its tabs and groups: the arrow of tasks of the ribbon, of its tab, of its group", () =>
            {
                if (ribbon == null) { Problem("no ribbon"); return; }
                SelectInOutline(Node(ribbon.Field));
                DesignNode sel = S.Selected;
                Note("selected before the arrow: " + (sel != null ? sel.Field + " " + TypeOf(sel) + " accepts " + (sel.Info != null ? sel.Info.Accepts : "?") + " in " + (sel.Parent != null ? sel.Parent.Field : "-") : "none"));
                // what a task adds is selected (F2 names it at once): its owner is selected again for the next one
                Task("Add tab");
                Note("after Add tab, " + (S.Selected != null ? S.Selected.Field : "nothing") + " is selected");
                SelectInOutline(Node(ribbon.Field));
                Task("Add tab");
                DesignNode tab = Last("RibbonTab");
                if (tab == null) { Problem("no tab"); return; }
                SelectInOutline(tab);
                Task("Add group");
                DesignNode group = Last("RibbonGroup");
                if (group == null) { Problem("no group"); return; }
                foreach (string task in new[] { "Add large button", "Add large button", "Add medium button", "Add small button" })
                {
                    SelectInOutline(Node(group.Field));
                    Task(task);
                }
                Note("the ribbon has " + S.Doc.Nodes.Count(n => (n.TypeName ?? "").Contains("RibbonButton")) + " buttons, " + S.Doc.Nodes.Count(n => (n.TypeName ?? "").EndsWith("RibbonTab", StringComparison.Ordinal)) + " tabs");
                Shot("use-02-ribbon.png");
            });

            Step("a status bar: placed just inside the bottom edge of the grid, docked at the bottom", () =>
            {
                PixelRect page = On(S.Doc.View);
                PixelRect fill = On(Node(content.Field));
                status = Place("StatusBar", new Pixel(page.Left + 60, fill.Bottom - 3));
                if (status == null) return;
                DockedAs(status, "Bottom");
                Rename("statusBar");
            });

            Step("the grid of the content: three columns typed in its ColumnDefinitions", () =>
            {
                content = Node(content.Field);
                if (!SelectInOutline(content)) return;
                if ((content.TypeName ?? "").EndsWith("Grid", StringComparison.Ordinal))
                {
                    Property("ColumnDefinitions", "240,*,300");
                    Property("ColumnSpacing", "8");
                }
                else Problem("the content is a " + content.TypeName + ", not a grid");
                Rename("body");
                content = Node("body") ?? content;
            });

            Step("the left: a tree of the stations placed in the first column", () =>
            {
                PixelRect body = On(content);
                nav = Place("TreeView", new Pixel(body.Left + 60, body.Top + 80));
                if (nav == null) return;
                if (nav.Parent == null || nav.Parent.Field != content.Field) Note("the tree went into " + (nav.Parent != null ? nav.Parent.Field : "?"));
                Rename("stations");
                if (!Task("Edit items…")) return;
                Dialog d = figure.Elements.OfType<Dialog>().LastOrDefault();
                if (d == null) { Problem("Edit items opened no dialog"); return; }
                Note("Edit items opened \"" + d.Title + "\"");
                foreach (string line in new[] { "North", "  Wind", "  Rain", "South", "  Wind", "East" })
                {
                    Type(line);
                    Press(AtlasPlot.Interactivity.Key.Enter);
                }
                if (!d.IsOpen) { Problem("Enter in the box of rows closed the dialog"); return; }
                if (!ClickDialogButton(d, "OK")) Problem("no OK in the editor of rows");
                DesignNode tree = Node("stations");
                ItemsDescription rows = S.Selected != null && S.Selected.Field == "stations" ? S.Last.Items : null;
                if (rows == null || rows.Texts.Length != 6 || rows.Depths == null || !rows.Depths.SequenceEqual(new[] { 0, 1, 1, 0, 1, 0 }))
                    Problem("the tree has " + (rows != null ? string.Join("|", rows.Texts.Select((t, i) => (rows.Depths != null ? rows.Depths[i] : -1) + t)) : "no rows") + " after typing six");
            });

            Step("the center: a TabControl in the second column, a plot on its first page, a grid of data on its second", () =>
            {
                PixelRect body = On(content);
                tabs = Place("TabControl", new Pixel((body.Left + body.Right) / 2, body.Top + 80));
                if (tabs == null) return;
                Rename("views");
                tabs = Node("views");
                if (tabs == null) return;
                if (Grid(tabs) != 1) Problem("the tabs landed in column " + Grid(tabs));
                Note("it came with " + tabs.Children.Count + " pages");
                SelectInOutline(tabs);
                Task("Add tab");
                tabs = Node("views");
                if (tabs.Children.Count < 3) Problem("Add tab added no page (" + tabs.Children.Count + ")");
                DesignNode first = Node(tabs.Children[0].Field), second = tabs.Children.Count > 1 ? Node(tabs.Children[1].Field) : null;
                // the first page, clicked on its tab, gets a plot; the second, clicked on its tab, a grid of data
                foreach (var pair in new[] { Tuple.Create(first, "Plot"), Tuple.Create(second, "DataGrid") })
                {
                    if (pair.Item1 == null) continue;
                    PixelRect tabRect = On(pair.Item1);
                    if (tabRect.Width <= 0) { Problem("the page " + pair.Item1.Field + " is not on the page"); continue; }
                    // a page not shown is drawn as its tab: a click on it shows it
                    Click(new Pixel(tabRect.Left + 6, tabRect.Top + 6));
                    if (S.Selected == null || S.Selected.Field != pair.Item1.Field) Problem("a click on the tab of " + pair.Item1.Field + " selected " + (S.Selected != null ? S.Selected.Field : "nothing"));
                    PixelRect shown = On(Node(pair.Item1.Field));
                    NodeInfo pi = S.Last.Node(pair.Item1.Field);
                    Note(pair.Item1.Field + " after the click: " + (pi != null ? (pi.Shown ? "shown " : "hidden ") + (pi.Right - pi.Left).ToString("0") + "x" + (pi.Bottom - pi.Top).ToString("0") : "no info") + "; a drop at its middle goes " + (view.Canvas.Describe(view.Canvas.DropAt(Center(shown), null, "Element")) ?? "nowhere") + "; under it: " + (view.Canvas.NodeAt(Center(shown)) != null ? view.Canvas.NodeAt(Center(shown)).Field : "none"));
                    DesignNode put = Place(pair.Item2, Center(shown));
                    if (put != null && (put.Parent == null || put.Parent.Field != pair.Item1.Field)) Problem(pair.Item2 + " went into " + (put.Parent != null ? put.Parent.Field : "?") + ", not into " + pair.Item1.Field);
                }
                Shot("use-03-center.png");
            });

            Step("the right: a form of fields placed one under the other (Ctrl+click keeps the tool)", () =>
            {
                PixelRect body = On(content);
                NodeInfo bi = Node(content.Field).Info;
                if (bi != null && bi.GridColumns != null) Note("the columns of body, on the view: " + string.Join(" ", bi.GridColumns.Select(c => c.ToString("0"))) + "; the page " + On(content).Left.ToString("0") + ".." + On(content).Right.ToString("0") + " on the canvas");
                form1 = Place("StackPanel", new Pixel(body.Right - 40, body.Top + 60));
                if (form1 == null) return;
                Rename("details");
                form1 = Node("details");
                if (Grid(form1) != 2) { Note("the form landed in column " + Grid(form1)); Property("Column", "2"); }
                string[] types = { "TextBlock", "TextBox", "TextBlock", "ComboBox", "CheckBox", "Slider", "NumericUpDown", "Button" };
                foreach (string t in types)
                {
                    PixelRect inside = On(Node("details"));
                    DesignNode n = Place(t, new Pixel((inside.Left + inside.Right) / 2, inside.Bottom - 4));
                    if (n != null && (n.Parent == null || n.Parent.Field != "details")) Note(t + " went into " + (n.Parent != null ? n.Parent.Field : "?") + ", not into the form");
                }
                Note("the form has " + (Node("details") != null ? Node("details").Children.Count : 0) + " fields");
            });

            Step("the texts of the form: each selected on the page, F2, typed", () =>
            {
                DesignNode f = Node("details");
                if (f == null) return;
                string[] texts = { "Station name", null, "Sensor", null, "Alarms on", null, null, "Apply" };
                for (int i = 0; i < f.Children.Count && i < texts.Length; i++)
                {
                    if (texts[i] == null) continue;
                    DesignNode n = Node(f.Children[i].Field);
                    Click(Center(On(n)));
                    if (S.Selected == null || S.Selected.Field != n.Field) { Problem("a click on " + n.Field + " on the page selected " + (S.Selected != null ? S.Selected.Field : "nothing")); SelectInOutline(n); }
                    Text(texts[i]);
                }
                Shot("use-04-form.png");
            });

            Step("arrange: Ctrl+A in the form, the same width; a field moved with the arrows", () =>
            {
                DesignNode f = Node("details");
                if (f == null || f.Children.Count == 0) return;
                SelectInOutline(Node(f.Children[1].Field));
                string order = string.Join(",", Node("details").Children.Select(c => c.Field));
                Press(AtlasPlot.Interactivity.Key.Down, KeyModifiers.Alt);
                string moved = string.Join(",", Node("details").Children.Select(c => c.Field));
                if (moved == order) Problem("Alt+Down did not move the field down in its StackPanel");
                Press(AtlasPlot.Interactivity.Key.Up, KeyModifiers.Alt);
            });

            Step("the events: the button of the form, Events in its tasks, Click", () =>
            {
                DesignNode b = Last("Button");
                if (b == null) return;
                SelectInOutline(b);
                PixelRect arrow = view.Canvas.TaskArrowRect();
                Click(Center(arrow));
                ContextMenu menu = view.OpenMenu;
                MenuItem events = menu != null ? menu.Items.FirstOrDefault(i => i.Header == "Events") : null;
                if (events == null) { Problem("no Events in the tasks"); if (menu != null) menu.Close(); return; }
                Move(Center(menu.ItemRect("Events")));
                Layout();
                PixelRect clickRect = menu.ItemRect("Click");
                if (clickRect.Width > 0) Click(Center(clickRect));
                else
                {
                    Fallback("the submenu Events did not open under the mouse: its Click invoked");
                    MenuItem click = events.Items.FirstOrDefault(i => i.Header == "Click");
                    menu.Close();
                    if (click != null) click.Invoke();
                }
                Note("the code-behind has a handler: " + (Node(b.Field) != null && Node(b.Field).Events.Any(e => e.Name == "Click")));
            });

            Step("the events in the inspector: a click on its lightning, the handler of Click seen, a click on the wrench", () => EventsByMouse(Last("Button")));

            Step("the palette: Ctrl+Shift+P, \"layout lines\", Enter", () =>
            {
                Press(AtlasPlot.Interactivity.Key.Character('P'), KeyModifiers.Control | KeyModifiers.Shift);
                if (view.Palette == null) { Problem("no palette"); return; }
                Type("layout lines");
                Press(AtlasPlot.Interactivity.Key.Enter);
            });

            Step("undo and redo: Ctrl+Z five times, Ctrl+Y five times, the same view", () =>
            {
                string before = DesignerFile.Write(S.Doc);
                for (int i = 0; i < 5; i++) Press(AtlasPlot.Interactivity.Key.Character('Z'), KeyModifiers.Control);
                for (int i = 0; i < 5; i++) Press(AtlasPlot.Interactivity.Key.Character('Y'), KeyModifiers.Control);
                if (DesignerFile.Write(S.Doc) != before) Problem("after five undos and five redos the view is not the same");
            });

            Step("save: Ctrl+S", () =>
            {
                Press(AtlasPlot.Interactivity.Key.Character('S'), KeyModifiers.Control);
                if (S.IsDirty) Problem("still not saved");
                Note(S.Doc.Nodes.Count() + " controls in the view; " + S.FindProblems().Count + " problems found by the designer");
                foreach (var pr in S.FindProblems().Take(6)) Note("problem: " + pr.Text);
                Shot("use-05-done.png");
            });

            Step("try: F5", () =>
            {
                Press(new AtlasPlot.Interactivity.Key("F5"));
                Application.DoEvents();
                if (S.Host.RunWindows == 0) Problem("no window: " + S.Status);
                else { Note(S.Status); S.Host.SaveRunWindow(Path.Combine(shots, "use-06-run.png")); }
            });
        }

        // a button of the row at the bottom of a dialog clicked where it is drawn
        private static bool ClickDialogButton(Dialog d, string label)
        {
            int i = d.Buttons.IndexOf(label);
            MethodInfo rect = typeof(Dialog).GetMethod("ButtonRect", BindingFlags.Instance | BindingFlags.NonPublic);
            if (i < 0 || rect == null) return false;
            var r = (SkiaSharp.SKRect)rect.Invoke(d, new object[] { d.LastRect, i });
            Click(new Pixel(r.MidX, r.MidY));
            return !d.IsOpen;
        }

        private static T Find<T>(FigureElement e) where T : FigureElement
        {
            if (e is T) return (T)e;
            foreach (string prop in new[] { "Content", "Child" })
            {
                PropertyInfo p = e.GetType().GetProperty(prop);
                var inner = p != null ? p.GetValue(e, null) as FigureElement : null;
                if (inner != null) { T f = Find<T>(inner); if (f != null) return f; }
            }
            PropertyInfo c = e.GetType().GetProperty("Children");
            var list = c != null ? c.GetValue(e, null) as System.Collections.IEnumerable : null;
            if (list != null) foreach (object o in list) { var fe = o as FigureElement; T f = fe != null ? Find<T>(fe) : null; if (f != null) return f; }
            return null;
        }

        private static string Said()
        {
            FieldInfo f = typeof(DesignerView).GetField("said", BindingFlags.Instance | BindingFlags.NonPublic);
            return f != null ? (f.GetValue(view) as string ?? "") : "?";
        }

        // a control put into the DockPanel of the view, docked to an edge, before the control that fills the rest
        private static void DockedAs(DesignNode n, string side)
        {
            DesignNode now = Node(n.Field);
            if (now == null) return;
            string dock = now.GetAttached("Dock");
            if (now.Parent != S.Doc.Root) Problem(n.Field + " went into " + (now.Parent != null ? now.Parent.Field : "?") + ", not into the DockPanel " + S.Doc.Root.Field);
            else if (dock != "Dock." + side) Problem(n.Field + " is docked " + (dock ?? "nowhere") + ", not " + side);
            else if (S.Doc.Root.Children.Last() == now) Problem(n.Field + " is the last of " + S.Doc.Root.Field + ": it fills the rest");
            else Note(n.Field + " docked " + side + ", child " + S.Doc.Root.Children.IndexOf(now) + " of " + S.Doc.Root.Children.Count);
        }

        private static int Grid(DesignNode n)
        {
            n = n == null ? null : Node(n.Field);
            if (n == null) return -1;
            string v = n.GetAttached("Column");
            int c;
            return v != null && int.TryParse(v, out c) ? c : 0;
        }

        private static AtlasPlot.Controls.Button FindButton(FigureElement e, string text)
        {
            var b = e as AtlasPlot.Controls.Button;
            if (b != null && (b.Content as string) == text) return b;
            foreach (string prop in new[] { "Children", "Buttons" })
            {
                PropertyInfo p = e.GetType().GetProperty(prop);
                var list = p != null ? p.GetValue(e, null) as System.Collections.IEnumerable : null;
                if (list == null) continue;
                foreach (object o in list)
                {
                    var found = o is FigureElement ? FindButton((FigureElement)o, text) : null;
                    if (found != null) return found;
                }
            }
            foreach (string prop in new[] { "Content", "Child" })
            {
                PropertyInfo p = e.GetType().GetProperty(prop);
                var inner = p != null ? p.GetValue(e, null) as FigureElement : null;
                if (inner != null) { var found = FindButton(inner, text); if (found != null) return found; }
            }
            return null;
        }

        #region A tour of the controls

        // the middle of a cell of a grid, on the canvas
        private static Pixel CellMiddle(DesignNode grid, int row, int column)
        {
            NodeInfo i = Node(grid.Field).Info;
            if (i == null || i.GridColumns == null || i.GridRows == null || i.GridColumns.Length < 2 * column + 2 || i.GridRows.Length < 2 * row + 2) { Problem("no cell " + row + "," + column + " in " + grid.Field); return Center(On(grid)); }
            PixelRect cell = view.Canvas.ToCanvas(new PixelRect(i.GridColumns[2 * column], i.GridColumns[2 * column + 1], i.GridRows[2 * row + 1], i.GridRows[2 * row]));
            return Center(cell);
        }

        // what a person finds out about a control just placed: where it went, F2, its tasks, how many properties
        private static void LookAt(DesignNode n, string expectedParent)
        {
            n = Node(n.Field);
            if (n == null) return;
            if (!SelectInOutline(n)) return;
            string parent = n.Parent != null ? n.Parent.Field : "?";
            Press(new AtlasPlot.Interactivity.Key("F2"));
            bool text = view.Canvas.TextEditNode != null;
            if (text)
            {
                // typed and kept: what a person sees
                Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                Type("Tour " + TypeOf(n));
                Press(AtlasPlot.Interactivity.Key.Enter);
                string caption = S.CaptionOf(Node(n.Field));
                string code = caption != null ? Node(n.Field).Get(caption) : null;
                if (code == null || code.IndexOf("Tour", StringComparison.Ordinal) < 0) Problem("F2 on " + n.Field + " opened its text, but what was typed did not stay (" + caption + " = " + (code ?? "nothing") + ")");
            }
            else if (view.IsTyping) Note("F2 on " + n.Field + ": no text, its name to type (Shift+F2 does that)");
            SelectInOutline(Node(n.Field));
            string tasks = "";
            PixelRect arrow = view.Canvas.TaskArrowRect();
            if (arrow.Width > 0)
            {
                Click(Center(arrow));
                ContextMenu menu = view.OpenMenu;
                if (menu != null) { tasks = string.Join(", ", menu.Items.Where(i => i.Header != null && !i.IsSeparator && !i.Header.StartsWith("Select ", StringComparison.Ordinal) && i.Header != "Lock" && i.Header != "Delete").Select(i => i.Header)); menu.Close(); Layout(); }
            }
            int properties = view.Inspector.Properties != null ? view.Inspector.Properties.Count() : 0;
            Note(TypeOf(n) + " " + n.Field + ": in " + parent + (expectedParent != null && parent != expectedParent ? " (meant for " + expectedParent + ")" : "") + " | F2 " + (text ? "edits its text" : "nothing to edit") + " | tasks: " + (tasks.Length > 0 ? tasks : "-") + " | " + properties + " properties");
            if (expectedParent != null && parent != expectedParent) Problem(TypeOf(n) + " dropped into " + expectedParent + " went into " + parent);
            foreach (string pr in Node(n.Field).Problems) Note("  its problem: " + pr);
        }

        // controls dropped one after the other into a container, near its bottom edge inside (after what it holds)
        private static void Fill(DesignNode container, params string[] types)
        {
            foreach (string t in types)
            {
                PixelRect r = On(Node(container.Field));
                if (r.Width <= 0) { Problem(container.Field + " is not on the page"); return; }
                DesignNode made = Place(t, new Pixel((r.Left + r.Right) / 2, r.Bottom - Math.Min(12, r.Height / 4)));
                if (made != null) LookAt(made, container.Field);
            }
        }

        private static void Tour(string project)
        {
            DesignNode root = null;
            Step("open the project and make a view TourView (Ctrl+N, Enter)", () =>
            {
                view.OpenProject(project);
                Layout();
                Press(AtlasPlot.Interactivity.Key.Character('N'), KeyModifiers.Control);
                Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                Type("TourView");
                Press(AtlasPlot.Interactivity.Key.Enter);
                if (S.Doc == null || S.Doc.ClassName != "TourView") { Problem("no TourView open"); return; }
                var rib = Field<Ribbon>(view, "ribbon");
                Click(Center(rib.PartRect(rib.Tabs.First(t => t.Header == "Page"))));
                foreach (var pair in new[] { Tuple.Create("widthBox", "1400"), Tuple.Create("heightBox", "860") })
                {
                    var box = Field<NumericUpDown>(view, pair.Item1);
                    Click(Center(box.LastRect));
                    Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                    Type(pair.Item2);
                    Press(AtlasPlot.Interactivity.Key.Enter);
                }
                Click(Center(rib.PartRect(rib.Tabs.First(t => t.Header == "Home"))));
                root = S.Doc.Root;
            });
            if (root == null) return;

            Step("the grid: three columns and two rows typed in the inspector", () =>
            {
                SelectInOutline(Node(root.Field));
                Property("ColumnDefinitions", "*,*,*");
                Property("RowDefinitions", "*,*");
                Property("ColumnSpacing", "10");
                Property("RowSpacing", "10");
                Property("Margin", "10");
            });

            var containers = new List<Tuple<string, int, int, string[]>>
            {
                Tuple.Create("GroupBox", 0, 0, new[] { "Button", "ToggleSwitch", "CheckBox", "RadioButton", "Slider", "NumericUpDown" }),
                Tuple.Create("Expander", 0, 1, new[] { "ComboBox", "AutoCompleteBox", "CalendarDatePicker", "ColorPicker" }),
                Tuple.Create("ScrollViewer", 0, 2, new[] { "TextBox", "TextArea", "ProgressBar", "Knob", "Gauge" }),
                Tuple.Create("Border", 1, 0, new[] { "Axes2D" }),
                Tuple.Create("StackPanel", 1, 2, new[] { "SegmentedControl", "ChipGroup", "RangeSlider", "ColorRangeBar", "ListBox" }),
            };
            foreach (var c in containers)
            {
                var spec = c;
                Step("a " + spec.Item1 + " in the cell " + spec.Item2 + "," + spec.Item3 + ", then " + string.Join(", ", spec.Item4) + " dropped into it", () =>
                {
                    DesignNode box = Place(spec.Item1, CellMiddle(root, spec.Item2, spec.Item3));
                    if (box == null) return;
                    LookAt(box, root.Field);
                    if (Grid(box) != spec.Item3) Problem(spec.Item1 + " landed in column " + Grid(box));
                    Fill(box, spec.Item4);
                    Shot("tour-" + spec.Item1.ToLowerInvariant() + ".png");
                });
            }

            Step("a TabControl in the cell 1,1: a 3D plot on its first page, a grid of data on its second", () =>
            {
                DesignNode tabs = Place("TabControl", CellMiddle(root, 1, 1));
                if (tabs == null) return;
                LookAt(tabs, root.Field);
                tabs = Node(tabs.Field);
                for (int k = 0; k < 2 && k < tabs.Children.Count; k++)
                {
                    DesignNode page = Node(tabs.Children[k].Field);
                    PixelRect tab = On(page);
                    Click(new Pixel(tab.Left + 6, tab.Top + 6));
                    DesignNode made = Place(k == 0 ? "Axes3D" : "DataGrid", Center(On(Node(page.Field))));
                    if (made != null) LookAt(made, page.Field);
                }
                Shot("tour-tabs.png");
            });

            Step("controls made for a plot: a ViewCube dropped on the 3D plot, a LegendView in the StackPanel with its axes chosen in the inspector", () =>
            {
                DesignNode cube3 = Last("Axes3D");
                if (cube3 == null) { Problem("no Axes3D"); return; }
                SelectInOutline(cube3);
                DesignNode cube = Place("ViewCube", Center(On(Node(cube3.Field))));
                if (cube != null)
                {
                    LookAt(cube, null);
                    DesignNode with = S.LinkedAxes(Node(cube.Field));
                    Note("the ViewCube went into " + Node(cube.Field).Parent.Field + ", made with " + (with != null ? with.Field : "nothing") + " (" + Node(cube.Field).ConstructorArguments + ")");
                    if (with == null || with.Field != cube3.Field) Problem("the ViewCube dropped on " + cube3.Field + " is not made with it");
                    NodeInfo ci = S.Last.Node(cube.Field);
                    if (ci == null || !ci.Shown || Node(cube.Field).Problems.Count > 0) Problem("the ViewCube is not drawn: " + string.Join("; ", Node(cube.Field).Problems));
                }
                DesignNode stack = Last("StackPanel");
                PixelRect r = On(Node(stack.Field));
                DesignNode legend = Place("LegendView", new Pixel((r.Left + r.Right) / 2, r.Bottom - 6));
                if (legend == null) return;
                LookAt(legend, stack.Field);
                SelectInOutline(Node(legend.Field));
                Click(Center(Field<TextBox>(view.Inspector, "search").LastRect));
                Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                Press(AtlasPlot.Interactivity.Key.Back);
                var row = view.Inspector.Extras.FirstOrDefault(x => x.Name == "Axes");
                if (row == null) { Problem("the inspector of the LegendView has no row Axes (rows: " + string.Join(", ", view.Inspector.Extras.Select(x => x.Name)) + ")"); return; }
                var box = row.Editor as ComboBox;
                Note("its row Axes offers " + (box != null ? string.Join(", ", box.Items) + " (" + box.SelectedItem + ")" : "no list"));
                DesignNode plot2 = Last("Axes2D");
                if (box == null || plot2 == null) return;
                Click(Center(box.LastRect));
                int at = box.Items.IndexOf(plot2.Field);
                for (int i = 0; i <= box.Items.Count && box.SelectedIndex != at; i++) Press(box.SelectedIndex < at ? AtlasPlot.Interactivity.Key.Down : AtlasPlot.Interactivity.Key.Up);
                Press(AtlasPlot.Interactivity.Key.Enter);
                if (box.IsDropDownOpen) Press(AtlasPlot.Interactivity.Key.Escape);
                DesignNode with2 = S.LinkedAxes(Node(legend.Field));
                if (with2 == null || with2.Field != plot2.Field) Problem("the LegendView is made with " + (with2 != null ? with2.Field : "nothing") + " after choosing " + plot2.Field);
                Shot("tour-linked.png");
            });

            Step("the items of the ListBox: Edit items…, three rows added and typed, OK", () =>
            {
                DesignNode list = Last("ListBox");
                if (list == null || !SelectInOutline(list)) return;
                if (!Task("Edit items…")) return;
                Dialog d = figure.Elements.OfType<Dialog>().LastOrDefault();
                if (d == null) { Problem("Edit items opened no dialog"); return; }
                var add = FindButton(d, "Add");
                Note("the editor of items: \"" + d.Title + "\", buttons " + string.Join(", ", d.Buttons) + (add == null ? "; no button Add found by its text" : ""));
                // Add once, then the rows typed one after the other, Enter between them: as a list is written
                if (add != null)
                {
                    Click(Center(add.LastRect));
                    Press(AtlasPlot.Interactivity.Key.Character('A'), KeyModifiers.Control);
                    string[] rows = { "North", "South", "East" };
                    for (int k = 0; k < rows.Length; k++)
                    {
                        Type(rows[k]);
                        if (k < rows.Length - 1) Press(AtlasPlot.Interactivity.Key.Enter);
                    }
                }
                if (!d.IsOpen) Problem("Enter closed the editor of items");
                else ClickDialogButton(d, "OK");
                List<string> written = Node(list.Field).Extra.Where(x => x.Contains(".Items.Add(")).ToList();
                Note("the ListBox is written with " + string.Join(" | ", written));
                ItemsDescription items = written.Count >= 3 ? new ItemsDescription { Texts = written.ToArray() } : null;
                if (items == null || items.Texts.Length < 3) Problem("the rows typed did not stay in the ListBox");
            });

            Step("the columns of the DataGrid: Edit columns…, two added, OK", () =>
            {
                DesignNode grid = Last("DataGrid");
                if (grid == null || !SelectInOutline(grid)) return;
                if (!Task("Edit columns…")) return;
                Dialog d = figure.Elements.OfType<Dialog>().LastOrDefault();
                if (d == null) { Problem("Edit columns opened no dialog"); return; }
                var add = FindButton(d, "Add");
                if (add == null) { Problem("no button Add in \"" + d.Title + "\""); ClickDialogButton(d, "Cancel"); return; }
                Click(Center(add.LastRect));
                Click(Center(add.LastRect));
                ClickDialogButton(d, "OK");
                Note("the DataGrid has " + S.ColumnsOf(Node(grid.Field)).Count + " columns");
                if (S.ColumnsOf(Node(grid.Field)).Count < 2) Problem("the columns added did not stay");
            });

            Step("save, the problems the designer finds, try it (F5)", () =>
            {
                Press(AtlasPlot.Interactivity.Key.Character('S'), KeyModifiers.Control);
                Note(S.Doc.Nodes.Count() + " controls; " + S.FindProblems().Count + " problems found by the designer");
                foreach (var pr in S.FindProblems().Take(10)) Note("problem: " + pr.Text);
                Shot("tour-done.png");
                Press(new AtlasPlot.Interactivity.Key("F5"));
                Application.DoEvents();
                if (S.Host.RunWindows == 0) Problem("no window: " + S.Status);
                else S.Host.SaveRunWindow(Path.Combine(shots, "tour-run.png"));
            });
        }

        #endregion

        #region Editing what is there

        // a submenu of the tasks of the control selected: the arrow, the item, then the item of its submenu
        private static bool TaskSub(string header, string child)
        {
            PixelRect arrow = view.Canvas.TaskArrowRect();
            if (arrow.Width <= 0) { Problem("no arrow of tasks for " + (S.Selected != null ? S.Selected.Field : "nothing")); return false; }
            Click(Center(arrow));
            return SubItem(view.OpenMenu, header, child);
        }

        private static bool SubItem(ContextMenu menu, string header, string child)
        {
            if (menu == null || !menu.IsOpen) { Problem("no menu for " + header); return false; }
            PixelRect parent = menu.ItemRect(header);
            if (parent.Width <= 0) { Problem("the menu has no \"" + header + "\": " + string.Join(" | ", menu.Items.Where(i => i.Header != null).Select(i => i.Header))); menu.Close(); return false; }
            Move(Center(parent));
            Click(Center(parent));
            Layout();
            PixelRect item = menu.ItemRect(child);
            if (item.Width <= 0)
            {
                MenuItem p = menu.Items.FirstOrDefault(i => i.Header == header);
                Problem("the submenu \"" + header + "\" has no \"" + child + "\": " + (p != null ? string.Join(" | ", p.Items.Where(i => i.Header != null).Select(i => i.Header)) : "?"));
                menu.Close();
                return false;
            }
            Click(Center(item));
            if (menu.IsOpen) menu.Close();
            Layout();
            return true;
        }

        // the menu of a right click on a control of the page
        private static ContextMenu RightClick(DesignNode n)
        {
            PixelRect r = On(Node(n.Field));
            Click(new Pixel(r.Left + 4, r.Top + 4), true);
            return view.OpenMenu;
        }

        // a file of the project opened from its tree: its folder opened with a double click, then the file
        private static bool OpenFromProject(string fileName)
        {
            var tabs = Field<SegmentedControl>(view, "leftTabs");
            Segment(tabs, 1);
            var tree = view.ProjectTreeView;
            Func<IEnumerable<ViewItem>, ViewItem> find = null;
            find = items => { foreach (ViewItem i in items) { if (i.Text == fileName) return i; ViewItem inner = find(i.Items); if (inner != null) return inner; } return null; };
            ViewItem item = find(tree.Items);
            if (item == null) { Problem(fileName + " is not in the tree of the project"); return false; }
            PixelRect r = tree.ItemRect(item);
            if (r.Width <= 0)
            {
                ViewItem folder = null;
                Func<IEnumerable<ViewItem>, ViewItem> parentOf = null;
                parentOf = items => { foreach (ViewItem i in items) { if (i.Items.Contains(item)) return i; ViewItem inner = parentOf(i.Items); if (inner != null) return inner; } return null; };
                folder = parentOf(tree.Items);
                if (folder != null) { DoubleClick(Center(tree.ItemRect(folder))); Layout(); }
                r = tree.ItemRect(item);
                if (r.Width <= 0) { Problem("a double click on the folder did not open it to " + fileName); return false; }
            }
            DoubleClick(Center(r));
            Application.DoEvents();
            Layout();
            string want = fileName.Replace(".cs", ".Designer.cs");
            if (S.FilePath == null || !S.FilePath.EndsWith(want, StringComparison.OrdinalIgnoreCase)) { Problem("a double click on " + fileName + " did not open it (" + (S.FilePath ?? "none") + ")"); return false; }
            Segment(tabs, 0);
            return true;
        }

        private static string Order(DesignNode panel) { return string.Join(",", Node(panel.Field).Children.Select(c => c.Field)); }

        private static void Edit(string project)
        {
            string original = null;
            Step("open the project, then SettingsView with a double click in its tree", () =>
            {
                if (S.Doc == null || view.CurrentProject == null) { view.OpenProject(project); Layout(); }
                // the drags of the figure itself: the drag of Windows is a loop of its own that a test cannot drive
                MethodInfo use = form.FigureControl.Host.GetType().GetMethod("UseSystemDragDrop", BindingFlags.Instance | BindingFlags.NonPublic);
                if (use != null) use.Invoke(form.FigureControl.Host, new object[] { null });
                Note("the drags below are those of the figure (the same drop of the designer), not the drag of Windows");
                if (!OpenFromProject("SettingsView.cs")) return;
                original = DesignerFile.Write(S.Doc);
                Note("SettingsView: " + Tree(S.Doc.Root));
            });
            if (original == null) return;

            Step("drag the check box \"Save the results\" from the grid of fields to the row of buttons", () =>
            {
                DesignNode box = Node("saveResults"), row = Node("buttons");
                PixelRect from = On(box), to = On(row);
                Drag(Center(from), new Pixel(to.Right - 4, (to.Top + to.Bottom) / 2));
                Application.DoEvents();
                Layout();
                DesignNode now = Node("saveResults");
                if (now == null || now.Parent == null || now.Parent.Field != "buttons") Problem("the check box dragged to the buttons is in " + (now != null && now.Parent != null ? now.Parent.Field : "?"));
                else Note("the buttons now: " + Order(row));
                if (now != null && now.Attached.Any(a => a.Owner.EndsWith("Grid", StringComparison.Ordinal))) Problem("it kept what the grid of fields kept for it: " + string.Join(", ", now.Attached.Select(a => a.Owner + "." + a.Name)));
            });

            Step("Alt+Down and Alt+Up: the button Save after Cancel, then back", () =>
            {
                SelectInOutline(Node("saveButton"));
                string before = Order(Node("buttons"));
                Press(AtlasPlot.Interactivity.Key.Down, KeyModifiers.Alt);
                string after = Order(Node("buttons"));
                if (after == before) Problem("Alt+Down did not move it: " + after);
                Press(AtlasPlot.Interactivity.Key.Up, KeyModifiers.Alt);
                if (Order(Node("buttons")) != before) Problem("Alt+Up did not put it back: " + Order(Node("buttons")));
            });

            Step("the row of buttons changed to a DockPanel (Change to), its buttons kept", () =>
            {
                SelectInOutline(Node("buttons"));
                int count = Node("buttons").Children.Count;
                if (!TaskSub("Change to", "DockPanel")) return;
                DesignNode now = Node("buttons");
                if (now == null || TypeOf(now) != "DockPanel" || now.Children.Count != count) Problem("after Change to DockPanel: " + (now != null ? TypeOf(now) + " with " + now.Children.Count : "gone"));
                Press(AtlasPlot.Interactivity.Key.Character('Z'), KeyModifiers.Control);
                if (TypeOf(Node("buttons")) != "StackPanel") Problem("Ctrl+Z did not give the StackPanel back");
            });

            Step("the title put in a Border (Put in), the row it is in given to the Border", () =>
            {
                SelectInOutline(Node("title"));
                if (!TaskSub("Put in", "Border")) return;
                DesignNode t = Node("title");
                DesignNode b = t != null ? t.Parent : null;
                if (b == null || TypeOf(b) != "Border") { Problem("the title is in " + (b != null ? TypeOf(b) : "?")); return; }
                Note("the title is in " + b.Field + ", which is in " + b.Parent.Field + " with " + string.Join(", ", b.Attached.Select(a => a.Name + "=" + a.Code)));
                if (b.Parent.Field != "root") Problem("the Border is not in root");
            });

            Step("a field duplicated (Ctrl+D), the copy deleted (Delete)", () =>
            {
                SelectInOutline(Node("nameBox"));
                int before = S.Doc.Nodes.Count();
                Press(AtlasPlot.Interactivity.Key.Character('D'), KeyModifiers.Control);
                DesignNode copy = S.Selected;
                if (S.Doc.Nodes.Count() != before + 1 || copy == null || copy.Field == "nameBox") { Problem("Ctrl+D made no copy"); return; }
                Note("the copy " + copy.Field + " is in " + copy.Parent.Field + " (" + string.Join(", ", copy.Attached.Select(a => a.Name + "=" + a.Code)) + ")");
                var overlap = S.FindProblems().Where(pr => pr.Text.Contains(copy.Field)).ToList();
                if (overlap.Count > 0) Note("the designer says: " + overlap[0].Text);
                Press(AtlasPlot.Interactivity.Key.Delete);
                if (Node(copy.Field) != null) Problem("Delete did not take the copy out");
            });

            Step("the two buttons selected with Ctrl+click on the page, made the same width (right click, Make same size)", () =>
            {
                Click(Center(On(Node("saveButton"))));
                Click(Center(On(Node("cancelButton"))), false, KeyModifiers.Control);
                if (S.Selection.Count != 2) { Problem("Ctrl+click selected " + S.Selection.Count + ": " + string.Join(", ", S.Selection.Select(n => n.Field))); return; }
                ContextMenu menu = RightClick(Node("cancelButton"));
                if (!SubItem(menu, "Make same size", "Width")) return;
                // as drawn: the one clicked last keeps its width, the other takes it
                Layout();
                PixelRect wa = On(Node("saveButton")), wb = On(Node("cancelButton"));
                if (Math.Abs(wa.Width - wb.Width) > 1) Problem("their widths drawn: " + wa.Width.ToString("0") + " and " + wb.Width.ToString("0"));
                else Note("both " + wa.Width.ToString("0") + " wide on the page; written: Save " + (Node("saveButton").Get("Width") ?? "auto") + ", Cancel " + (Node("cancelButton").Get("Width") ?? "auto"));
            });

            Step("the title locked (Lock), then a drag that does not move it", () =>
            {
                SelectInOutline(Node("title"));
                Task("Lock");
                if (!S.IsLocked(Node("title"))) { Problem("Lock did not lock it"); return; }
                string before = Tree(S.Doc.Root);
                PixelRect r = On(Node("title"));
                Drag(Center(r), new Pixel(r.Left + 40, r.Bottom + 120));
                Application.DoEvents();
                if (Tree(S.Doc.Root) != before) Problem("the title locked moved: " + Tree(S.Doc.Root));
                Note("the status bar says: " + Said());
                SelectInOutline(Node("title"));
                Task("Unlock");
            });

            Step("the button Save renamed okButton with Shift+F2 (the code-behind follows), a handler for Cancel by a double click", () =>
            {
                SelectInOutline(Node("saveButton"));
                Rename("okButton");
                Click(Center(On(Node("cancelButton"))));
                DoubleClick(Center(On(Node("cancelButton"))));
                Application.DoEvents();
                DesignNode cancel = Node("cancelButton");
                if (cancel == null || !cancel.Events.Any(e => e.Name == "Click")) Problem("a double click on Cancel wrote no handler of Click");
                else Note("Cancel: Click → " + cancel.Events.First(e => e.Name == "Click").Handler);
                var views = Field<SegmentedControl>(view, "views");
                if (views != null && views.SelectedIndex == 2) Note("the double click showed the code-behind");
                if (views != null) Segment(views, 0);
            });

            Step("the events of Cancel in the inspector: a click on its lightning, its handler seen, a click on the wrench", () => EventsByMouse(Node("cancelButton")));

            Step("the code of the designer file: the tab Designer file shows the changes", () =>
            {
                var views = Field<SegmentedControl>(view, "views");
                Segment(views, 1);
                var code = Field<TextArea>(view, "code");
                string text = code != null ? code.Text ?? "" : "";
                foreach (string want in new[] { "okButton", "this.buttons.Children.Add(this.saveResults);", "cancelButton.Click" })
                    if (text.IndexOf(want, StringComparison.Ordinal) < 0) Problem("the code shown has no " + want);
                Segment(views, 0);
            });

            Step("a control cut in SettingsView (Ctrl+X) and pasted in MainView (Ctrl+V), then undone in both", () =>
            {
                int p0 = problems;
                string cutSaid = null, pasteSaid = null;
                var pastedNames = new List<string>();
                try { CutAndPaste(ref cutSaid, ref pasteSaid, pastedNames); }
                finally
                {
                    // what the designer said and what it pasted, to tell a clipboard held by another program from the rest
                    if (problems > p0)
                        Note("the designer said after Ctrl+X: " + (cutSaid ?? "(not reached)") + "; after Ctrl+V: " + (pasteSaid ?? "(not reached)")
                            + "; pasted: " + (pastedNames.Count > 0 ? string.Join(", ", pastedNames) : "nothing") + "; now: " + view.StatusText);
                }
            });

            Step("undo everything (Ctrl+Z until nothing is left), redo everything (Ctrl+Y)", () =>
            {
                string edited = DesignerFile.Write(S.Doc);
                int undos = 0, redos = 0, waiting = S.RedoNames.Count;   // the cut undone just before waits to be redone
                while (S.CanUndo && undos < 100) { Press(AtlasPlot.Interactivity.Key.Character('Z'), KeyModifiers.Control); undos++; }
                if (DesignerFile.Write(S.Doc) != original) Problem("after " + undos + " undos the view is not the one opened");
                if (S.RedoNames.Count != undos + waiting) Problem(S.RedoNames.Count + " steps to redo, not " + (undos + waiting));
                while (S.CanRedo && redos < undos) { Press(AtlasPlot.Interactivity.Key.Character('Y'), KeyModifiers.Control); redos++; }
                if (DesignerFile.Write(S.Doc) != edited) Problem("after " + redos + " redos the view is not the one edited");
                Note(undos + " steps undone, " + redos + " redone, " + S.RedoNames.Count + " left to redo (" + string.Join(" | ", S.RedoNames) + "); the history says: " + string.Join(" | ", S.UndoNames.Take(6)));
            });

            Step("save both (Ctrl+S), close MainView (Ctrl+W), try SettingsView (F5)", () =>
            {
                Press(AtlasPlot.Interactivity.Key.Character('S'), KeyModifiers.Control);
                if (S.IsDirty) Problem("SettingsView still not saved");
                string behind = File.Exists(S.Behind.Path) ? File.ReadAllText(S.Behind.Path) : "";
                // the field renamed everywhere; its handler keeps its name (saveButton_Click), as Visual Studio does
                if (System.Text.RegularExpressions.Regex.IsMatch(behind, @"\bsaveButton\b")) Problem("the code-behind still says saveButton");
                if (!behind.Contains("okButton.Content")) Problem("the code-behind does not say okButton");
                if (!behind.Contains("cancelButton_Click")) Problem("the code-behind has no cancelButton_Click");
                Press(new AtlasPlot.Interactivity.Key("Tab"), KeyModifiers.Control);
                if (S.IsDirty) Press(AtlasPlot.Interactivity.Key.Character('S'), KeyModifiers.Control);
                int open = view.OpenViews.Count;
                Press(AtlasPlot.Interactivity.Key.Character('W'), KeyModifiers.Control);
                if (view.OpenViews.Count != open - 1) Problem("Ctrl+W did not close MainView");
                Note(S.FindProblems().Count + " problems found by the designer in " + (S.Doc != null ? S.Doc.ClassName : "?"));
                Shot("edit-done.png");
                Press(new AtlasPlot.Interactivity.Key("F5"));
                Application.DoEvents();
                if (S.Host.RunWindows == 0) Problem("no window: " + S.Status);
                else S.Host.SaveRunWindow(Path.Combine(shots, "edit-run.png"));
            });
        }

        #endregion
    }
}
#endif
