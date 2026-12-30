using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using AtlasPlot.Designer.Code;
using AtlasPlot.Designer.Ui;
using AtlasPlot.WinForms;

namespace AtlasPlot.Designer.SelfTest
{
    /// <summary>
    /// <c>AtlasPlot.Designer.exe --screenshots View.Designer.cs folder</c>: pictures of the designer on a view for the
    /// documentation (the page, the events, the code, the picker of icons). The view is not changed.
    /// </summary>
    internal static class Screenshots
    {
        public static int Run(string file, string folder, string select, string toolboxFilter = null)
        {
            Directory.CreateDirectory(folder);
            var form = new DesignerForm { Width = 1300, Height = 820 };
            form.Show();
            Application.DoEvents();
            DesignerView view = form.View;
            if (!view.Open(file)) { TestWindow.End(form); return 1; }
            Figure figure = form.FigureControl.Figure;
            DesignNode node = view.Session.Doc.Find(select) ?? view.Session.Doc.Root;
            Action<string> shot = name =>
            {
                using (Bitmap warm = figure.ToBitmap(1280, 760)) { }   // laid out once, drawn after
                if (view.RedrawIfZoomed()) using (Bitmap again = figure.ToBitmap(1280, 760)) { }   // the page drawn at the scale shown
                using (Bitmap b = figure.ToBitmap(1280, 760)) b.Save(Path.Combine(folder, name), ImageFormat.Png);
            };
            view.Session.Selected = node;
            view.ShowPage(false);
            if (toolboxFilter != null) view.FilterToolbox(toolboxFilter);
            shot("designer-page.png");
            view.Session.Selected = view.Session.Doc.View;
            view.Outline.ScrollIntoView(view.Outline.Items[0]);
            shot("designer-view.png");
            view.Session.Selected = node;
            view.ShowPage(true);
            shot("designer-events.png");
            view.ShowPage(false);
            view.ShowCode(1);
            shot("designer-code.png");
            view.ShowCode(0);
            view.SetLeftPanel(false);
            view.SetRightPanel(false);
            shot("designer-focus.png");
            view.SetLeftPanel(true);
            view.SetRightPanel(true);
            view.ShowLeft(1);
            shot("designer-project.png");
            view.ShowLeft(0);
            view.ShowIconPicker(node, "Icon");
            shot("designer-icons.png");
            if (view.IconPicker != null) view.IconPicker.Dialog.Close();
            // the editor of the items of the first list of the view
            foreach (DesignNode list in view.Session.Doc.Nodes.ToList())
            {
                view.Session.Selected = list;
                if (view.Session.Last.Items == null || view.Session.Last.Items.Texts.Length == 0) continue;
                ListEditor items = view.EditItems(list, view.Session.Last.Items);
                if (items == null) break;
                items.SelectAt(0);
                shot("designer-items.png");
                items.Dialog.Close("Cancel");
                break;
            }
            // the editor of the columns of the first list that has some
            foreach (DesignNode list in view.Session.Doc.Nodes.ToList())
            {
                if (!DesignSession.HasColumns(list) || view.Session.ColumnsOf(list).Count == 0) continue;
                view.Session.Selected = list;
                ListEditor columns = view.EditColumns(list);
                if (columns == null) break;
                columns.SelectAt(1);
                shot("designer-columns.png");
                columns.Dialog.Close("Cancel");
                break;
            }
            // THROWAWAY: the editor of the pieces of the formatted text of the node
            view.Session.Selected = node;
            PropertyDescription pieces = view.Session.Last.Properties.FirstOrDefault(x => x.Name == "Inlines");
            if (pieces != null && pieces.Pieces != null)
            {
                InlineEditor editor = InlineEditor.Show(figure, pieces.Pieces, pieces.PiecesBeyondEditor, x => { });
                editor.SelectAt(6);
                shot("designer-inlines.png");
                editor.Dialog.Close("Cancel");
            }
            view.SetBothThemes(true);
            view.Session.Selected = node;
            shot("designer-both.png");
            view.SetBothThemes(false);
            view.SetDarkDesigner(false);
            view.Session.Selected = node;
            shot("designer-light.png");
            view.SetDarkDesigner(true);
            // the build of the project is loaded in the AppDomain of the preview only, never in the designer's
            string build = view.Session.Project != null ? view.Session.Project.OutputAssembly() : null;
            int result = 0;
            if (build != null)
            {
                string name = Path.GetFileNameWithoutExtension(build);
                bool here = Array.Exists(AppDomain.CurrentDomain.GetAssemblies(), a => string.Equals(a.GetName().Name, name, StringComparison.OrdinalIgnoreCase));
                File.WriteAllText(Path.Combine(folder, "preview.txt"), "Preview: " + (view.Session.Host.IsIsolated ? "AppDomain of its own" : "designer's domain") + ", build " + (view.Session.Last.Build ?? "(none)") + ", generation " + view.Session.Host.Generation + ", " + name + (here ? " LOADED in the designer's domain" : " not in the designer's domain"));
                // the designer open on itself: its build is the designer, here by nature
                bool itself = string.Equals(name, typeof(Screenshots).Assembly.GetName().Name, StringComparison.OrdinalIgnoreCase);
                if (here && view.Session.Host.IsIsolated && !itself) result = 3;
            }
            // what the preview found: the libraries, the views of the project, a control not found
            var report = new System.Text.StringBuilder();
            foreach (ReferenceStatus r in view.Session.Last.References) report.AppendLine("Reference " + r.Name + ": " + r.Status + (r.Controls > 0 ? ", " + r.Controls + " controls" : ""));
            foreach (NodeInfo i in view.Session.Last.Nodes)
            {
                if (i.IsProjectView) report.AppendLine("View " + i.Field + " (" + i.TypeName + "): drawn from its designer file: " + (view.Session.Doc.Find(i.Field) != null && view.Session.Doc.Find(i.Field).Info != null));
                if (!i.TypeFound && !i.IsProjectView && i.Field != "this") { report.AppendLine("NOT FOUND " + i.Field + " " + i.TypeName); result = 4; }
            }
            if (view.Session.Last.Error != null) { report.AppendLine("ERROR " + view.Session.Last.Error); result = 5; }
            // the palette of commands, a few letters typed
            CommandPalette palette = view.OpenPalette();
            if (palette != null)
            {
                palette.Text = "al";
                shot("designer-palette.png");
                palette.Close();
            }
            // the view tried in a window (F5)
            RunResult tried = view.TryView();
            report.AppendLine("Tried: " + (tried == null ? "nothing" : (tried.Shown ? "shown" : "not shown") + (tried.FromBuild ? ", from the build" : ", from the designer file: " + tried.Message)));
            Application.DoEvents();
            view.Session.Host.SaveRunWindow(Path.Combine(folder, "designer-run.png"));
            File.AppendAllText(Path.Combine(folder, "preview.txt"), Environment.NewLine + report);
            TestWindow.End(form);
            return result;
        }
    }
}
