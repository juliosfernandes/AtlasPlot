using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;
using AtlasPlot.Interactivity.UserActions;
using Button = AtlasPlot.Controls.Button;
using MenuItem = AtlasPlot.Controls.MenuItem;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Designer.SelfTest
{
    // every button of the designer clicked with the mouse of the figure: the buttons of the ribbon found in the ribbon itself
    // (a button with no check here fails, by its name), those of the inspector, of the tree of the project and the play
    // beside the tabs; a window that answers the dialogs (open, new view, folder, zip); also as one view alone (VS Code)
    internal static partial class WindowTests
    {
        // the window around the designer: it answers what the designer asks; with one view alone, it does Save, Undo and Redo
        private sealed class AnsweringWindow : IDesignerWindow
        {
            public readonly List<string> Opened = new List<string>();
            public readonly List<string> Commands = new List<string>();
            public bool TakesCommands;
            public string Folder, OpenPath, ProjectPath, IconFolder, Zip;
            private int news;
            public bool OpenView(string path) { Opened.Add(path); return true; }
            public string AskOpenFile() { return OpenPath; }
            public string AskNewFile() { return Path.Combine(Folder, "Asked" + (++news) + ".cs"); }
            public string AskFolder(string title, string current) { return IconFolder; }
            public string[] AskImages() { return null; }
            public string AskProject() { return ProjectPath; }
            public AtlasPlot.Icons.IconSource ShellIcon(string path, bool folder) { return null; }
            public string AskFile(string title, string filter) { return null; }
            public string Clipboard;
            public string ClipboardText { get { return Clipboard; } }
            public bool SetClipboardText(string text) { Clipboard = text; return true; }
            public string AskZip(string title) { return Zip; }
            public bool? AskSaveChanges(string file) { return false; }
            public void SetTitle(string title) { }
            public void Exit() { }
            public bool RunDocumentCommand(DocumentCommand command, int count) { if (!TakesCommands) return false; Commands.Add(command + " " + count); return true; }
        }

        // what clicking a button must do: Before makes the state it needs, Verify says what is wrong (null: nothing);
        // a toggle is clicked twice and everything must be as before; Hides names a part it may hide (ribbon, page, grid)
        private sealed class ButtonCheck
        {
            public Action Before;
            public Func<string> Verify;
            public bool Toggle;
            public string Hides;
            public Func<string> Menu;   // the arrow of a split or drop-down button: its menu opened and an item clicked
            public bool Asks;           // it opens a dialog of the designer, answered with Enter
        }

        private static bool InSight(FigureElement e)
        {
            if (e == null || e.LastRect.Height <= 0 || e.LastRect.Width <= 0) return false;
            for (FigureElement x = e; x != null; x = x.Parent) if (!x.IsVisible) return false;
            return true;
        }

        private static void AllButtons(string folder, bool single)
        {
            string mode = single ? "one view alone: " : "";
            string file = CodeTests.ProjectFiles(folder);
            string second = Path.Combine(folder, "UndoView2.Designer.cs");
            File.Copy(file, second);
            string icons = Path.Combine(folder, "icons");
            Directory.CreateDirectory(icons);
            const string svg = "<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect width='16' height='16'/></svg>";
            File.WriteAllText(Path.Combine(icons, "Button_16x.svg"), svg);
            string zip = Path.Combine(folder, "VS Image Library.zip");
            using (FileStream z = File.Create(zip))
            using (var archive = new System.IO.Compression.ZipArchive(z, System.IO.Compression.ZipArchiveMode.Create))
            using (var w = new StreamWriter(archive.CreateEntry("Images/Slider_16x.svg").Open())) w.Write(svg);

            var window = new AnsweringWindow { TakesCommands = single, Folder = folder, OpenPath = second, ProjectPath = Path.Combine(folder, "Demo.csproj"), IconFolder = icons, Zip = zip };
            var settings = new DesignerSettings(Path.Combine(folder, "settings.txt"));
            settings.AddRecent(second);
            var view = new DesignerView(window, settings);
            var figure = new Figure { Content = view };
            figure.Input.SetSize(1400, 860);   // the size the mouse finds things at: the size drawn below
            Action layout = () => { using (figure.GetImage(1400, 860, 1)) { } };
            layout();
            if (single) view.SingleDocument = true;
            Check(view.Open(file), mode + "the view open for the clicks");
            DesignSession s = view.Session;
            var failures = new List<string>();
            view.ActionFailed += (o, e) => failures.Add(e.Exception.Message);
            layout();

            Func<DesignNode> lastChild = () => s.Doc.Root.Children.LastOrDefault();
            Func<int> count = () => s.Doc.Nodes.Count();
            int before = 0, undos = 0, redos = 0, index = 0;
            string savedText = null;
            DesignNode picked = null;
            Func<string, string> said = text => (view.StatusText ?? "").IndexOf(text, StringComparison.OrdinalIgnoreCase) >= 0 ? null : "the status bar says: " + view.StatusText;
            Func<string, string> command = name => window.Commands.LastOrDefault() == name ? null : "the window did " + (window.Commands.LastOrDefault() ?? "nothing");
            Action closeRun = () => view.HandleShortcut(new AtlasPlot.Interactivity.Key("F5"), AtlasPlot.Interactivity.KeyModifiers.Shift);
            Action enter = () =>
            {
                figure.Input.Process(new KeyDown(AtlasPlot.Interactivity.Key.Enter));
                figure.Input.Process(new KeyUp(AtlasPlot.Interactivity.Key.Enter));
                layout();
            };
            // a view made (with the project open, its name asked by a dialog of the designer) and opened by the window
            Func<HashSet<string>> views = () => new HashSet<string>(Directory.GetFiles(folder, "*.Designer.cs", SearchOption.AllDirectories));
            HashSet<string> viewsBefore = views();
            Func<string> newFile = () =>
            {
                List<string> made = views().Except(viewsBefore).ToList();
                viewsBefore = views();
                return made.Count == 1 && window.Opened.LastOrDefault() == made[0] ? null : "made " + made.Count + " views (" + string.Join(", ", made.Select(Path.GetFileName)) + "), opened " + window.Opened.LastOrDefault();
            };
            // an item of the menu open clicked with the mouse (the first that can be), null if there is none
            Func<string> clickMenuItem = () =>
            {
                ContextMenu menu = figure.Elements.OfType<ContextMenu>().LastOrDefault();
                MenuItem item = menu == null ? null : menu.Items.FirstOrDefault(i => i != null && i.IsEnabled && !string.IsNullOrEmpty(i.Header));
                if (item == null) return "no menu opened";
                PixelRect r = menu.ItemRect(item.Header);
                if (r.Width <= 0) return "the item " + item.Header + " not drawn";
                Click(figure, Center(r), false);
                layout();
                return figure.Elements.OfType<ContextMenu>().Any() ? "the menu still open after " + item.Header : null;
            };
            // two controls in the panel at least, to move one (with one view alone the window undid nothing)
            Action twoChildren = () => { if (s.Doc.Root.Children.Count < 2) { s.Selected = s.Doc.Find("ok"); view.DuplicateSelected(); } };
            Action ensureUndo = () => { if (!s.CanUndo) s.SetValue(s.Doc.Find("ok"), "Width", 90f); };
            Action ensureRedo = () => { ensureUndo(); if (!s.CanRedo) s.Undo(); };

            var checks = new Dictionary<string, ButtonCheck>
            {
                ["Home/New view"] = new ButtonCheck { Before = () => viewsBefore = views(), Asks = true, Verify = newFile, Menu = () => { viewsBefore = views(); string m = clickMenuItem(); if (m != null) return m; enter(); return newFile(); } },
                ["Home/Open"] = new ButtonCheck { Verify = () => window.Opened.LastOrDefault() == second ? null : "the window was not asked to open " + second },
                ["Home/Save"] = new ButtonCheck
                {
                    Before = () => { s.SetValue(s.Doc.Find("ok"), "Width", 77f); savedText = File.ReadAllText(file); },
                    Verify = () => single ? command("Save 1") : !s.IsDirty && File.ReadAllText(file).Contains("77f") ? null : "not saved (dirty " + s.IsDirty + ")",
                },
                ["Home/Open a project"] = new ButtonCheck { Verify = () => view.ProjectTreeView.Items.Count > 0 ? said("Project Demo.csproj") : "the tree of the project is empty" },
                ["Home/Recent"] = new ButtonCheck { Before = () => window.Opened.Clear(), Verify = () => window.Opened.Count == 1 && settings.RecentFiles.Contains(window.Opened[0]) ? null : "no recent view opened (" + string.Join(", ", window.Opened) + ")" },
                ["Home/Paste"] = new ButtonCheck
                {
                    Before = () => { s.Selected = s.Doc.Find("ok"); view.CopySelected(); before = count(); },
                    Verify = () => count() == before + 1 ? null : "nothing pasted (" + count() + " controls)",
                },
                ["Home/Copy"] = new ButtonCheck
                {
                    Before = () => { s.Selected = s.Doc.Find("ok"); window.Clipboard = null; },
                    Verify = () => DesignSession.IsCopied(window.Clipboard) ? null : "nothing on the clipboard",
                },
                ["Home/Cut"] = new ButtonCheck
                {
                    Before = () => { picked = lastChild(); s.Selected = picked; window.Clipboard = null; before = count(); },
                    Verify = () => count() == before - 1 && s.Doc.Find(picked.Field) == null && DesignSession.IsCopied(window.Clipboard) ? null : "not cut",
                },
                ["Home/Duplicate"] = new ButtonCheck
                {
                    Before = () => { s.Selected = s.Doc.Find("ok"); before = count(); },
                    Verify = () => count() == before + 1 ? null : "not duplicated",
                },
                ["Home/Undo"] = new ButtonCheck
                {
                    Before = () => { ensureUndo(); undos = s.UndoNames.Count; },
                    Verify = () => single ? command("Undo 1") : s.UndoNames.Count == undos - 1 && s.CanRedo ? null : "not undone",
                    Menu = () =>
                    {
                        undos = s.UndoNames.Count;
                        string m = clickMenuItem();
                        return m ?? (single ? command("Undo 1") : s.UndoNames.Count == undos - 1 ? null : "the first change of the list not undone");
                    },
                },
                ["Home/Redo"] = new ButtonCheck
                {
                    Before = () => { ensureRedo(); redos = s.RedoNames.Count; },
                    Verify = () => single ? command("Redo 1") : s.RedoNames.Count == redos - 1 ? null : "not done again",
                    Menu = () =>
                    {
                        ensureRedo();
                        layout();
                        redos = s.RedoNames.Count;
                        string m = clickMenuItem();
                        return m ?? (single ? command("Redo 1") : s.RedoNames.Count == redos - 1 ? null : "the first change of the list not done again");
                    },
                },
                ["Home/Delete"] = new ButtonCheck
                {
                    Before = () => { picked = lastChild(); s.Selected = picked; before = count(); },
                    Verify = () => count() == before - 1 && s.Doc.Find(picked.Field) == null ? null : "not deleted",
                },
                ["Home/Panel above"] = new ButtonCheck
                {
                    Before = () => s.Selected = s.Doc.Find("ok"),
                    Verify = () => s.Selected == s.Doc.Root ? null : "selected: " + (s.Selected == null ? "nothing" : s.Selected.Field),
                },
                ["Home/Move up"] = new ButtonCheck
                {
                    Before = () => { twoChildren(); picked = lastChild(); s.Selected = picked; index = s.Doc.Root.Children.IndexOf(picked); },
                    Verify = () => s.Doc.Root.Children.FindIndex(n => n.Field == picked.Field) == index - 1 ? null : "not moved up",
                },
                ["Home/Move down"] = new ButtonCheck
                {
                    Before = () => { twoChildren(); picked = s.Doc.Root.Children[0]; s.Selected = picked; },
                    Verify = () => s.Doc.Root.Children.FindIndex(n => n.Field == picked.Field) == 1 ? null : "not moved down",
                },
                ["Home/Toolbox"] = new ButtonCheck { Toggle = true, Verify = () => !view.IsLeftPanelVisible ? null : "the toolbox still shown" },
                ["Home/Properties"] = new ButtonCheck { Toggle = true, Hides = "grid", Verify = () => !view.IsRightPanelVisible ? null : "the properties still shown" },
                ["Home/Try"] = new ButtonCheck
                {
                    Verify = () => { string r = s.Host.RunWindows == 1 ? null : "no window of the view (" + view.StatusText + ")"; closeRun(); return r; },
                },
                ["Page/Fit"] = new ButtonCheck { Before = () => view.Canvas.Zoom = 2, Verify = () => view.Canvas.Zoom == 0 ? null : "zoom " + view.Canvas.Zoom },
                ["Page/Layout lines"] = new ButtonCheck { Toggle = true, Verify = () => null },
                ["Page/Tab order"] = new ButtonCheck { Toggle = true, Verify = () => view.Canvas.ShowsTabOrder ? null : "no tab order shown" },
                ["Page/Light"] = new ButtonCheck { Verify = () => !s.DarkPage ? null : "the page dark" },
                ["Page/Dark"] = new ButtonCheck { Verify = () => s.DarkPage ? null : "the page light" },
                ["Page/Both"] = new ButtonCheck { Toggle = true, Verify = () => s.BothThemes ? null : "one theme only" },
                ["Tools/Visual Studio library"] = new ButtonCheck { Verify = () => said("icons found in " + zip) },
                ["Tools/Folder of icons"] = new ButtonCheck { Verify = () => said("icons found in " + icons) },
                ["Tools/Designer's glyphs"] = new ButtonCheck { Verify = () => said("designer's own icons") },
                ["Tools/Load the build"] = new ButtonCheck { Verify = () => said("The project is not built yet") == null || said("build") == null ? null : "the status bar says: " + view.StatusText },
                ["Tools/Dark"] = new ButtonCheck { Toggle = true, Verify = () => null },
            };

            // the state a toggle clicked twice must give back
            Func<string> state = () => string.Join("|", new object[]
            {
                view.IsLeftPanelVisible, view.IsRightPanelVisible, view.Canvas.ShowsLayoutLines, view.Canvas.ShowsTabOrder, s.BothThemes, s.DarkPage, Fluent.Dark,
                view.Inspector.ByName, view.Inspector.OnlySet, view.Inspector.ShowsEvents, s.IsDirty, s.UndoNames.Count, DesignerFile.Write(s.Doc),
                string.Join(",", view.Ribbon.Tabs.SelectMany(t => t.Groups).SelectMany(g => g.Items).OfType<RibbonButton>().Where(b => b.Kind == RibbonButtonKind.Toggle).Select(b => b.IsChecked)),
            });
            Func<string, string> seen = hides =>
            {
                var hidden = new List<string>();
                if (hides != "ribbon" && !InSight(view.Ribbon)) hidden.Add("the ribbon");
                if (hides != "page" && !InSight(view.Canvas)) hidden.Add("the page");
                if (hides != "grid" && !view.InspectorInSight) hidden.Add("the grid of properties");
                return hidden.Count == 0 ? null : string.Join(", ", hidden) + " hidden";
            };
            int clicked = 0;
            // one click (or two for a toggle) and its checks
            Action<string, Action, ButtonCheck> tryClick = (name, click, c) =>
            {
                int failedBefore = failures.Count;
                if (c.Before != null) c.Before();
                s.Selected = s.Selected ?? s.Doc.Find("ok");
                layout();
                string was = state();
                click();
                layout();
                if (c.Asks)
                {
                    if (figure.Elements.OfType<Dialog>().Any()) enter();
                    else failures.Add(name + " opened no dialog");
                }
                string wrong = c.Verify();
                Dialog left = figure.Elements.OfType<Dialog>().LastOrDefault();
                if (left != null) { wrong = (wrong == null ? "" : wrong + "; ") + "a dialog left open: " + left.Title; left.Close(); layout(); }
                string hidden = seen(c.Toggle && c.Hides != null ? c.Hides : null);
                if (c.Toggle)
                {
                    click();
                    layout();
                    string now = state();
                    if (now != was) wrong = (wrong == null ? "" : wrong + "; ") + "clicked twice, not as before: " + was + " -> " + now;
                    hidden = hidden ?? seen(null);
                }
                else if (c.Hides == null && hidden == null) hidden = seen(null);
                if (failures.Count > failedBefore) wrong = (wrong == null ? "" : wrong + "; ") + "an action failed: " + string.Join("; ", failures.Skip(failedBefore));
                Check(wrong == null && hidden == null, mode + "a click on " + name + (c.Toggle ? " (twice)" : "") + ": " + (wrong ?? "done") + (hidden != null ? "; " + hidden : ""));
                clicked++;
            };

            // the ribbon, tab by tab, from itself
            Ribbon ribbon = view.Ribbon;
            var found = new HashSet<string>();
            foreach (RibbonTab tab in ribbon.Tabs)
            {
                if (ribbon.IsMinimized) { Check(false, mode + "the ribbon minimized before the tab " + tab.Header); ribbon.IsMinimized = false; }
                PixelRect tr = ribbon.PartRect(tab);
                if (tr.Width <= 0) { Check(false, mode + "the tab " + tab.Header + " of the ribbon is not drawn"); continue; }
                Click(figure, Center(tr), false);
                layout();
                foreach (RibbonItem item in tab.Groups.SelectMany(g => g.Items).ToList())
                {
                    if (item is RibbonControl) continue;   // a field (zoom, size): no button
                    string name = tab.Header + "/" + item.Text;
                    var button = item as RibbonButton;
                    ButtonCheck c;
                    if (button == null || !checks.TryGetValue(name, out c)) { Check(false, mode + "no check for the button " + name + " of the ribbon"); continue; }
                    found.Add(name);
                    if (!item.IsVisible || !item.IsEnabled) { Check(false, mode + "the button " + name + " is " + (item.IsVisible ? "disabled" : "hidden")); continue; }
                    Func<PixelRect> rect = () => ribbon.PartRect(item);
                    if (rect().Width <= 0) { Check(false, mode + "the button " + name + " is not drawn"); continue; }
                    bool large = button.Size == RibbonItemSize.Large;
                    Action main = () =>
                    {
                        PixelRect r = rect();
                        if (button.Kind == RibbonButtonKind.Split) Click(figure, large ? new Pixel((r.Left + r.Right) / 2, r.Top + 10) : new Pixel(r.Left + 10, (r.Top + r.Bottom) / 2), false);
                        else Click(figure, Center(r), false);
                    };
                    if (button.Kind == RibbonButtonKind.DropDown)
                    {
                        // its menu is its click
                        tryClick(name, () => { main(); layout(); string m = clickMenuItem(); if (m != null) Check(false, mode + name + ": " + m); }, c);
                        continue;
                    }
                    tryClick(name, main, c);
                    if (c.Menu != null)
                    {
                        int failedBefore = failures.Count;
                        if (name.EndsWith("Undo", StringComparison.Ordinal)) ensureUndo();
                        layout();
                        PixelRect r = rect();
                        Click(figure, large ? new Pixel((r.Left + r.Right) / 2, r.Bottom - 6) : new Pixel(r.Right - 5, (r.Top + r.Bottom) / 2), false);
                        layout();
                        string wrong = c.Menu();
                        if (failures.Count > failedBefore) wrong = (wrong == null ? "" : wrong + "; ") + "an action failed: " + string.Join("; ", failures.Skip(failedBefore));
                        Check(wrong == null && seen(null) == null, mode + "the arrow of " + name + " and an item of its menu: " + (wrong ?? "done") + (seen(null) != null ? "; " + seen(null) : ""));
                        clicked++;
                    }
                }
            }
            foreach (string missing in checks.Keys.Where(k => !found.Contains(k))) Check(false, mode + "a check for " + missing + ", a button no longer in the ribbon");
            // the page as it was for what follows
            ribbon.SelectedTab = ribbon.Tabs[0];
            if (s.DarkPage) view.Canvas.SetTheme(false);

            // the buttons of the inspector, a control selected
            PropertyGrid grid = view.Inspector;
            s.Selected = s.Doc.Find("ok");
            grid.ShowsEvents = false;
            layout();
            var gridChecks = new List<Tuple<string, Button, ButtonCheck>>
            {
                Tuple.Create("the inspector's Categorized", grid.ToolButtons[0], new ButtonCheck { Before = () => grid.ByName = true, Verify = () => !grid.ByName ? null : "still A to Z" }),
                Tuple.Create("the inspector's Alphabetical", grid.ToolButtons[1], new ButtonCheck { Verify = () => grid.ByName ? null : "still by category" }),
                Tuple.Create("the inspector's only set", grid.ToolButtons[4], new ButtonCheck { Toggle = true, Verify = () => grid.OnlySet ? null : "all shown" }),
                Tuple.Create("the inspector's Events", grid.ToolButtons[3], new ButtonCheck { Verify = () => grid.ShowsEvents && grid.EventRowRect("Click").Height > 0 ? null : "no events" }),
                Tuple.Create("the inspector's Properties", grid.ToolButtons[2], new ButtonCheck { Verify = () => !grid.ShowsEvents && grid.Properties.Length > 0 ? null : "no properties" }),
            };
            foreach (var g in gridChecks)
            {
                Button b = g.Item2;
                tryClick(g.Item1, () => Click(figure, Center(b.LastRect), false), g.Item3);
            }

            // the buttons of rows of the inspector the controls of later stages brought: Ready of a Pattern (its menu, a pattern
            // chosen) and ... of formatted text (the editor of pieces, answered with Enter), each row found by the search box
            DesignNode patternField = s.Insert(typeof(TextBox), s.Doc.Root), formatted = s.Insert(typeof(TextBlock), s.Doc.Root);
            Func<string, Func<FigureElement, bool>, FigureElement> inRow = (property, which) =>
            {
                var open = new Stack<FigureElement>();
                FigureElement editor = grid.RowEditor(property);
                if (editor != null) open.Push(editor);
                while (open.Count > 0)
                {
                    FigureElement e = open.Pop();
                    if (which(e)) return e;
                    var c = e as ContainerElement;
                    if (c != null) foreach (FigureElement child in c.Children) open.Push(child);
                }
                return null;
            };
            Action<string, Func<FigureElement, bool>> clickInRow = (property, which) =>
            {
                FigureElement b = inRow(property, which);
                if (b == null || b.LastRect.Width <= 0) { failures.Add("no button in the row " + property + " of the inspector"); return; }
                Click(figure, Center(b.LastRect), false);
                layout();
            };
            tryClick("the inspector's Ready of Pattern and a pattern of its menu", () =>
            {
                clickInRow("Pattern", e => e is DropDownButton);
                string m = clickMenuItem();
                if (m != null) failures.Add(m);
            }, new ButtonCheck
            {
                Before = () => { s.Selected = s.Doc.Find(patternField.Field); grid.SearchText = "Pattern"; },
                Verify = () =>
                {
                    if (s.Doc.Find(patternField.Field).Get("Pattern") == null || s.Doc.Find(patternField.Field).Get("PatternMessage") == null) return "no pattern and message written";
                    // the field that tests a text is in the row of Pattern, not over the row under it
                    layout();
                    FigureElement test = inRow("Pattern", e => e is TextBox && ((TextBox)e).PlaceholderText == "Test a text");
                    FigureElement message = inRow("PatternMessage", e => e is TextBox);
                    if (test == null || message == null) return "the test field or the row PatternMessage not found";
                    return test.LastRect.Height > 0 && test.LastRect.Bottom <= message.LastRect.Top + 1 ? null : "the test field " + test.LastRect + " over the row PatternMessage " + message.LastRect;
                },
            });
            tryClick("the inspector's ... of formatted text", () => clickInRow("Inlines", e => e is Button && ((Button)e).Content as string == "..."), new ButtonCheck
            {
                Before = () => { s.Selected = s.Doc.Find(formatted.Field); grid.SearchText = "Inlines"; },
                Asks = true,
                Verify = () => grid.OpenInlineEditor == null ? null : "the editor of pieces still open",
            });
            grid.SearchText = "";
            s.Delete(new[] { s.Doc.Find(patternField.Field), s.Doc.Find(formatted.Field) });
            layout();

            // the buttons of the tree of the project: a new view and a new folder (their dialogs answered with Enter), refresh
            view.ShowLeft(1);
            layout();
            Button[] bar = view.ProjectButtons;
            Func<string, string> madeOnce = name => Directory.GetFileSystemEntries(folder, name, SearchOption.AllDirectories).Length == 1 ? null : "no " + name + " made";
            tryClick("the project's New view", () => Click(figure, Center(bar[0].LastRect), false),
                new ButtonCheck { Before = () => viewsBefore = views(), Asks = true, Verify = newFile });
            tryClick("the project's New folder", () => Click(figure, Center(bar[1].LastRect), false),
                new ButtonCheck { Asks = true, Verify = () => madeOnce("NewFolder") });
            ViewItem first = null;
            tryClick("the project's Refresh", () => Click(figure, Center(bar[2].LastRect), false),
                new ButtonCheck { Before = () => first = view.ProjectTreeView.Items.FirstOrDefault(), Verify = () => view.ProjectTreeView.Items.Count > 0 && view.ProjectTreeView.Items[0] != first ? null : "the tree not made again" });
            view.ShowLeft(0);

            // the play beside the tabs (there with one view alone too)
            tryClick("the play beside the tabs", () => Click(figure, Center(view.StripPlay.PlayRect()), false),
                new ButtonCheck { Verify = () => { string r = s.Host.RunWindows == 1 ? null : "no window of the view (" + view.StatusText + ")"; closeRun(); return r; } });

            Check(failures.Count == 0, mode + clicked + " buttons clicked, no action failed" + (failures.Count > 0 ? ": " + string.Join("; ", failures) : ""));
        }
    }
}
