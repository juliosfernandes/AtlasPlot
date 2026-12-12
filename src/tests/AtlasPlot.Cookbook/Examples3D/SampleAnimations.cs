using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Animations;
using AtlasPlot.Cookbook.Pages;
using AtlasPlot.Plot3D;

namespace AtlasPlot.Cookbook
{
    /// <summary>Sample animations for the player demos.</summary>
    public static class SampleAnimations
    {
        /// <summary>
        /// An aircraft flying a climbing left turn: the scene is added to <paramref name="axes"/> and the returned
        /// animation moves the aircraft (Transform keyframes) and orbits the axes' camera.
        /// </summary>
        public static Animation AircraftFlight(Axes3D axes)
        {
            Plot plot = axes.Plot;
            const double radius = 6, climb = 0.8, duration = 20, turn = 1.5 * Math.PI;

            var xs = new List<double>();
            var ys = new List<double>();
            var zs = new List<double>();
            for (int i = 0; i <= 120; i++)
            {
                double a = turn * i / 120;
                xs.Add(radius * Math.Sin(a)); ys.Add(radius - radius * Math.Cos(a)); zs.Add(climb * a);
            }
            var path = plot.Add.Scatter(xs.ToArray(), ys.ToArray(), zs.ToArray(), Colors.Gray);
            path.MarkerSize = 0;
            path.LineWidth = 1.5f;

            var aircraft = new Transform3D { Scale = new Vector3(0.9f) };
            Transforms.AddAircraft(plot, aircraft, new Color(31, 119, 180), 1f);

            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Axes.SetLimits(-7, 7, -1.5, 12.5, -2, 6);

            var animation = new Animation { Duration = duration };
            double gamma = Math.Atan2(climb, radius) * 180 / Math.PI;
            var track = animation.Transform(aircraft);
            for (int k = 0; k <= 40; k++)
            {
                double t = duration * k / 40, a = turn * k / 40;
                double bank = -35 * Math.Min(1, Math.Min(a / 0.6, (turn - a) / 0.6));   // roll in and out of the turn
                track.Add(t, TransformPose.FromEuler(
                    new Coordinates3D(radius * Math.Sin(a), radius - radius * Math.Cos(a), climb * a),
                    bank, -gamma, a * 180 / Math.PI, new Vector3(0.9f)), Easing.Linear);
            }

            animation.Camera(axes)
                .Add(0, new CameraPose(-60, 25))
                .Add(8, new CameraPose(-35, 32))
                .Add(20, new CameraPose(40, 20));
            animation.Marker(0, "Entry").Marker(5, "Turn").Marker(14, "Climb").Marker(18, "Exit");
            return animation;
        }
    }
}
