using System;
using AtlasPlot.Expressions;

namespace AtlasPlot.Plot3D.Plottables
{
    /// <summary>
    /// A <see cref="Surface3D"/> defined by a text expression in x and y (e.g. <c>"sinc(sqrt(x^2 + y^2))"</c>), compiled
    /// by <see cref="AlgebraicParser"/>. Changing <see cref="Expression"/>, the ranges or the resolution re-samples the
    /// grid, so a user can type functions and see them at once (the property editors of the demos work on it directly).
    /// Points where the expression is not finite (division by zero, sqrt of a negative) become holes.
    /// </summary>
    public class ExpressionSurface3D : Surface3D
    {
        private string expression;
        private Func<double, double, double> function;
        private double xMin, xMax, yMin, yMax;
        private int resolution;

        /// <summary>The surface z = <paramref name="expression"/> (in x and y) on a <paramref name="resolution"/> × <paramref name="resolution"/> grid.</summary>
        public ExpressionSurface3D(string expression, double xMin, double xMax, double yMin, double yMax, int resolution = 80)
            : base(new[] { 0.0, 1.0 }, new[] { 0.0, 1.0 }, new double[2, 2])
        {
            this.function = AlgebraicParser.Compile(expression);
            this.expression = expression;
            this.xMin = xMin; this.xMax = xMax; this.yMin = yMin; this.yMax = yMax;
            this.resolution = Math.Max(2, resolution);
            Resample();
        }

        /// <summary>z = f(x, y). An invalid expression throws (see <see cref="TrySetExpression"/>) and keeps the surface.</summary>
        public string Expression
        {
            get { return expression; }
            set
            {
                function = AlgebraicParser.Compile(value);
                expression = value;
                LastError = null;
                Resample();
            }
        }

        /// <summary>Sets the expression if it compiles; otherwise keeps the current one and returns the error message.</summary>
        public bool TrySetExpression(string text, out string error)
        {
            try
            {
                Expression = text;
                error = null;
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                LastError = error;
                return false;
            }
        }

        /// <summary>Message of the last expression that failed to compile (null after a success).</summary>
        public string LastError { get; private set; }

        /// <summary>Lower X of the sampled region (setting it samples again).</summary>
        public double XMin { get { return xMin; } set { xMin = value; Resample(); } }
        /// <summary>Upper X of the sampled region (setting it samples again).</summary>
        public double XMax { get { return xMax; } set { xMax = value; Resample(); } }
        /// <summary>Lower Y of the sampled region (setting it samples again).</summary>
        public double YMin { get { return yMin; } set { yMin = value; Resample(); } }
        /// <summary>Upper Y of the sampled region (setting it samples again).</summary>
        public double YMax { get { return yMax; } set { yMax = value; Resample(); } }

        /// <summary>Samples along each axis (2 to 400).</summary>
        public int Resolution
        {
            get { return resolution; }
            set { resolution = Math.Max(2, Math.Min(400, value)); Resample(); }
        }

        /// <summary>Changes the domain at once (one re-sampling).</summary>
        public void SetDomain(double xMin, double xMax, double yMin, double yMax)
        {
            this.xMin = xMin; this.xMax = xMax; this.yMin = yMin; this.yMax = yMax;
            Resample();
        }

        private void Resample()
        {
            int n = resolution;
            var xs = new double[n];
            var ys = new double[n];
            var zs = new double[n, n];
            for (int i = 0; i < n; i++) xs[i] = xMin + (xMax - xMin) * i / (n - 1);
            for (int j = 0; j < n; j++) ys[j] = yMin + (yMax - yMin) * j / (n - 1);
            for (int i = 0; i < n; i++)
                for (int j = 0; j < n; j++)
                {
                    double z = function(xs[i], ys[j]);
                    zs[i, j] = double.IsInfinity(z) ? double.NaN : z;
                }
            SetData(xs, ys, zs);
        }
    }
}
