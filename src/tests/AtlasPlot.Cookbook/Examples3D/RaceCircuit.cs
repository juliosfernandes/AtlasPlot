using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;

namespace AtlasPlot.Cookbook
{
    /// <summary>Where the car is, which way it points and how fast it goes at one moment of a lap.</summary>
    public struct CarState
    {
        /// <summary>Position on the ground, in meters.</summary>
        public double X, Y, Z;

        /// <summary>Direction of travel, degrees from +X towards +Y.</summary>
        public double Heading;

        /// <summary>Slope along the direction of travel (rise over run): positive uphill.</summary>
        public double Grade;

        /// <summary>Speed in km/h.</summary>
        public double Speed;

        /// <summary>Distance from the start line, in meters.</summary>
        public double Distance;
    }

    /// <summary>
    /// A race circuit for the samples: the center line and widths of a real track (Interlagos, from the TUMFTM
    /// racetrack database, see Assets/README.md), drawn wider than it is, a hill under it, and a lap driven at a speed
    /// limited by the grip in the corners (a simple lap-time model: full throttle and braking at constant rates, the
    /// corner speed from the curvature), scaled to 40 km/h in the slowest corner and 350 km/h at the fastest point.
    /// Everything is in meters, X east, Y north, Z up.
    /// </summary>
    public sealed class RaceCircuit
    {
        private const double LateralGrip = 15, Acceleration = 7, Braking = 16, TopSpeed = 80;   // m/s² and m/s

        /// <summary>The slowest corner and the fastest point of the lap, in km/h: the speeds are scaled to this range.</summary>
        public const double SlowestSpeed = 40, FastestSpeed = 350;

        /// <summary>
        /// The track is drawn this many times wider than the real one (at most <see cref="MaxWidth"/> meters), so that
        /// the cars, drawn larger than life to be seen from afar, fit on it.
        /// </summary>
        public const double Widening = 2.5, MaxWidth = 36;

        private RaceCircuit(double[] x, double[] y, double[] right, double[] left)
        {
            int n = x.Length;
            X = Smooth(x, 3);
            Y = Smooth(y, 3);
            WidthRight = new double[n];
            WidthLeft = new double[n];
            for (int i = 0; i < n; i++)
            {
                double k = Math.Min(Widening, MaxWidth / (right[i] + left[i]));
                WidthRight[i] = right[i] * k;
                WidthLeft[i] = left[i] * k;
            }
            Z = new double[n];
            for (int i = 0; i < n; i++) Z[i] = Elevation(X[i], Y[i]);

            // direction of travel, and the left normal used to place the edges
            NormalX = new double[n];
            NormalY = new double[n];
            Heading = new double[n];
            for (int i = 0; i < n; i++)
            {
                double tx = X[(i + 1) % n] - X[(i + n - 1) % n], ty = Y[(i + 1) % n] - Y[(i + n - 1) % n];
                double length = Math.Sqrt(tx * tx + ty * ty);
                NormalX[i] = -ty / length;
                NormalY[i] = tx / length;
                Heading[i] = Math.Atan2(ty, tx) * 180 / Math.PI;
            }

            // distance along the center line (the last entry is the full lap)
            Distance = new double[n + 1];
            for (int i = 0; i < n; i++)
                Distance[i + 1] = Distance[i] + Math.Sqrt(Sq(X[(i + 1) % n] - X[i]) + Sq(Y[(i + 1) % n] - Y[i]));
            Length = Distance[n];

            // speed: the corner limit from the (smoothed) curvature, then accelerating out of and braking into each corner
            double[] cx = Smooth(x, 20), cy = Smooth(y, 20), curvature = new double[n];
            for (int i = 0; i < n; i++)
            {
                double dx = (cx[(i + 1) % n] - cx[(i + n - 1) % n]) / 2, dy = (cy[(i + 1) % n] - cy[(i + n - 1) % n]) / 2;
                double ddx = cx[(i + 1) % n] - 2 * cx[i] + cx[(i + n - 1) % n], ddy = cy[(i + 1) % n] - 2 * cy[i] + cy[(i + n - 1) % n];
                curvature[i] = Math.Abs(dx * ddy - dy * ddx) / Math.Pow(dx * dx + dy * dy, 1.5);
            }
            curvature = Smooth(curvature, 10);
            var v = new double[n];
            for (int i = 0; i < n; i++) v[i] = Math.Min(TopSpeed, Math.Sqrt(LateralGrip / Math.Max(curvature[i], 1e-6)));
            for (int pass = 0; pass < 3; pass++)   // around the loop a few times, so the start line joins up
            {
                for (int i = 0; i < n; i++)
                {
                    int j = (i + 1) % n;
                    v[j] = Math.Min(v[j], Math.Sqrt(v[i] * v[i] + 2 * Acceleration * (Distance[i + 1] - Distance[i])));
                }
                for (int i = n - 1; i >= 0; i--)
                {
                    int j = (i + 1) % n;
                    v[i] = Math.Min(v[i], Math.Sqrt(v[j] * v[j] + 2 * Braking * (Distance[i + 1] - Distance[i])));
                }
            }
            // the same profile, scaled so the slowest corner and the fastest point have the speeds asked for
            double vMin = double.MaxValue, vMax = 0;
            foreach (double s in v) { vMin = Math.Min(vMin, s); vMax = Math.Max(vMax, s); }
            for (int i = 0; i < n; i++)
                v[i] = (SlowestSpeed + (v[i] - vMin) / (vMax - vMin) * (FastestSpeed - SlowestSpeed)) / 3.6;
            Speed = v;

            // time at each point (the last entry is the lap time)
            Time = new double[n + 1];
            for (int i = 0; i < n; i++)
                Time[i + 1] = Time[i] + 2 * (Distance[i + 1] - Distance[i]) / (v[i] + v[(i + 1) % n]);
            LapTime = Time[n];
        }

        /// <summary>Interlagos (Autódromo José Carlos Pace, São Paulo), counter-clockwise, from the start line.</summary>
        public static RaceCircuit Interlagos()
        {
            var x = new List<double>();
            var y = new List<double>();
            var right = new List<double>();
            var left = new List<double>();
            using (var reader = new StreamReader(SampleData.Asset("interlagos.csv")))
            {
                string line;
                while ((line = reader.ReadLine()) != null)
                {
                    if (line.StartsWith("#") || line.Trim().Length == 0) continue;
                    string[] p = line.Split(',');
                    x.Add(double.Parse(p[0], CultureInfo.InvariantCulture));
                    y.Add(double.Parse(p[1], CultureInfo.InvariantCulture));
                    right.Add(double.Parse(p[2], CultureInfo.InvariantCulture));
                    left.Add(double.Parse(p[3], CultureInfo.InvariantCulture));
                }
            }
            return new RaceCircuit(x.ToArray(), y.ToArray(), right.ToArray(), left.ToArray());
        }

        /// <summary>Center line, in meters (the loop is closed: the last point joins the first).</summary>
        public double[] X { get; }
        /// <summary>Center line, in meters.</summary>
        public double[] Y { get; }
        /// <summary>Height of the ground under the center line.</summary>
        public double[] Z { get; }
        /// <summary>Track width right of the center line, as drawn (see <see cref="Widening"/>).</summary>
        public double[] WidthRight { get; }
        /// <summary>Track width left of the center line, as drawn (see <see cref="Widening"/>).</summary>
        public double[] WidthLeft { get; }
        /// <summary>Unit vector pointing left of the direction of travel.</summary>
        public double[] NormalX { get; }
        /// <summary>Unit vector pointing left of the direction of travel.</summary>
        public double[] NormalY { get; }
        /// <summary>Direction of travel at each point, in degrees.</summary>
        public double[] Heading { get; }
        /// <summary>Distance from the start line at each point; one more entry than points: the lap length.</summary>
        public double[] Distance { get; }
        /// <summary>Speed at each point, in m/s.</summary>
        public double[] Speed { get; }
        /// <summary>Time from the start line at each point; one more entry than points: the lap time.</summary>
        public double[] Time { get; }
        /// <summary>Lap length in meters.</summary>
        public double Length { get; }
        /// <summary>Lap time in seconds.</summary>
        public double LapTime { get; }

        /// <summary>The area the samples show, in meters: a margin around the track.</summary>
        public static readonly double XMin = -150, XMax = 700, YMin = -420, YMax = 820;

        /// <summary>Height of the ground: a hill whose top is near the start line, 35 m above the lake.</summary>
        public static double Elevation(double x, double y)
        {
            return 35 * Math.Exp(-(Sq(x - 50) + Sq(y)) / (2 * 350.0 * 350.0));
        }

        /// <summary>The car <paramref name="seconds"/> after crossing the start line (any time: laps repeat).</summary>
        public CarState At(double seconds)
        {
            double t = seconds % LapTime;
            if (t < 0) t += LapTime;
            int n = X.Length;
            int i = Array.BinarySearch(Time, t);
            if (i < 0) i = ~i - 1;
            i = Math.Max(0, Math.Min(n - 1, i));
            int j = (i + 1) % n;
            double f = (t - Time[i]) / (Time[i + 1] - Time[i]);

            var state = new CarState
            {
                X = X[i] + (X[j] - X[i]) * f,
                Y = Y[i] + (Y[j] - Y[i]) * f,
                Distance = Distance[i] + (Distance[i + 1] - Distance[i]) * f,
                Speed = (Speed[i] + (Speed[j] - Speed[i]) * f) * 3.6,
            };
            state.Z = Elevation(state.X, state.Y);
            double turn = Heading[j] - Heading[i];
            if (turn > 180) turn -= 360;
            if (turn < -180) turn += 360;
            state.Heading = Heading[i] + turn * f;
            double run = Distance[i + 1] - Distance[i];
            state.Grade = (Z[j] - Z[i]) / run;
            return state;
        }

        private static double Sq(double v) { return v * v; }

        // closed-loop [1 2 1]/4 smoothing, repeated
        private static double[] Smooth(double[] values, int passes)
        {
            int n = values.Length;
            var a = (double[])values.Clone();
            var b = new double[n];
            for (int p = 0; p < passes; p++)
            {
                for (int i = 0; i < n; i++) b[i] = (a[(i + n - 1) % n] + 2 * a[i] + a[(i + 1) % n]) / 4;
                double[] swap = a; a = b; b = swap;
            }
            return a;
        }
    }
}
