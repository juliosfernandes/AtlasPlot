using System.ComponentModel;
using AtlasPlot.Controls;
using AtlasPlot.Design;
using AtlasPlot.Skia;
using ScottPlot;
using SkiaSharp;

namespace AtlasPlot.Examples.Controls
{
    /// <summary>What a <see cref="StatusBadge"/> says.</summary>
    public enum RunStatus
    {
        /// <summary>Not run yet.</summary>
        Idle,
        /// <summary>Running.</summary>
        Running,
        /// <summary>Done.</summary>
        Done,
        /// <summary>Stopped by an error.</summary>
        Failed,
    }

    /// <summary>
    /// A pill with a dot and a word, colored by <see cref="Status"/>. It lives in a library of its own: the designer finds it
    /// through the reference of the project and offers it in its toolbox.
    /// </summary>
    [ToolboxGroup("Runs")]
    [ToolboxIcon("Icons.badge.svg")]
    [Description("The status of a run, as a colored pill")]
    public class StatusBadge : Control, ISkiaRenderable, IDesiredSize
    {
        private RunStatus status = RunStatus.Idle;
        private string text;

        /// <summary>The status shown.</summary>
        [Category("Status"), DefaultValue(RunStatus.Idle), Description("Sets the color: gray, blue, green or red")]
        public RunStatus Status { get { return status; } set { SetProperty(ref status, value); } }

        /// <summary>The word shown (null: the name of the status).</summary>
        [Category("Status"), DesignerCaption, Description("The word shown; empty: the name of the status")]
        public string Text { get { return text; } set { SetProperty(ref text, value); } }

        /// <summary>When the status was set last (set by the program: not in the designer).</summary>
        [Browsable(false)]
        public System.DateTime Since { get; set; }

        private string Shown { get { return string.IsNullOrEmpty(text) ? status.ToString() : text; } }

        private SKColor Tint
        {
            get
            {
                switch (status)
                {
                    case RunStatus.Running: return new SKColor(37, 99, 235);
                    case RunStatus.Done: return new SKColor(22, 163, 74);
                    case RunStatus.Failed: return new SKColor(220, 38, 38);
                    default: return new SKColor(107, 114, 128);
                }
            }
        }

        /// <inheritdoc/>
        public PixelSize DesiredSize
        {
            get
            {
                using (var font = new SKPaint { TextSize = 12 }) return new PixelSize(font.MeasureText(Shown) + 34, 24);
            }
        }

        /// <inheritdoc/>
        public void Render(SKCanvas canvas, PixelRect rect, SkiaRenderOptions options)
        {
            SKColor tint = Tint;
            float h = System.Math.Min(rect.Height, 24), top = rect.Top + (rect.Height - h) / 2;
            var pill = SKRect.Create(rect.Left, top, System.Math.Min(rect.Width, DesiredSize.Width), h);
            using (var fill = new SKPaint { IsAntialias = true, Color = tint.WithAlpha(36) })
            using (var dot = new SKPaint { IsAntialias = true, Color = tint })
            using (var word = new SKPaint { IsAntialias = true, Color = tint, TextSize = 12, FakeBoldText = true })
            {
                canvas.DrawRoundRect(pill, h / 2, h / 2, fill);
                canvas.DrawCircle(pill.Left + 12, pill.MidY, 4, dot);
                canvas.DrawText(Shown, pill.Left + 22, pill.MidY + 4, word);
            }
        }
    }
}
