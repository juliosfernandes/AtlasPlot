using System;

namespace Plot3D.Colormaps
{
    public interface IColormap
    {
        string Name { get; }

        /// <summary>Color for a normalized value in [0, 1] (values outside are clamped).</summary>
        Color GetColor(double fraction);
    }

    /// <summary>Colormap defined by evenly spaced control points with linear interpolation.</summary>
    public abstract class ControlPointColormap : IColormap
    {
        private readonly Color[] points;

        protected ControlPointColormap(string name, params Color[] controlPoints)
        {
            if (controlPoints == null || controlPoints.Length < 2)
                throw new ArgumentException("At least two control points are required");
            Name = name;
            points = controlPoints;
        }

        public string Name { get; private set; }

        public Color GetColor(double fraction)
        {
            if (double.IsNaN(fraction)) return Colors.Transparent;
            fraction = MathUtil.Clamp(fraction, 0, 1);
            double pos = fraction * (points.Length - 1);
            int i = Math.Min((int)pos, points.Length - 2);
            return Color.Lerp(points[i], points[i + 1], pos - i);
        }
    }

    public class Viridis : ControlPointColormap
    {
        public Viridis() : base("Viridis",
            new Color(68, 1, 84), new Color(71, 44, 122), new Color(59, 81, 139),
            new Color(44, 113, 142), new Color(33, 144, 141), new Color(39, 173, 129),
            new Color(92, 200, 99), new Color(170, 220, 50), new Color(253, 231, 37))
        { }
    }

    public class Jet : IColormap
    {
        public string Name { get { return "Jet"; } }

        public Color GetColor(double t)
        {
            if (double.IsNaN(t)) return Colors.Transparent;
            t = MathUtil.Clamp(t, 0, 1);
            return Color.FromFloats(
                MathUtil.Clamp(1.5 - Math.Abs(4 * t - 3), 0, 1),
                MathUtil.Clamp(1.5 - Math.Abs(4 * t - 2), 0, 1),
                MathUtil.Clamp(1.5 - Math.Abs(4 * t - 1), 0, 1));
        }
    }

    public class Grayscale : ControlPointColormap
    {
        public Grayscale() : base("Grayscale", Colors.Black, Colors.White) { }
    }

    /// <summary>Maps values from a data range to a colormap.</summary>
    public struct ColormapRange
    {
        public readonly double Min, Max;

        public ColormapRange(double min, double max) { Min = min; Max = max; }

        public double Normalize(double value)
        {
            double span = Max - Min;
            return span > 0 ? (value - Min) / span : 0.5;
        }
    }
}
