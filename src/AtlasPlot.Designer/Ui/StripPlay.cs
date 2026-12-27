using System;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Skia;
using SkiaSharp;
using Color = ScottPlot.Color;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// The end of the strip of the tabs of the views: a thin play, as the button Run of an editor of code, on the strip's
    /// color, its top right corner round as the card's, the line under the strip going on under it.
    /// </summary>
    public sealed class StripPlay : Control, ISkiaRenderable, IInputElement, IDesiredSize
    {
        private const float Box = 22, Padding = 8;

        /// <summary>A button of the mouse alone: the keys stay with the page, no ring of focus.</summary>
        public StripPlay() { Focusable = false; }

        /// <summary>What a click does.</summary>
        public Action Play { get; set; }

        /// <summary>The look of the tabs it ends: their strip, their line.</summary>
        public TabStyle Look { get; set; } = TabStyle.Documents(true);

        /// <summary>The radius of its top right corner, as the card's (0: square).</summary>
        public float CornerRadius { get; set; }

        /// <inheritdoc/>
        public ScottPlot.PixelSize DesiredSize { get { return new ScottPlot.PixelSize(Box + 2 * Padding, Look.TabHeight); } }

        /// <summary>Where the play is, in figure pixels.</summary>
        public PixelRect PlayRect()
        {
            float cx = LastRect.Right - Padding - Box / 2, cy = LastRect.Top + Look.TabHeight / 2;
            return new PixelRect(cx - Box / 2, cx + Box / 2, cy + Box / 2, cy - Box / 2);
        }

        InputResult IInputElement.Execute(UserInputProcessor input, IUserAction action)
        {
            var button = action as IMouseButtonAction;
            if (button == null || button.Button != MouseButton.Left) return InputResult.None;
            if (button.IsPressed && Play != null) Play();
            return InputResult.Done;
        }

        private static SKColor Sk(Color c) { return new SKColor(c.R, c.G, c.B, c.A); }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            var strip = new SKRect(rect.Left, rect.Top, rect.Right, rect.Top + Look.TabHeight);
            canvas.Save();
            if (CornerRadius > 0)
                using (var round = new SKPath())
                {
                    // the top right corner round as the card's: the strip goes on to the left, under the tabs
                    round.AddRoundRect(new SKRoundRect(new SKRect(strip.Left - CornerRadius - 1, strip.Top, strip.Right, strip.Bottom + CornerRadius + 1), CornerRadius, CornerRadius));
                    canvas.ClipPath(round, SKClipOperation.Intersect, true);
                }
            using (var fill = new SKPaint { Color = Sk(Look.StripColor) }) canvas.DrawRect(strip, fill);
            using (var line = new SKPaint { Color = Sk(Look.BorderColor) }) canvas.DrawRect(new SKRect(strip.Left, strip.Bottom - 1, strip.Right, strip.Bottom), line);
            PixelRect m = PlayRect();
            var box = new SKRect(m.Left, m.Top, m.Right, m.Bottom);
            using (var pen = new SKPaint { Color = Sk(Look.SelectedTextColor), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.1f, StrokeJoin = SKStrokeJoin.Round })
            using (var path = new SKPath())
            {
                path.MoveTo(box.MidX - 3.5f, box.MidY - 5);
                path.LineTo(box.MidX + 4.5f, box.MidY);
                path.LineTo(box.MidX - 3.5f, box.MidY + 5);
                path.Close();
                canvas.DrawPath(path, pen);
            }
            canvas.Restore();
        }
    }
}
