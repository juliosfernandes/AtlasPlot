using System.Collections.Generic;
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
        public bool IsEnabled { get { return isEnabled && IsEnabledCore; } set { if (SetProperty(ref isEnabled, value)) RefreshErrorsAbove(); } }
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

        #region Errors of its value

        private ValidationState validation;

        internal ValidationState ValidationOrNull { get { return validation; } }

        internal ValidationState Validation { get { return validation ?? (validation = new ValidationState(this)); } }

        /// <summary>The bindings whose target is this control: their errors are its errors.</summary>
        internal readonly List<BindingExpression> Bindings = new List<BindingExpression>(0);

        /// <summary>
        /// How it shows the errors of its value (<see cref="DataValidationErrors"/>): <see cref="Controls.ErrorDisplay.BelowField"/>,
        /// the default, a border and the message below it; <see cref="Controls.ErrorDisplay.Tip"/>, a border and an icon, the
        /// message in a tip on pointing at it or while it has the keyboard.
        /// </summary>
        public ErrorDisplay ErrorDisplay { get { return errorDisplay; } set { SetProperty(ref errorDisplay, value); OnErrorsChanged(); } }
        private ErrorDisplay errorDisplay;

        /// <summary>True while it has an error (a list: also one of its cells).</summary>
        internal virtual bool HasAnyErrors { get { return validation != null && validation.HasErrors; } }

        /// <summary>True while it shows an error (a list: also one of its cells): what a panel's HasErrors counts.</summary>
        internal virtual bool HasShownErrors { get { return validation != null && validation.Shown.Count > 0; } }

        /// <summary>No room below it for its messages (a fixed place): they show in a tip, with an icon, as <see cref="Controls.ErrorDisplay.Tip"/>.</summary>
        internal bool MessageHasNoRoom;

        /// <summary>Its errors show as a tip with an icon: chosen so, or no room below it.</summary>
        internal bool ErrorsInTip { get { return ErrorDisplay == ErrorDisplay.Tip || MessageHasNoRoom; } }

        /// <summary>True while it holds no value (an empty field): no error shows before the user has been in it and left.</summary>
        internal virtual bool IsEmptyForValidation { get { return false; } }

        /// <summary>The slot of the errors it finds itself (a pattern, a required text), shown once it was touched; null: none.</summary>
        internal virtual object OwnChecks { get { return null; } }

        /// <summary>Its own checks run again (a pattern, a required text).</summary>
        internal virtual void CheckOwn() { }

        internal virtual string ErrorFontName { get { return null; } }

        internal virtual float ErrorCornerRadius { get { return 4; } }

        /// <summary>True when its text is at the right: the icon of an error goes at the left.</summary>
        internal virtual bool ErrorIconAtLeft { get { return false; } }

        /// <summary>The height its messages take below it at <paramref name="width"/> (layout); see <see cref="ErrorDisplay"/>.</summary>
        internal float ErrorBand(float width) { return validation == null ? 0 : ValidationPainter.BandHeight(this, System.Math.Max(1, width - ErrorLabelRoom)); }

        /// <summary>The user was in it and left: its errors show.</summary>
        internal void LeftByFocus()
        {
            if (validation != null || OwnChecks != null || Bindings.Count > 0) Validation.Left();
        }

        /// <summary>Everything about its value checked now and shown (the check of a whole form).</summary>
        /// <summary>The width of the label at its left, which the border and the message of its errors leave out.</summary>
        internal virtual float ErrorLabelRoom { get { return 0; } }

        /// <summary>The width of <paramref name="label"/> and the gap after it, as the controls with a label at their left draw it.</summary>
        internal float LabelRoom(string label, string fontName, float fontSize)
        {
            if (string.IsNullOrEmpty(label)) return 0;
            using (SkiaSharp.SKPaint paint = ControlPainter.Text(fontName, fontSize, false, new ScottPlot.Color(0, 0, 0))) return paint.MeasureText(label) + 12;
        }

        /// <summary>True while it shows a message that is not an error (a cell's text refused, back to its value).</summary>
        internal virtual bool HasNotices { get { return false; } }

        internal override void CommitTyped()
        {
            foreach (BindingExpression b in Bindings.ToList()) b.WritePending();
        }

        internal virtual void ValidateNow()
        {
            foreach (BindingExpression b in Bindings.ToList()) if (b.Mode == BindingMode.TwoWay || b.Mode == BindingMode.OneWayToSource) b.Validate();
            CheckOwn();
            if (validation != null || OwnChecks != null || Bindings.Count > 0) Validation.Left();   // shown now, as if left
        }

        /// <summary>Its errors changed, or the way they show: drawn and laid out again, its containers told.</summary>
        internal void OnErrorsChanged()
        {
            Figure figure = Figure;
            bool has = HasAnyErrors || HasNotices;
            if (figure != null)
            {
                if (has) figure.ErrorElements.Add(this); else figure.ErrorElements.Remove(this);
                figure.InvalidateFrame();
            }
            Invalidate();
            for (FigureElement e = RoutingParent; e != null; e = e.RoutingParent)
            {
                var container = e as ContainerElement;
                if (container != null) container.RefreshHasErrors();
            }
        }

        #endregion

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
            if (HasAnyErrors || HasNotices) Figure.ErrorElements.Add(this);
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
