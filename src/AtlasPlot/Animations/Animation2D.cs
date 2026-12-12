namespace AtlasPlot.Animations
{
    /// <summary>Animation tracks for 2D axes (not in the netstandard2.0 build, which has no 2D axes).</summary>
    public static class Animation2D
    {
        /// <summary>Keyframes for the limits of a 2D axes (each edge interpolated): a zoom or a pan over time.</summary>
        public static KeyframeTrack<ScottPlot.AxisLimits> Limits(this Animation animation, Axes2D axes)
        {
            var track = new KeyframeTrack<ScottPlot.AxisLimits>(
                (a, b, f) => new ScottPlot.AxisLimits(
                    Animation.Lerp(a.Left, b.Left, f), Animation.Lerp(a.Right, b.Right, f),
                    Animation.Lerp(a.Bottom, b.Bottom, f), Animation.Lerp(a.Top, b.Top, f)),
                limits => axes.Plot.Axes.SetLimits(limits));
            animation.Tracks.Add(track);
            return track;
        }
    }
}
