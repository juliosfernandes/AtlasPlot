namespace AtlasPlot.Controls
{
    /// <summary>A look for all the controls of a figure at once.</summary>
    public enum WidgetTheme
    {
        /// <summary>Light controls, for a light figure.</summary>
        Light,
        /// <summary>Dark controls, for a dark figure.</summary>
        Dark,
    }

    /// <summary>Applies a <see cref="WidgetTheme"/> to every control of a figure.</summary>
    public static class WidgetThemeExtensions
    {
        /// <summary>
        /// Gives every control of <paramref name="figure"/> (and its context menu, toasts and tooltips) the
        /// <see cref="WidgetTheme.Light"/> or <see cref="WidgetTheme.Dark"/> preset of its style, and leaves the axes and the
        /// background alone. Controls added later get it too. Styles changed by hand before are replaced: call it first,
        /// then change what you like. <see cref="Figure.Theme"/> does more: your own colors and font, the axes and the
        /// background too, and it keeps what you styled by hand.
        /// </summary>
        public static void ApplyWidgetTheme(this Figure figure, WidgetTheme theme)
        {
            figure.SetTheme(new Theme(theme == WidgetTheme.Dark) { StylesAxes = false }, true);
        }
    }
}
