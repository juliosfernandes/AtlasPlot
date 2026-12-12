namespace AtlasPlot
{
    /// <summary>Anchor of a text label relative to its pixel position.</summary>
    public enum Alignment
    {
        /// <summary>The position is the top left of the text.</summary>
        UpperLeft,
        /// <summary>The position is the top center of the text.</summary>
        UpperCenter,
        /// <summary>The position is the top right of the text.</summary>
        UpperRight,
        /// <summary>The position is the middle left of the text.</summary>
        MiddleLeft,
        /// <summary>The position is the center of the text.</summary>
        MiddleCenter,
        /// <summary>The position is the middle right of the text.</summary>
        MiddleRight,
        /// <summary>The position is the bottom left of the text.</summary>
        LowerLeft,
        /// <summary>The position is the bottom center of the text.</summary>
        LowerCenter,
        /// <summary>The position is the bottom right of the text.</summary>
        LowerRight,
    }

    /// <summary>Predefined camera orientations.</summary>
    public enum ViewPreset
    {
        /// <summary>Default oblique view (azimuth -60°, elevation 30°).</summary>
        Isometric,
        /// <summary>Looking down the Z axis: X to the right, Y up.</summary>
        XY,
        /// <summary>Looking along +Y: X to the right, Z up.</summary>
        XZ,
        /// <summary>Looking along -X: Y to the right, Z up.</summary>
        YZ,
    }
}
