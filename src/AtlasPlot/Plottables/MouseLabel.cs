using System;
using LabelStyle = ScottPlot.LabelStyle;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Plottables
{
    /// <summary>The label beside what the mouse is over: above it, inside the data area, or below it where there is no room.</summary>
    internal static class MouseLabel
    {
        /// <summary>Draws <paramref name="text"/> <paramref name="above"/> pixels over <paramref name="at"/>, or <paramref name="below"/> pixels under it.</summary>
        public static void Draw(ScottPlot.RenderPack rp, LabelStyle style, string text, Pixel at, float above, float below)
        {
            PixelRect area = rp.DataRect;
            if (string.IsNullOrEmpty(text) || !area.Contains(at)) return;
            ScottPlot.PixelSize size = style.Measure(text, rp.Paint).Size;
            ScottPlot.PixelPadding padding = style.PixelPadding;
            float w = size.Width / 2 + Math.Max(padding.Left, padding.Right) + 2, h = size.Height / 2 + Math.Max(padding.Top, padding.Bottom) + 2;
            float y = at.Y - h - above;
            if (y - h < area.Top) y = at.Y + h + below;
            float x = Math.Max(area.Left + w, Math.Min(area.Right - w, at.X));
            style.Render(rp.Canvas, new Pixel(x, y), rp.Paint, text);
        }

        /// <summary>The style such labels start with.</summary>
        public static LabelStyle NewStyle()
        {
            return new LabelStyle
            {
                FontSize = 12, Bold = true, Alignment = ScottPlot.Alignment.MiddleCenter, ForeColor = ScottPlot.Colors.Black,
                BackgroundColor = ScottPlot.Colors.White, BorderColor = new ScottPlot.Color(120, 120, 120), BorderWidth = 1, Padding = 4,
            };
        }
    }
}
