using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Animations;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Plottables;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;

namespace AtlasPlot.Cookbook
{
    /// <summary>The race car and circuit scenes of the transform and animation recipes.</summary>
    public static class SampleAnimations
    {
        /// <summary>Seconds of animation per lap: the real lap is played about five times faster.</summary>
        public const double LapSeconds = 20;

        /// <summary>How many times the Z axis is stretched in the circuit scenes, so the hill shows.</summary>
        public const float HeightScale = 4;

        private static readonly Color Asphalt = new Color(38, 38, 42), Grass = new Color(96, 158, 64), Paint = Colors.White;

        /// <summary>
        /// The race car (Assets/race-car-*.stl: X forward, Y left, Z up, the origin on the ground between the axles),
        /// body and wheels sharing <paramref name="transform"/>, in ZOrder 3 (over the track). Returns the body, then the wheels.
        /// </summary>
        public static TriSurface3D[] AddCar(Plot plot, Transform3D transform, Color color)
        {
            TriSurface3D body = plot.Add.Stl(SampleData.Asset("race-car-body.stl"), color);
            TriSurface3D wheels = plot.Add.Stl(SampleData.Asset("race-car-wheels.stl"), new Color(45, 45, 50));
            body.Transform = transform;
            wheels.Transform = transform;
            body.ZOrder = 3;   // over the ground, the asphalt and the paint (ZOrder 0, 1 and 2)
            wheels.ZOrder = 3;
            return new[] { body, wheels };
        }

        /// <summary>
        /// The ground (a green hill, ZOrder 0), the track (asphalt, ZOrder 1, with white edge lines, a dashed center line
        /// and the start line, ZOrder 2) and the axes set up for it: equal scale, Z stretched <see cref="HeightScale"/> times, no frame.
        /// </summary>
        public static void AddCircuit(Plot plot, RaceCircuit circuit, float heightScale = HeightScale)
        {
            Surface3D ground = plot.Add.Function(RaceCircuit.Elevation,
                RaceCircuit.XMin, RaceCircuit.XMax, RaceCircuit.YMin, RaceCircuit.YMax, 50, 70);
            ground.SolidColor = Grass;
            ground.ShowEdges = false;
            ground.ZOrder = 0;   // layers lying on each other: ground, then asphalt, then paint, then cars (ZOrder 3)

            int n = circuit.X.Length;
            var all = new bool[n];
            var dashes = new bool[n];
            for (int i = 0; i < n; i++)
            {
                all[i] = true;
                dashes[i] = circuit.Distance[i] % 24 < 10;
            }
            Ribbon(plot, circuit, i => -circuit.WidthRight[i], i => circuit.WidthLeft[i], all, Asphalt, 1);
            Ribbon(plot, circuit, i => circuit.WidthLeft[i] - 2.4, i => circuit.WidthLeft[i] - 0.8, all, Paint, 2);
            Ribbon(plot, circuit, i => -circuit.WidthRight[i] + 0.8, i => -circuit.WidthRight[i] + 2.4, all, Paint, 2);
            Ribbon(plot, circuit, i => -0.6, i => 0.6, dashes, Paint, 2);
            var start = new bool[n];
            start[0] = true;
            Ribbon(plot, circuit, i => -circuit.WidthRight[i], i => circuit.WidthLeft[i], start, Paint, 2);

            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Axes.AxisScale = new Vector3(1, 1, heightScale);
            plot.Axes.SetLimits(RaceCircuit.XMin, RaceCircuit.XMax, RaceCircuit.YMin, RaceCircuit.YMax, 0, 40);
            plot.Axes.Frameless();
        }

        // a strip along the track between two offsets from the center line (positive: left), over the segments marked
        private static void Ribbon(Plot plot, RaceCircuit c, Func<int, double> from, Func<int, double> to, bool[] segments, Color color, int zOrder)
        {
            int n = c.X.Length;
            var xs = new List<double>();
            var ys = new List<double>();
            var zs = new List<double>();
            var triangles = new List<int>();
            for (int i = 0; i < n; i++)
            {
                if (!segments[i]) continue;
                int j = (i + 1) % n, v = xs.Count;
                foreach (int k in new[] { i, j })
                    foreach (double offset in new[] { from(k), to(k) })
                    {
                        double x = c.X[k] + c.NormalX[k] * offset, y = c.Y[k] + c.NormalY[k] * offset;
                        xs.Add(x); ys.Add(y); zs.Add(RaceCircuit.Elevation(x, y));
                    }
                triangles.AddRange(new[] { v, v + 2, v + 1, v + 1, v + 2, v + 3 });
            }
            var strip = new TriSurface3D(xs.ToArray(), ys.ToArray(), zs.ToArray(), triangles.ToArray())
            {
                SolidColor = color,
                IsLit = false,
                ShowEdges = false,
                ZOrder = zOrder,
            };
            plot.Add.Plottable(strip);
        }

        /// <summary>
        /// The pose of a car <paramref name="state"/>: on the ground, pointing along the track, pitched with the slope as
        /// it looks with Z stretched <paramref name="heightScale"/> times, <paramref name="scale"/> times its real size.
        /// </summary>
        public static void Place(Transform3D car, CarState state, float scale, float heightScale = HeightScale)
        {
            car.Translation = new Coordinates3D(state.X, state.Y, state.Z);
            car.Scale = new Vector3(scale);
            double pitch = Math.Atan(heightScale * state.Grade) * 180 / Math.PI;
            car.SetRotation(0, -pitch, state.Heading);   // nose up when climbing
        }

        /// <summary>
        /// Two laps of Interlagos on <paramref name="axes"/>: the circuit and a car (8 times its size, to be seen from
        /// afar) that brakes into the corners. On the first lap the camera stays put; on the second it closes in on the
        /// car, follows it and slowly goes back, so the last frame is the first and the animation loops seamlessly.
        /// </summary>
        public static Animation InterlagosLaps(Axes3D axes, RaceCircuit circuit)
        {
            Plot plot = axes.Plot;
            AddCircuit(plot, circuit);
            var car = new Transform3D();
            foreach (TriSurface3D part in AddCar(plot, car, new Color(214, 39, 40)))
                part.IgnoreAxisScale = true;   // the car keeps its shape in the stretched axes

            var animation = new Animation { Duration = 2 * LapSeconds };
            animation.OnFrame(t => Place(car, circuit.At(LapTime(circuit, t)), 8));

            const double azimuth = -20, elevation = 38, closeZoom = 6, closeElevation = 24;
            var center = new Coordinates3D((RaceCircuit.XMin + RaceCircuit.XMax) / 2, (RaceCircuit.YMin + RaceCircuit.YMax) / 2, 20);
            KeyframeTrack<CameraPose> camera = animation.Camera(axes);
            camera.Add(0, new CameraPose(azimuth, elevation, 1, center))
                  .Add(LapSeconds, new CameraPose(azimuth, elevation, 1, center), Easing.Linear);
            const int steps = 600;   // 30 camera keys a second: the camera follows the car without lagging behind in turns
            for (int k = 1; k <= steps; k++)
            {
                double t = LapSeconds + LapSeconds * k / steps;
                // 0 = the fixed view, 1 = following the car: in over 2 s, back over the last 6 s
                double follow = SmoothStep((t - LapSeconds) / 2) * SmoothStep((2 * LapSeconds - t) / 6);
                CarState s = circuit.At(LapTime(circuit, t));
                var target = new Coordinates3D(center.X + (s.X - center.X) * follow, center.Y + (s.Y - center.Y) * follow,
                                               center.Z + (s.Z - center.Z) * follow);
                camera.Add(t, new CameraPose(azimuth, elevation + (closeElevation - elevation) * follow,
                                             Math.Exp(follow * Math.Log(closeZoom)), target), Easing.Linear);
            }
            animation.Marker(0, "Lap 1").Marker(LapSeconds, "Lap 2, following the car");
            return animation;
        }

        /// <summary>Seconds of the real lap at <paramref name="animationSeconds"/> of the animation (laps repeat).</summary>
        public static double LapTime(RaceCircuit circuit, double animationSeconds)
        {
            return animationSeconds / LapSeconds * circuit.LapTime;
        }

        private static double SmoothStep(double x)
        {
            x = Math.Max(0, Math.Min(1, x));
            return x * x * (3 - 2 * x);
        }
    }
}
