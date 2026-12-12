using System.Drawing;
using System.Windows.Forms;

namespace AtlasPlot.WinForms
{
    /// <summary>
    /// Windows Forms control that displays a <see cref="AtlasPlot.Figure"/>: one control for 2D, 3D and mixed figures.
    /// </summary>
    /// <remarks>Skeleton: draws a placeholder until the figure model and its renderers are in place.</remarks>
    public class FigureControl : UserControl
    {
        /// <summary>The figure shown by this control.</summary>
        public Figure Figure { get; } = new Figure();

        /// <summary>A control showing an empty figure.</summary>
        public FigureControl()
        {
            DoubleBuffered = true;
            BackColor = System.Drawing.Color.White;
        }

        /// <inheritdoc/>
        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            string text = string.IsNullOrEmpty(Figure.Title) ? "AtlasPlot" : Figure.Title;
            TextRenderer.DrawText(e.Graphics, text, Font, ClientRectangle, ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }
}
