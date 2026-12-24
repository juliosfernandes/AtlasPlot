// A Windows Forms window with a ribbon above its controls (RibbonHost): docked at the top, as tall as the ribbon, and
// its menus and galleries open over the tree and the figure under it. Ctrl+F1, a double click on a tab or the button at
// the right of the tabs minimizes it; the controls under it move up.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using AtlasPlot.Controls;
using AtlasPlot.WinForms;
using Control = System.Windows.Forms.Control;
using MenuItem = AtlasPlot.Controls.MenuItem;
using ContextMenu = AtlasPlot.Controls.ContextMenu;
using TreeView = System.Windows.Forms.TreeView;
using FigureCommand = AtlasPlot.Interactivity.FigureCommand;

namespace AtlasPlot.Examples.RibbonHost
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            WinForms.RibbonHost ribbonHost;
            RibbonGallery colors;
            if (args.Length == 2 && args[0] == "--selftest")
            {
                try
                {
                    Form window = MakeWindow(out ribbonHost, out colors);
                    return SelfTest(window, ribbonHost, colors, args[1]);
                }
                catch (Exception ex)
                {
                    File.WriteAllText(args[1], "FAIL  " + ex);
                    return 1;
                }
            }
            Form form = MakeWindow(out ribbonHost, out colors);
            Application.Run(form);
            return 0;
        }

        private static Form MakeWindow(out WinForms.RibbonHost ribbonHost, out RibbonGallery colors)
        {
            var form = new Form { Text = "A ribbon above the controls of a form", Width = 1000, Height = 620 };

            // under the ribbon: ordinary Windows Forms controls, and a figure
            var split = new SplitContainer { Dock = DockStyle.Fill };
            var tree = new TreeView { Dock = DockStyle.Fill };
            TreeNode runs = tree.Nodes.Add("Runs");
            for (int i = 1; i <= 12; i++) runs.Nodes.Add("Run " + i);
            runs.Expand();
            split.Panel1.Controls.Add(tree);
            var figure = new FigureControl { Dock = DockStyle.Fill };
            Axes2D axes = figure.Figure.AddAxes2D();
            var signal = axes.Plot.Add.Signal(ScottPlot.Generate.Sin(200, 3));
            split.Panel2.Controls.Add(figure);

            // the ribbon
            ribbonHost = new WinForms.RibbonHost();
            Ribbon ribbon = ribbonHost.Ribbon;
            ribbon.ApplicationMenu.Add(new MenuItem("Open…", null));
            ribbon.ApplicationMenu.Add(new MenuItem("Save", null) { InputGesture = "Ctrl+S" });
            RibbonTab home = ribbon.AddTab("Home");
            RibbonGroup view = home.AddGroup("View");
            view.AddLarge(new FigureCommand("Fit", () => { axes.Plot.Axes.AutoScale(); axes.Invalidate(); }));
            view.AddMedium(new FigureCommand("Zoom in", () => { axes.Plot.Axes.ZoomIn(1.25, 1.25); axes.Invalidate(); }));
            view.AddMedium(new FigureCommand("Zoom out", () => { axes.Plot.Axes.ZoomOut(1.25, 1.25); axes.Invalidate(); }));
            view.AddMedium(FigureCommand.Toggle("Grid", true, on => { axes.Plot.Grid.IsVisible = on; axes.Invalidate(); }));
            RibbonGroup line = home.AddGroup("Line");
            line.AddDropDown("Pattern", null, RibbonItemSize.Large,
                new MenuItem("Solid", () => { signal.LineStyle.Pattern = ScottPlot.LinePattern.Solid; axes.Invalidate(); }),
                new MenuItem("Dashed", () => { signal.LineStyle.Pattern = ScottPlot.LinePattern.Dashed; axes.Invalidate(); }),
                new MenuItem("Dotted", () => { signal.LineStyle.Pattern = ScottPlot.LinePattern.Dotted; axes.Invalidate(); }));
            colors = line.AddGallery("Color");
            var swatches = new Dictionary<string, ScottPlot.Color>
            {
                { "Blue", ScottPlot.Colors.Blue }, { "Orange", ScottPlot.Colors.Orange }, { "Green", ScottPlot.Colors.Green },
                { "Red", ScottPlot.Colors.Red }, { "Purple", ScottPlot.Colors.Purple }, { "Brown", ScottPlot.Colors.Brown },
                { "Pink", ScottPlot.Colors.Pink }, { "Gray", ScottPlot.Colors.Gray },
            };
            foreach (KeyValuePair<string, ScottPlot.Color> swatch in swatches)
            {
                ScottPlot.Color color = swatch.Value;
                RibbonGalleryItem item = colors.Add(swatch.Key, (canvas, r) =>
                {
                    using (var paint = new SkiaSharp.SKPaint { Color = color.ToSKColor(), IsAntialias = true })
                        canvas.DrawRoundRect(r, 3, 3, paint);
                });
                item.Tag = color;
            }
            RibbonGallery gallery = colors;
            colors.SelectionChanged += (s, e) =>
            {
                if (gallery.SelectedItem == null) return;
                signal.LineStyle.Color = (ScottPlot.Color)gallery.SelectedItem.Tag;
                axes.Invalidate();
            };
            ribbon.AddTab("Insert").AddGroup("Shapes").AddLarge("Rectangle");
            ribbon.AddTab("View").AddGroup("Window").AddLarge(new FigureCommand("Minimize the ribbon", ribbonHost.ToggleMinimized));

            // the ribbon is added last: docked at the top, above the controls that fill the rest
            form.Controls.Add(split);
            form.Controls.Add(ribbonHost);
            split.SplitterDistance = 220;
            return form;
        }

        // the window on the screen: the ribbon's height, minimizing it, a gallery opened over the controls
        private static int SelfTest(Form form, WinForms.RibbonHost host, RibbonGallery colors, string output)
        {
            var text = new StringBuilder();
            int failed = 0;
            Action<bool, string> check = (ok, what) => { text.AppendLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; };
            Control under = form.Controls[0];
            form.StartPosition = FormStartPosition.Manual;
            form.Location = new Point(40, 40);
            form.Show();
            Pump(800);
            int full = host.Height;
            check(full == host.RibbonHeight && full > 60, "as tall as the ribbon: " + full);
            check(under.Top == full, "the controls under it start at its bottom: " + under.Top);

            host.IsMinimized = true;
            Pump(400);
            check(host.Height < full && host.Height == host.RibbonHeight, "minimized, only the tabs: " + host.Height);
            check(under.Top == host.Height, "the controls moved up: " + under.Top);
            host.IsMinimized = false;
            Pump(400);
            check(host.Height == full, "restored: " + host.Height);

            host.Ribbon.OpenGallery(colors);
            Pump(600);
            check(host.IsPopupOpen, "the gallery opens over the controls under the ribbon");
            for (int i = 0; i < 20; i++) { host.Figure.Invalidate(); Pump(30); }   // frames again: the shadow must not darken
            check(host.Height == full && under.Top == full, "the ribbon and the controls did not move: " + host.Height + ", " + under.Top);
            SaveScreen(form, Path.ChangeExtension(output, ".png"));
            host.ClosePopup();
            Pump(300);

            // a drop-down menu (as a drop-down button of the ribbon opens): drawn in a layer over the whole figure
            ContextMenu.Show(host.Figure, new[] { new MenuItem("Solid", null), new MenuItem("Dashed", null), new MenuItem("Dotted", null) },
                new ScottPlot.Pixel(150, host.Height - 8));
            host.Figure.Invalidate();   // opened from code, not by a click: ask for the frame
            Pump(500);
            check(host.IsPopupOpen, "a drop-down menu opens over the controls under the ribbon");
            SaveScreen(form, Path.ChangeExtension(output, ".menu.png"));
            host.ClosePopup();
            Pump(400);
            check(!host.IsPopupOpen, "closed");

            host.Ribbon.OpenGallery(colors);
            Pump(400);
            form.Location = new Point(60, 60);   // the form moves: what is open closes
            Pump(400);
            check(!host.IsPopupOpen, "closed when the form moves");

            form.Close();
            Mdi(check);

            text.AppendLine(failed == 0 ? "self test: all passed" : "self test: " + failed + " failed");
            File.WriteAllText(output, text.ToString());
            return failed == 0 ? 0 : 1;
        }

        // an MDI application: a ribbon on the parent above the children, and a ribbon in a child
        private static void Mdi(Action<bool, string> check)
        {
            var parent = new Form { IsMdiContainer = true, Width = 900, Height = 600, StartPosition = FormStartPosition.Manual, Location = new Point(40, 40) };
            var top = new WinForms.RibbonHost();
            RibbonGallery gallery = top.Ribbon.AddTab("Home").AddGroup("Colors").AddGallery("Color");
            for (int i = 0; i < 8; i++) gallery.Add("Item " + i);
            parent.Controls.Add(top);
            parent.Show();
            var child = new Form { MdiParent = parent, Text = "Child", Width = 500, Height = 350 };
            var inner = new WinForms.RibbonHost();
            RibbonGallery childGallery = inner.Ribbon.AddTab("Child").AddGroup("Colors").AddGallery("Color");
            for (int i = 0; i < 8; i++) childGallery.Add("Item " + i);
            child.Controls.Add(new TreeView { Dock = DockStyle.Fill });
            child.Controls.Add(inner);
            child.Show();
            Pump(600);
            check(top.Height == top.RibbonHeight && top.Height > 60, "MDI: the parent's ribbon above the children: " + top.Height);
            top.Ribbon.OpenGallery(gallery);
            Pump(500);
            check(top.IsPopupOpen, "MDI: the parent's gallery opens over the children");
            top.ClosePopup();
            Pump(300);
            inner.Ribbon.OpenGallery(childGallery);
            Pump(500);
            check(inner.IsPopupOpen, "MDI: a child's ribbon opens its gallery");
            inner.ClosePopup();
            Pump(300);
            check(!inner.IsPopupOpen, "MDI: and closes it");
            parent.Close();
        }

        private static void Pump(int milliseconds)
        {
            DateTime end = DateTime.Now.AddMilliseconds(milliseconds);
            while (DateTime.Now < end)
            {
                Application.DoEvents();
                Thread.Sleep(10);
            }
        }

        private static void SaveScreen(Form form, string path)
        {
            Rectangle r = form.Bounds;
            using (var picture = new Bitmap(r.Width, r.Height))
            {
                // BitBlt with CAPTUREBLT: the layered windows (what the ribbon opened) are in the picture too
                using (Graphics g = Graphics.FromImage(picture))
                {
                    IntPtr target = g.GetHdc();
                    IntPtr screen = GetDC(IntPtr.Zero);
                    BitBlt(target, 0, 0, r.Width, r.Height, screen, r.X, r.Y, 0x00CC0020 | 0x40000000);
                    ReleaseDC(IntPtr.Zero, screen);
                    g.ReleaseHdc(target);
                }
                picture.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            }
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern bool BitBlt(IntPtr dest, int x, int y, int width, int height, IntPtr source, int sx, int sy, int operation);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr window);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr window, IntPtr dc);
    }
}
