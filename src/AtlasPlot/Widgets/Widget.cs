using System.Linq;

namespace AtlasPlot.Widgets
{
    /// <summary>
    /// What every control has: <see cref="IsEnabled"/> (a disabled control takes no input, and the mouse over it reaches
    /// nothing below) and a <see cref="ToolTip"/> shown when the mouse rests on it (by the figure's
    /// <see cref="FigureTooltipExtensions.Tooltips"/>, made when needed).
    /// </summary>
    public abstract class Widget : FigureElement
    {
        private string toolTip;

        /// <summary>False to show it faded and ignore the mouse and the keys.</summary>
        public bool IsEnabled { get { return isEnabled; } set { SetProperty(ref isEnabled, value); } }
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

        internal override bool CanTakeFocus { get { return IsEnabled; } }

        /// <inheritdoc/>
        protected override int DefaultZOrder { get { return 100; } }

        /// <inheritdoc/>
        protected internal override void OnAdded()
        {
            if (toolTip != null) Figure.Tooltips();
        }
    }
}
