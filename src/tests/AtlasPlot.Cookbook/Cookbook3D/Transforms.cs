using System;
using System.Collections.Generic;
using System.Numerics;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plot3D;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(26, "3d-transform", "3D: Moving and rotating", "Transform places a plottable on the axes without touching its data: rotation, translation, scale and a pivot. Only a matrix changes, so large meshes can be moved every frame; parents make parts move with a body.")]
    public static class Transforms
    {
        [Recipe("Roll, pitch and yaw", "The same aircraft twice: in gray as its data is, in color with one Transform shared by every part (roll 30°, pitch −15°, yaw 35° about its center of gravity). The data is never rebuilt.")]
        public static void RollPitchYaw(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            AddAircraft(plot, new Transform3D(), Colors.Gray, 0.25f);

            var attitude = new Transform3D { Pivot = new Coordinates3D(0, 0, 0) };   // center of gravity
            attitude.SetRotation(30, -15, 35);   // degrees about X, Y, Z (positive pitch lowers the nose)
            AddAircraft(plot, attitude, new Color(31, 119, 180), 1f);

            Frame(plot, 2.6);
        }

        [Recipe("Parts that move with the body", "The elevator has its own Transform, a rotation about its hinge, whose Parent is the aircraft's: turning the aircraft carries the deflected elevator along.")]
        public static void Parts(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var body = new Transform3D();
            body.SetRotation(20, -10, 30);
            List<ParametricSurface3D> parts = AddAircraft(plot, body, new Color(31, 119, 180), 1f);

            ParametricSurface3D elevator = parts[parts.Count - 1];
            elevator.SolidColor = new Color(255, 127, 14);
            elevator.Transform = new Transform3D
            {
                Parent = body,
                Pivot = new Coordinates3D(-1.45, 0, 0),   // hinge line, along Y
            };
            elevator.Transform.SetRotation(0, 25, 0);   // trailing edge (towards −X) up

            Frame(plot, 2.6);
        }

        [Recipe("Poses along a trajectory", "Six copies of the aircraft along a climbing turn: each Transform sets the position (Translation), the heading, the bank and the climb angle. In an animation, change one Transform and call Refresh on every frame.")]
        public static void Trajectory(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            ClimbingTurn(plot, false);
            plot.Axes.SetLimits(-7, 7, -1.5, 12.5, -2, 6);
        }

        [Recipe("Exaggerated height, true-shaped aircraft", "AxisScale (1, 1, 3) stretches Z three times to show a gentle climb; with IgnoreAxisScale the aircraft keep their real proportions, whatever their attitude.")]
        public static void ExaggeratedHeight(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            ClimbingTurn(plot, true);
            plot.Axes.AxisScale = new Vector3(1, 1, 3);   // one unit of Z is three times as long
            plot.Axes.SetLimits(-7, 7, -1.5, 12.5, -0.5, 4.5);
        }

        [Recipe("Animation player", "Animation keyframes for the aircraft and the camera, played by AnimationPlayer with a YouTube-like control bar (PlayerOverlay). In WinForms, PlayerPlot3D does all of this: plays, scrubs, exports GIF/MP4 and goes fullscreen; pan, rotate and zoom keep working while it plays.")]
        public static void Player(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Plot3D.Animations.Animation animation = SampleAnimations.AircraftFlight(plot);
            var player = new Plot3D.Animations.AnimationPlayer(plot, animation);
            plot.Overlays.Add(new Plot3D.Animations.PlayerOverlay(player));   // screen layer over the scene
            player.Seek(9);   // paused at 0:09: the bar stays visible

            // WinForms: playerPlot3D.Load(animation) instead (it adds the overlay, the input and the clock)
        }

        [Recipe("Player settings menu", "ShowSettings adds a gear to the control bar; SettingsMenu lists its rows: choices (pages of options, like a combo box), on/off switches, buttons, submenus and separators, each of which can be disabled or hidden. Here speed and loop moved from the bar into the menu.")]
        public static void PlayerMenu(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            Plot3D.Animations.Animation animation = SampleAnimations.AircraftFlight(plot);
            var player = new Plot3D.Animations.AnimationPlayer(plot, animation);
            var overlay = new Plot3D.Animations.PlayerOverlay(player)
            {
                ShowSettings = true,   // the gear
                ShowSpeed = false,     // speed and loop are in the menu instead
                ShowLoop = false,
            };
            AtlasPlot.Plot3D.Plottables.Scatter3D path = null;
            foreach (var p in plot.PlottableList) if (p is AtlasPlot.Plot3D.Plottables.Scatter3D) { path = (AtlasPlot.Plot3D.Plottables.Scatter3D)p; break; }

            overlay.SettingsMenu.Add(Plot3D.Animations.PlayerMenuItems.Speed(overlay, new double[] { 0.5, 1, 2, 4, 8, 16 }));
            overlay.SettingsMenu.Add(Plot3D.Animations.PlayerMenuItems.Loop(player));
            overlay.SettingsMenu.Add(new Plot3D.Animations.MenuToggle("Show trajectory", () => path.IsVisible, v => path.IsVisible = v));
            overlay.SettingsMenu.Add(new Plot3D.Animations.MenuChoice("Camera", new[] { "Animation", "Free" }, 0, i => { }));
            overlay.SettingsMenu.Add(new Plot3D.Animations.MenuSeparator());
            overlay.SettingsMenu.Add(Plot3D.Animations.PlayerMenuItems.Export(overlay, "Export video…"));
            overlay.SettingsMenu.Add(new Plot3D.Animations.MenuAction("Reset view", player.ResetCameraOffset) { IsEnabled = false });

            plot.Overlays.Add(overlay);
            player.Seek(9);
            overlay.OpenSettings();   // shown open for the picture; normally the gear opens it
        }

        private static void ClimbingTurn(Plot plot, bool trueShape)
        {
            const double radius = 6, climb = 0.8;   // climb per radian of turn
            var xs = new List<double>();
            var ys = new List<double>();
            var zs = new List<double>();
            for (int i = 0; i <= 100; i++)
            {
                double a = 1.5 * Math.PI * i / 100;
                xs.Add(radius * Math.Sin(a)); ys.Add(radius - radius * Math.Cos(a)); zs.Add(climb * a);
            }
            var path = plot.Add.Scatter(xs.ToArray(), ys.ToArray(), zs.ToArray(), Colors.Gray);
            path.MarkerSize = 0;
            path.LineWidth = 1.5f;

            double gamma = Math.Atan2(climb, radius) * 180 / Math.PI;   // climb angle
            var palette = new AtlasPlot.Palettes.Category10();
            for (int k = 0; k < 6; k++)
            {
                double a = 1.5 * Math.PI * k / 5;
                var pose = new Transform3D
                {
                    Translation = new Coordinates3D(radius * Math.Sin(a), radius - radius * Math.Cos(a), climb * a),
                    Scale = new Vector3(0.6f),
                };
                pose.SetRotation(-35, -gamma, a * 180 / Math.PI);   // left turn: left wing (+Y) down, nose up
                foreach (var part in AddAircraft(plot, pose, palette.GetColor(k), 1f))
                    part.IgnoreAxisScale = trueShape;
            }

            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Camera.Azimuth = -60;
            plot.Camera.Elevation = 25;
        }

        /// <summary>
        /// A simple aircraft made of ellipsoids, in its body frame: nose along +X, left wing along +Y, up along +Z,
        /// center of gravity at the origin. Every part gets <paramref name="transform"/>; the elevator is the last part.
        /// </summary>
        internal static List<ParametricSurface3D> AddAircraft(Plot plot, Transform3D transform, Color color, float opacity)
        {
            var parts = new List<ParametricSurface3D>
            {
                Ellipsoid(plot, new Coordinates3D(0, 0, 0), 2.0, 0.28, 0.28),        // fuselage
                Ellipsoid(plot, new Coordinates3D(0.15, 0, -0.05), 0.45, 2.3, 0.05), // wing
                Ellipsoid(plot, new Coordinates3D(-1.7, 0, 0.38), 0.32, 0.03, 0.4),  // fin
                Ellipsoid(plot, new Coordinates3D(-1.75, 0, 0.05), 0.3, 0.85, 0.03), // elevator
            };
            foreach (var part in parts)
            {
                part.Transform = transform;
                part.SolidColor = color;
                part.Opacity = opacity;
                part.ShowEdges = false;
            }
            return parts;
        }

        private static ParametricSurface3D Ellipsoid(Plot plot, Coordinates3D center, double a, double b, double c)
        {
            return plot.Add.ParametricSurface((u, v) => new Coordinates3D(
                    center.X + a * Math.Cos(u),
                    center.Y + b * Math.Sin(u) * Math.Cos(v),
                    center.Z + c * Math.Sin(u) * Math.Sin(v)),
                0, Math.PI, 0, 2 * Math.PI, 33, 33);
        }

        private static void Frame(Plot plot, double size)
        {
            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Axes.SetLimits(-size, size, -size, size, -size, size);
            plot.Camera.Azimuth = -125;
            plot.Camera.Elevation = 25;
        }
    }
}
