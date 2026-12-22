namespace AtlasPlot.Interactivity
{
    /// <summary>The mouse cursors a figure can ask its control for (<see cref="UserInputProcessor.Cursor"/>).</summary>
    public enum FigureCursor
    {
        /// <summary>The control's usual arrow.</summary>
        Default,

        /// <summary>A cross, to draw.</summary>
        Cross,

        /// <summary>Four arrows, to move.</summary>
        Move,

        /// <summary>A double arrow up and down.</summary>
        SizeNS,

        /// <summary>A double arrow left and right.</summary>
        SizeWE,

        /// <summary>A double arrow from the top left to the bottom right.</summary>
        SizeNWSE,

        /// <summary>A double arrow from the top right to the bottom left.</summary>
        SizeNESW,

        /// <summary>To turn something (a shape's rotation handle).</summary>
        Rotate,

        /// <summary>The text cursor (I-beam).</summary>
        Text,

        /// <summary>A pointing hand.</summary>
        Hand,

        /// <summary>Not allowed here (a drag that cannot drop).</summary>
        No,
    }
}
