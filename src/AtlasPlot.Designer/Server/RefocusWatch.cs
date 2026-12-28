namespace AtlasPlot.Designer.Server
{
    /// <summary>
    /// When the code editor is to take the keyboard back: a window of F5 closed while a window of the designer was in front
    /// (the person closed it, or a new build closed it under them). One closed by a new build while the person was elsewhere
    /// (the terminal of VS Code) does not take the keyboard from there.
    /// </summary>
    internal sealed class RefocusWatch
    {
        private int windows;
        private bool designerInFront;

        /// <summary>
        /// Called a few times a second with the windows of F5 open and whether a window of the designer's process is in front
        /// now; true when a window closed since the last call while one of the designer's was in front.
        /// </summary>
        public bool Tick(int runWindows, bool designerInFrontNow)
        {
            bool refocus = runWindows < windows && designerInFront;
            windows = runWindows;
            designerInFront = runWindows > 0 && designerInFrontNow;
            return refocus;
        }
    }
}
