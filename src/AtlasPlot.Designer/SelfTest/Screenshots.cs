using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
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
        public static int Run(string file, string folder, string select)
        {
            Directory.CreateDirectory(folder);
            var form = new DesignerForm { Width = 1300, Height = 820 };
            form.Show();
            Application.DoEvents();
            DesignerView view = form.View;
            if (!view.Open(file)) return 1;
            Figure figure = form.FigureControl.Figure;
            DesignNode node = view.Session.Doc.Find(select) ?? view.Session.Doc.Root;
            Action<string> shot = name =>
            {
                using (Bitmap warm = figure.ToBitmap(1280, 760)) { }   // laid out once, drawn after
                using (Bitmap b = figure.ToBitmap(1280, 760)) b.Save(Path.Combine(folder, name), ImageFormat.Png);
            };
            view.Session.Selected = node;
            view.ShowPage(false);
            shot("designer-page.png");
            view.ShowPage(true);
            shot("designer-events.png");
            view.ShowPage(false);
            view.ShowCode(1);
            shot("designer-code.png");
            view.ShowCode(0);
            view.ShowIconPicker(node, "Icon");
            shot("designer-icons.png");
            form.Close();
            return 0;
        }
    }
}
