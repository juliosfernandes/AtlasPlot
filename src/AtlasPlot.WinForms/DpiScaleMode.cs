namespace AtlasPlot.WinForms
{
    /// <summary>Who sets the scale a control draws its figure at (<see cref="FigureControl.DpiScale"/>).</summary>
    public enum DpiScaleMode
    {
        /// <summary>The scale of the screen the control is on, also after its window moves to another screen or the setting of Windows changes.</summary>
        Automatic,
        /// <summary>The scale given to <see cref="FigureControl.DpiScale"/>, on every screen.</summary>
        Manual,
    }
}
