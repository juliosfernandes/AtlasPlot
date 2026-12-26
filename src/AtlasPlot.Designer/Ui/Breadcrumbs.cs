using System;
using System.Collections.Generic;
using AtlasPlot.Controls;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>A part of the <see cref="Breadcrumbs"/>: a node on the way to the one selected.</summary>
    public sealed class Crumb
    {
        /// <summary>The name shown.</summary>
        public string Text { get; set; }

        /// <summary>The icon before it (null: none).</summary>
        public IconSource Icon { get; set; }

        /// <summary>What it stands for (a node of the view).</summary>
        public object Tag { get; set; }
    }

    /// <summary>
    /// The way to the control selected, as an editor of code shows the way to the symbol under the cursor: the view, the
    /// panels it is in, the control, each with its icon, a chevron between them; a click on one opens the menu the view
    /// gives (<see cref="Clicked"/>: the controls of that level, to go to one).
    /// </summary>
    public sealed class Breadcrumbs : Control, ISkiaRenderable, IInputElement, IHoverable, IDesiredSize
    {
        private const float BarHeight = 22, PaddingX = 10, IconSize = 16, IconGap = 4, ChevronWidth = 16;
        private int hover = -1;

        /// <summary>The parts, from the view to the control selected.</summary>
        public List<Crumb> Crumbs { get; } = new List<Crumb>();

        /// <summary>A part was clicked: its index, and where its menu goes (under it).</summary>
        public event EventHandler<Tuple<int, Pixel>> Clicked;

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(200, BarHeight); } }

        private static bool Dark { get { return Fluent.Dark; } }

        // Visual Studio Code's breadcrumb.foreground, focusForeground, and the icon of the chevron
        private static Color Ink { get { return Dark ? new Color(0xCC, 0xCC, 0xCC, 0xCC) : new Color(0x61, 0x61, 0x61, 0xCC); } }
        private static Color HoverInk { get { return Dark ? new Color(0xE0, 0xE0, 0xE0) : new Color(0x4E, 0x4E, 0x4E); } }

        private static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        private static SKPaint TextPaint(Color c)
        {
            return new SKPaint
            {
                IsAntialias = true,
                SubpixelText = true,
                LcdRenderText = true,
                Color = Sk(c),
                TextSize = 13,
                Typeface = SKTypeface.FromFamilyName("Segoe UI"),
            };
        }

        /// <summary>Where a part is, in figure pixels.</summary>
        public PixelRect CrumbRect(int index)
        {
            float x = LastRect.Left + PaddingX;
            using (SKPaint text = TextPaint(Ink))
                for (int i = 0; i < Crumbs.Count; i++)
                {
                    float w = (Crumbs[i].Icon != null ? IconSize + IconGap : 0) + text.MeasureText(Crumbs[i].Text ?? "");
                    if (i == index) return new PixelRect(x, x + w, LastRect.Top + BarHeight, LastRect.Top);
                    x += w + ChevronWidth;
                }
            return default(PixelRect);
        }

        private int CrumbAt(Pixel p)
        {
            if (p.Y < LastRect.Top || p.Y > LastRect.Top + BarHeight) return -1;
            for (int i = 0; i < Crumbs.Count; i++)
            {
                PixelRect r = CrumbRect(i);
                if (p.X >= r.Left - 2 && p.X <= r.Right + 2) return i;
            }
            return -1;
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var move = action as MouseMove;
            if (move != null)
            {
                int h = CrumbAt(move.Pixel);
                if (h != hover) { hover = h; Invalidate(); }
                return InputResult.None;
            }
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != MouseButton.Left) return InputResult.None;
            int at = CrumbAt(button.Pixel);
            if (at < 0) return InputResult.None;
            if (!button.IsPressed)
            {
                PixelRect r = CrumbRect(at);
                EventHandler<Tuple<int, Pixel>> clicked = Clicked;
                if (clicked != null) clicked(this, Tuple.Create(at, new Pixel(r.Left, r.Bottom)));
            }
            return InputResult.Done;
        }

        void IHoverable.OnPointerEntered(ItemPointerEventArgs e) { }

        void IHoverable.OnPointerExited(ItemPointerEventArgs e)
        {
            if (hover < 0) return;
            hover = -1;
            Invalidate();
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            canvas.Save();
            canvas.ClipRect(new SKRect(rect.Left, rect.Top, rect.Right, rect.Top + BarHeight));
            float mid = rect.Top + BarHeight / 2;
            using (SKPaint probe = TextPaint(Ink))
            {
                SKFontMetrics m;
                probe.GetFontMetrics(out m);
                float baseline = mid - (m.Ascent + m.Descent) / 2;
                for (int i = 0; i < Crumbs.Count; i++)
                {
                    PixelRect r = CrumbRect(i);
                    Color ink = i == hover || i == Crumbs.Count - 1 ? HoverInk : Ink;
                    float x = r.Left;
                    if (Crumbs[i].Icon != null)
                    {
                        Crumbs[i].Icon.Draw(canvas, new SKRect(x, mid - IconSize / 2, x + IconSize, mid + IconSize / 2), ink);
                        x += IconSize + IconGap;
                    }
                    using (SKPaint text = TextPaint(ink)) canvas.DrawText(Crumbs[i].Text ?? "", x, baseline, text);
                    if (i == Crumbs.Count - 1) break;
                    // the chevron to the next
                    float cx = r.Right + ChevronWidth / 2;
                    using (var pen = new SKPaint { Color = Sk(Ink), IsAntialias = true, StrokeWidth = 1.1f, Style = SKPaintStyle.Stroke, StrokeCap = SKStrokeCap.Round })
                    {
                        canvas.DrawLine(cx - 1.5f, mid - 3.5f, cx + 2, mid, pen);
                        canvas.DrawLine(cx + 2, mid, cx - 1.5f, mid + 3.5f, pen);
                    }
                }
            }
            canvas.Restore();
        }
    }
}
