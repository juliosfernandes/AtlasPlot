using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Design;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace AtlasPlot.WinForms.Inspection
{
    /// <summary>
    /// ScottPlot colors: a swatch (over a checkerboard, for the alpha), and AtlasPlot's own color chooser
    /// (<see cref="AtlasPlot.Controls.ColorView"/>) dropped down below the row: a saturation and brightness square, hue
    /// and opacity bars and swatches. The color is kept when the drop-down closes; Escape keeps the old one.
    /// </summary>
    internal sealed class ColorEditor : UITypeEditor
    {
        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.DropDown; }

        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            var service = provider == null ? null : provider.GetService(typeof(System.Windows.Forms.Design.IWindowsFormsEditorService)) as System.Windows.Forms.Design.IWindowsFormsEditorService;
            if (service == null) return value;
            ScottPlot.Color current = value is ScottPlot.Color ? (ScottPlot.Color)value : new ScottPlot.Color(0, 0, 0, 255);
            bool cancelled = false;
            using (FigureControl chooser = MakeChooser(current, () => { cancelled = true; service.CloseDropDown(); }))
            {
                service.DropDownControl(chooser);
                if (cancelled) return value;
                var panel = chooser.Figure.Elements.OfType<AtlasPlot.Controls.ColorView>().First();
                return panel.Color;
            }
        }

        /// <summary>A small figure holding only a color panel, the size it wants.</summary>
        internal static FigureControl MakeChooser(ScottPlot.Color color, Action cancel)
        {
            var panel = new AtlasPlot.Controls.ColorView(color);
            panel.Style.CornerRadius = 0;
            panel.Style.BorderWidth = 0;
            panel.Style.ShadowColor = ScottPlot.Colors.Transparent;
            panel.CloseRequested += (s, e) => cancel();
            ScottPlot.PixelSize size = panel.Size;
            var figure = new Figure { Padding = 0 };
            figure.Add(panel, new PixelPlacement(new ScottPlot.PixelRect(0, size.Width, size.Height, 0)));
            figure.Input.DrawsContextMenus = false;
            var control = new FigureControl(FigureRendering.Skia)
            {
                Figure = figure,
                ShowContextMenu = false,
                Size = new Size((int)Math.Ceiling(size.Width), (int)Math.Ceiling(size.Height)),
            };
            return control;
        }

        public override bool GetPaintValueSupported(ITypeDescriptorContext context) { return true; }

        public override void PaintValue(PaintValueEventArgs e)
        {
            if (!(e.Value is ScottPlot.Color)) return;
            var c = (ScottPlot.Color)e.Value;
            Paint.Checkerboard(e.Graphics, e.Bounds);
            using (var brush = new SolidBrush(Color.FromArgb(c.A, c.R, c.G, c.B))) e.Graphics.FillRectangle(brush, e.Bounds);
        }
    }

    /// <summary>
    /// Fonts kept in an object of the plotting libraries (ScottPlot's FontStyle, LabelStyle, AtlasPlot's text styles):
    /// the font dialog sets its name, size, bold, italic and, where there is one, color.
    /// </summary>
    internal sealed class FontEditor : UITypeEditor
    {
        private static readonly string[] NameProps = { "Name", "FontName" };
        private static readonly string[] SizeProps = { "Size", "FontSize" };

        // an object with a writable font name and size
        public static bool Handles(Type type)
        {
            return Find(type, NameProps, typeof(string)) != null && Find(type, SizeProps, null) != null;
        }

        private static PropertyInfo Find(Type type, string[] names, Type propertyType)
        {
            foreach (string n in names)
            {
                PropertyInfo p = type.GetProperty(n, BindingFlags.Public | BindingFlags.Instance);
                if (p != null && p.GetSetMethod() != null && (propertyType == null || p.PropertyType == propertyType)
                    && (propertyType != null || p.PropertyType == typeof(float) || p.PropertyType == typeof(double)))
                    return p;
            }
            return null;
        }

        private static T Read<T>(object o, string name, T fallback)
        {
            PropertyInfo p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.PropertyType == typeof(T)) return (T)p.GetValue(o, null);
            FieldInfo f = o.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            return f != null && f.FieldType == typeof(T) ? (T)f.GetValue(o) : fallback;
        }

        private static void Write(object o, string name, object value)
        {
            PropertyInfo p = o.GetType().GetProperty(name, BindingFlags.Public | BindingFlags.Instance);
            if (p != null && p.GetSetMethod() != null && p.PropertyType == value.GetType()) { p.SetValue(o, value, null); return; }
            FieldInfo f = o.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
            if (f != null && !f.IsInitOnly && f.FieldType == value.GetType()) f.SetValue(o, value);
        }

        public override UITypeEditorEditStyle GetEditStyle(ITypeDescriptorContext context) { return UITypeEditorEditStyle.Modal; }

        public override object EditValue(ITypeDescriptorContext context, IServiceProvider provider, object value)
        {
            if (value == null) return value;
            Type t = value.GetType();
            PropertyInfo nameProp = Find(t, NameProps, typeof(string)), sizeProp = Find(t, SizeProps, null);
            if (nameProp == null || sizeProp == null) return value;
            string name = (string)nameProp.GetValue(value, null);
            float size = Convert.ToSingle(sizeProp.GetValue(value, null));
            FontStyle style = (Read(value, "Bold", false) ? FontStyle.Bold : 0) | (Read(value, "Italic", false) ? FontStyle.Italic : 0);
            Font font;
            try { font = new Font(string.IsNullOrEmpty(name) ? "Arial" : name, Math.Max(1, size), style, GraphicsUnit.Pixel); }
            catch (ArgumentException) { font = new Font(FontFamily.GenericSansSerif, Math.Max(1, size), style, GraphicsUnit.Pixel); }

            string colorName = new[] { "Color", "ForeColor" }.FirstOrDefault(n => t.GetProperty(n) != null && t.GetProperty(n).PropertyType == typeof(ScottPlot.Color));
            using (var dialog = new FontDialog { Font = font, ShowColor = colorName != null, FontMustExist = true })
            {
                if (colorName != null)
                {
                    var c = (ScottPlot.Color)t.GetProperty(colorName).GetValue(value, null);
                    dialog.Color = Color.FromArgb(c.R, c.G, c.B);
                }
                if (dialog.ShowDialog() != DialogResult.OK) return value;
                Font f = dialog.Font;
                nameProp.SetValue(value, f.Name, null);
                // the dialog speaks points; the figure, pixels (at 96 dpi)
                float pixels = f.Unit == GraphicsUnit.Pixel ? f.Size : f.SizeInPoints * 96f / 72f;
                sizeProp.SetValue(value, Convert.ChangeType(Math.Round(pixels, 1), sizeProp.PropertyType), null);
                Write(value, "Bold", f.Bold);
                Write(value, "Italic", f.Italic);
                if (colorName != null)
                {
                    var old = (ScottPlot.Color)t.GetProperty(colorName).GetValue(value, null);
                    t.GetProperty(colorName).SetValue(value, new ScottPlot.Color(dialog.Color.R, dialog.Color.G, dialog.Color.B, old.A), null);
                }
            }
            InspectorChanges.Raise(value);
            return value;
        }

        public override bool GetPaintValueSupported(ITypeDescriptorContext context) { return true; }

        public override void PaintValue(PaintValueEventArgs e)
        {
            if (e.Value == null) return;
            using (var font = new Font(FontFamily.GenericSerif, Math.Max(6, e.Bounds.Height - 3), FontStyle.Regular, GraphicsUnit.Pixel))
                TextRenderer.DrawText(e.Graphics, "A", font, e.Bounds, Color.Black, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// <summary>Line patterns drawn as a line in the list and the grid.</summary>
    internal sealed class LinePatternEditor : UITypeEditor
    {
        public override bool GetPaintValueSupported(ITypeDescriptorContext context) { return true; }

        public override void PaintValue(PaintValueEventArgs e)
        {
            if (!(e.Value is ScottPlot.LinePattern)) return;
            var p = (ScottPlot.LinePattern)e.Value;
            using (var pen = new Pen(Color.Black, 1.5f))
            {
                float[] intervals = p.Intervals;
                if (intervals != null && intervals.Length >= 2 && intervals.All(v => v > 0))
                    pen.DashPattern = intervals.Select(v => Math.Max(0.5f, v / 1.5f)).ToArray();
                float y = e.Bounds.Top + e.Bounds.Height / 2f;
                e.Graphics.DrawLine(pen, e.Bounds.Left + 1, y, e.Bounds.Right - 2, y);
            }
        }
    }

    /// <summary>Marker shapes drawn in the list and the grid (an approximation of ScottPlot's).</summary>
    internal sealed class MarkerShapeEditor : UITypeEditor
    {
        public override bool GetPaintValueSupported(ITypeDescriptorContext context) { return true; }

        public override void PaintValue(PaintValueEventArgs e)
        {
            if (!(e.Value is ScottPlot.MarkerShape)) return;
            Paint.Marker(e.Graphics, (ScottPlot.MarkerShape)e.Value, e.Bounds);
        }
    }

    /// <summary>Colormaps drawn as a gradient.</summary>
    internal sealed class ColormapEditor : UITypeEditor
    {
        public override bool GetPaintValueSupported(ITypeDescriptorContext context) { return true; }

        public override void PaintValue(PaintValueEventArgs e)
        {
            var map = e.Value as ScottPlot.IColormap;
            if (map == null) return;
            Rectangle r = e.Bounds;
            for (int x = 0; x < r.Width; x++)
            {
                ScottPlot.Color c;
                try { c = map.GetColor(r.Width < 2 ? 0 : (double)x / (r.Width - 1)); }
                catch (Exception) { return; }
                using (var pen = new Pen(Color.FromArgb(c.A, c.R, c.G, c.B))) e.Graphics.DrawLine(pen, r.Left + x, r.Top, r.Left + x, r.Bottom - 1);
            }
        }
    }

    /// <summary>Palettes drawn as their first colors.</summary>
    internal sealed class PaletteEditor : UITypeEditor
    {
        public override bool GetPaintValueSupported(ITypeDescriptorContext context) { return true; }

        public override void PaintValue(PaintValueEventArgs e)
        {
            var palette = e.Value as ScottPlot.IPalette;
            if (palette == null || palette.Colors == null || palette.Colors.Length == 0) return;
            Rectangle r = e.Bounds;
            int n = Math.Min(palette.Colors.Length, Math.Max(1, r.Width / 3));
            for (int i = 0; i < n; i++)
            {
                ScottPlot.Color c = palette.Colors[i];
                int x0 = r.Left + r.Width * i / n, x1 = r.Left + r.Width * (i + 1) / n;
                using (var brush = new SolidBrush(Color.FromArgb(c.A, c.R, c.G, c.B))) e.Graphics.FillRectangle(brush, x0, r.Top, x1 - x0, r.Height);
            }
        }
    }

    /// <summary>Small drawings shared by the editors.</summary>
    internal static class Paint
    {
        public static void Checkerboard(Graphics g, Rectangle r)
        {
            g.FillRectangle(Brushes.White, r);
            for (int y = r.Top; y < r.Bottom; y += 4)
                for (int x = r.Left + ((y - r.Top) / 4 % 2) * 4; x < r.Right; x += 8)
                    g.FillRectangle(Brushes.LightGray, x, y, Math.Min(4, r.Right - x), Math.Min(4, r.Bottom - y));
        }

        public static void Marker(Graphics g, ScottPlot.MarkerShape shape, Rectangle bounds)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            float s = Math.Min(bounds.Width, bounds.Height) - 4, cx = bounds.Left + bounds.Width / 2f, cy = bounds.Top + bounds.Height / 2f, h = s / 2;
            var box = new RectangleF(cx - h, cy - h, s, s);
            string name = shape.ToString();
            bool filled = name.StartsWith("Filled");
            using (var pen = new Pen(Color.Black, 1.2f))
            using (var brush = new SolidBrush(Color.FromArgb(31, 119, 180)))
            {
                Action<PointF[]> poly = pts => { if (filled) g.FillPolygon(brush, pts); else g.DrawPolygon(pen, pts); };
                if (name.Contains("Circle"))
                {
                    if (filled) g.FillEllipse(brush, box); else g.DrawEllipse(pen, box);
                    if (name.EndsWith("Dot")) g.FillEllipse(Brushes.Black, cx - 1.5f, cy - 1.5f, 3, 3);
                    if (name.EndsWith("Cross")) { g.DrawLine(pen, cx - h, cy, cx + h, cy); g.DrawLine(pen, cx, cy - h, cx, cy + h); }
                    if (name.EndsWith("Eks")) { float d = h * 0.7f; g.DrawLine(pen, cx - d, cy - d, cx + d, cy + d); g.DrawLine(pen, cx - d, cy + d, cx + d, cy - d); }
                    if (name.Contains("LineLeft")) g.DrawLine(pen, cx - h - 3, cy, cx - h, cy);
                    if (name.Contains("LineRight")) g.DrawLine(pen, cx + h, cy, cx + h + 3, cy);
                }
                else if (name.Contains("Square")) { if (filled) g.FillRectangle(brush, box); else g.DrawRectangle(pen, box.X, box.Y, box.Width, box.Height); }
                else if (name.Contains("TriangleUp") || name.StartsWith("TriangleWith")) poly(new[] { new PointF(cx, cy - h), new PointF(cx + h, cy + h), new PointF(cx - h, cy + h) });
                else if (name.Contains("TriangleDown")) poly(new[] { new PointF(cx, cy + h), new PointF(cx + h, cy - h), new PointF(cx - h, cy - h) });
                else if (name.Contains("Diamond")) poly(new[] { new PointF(cx, cy - h), new PointF(cx + h, cy), new PointF(cx, cy + h), new PointF(cx - h, cy) });
                else if (shape == ScottPlot.MarkerShape.Eks || shape == ScottPlot.MarkerShape.Asterisk)
                {
                    g.DrawLine(pen, cx - h, cy - h, cx + h, cy + h);
                    g.DrawLine(pen, cx - h, cy + h, cx + h, cy - h);
                    if (shape == ScottPlot.MarkerShape.Asterisk) g.DrawLine(pen, cx - h, cy, cx + h, cy);
                }
                else if (shape == ScottPlot.MarkerShape.Cross) { g.DrawLine(pen, cx - h, cy, cx + h, cy); g.DrawLine(pen, cx, cy - h, cx, cy + h); }
                else if (shape == ScottPlot.MarkerShape.VerticalBar) g.DrawLine(pen, cx, cy - h, cx, cy + h);
                else if (shape == ScottPlot.MarkerShape.HorizontalBar) g.DrawLine(pen, cx - h, cy, cx + h, cy);
                else if (shape == ScottPlot.MarkerShape.TriUp || shape == ScottPlot.MarkerShape.TriDown)
                {
                    float sign = shape == ScottPlot.MarkerShape.TriUp ? -1 : 1;
                    g.DrawLine(pen, cx, cy, cx, cy + sign * h);
                    g.DrawLine(pen, cx, cy, cx - h * 0.87f, cy - sign * h * 0.5f);
                    g.DrawLine(pen, cx, cy, cx + h * 0.87f, cy - sign * h * 0.5f);
                }
                else if (shape == ScottPlot.MarkerShape.HashTag)
                {
                    float d = h / 2;
                    g.DrawLine(pen, cx - d, cy - h, cx - d, cy + h); g.DrawLine(pen, cx + d, cy - h, cx + d, cy + h);
                    g.DrawLine(pen, cx - h, cy - d, cx + h, cy - d); g.DrawLine(pen, cx - h, cy + d, cx + h, cy + d);
                }
                // None: nothing
            }
        }
    }
}
