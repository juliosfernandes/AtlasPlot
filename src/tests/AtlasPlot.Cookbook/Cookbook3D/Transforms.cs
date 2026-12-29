using System.Linq;
using AtlasPlot.Plot3D;
using AtlasPlot.Plot3D.Plottables;
using Color = ScottPlot.Color;
using Colors = ScottPlot.Colors;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(41, "3d-transform", "3D: Moving and rotating", "Transform places a plottable on the axes without touching its data: rotation, translation, scale and a pivot. Only a matrix changes, so large meshes can be moved every frame; parents make parts move with a body.", Section = "3D plots")]
    public static class Transforms
    {
        [Recipe("Roll, pitch and yaw", "The same race car twice: in gray as its STL file is, in color with one Transform shared by body and wheels (roll 15°, pitch −10°, yaw 35° about the middle of the car). The data is never rebuilt.")]
        public static void RollPitchYaw(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            foreach (TriSurface3D part in SampleAnimations.AddCar(plot, new Transform3D(), Colors.Gray))
                part.Opacity = 0.3f;

            var attitude = new Transform3D { Pivot = new Coordinates3D(0, 0, 0.6) };   // the middle of the car
            attitude.SetRotation(15, -10, 35);   // degrees about X, Y, Z (positive pitch lowers the nose)
            SampleAnimations.AddCar(plot, attitude, new Color(214, 39, 40));

            Frame(plot);
        }

        [Recipe("Parts that move with the body", "The car's Transform turns it and sets it on a slope; the body has its own Transform, a roll on its suspension about the axle line, whose Parent is the car's: the leaning body goes wherever the car goes.")]
        public static void Parts(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            var car = new Transform3D();
            car.SetRotation(0, -8, 30);   // uphill, heading 30°
            TriSurface3D[] parts = SampleAnimations.AddCar(plot, car, new Color(214, 39, 40));

            parts[0].Transform = new Transform3D   // the body
            {
                Parent = car,
                Pivot = new Coordinates3D(0, 0, 0.35),   // the axle line, along X
            };
            parts[0].Transform.SetRotation(6, 0, 0);   // leans to the left, as in a right-hand corner

            Frame(plot);
        }

        [Recipe("Poses along a track", "Six copies of the car around Interlagos, each placed by its own Transform: position (Translation), heading and pitch on the slope, and a scale of 8 so they can be seen (the track is drawn wider to match). ZOrder stacks the layers that lie on each other: ground 0, asphalt 1, paint 2, cars 3; each is drawn over the lower ones, whatever the depth.")]
        public static void Trajectory(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            RaceCircuit circuit = RaceCircuit.Interlagos();
            SampleAnimations.AddCircuit(plot, circuit, heightScale: 1);   // true heights: the hill is hard to see

            var palette = new ScottPlot.Palettes.Category10();
            for (int k = 0; k < 6; k++)
            {
                var pose = new Transform3D();
                SampleAnimations.Place(pose, circuit.At(circuit.LapTime * k / 6), 8, heightScale: 1);
                SampleAnimations.AddCar(plot, pose, palette.GetColor(k));
            }
            plot.Camera.Azimuth = -20;
            plot.Camera.Elevation = 38;
        }

        [Recipe("Exaggerated height, true-shaped cars", "AxisScale (1, 1, 4) stretches Z four times to show the hill the track climbs; with IgnoreAxisScale the cars keep their real proportions, pitched as the stretched slope looks.")]
        public static void ExaggeratedHeight(Figure figure)
        {
            Plot plot = figure.AddAxes3D().Plot;
            RaceCircuit circuit = RaceCircuit.Interlagos();
            SampleAnimations.AddCircuit(plot, circuit, heightScale: 4);   // sets AxisScale (1, 1, 4)

            var palette = new ScottPlot.Palettes.Category10();
            for (int k = 0; k < 6; k++)
            {
                var pose = new Transform3D();
                SampleAnimations.Place(pose, circuit.At(circuit.LapTime * k / 6), 8, heightScale: 4);
                foreach (TriSurface3D part in SampleAnimations.AddCar(plot, pose, palette.GetColor(k)))
                    part.IgnoreAxisScale = true;
            }
            plot.Camera.Azimuth = -20;
            plot.Camera.Elevation = 38;
        }

        [Recipe("Animation player", "Animation moves the car every frame and drives the camera (keyframes with a target: on the second lap it follows the car), played by AnimationPlayer on the figure with a YouTube-like control bar (PlayerOverlay, a figure element). Pan, rotate and zoom keep working while it plays.")]
        public static void Player(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            Animations.Animation animation = SampleAnimations.InterlagosLaps(axes, RaceCircuit.Interlagos());
            var player = new Animations.AnimationPlayer(figure, animation);
            figure.Add(new Animations.PlayerOverlay(player));   // over the whole figure
            player.Seek(25);   // paused on the second lap: the bar stays visible
        }

        [Recipe("Player settings menu", "ShowSettings adds a gear to the control bar; SettingsMenu lists its rows: choices (pages of options, like a combo box), on/off switches, buttons, submenus and separators, each of which can be disabled or hidden. Here speed and loop moved from the bar into the menu.")]
        public static void PlayerMenu(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            Animations.Animation animation = SampleAnimations.InterlagosLaps(axes, RaceCircuit.Interlagos());
            var player = new Animations.AnimationPlayer(figure, animation);
            var overlay = new Animations.PlayerOverlay(player)
            {
                ShowSettings = true,   // the gear
                ShowSpeed = false,     // speed and loop are in the menu instead
                ShowLoop = false,
                Speeds = new double[] { 0.5, 1, 2, 4, 8, 16 },
            };
            Surface3D ground = axes.Plot.GetPlottables<Surface3D>().First();

            overlay.SettingsMenu.Add(Animations.PlayerMenuItems.Speed(overlay));
            overlay.SettingsMenu.Add(Animations.PlayerMenuItems.Loop(player));
            overlay.SettingsMenu.Add(new Animations.MenuToggle("Show ground", () => ground.IsVisible, v => ground.IsVisible = v));
            overlay.SettingsMenu.Add(new Animations.MenuChoice("Projection", new[] { "Perspective", "Orthographic" }, axes.Plot.Camera.Orthographic ? 1 : 0, i => axes.Plot.Camera.Orthographic = i == 1));
            overlay.SettingsMenu.Add(new Animations.MenuSeparator());
            overlay.SettingsMenu.Add(Animations.PlayerMenuItems.Export(overlay, "Export video…"));
            overlay.SettingsMenu.Add(new Animations.MenuAction("Reset view", player.ResetCameraOffset) { IsEnabled = false });

            figure.Add(overlay);
            player.Seek(8);
            overlay.OpenSettings();   // shown open for the picture; normally the gear opens it
        }

        private static void Frame(Plot plot)
        {
            plot.Axes.EqualScale = true;
            plot.Axes.FillMode = AxesFillMode.Cube;
            plot.Axes.SetLimits(-3, 3, -3, 3, -1.5, 3);
            plot.Camera.Azimuth = -125;
            plot.Camera.Elevation = 25;
        }
    }
}
