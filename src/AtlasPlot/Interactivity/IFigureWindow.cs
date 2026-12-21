namespace AtlasPlot.Interactivity
{
    /// <summary>
    /// The window a figure is shown in, as the control that shows it (WinForms, Avalonia) gives it to the figure
    /// (<see cref="Figure.Window"/>): what a <see cref="Controls.TitleBar"/> drawn in the figure needs to move, minimize,
    /// maximize and close it. In a browser there is no window, and the figure's is null.
    /// </summary>
    public interface IFigureWindow
    {
        /// <summary>True while the window is maximized.</summary>
        bool IsMaximized { get; }

        /// <summary>Starts moving the window with the mouse, as a press on its native title bar does (the button is down).</summary>
        void BeginMove();

        /// <summary>Starts resizing the window from <paramref name="edge"/> with the mouse (the button is down).</summary>
        void BeginResize(WindowEdge edge);

        /// <summary>Minimizes the window.</summary>
        void Minimize();

        /// <summary>Maximizes the window, or restores it when it is maximized.</summary>
        void ToggleMaximize();

        /// <summary>Closes the window (its own closing events can still cancel it).</summary>
        void Close();
    }

    /// <summary>An edge or a corner of a window, to resize it from.</summary>
    public enum WindowEdge
    {
        /// <summary>The left edge.</summary>
        Left,
        /// <summary>The right edge.</summary>
        Right,
        /// <summary>The top edge.</summary>
        Top,
        /// <summary>The bottom edge.</summary>
        Bottom,
        /// <summary>The top left corner.</summary>
        TopLeft,
        /// <summary>The top right corner.</summary>
        TopRight,
        /// <summary>The bottom left corner.</summary>
        BottomLeft,
        /// <summary>The bottom right corner.</summary>
        BottomRight,
    }
}
