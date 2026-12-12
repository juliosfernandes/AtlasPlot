namespace AtlasPlot.Plot3D
{
    /// <summary>Anchor of a text label relative to its pixel position.</summary>
    public enum Alignment
    {
        UpperLeft, UpperCenter, UpperRight,
        MiddleLeft, MiddleCenter, MiddleRight,
        LowerLeft, LowerCenter, LowerRight,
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
