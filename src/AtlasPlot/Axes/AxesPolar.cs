using System;

namespace AtlasPlot
{
    /// <summary>
    /// A polar axes: data given as (radius, angle in degrees), drawn by ScottPlot's polar axis (circles and spokes)
    /// with equal scales, so circles stay round. Add curves with <see cref="AddLine"/>, or convert points with
    /// <see cref="ToCoordinates"/> and use any ScottPlot plottable on <see cref="Axes2D.Plot"/>.
    /// </summary>
    public class AxesPolar : Axes2D
    {
        /// <summary>An empty polar axes; set its size with <see cref="SetRadius"/> and add lines with <see cref="AddLine"/>.</summary>
        public AxesPolar()
        {
            PolarAxis = Plot.Add.PolarAxis();
            Plot.Axes.SquareUnits();
        }

        /// <summary>The ScottPlot polar axis: its circles, spokes, rotation and direction.</summary>
        public ScottPlot.Plottables.PolarAxis PolarAxis { get; private set; }

        /// <inheritdoc/>
        public override CoordinateSystem CoordinateSystem { get { return CoordinateSystem.Polar; } }

        /// <summary>Sets the outer circle to <paramref name="radius"/>, with <paramref name="circles"/> circles and <paramref name="spokes"/> spokes.</summary>
        public void SetRadius(double radius, int circles = 5, int spokes = 12)
        {
            PolarAxis.SetCircles(radius, circles);
            PolarAxis.SetSpokes(spokes, radius * 1.1);
        }

        /// <summary>The plot coordinates of points given as radius and angle (degrees, counterclockwise from the right).</summary>
        public ScottPlot.Coordinates[] ToCoordinates(double[] radii, double[] degrees)
        {
            if (radii == null || degrees == null || radii.Length != degrees.Length)
                throw new ArgumentException("one angle per radius");
            var points = new ScottPlot.Coordinates[radii.Length];
            for (int i = 0; i < radii.Length; i++) points[i] = PolarAxis.GetCoordinates(radii[i], degrees[i]);
            return points;
        }

        /// <summary>Adds a line through points given as radius and angle (degrees).</summary>
        public ScottPlot.Plottables.Scatter AddLine(double[] radii, double[] degrees)
        {
            ScottPlot.Plottables.Scatter line = Plot.Add.Scatter(ToCoordinates(radii, degrees));
            line.MarkerSize = 0;
            return line;
        }
    }
}
