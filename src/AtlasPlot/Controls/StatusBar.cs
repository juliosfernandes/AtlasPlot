using System;
using System.Collections.Generic;
using System.Globalization;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;
using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// A bar of status text, usually along the bottom of the figure (<see cref="AddTo"/>): at the left what is under
    /// the mouse (the coordinates in a 2D axes, the point hit in a 3D axes), at the right the texts of
    /// <see cref="Items"/> (a tool, a count, a mode), which the application keeps up to date.
    /// </summary>
    public class StatusBar : Control, ISkiaRenderable, IPointerWatcher, IDesiredSize
    {
        internal override bool FollowsViews { get { return true; } }

        private string pointer = "";

        /// <summary>The texts at the right, left to right.</summary>
        [Content]
        public List<string> Items { get; } = new List<string>();
        /// <summary>Shows what is under the mouse at the left.</summary>
        public bool ShowPointer { get { return showPointer; } set { SetProperty(ref showPointer, value); } }
        private bool showPointer = true;
        /// <summary>How coordinates are shown (a .NET number format).</summary>
        public string ValueFormat { get { return valueFormat; } set { SetProperty(ref valueFormat, value); } }
        private string valueFormat = "0.###";
        /// <summary>Makes the text for the pixel under the mouse (null: the default, the coordinates there).</summary>
        public Func<Pixel, string> PointerText { get { return pointerText; } set { SetProperty(ref pointerText, value); } }
        private Func<Pixel, string> pointerText;
        /// <summary>Background.</summary>
        public Color Background { get { return fillColor; } set { SetProperty(ref fillColor, value); SetByHand("FillColor"); } }
        private Color fillColor = new Color(249, 250, 251);
        /// <summary>Text.</summary>
        public Color Foreground { get { return textColor; } set { SetProperty(ref textColor, value); SetByHand("TextColor"); } }
        private Color textColor = new Color(75, 85, 99);
        /// <summary>The line above the bar and between the items.</summary>
        public Color BorderBrush { get { return lineColor; } set { SetProperty(ref lineColor, value); SetByHand("LineColor"); } }
        private Color lineColor = new Color(229, 231, 235);
        /// <summary>Text size, in pixels.</summary>
        public float FontSize { get { return fontSize; } set { SetProperty(ref fontSize, value); } }
        private float fontSize = 12;
        /// <summary>Font family (null: the default font, monospaced digits read better: e.g. "Consolas").</summary>
        public string FontFamily { get { return fontName; } set { SetProperty(ref fontName, value); } }
        private string fontName;

        /// <inheritdoc/>
        public override bool IsHitTestVisible { get { return false; } }
        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 150; } }
        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(400, FontSize * 2 + 2); } }

        /// <summary>The text shown at the left now.</summary>
        public string PointerStatus { get { return pointer; } }

        /// <summary>Puts a status bar along the bottom of <paramref name="figure"/> and returns it.</summary>
        public static StatusBar AddTo(Figure figure)
        {
            var bar = new StatusBar();
            figure.Add(bar, AnchorPlacement.Bottom(float.NaN, 0));
            return bar;
        }

        private string Describe(Pixel p)
        {
            if (PointerText != null) return PointerText(p) ?? "";
            Axes axes = Figure.AxesAt(p);
            var axes2 = axes as Axes2D;
            if (axes2 != null)
            {
                ScottPlot.Coordinates c = axes2.GetCoordinates(p);
                return "x = " + c.X.ToString(ValueFormat, CultureInfo.CurrentCulture) + "   y = " + c.Y.ToString(ValueFormat, CultureInfo.CurrentCulture);
            }
            var axes3 = axes as Axes3D;
            if (axes3 != null)
            {
                HitTestResult hit = axes3.HitTest(p);
                if (hit == null) return "";
                Coordinates3D c = hit.Coordinates;
                return string.Format(CultureInfo.CurrentCulture, "x = {0}   y = {1}   z = {2}",
                    c.X.ToString(ValueFormat), c.Y.ToString(ValueFormat), c.Z.ToString(ValueFormat));
            }
            return "";
        }

        bool IPointerWatcher.Watch(UserInputProcessor input, IUserAction action)
        {
            if (!ShowPointer) return false;
            string now = pointer;
            var move = action as MouseMove;
            if (move != null) now = Describe(move.Pixel);
            else if (action is MouseLeave) now = "";
            if (now == pointer) return false;
            pointer = now;
            Invalidate();   // the bar alone changed
            return false;
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            var band = new SKRect(rect.Left, rect.Top, rect.Right, rect.Bottom);
            using (SKPaint fill = ControlPainter.Fill(Background)) canvas.DrawRect(band, fill);
            using (var line = new SKPaint { Color = ControlPainter.Sk(BorderBrush), StrokeWidth = 1 })
            {
                canvas.DrawLine(band.Left, band.Top + 0.5f, band.Right, band.Top + 0.5f, line);
                using (SKPaint text = ControlPainter.Text(FontFamily, FontSize, false, Foreground))
                {
                    if (ShowPointer && !options.Vector) ControlPainter.DrawTextMiddle(canvas, pointer, band.Left + 10, band.MidY, text);
                    text.TextAlign = SKTextAlign.Right;
                    float x = band.Right - 10;
                    for (int i = Items.Count - 1; i >= 0; i--)
                    {
                        ControlPainter.DrawTextMiddle(canvas, Items[i], x, band.MidY, text);
                        x -= text.MeasureText(Items[i]) + 10;
                        if (i > 0) canvas.DrawLine(x + 0.5f, band.Top + 5, x + 0.5f, band.Bottom - 5, line);
                        x -= 10;
                    }
                }
            }
        }
    }
}
