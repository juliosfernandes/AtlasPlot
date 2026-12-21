using System.Linq;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// What every control has: <see cref="IsEnabled"/> (a disabled control takes no input, and the mouse over it reaches
    /// nothing below) and a <see cref="ToolTip"/> shown when the mouse rests on it (by the figure's
    /// <see cref="FigureTooltipExtensions.Tooltips"/>, made when needed).
    /// </summary>
    public abstract class Control : FigureElement
    {
        private string toolTip;

        /// <summary>False to show it faded and ignore the mouse and the keys.</summary>
        public bool IsEnabled { get { return isEnabled && IsEnabledCore; } set { SetProperty(ref isEnabled, value); } }
        private bool isEnabled = true;

        /// <summary>A short text shown when the mouse rests on it (null: none).</summary>
        public string ToolTip
        {
            get { return toolTip; }
            set
            {
                toolTip = value;
                if (value != null && Figure != null) Figure.Tooltips();
            }
        }

        /// <summary>False while something else than <see cref="IsEnabled"/> disables it (a button whose command cannot run).</summary>
        protected virtual bool IsEnabledCore { get { return true; } }

        /// <summary>Asks for a frame that draws it again (<see cref="FigureElement.Invalidate"/>).</summary>
        public void InvalidateVisual() { Invalidate(); }

        internal override bool CanTakeFocus { get { return IsEnabled; } }

        /// <inheritdoc/>
        protected override int DefaultZIndex { get { return 100; } }

        /// <inheritdoc/>
        protected internal override void OnAdded()
        {
            if (toolTip != null) Figure.Tooltips();
        }
    }

    /// <summary>The tips of controls, set from outside them (<see cref="Control.ToolTip"/>).</summary>
    public static class ToolTip
    {
        /// <summary>Shows <paramref name="tip"/> when the mouse rests on <paramref name="control"/> (null: none).</summary>
        public static void SetTip(Control control, string tip) { control.ToolTip = tip; }

        /// <summary>The tip of <paramref name="control"/>, or null.</summary>
        public static string GetTip(Control control) { return control.ToolTip; }
    }
}
