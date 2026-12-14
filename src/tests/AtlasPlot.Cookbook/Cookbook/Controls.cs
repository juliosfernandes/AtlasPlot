using System;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Plot3D.Plottables;
using AtlasPlot.Plottables;
using AtlasPlot.Widgets;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(9, "controls", "Controls and clickable plottables", "Buttons, and plottables that react to the pointer themselves: IClickable (pressed, released, clicked) and IHoverable (the mouse comes and goes). A ControlStyle gives them a modern look: rounded corners, colors for each state, a border and a soft shadow.")]
    public static class Controls
    {
        [Recipe("Button styles", "Four presets of ControlStyle (Light, Dark, Accent, Outline), any of them changed further: here a green pill and a disabled button. Each button lights up under the mouse and sinks a little while pressed; in the image the mouse is over the second one and the third is held down.")]
        public static void ButtonStyles(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            figure.Add(new Button("Light"), new FigureRect(0.06, 0.06, 0.25, 0.09));
            figure.Add(new Button("Dark") { Style = ControlStyle.Dark() }, new FigureRect(0.37, 0.06, 0.25, 0.09));
            figure.Add(new Button("Accent") { Style = ControlStyle.Accent() }, new FigureRect(0.68, 0.06, 0.25, 0.09));
            figure.Add(new Button("Outline") { Style = ControlStyle.Outline() }, new FigureRect(0.06, 0.18, 0.25, 0.09));

            ControlStyle pill = ControlStyle.Accent(new Color(22, 163, 74));   // green, as round as it gets
            pill.CornerRadius = 100;
            figure.Add(new Button("Pill") { Style = pill }, new FigureRect(0.37, 0.18, 0.25, 0.09));
            figure.Add(new Button("Disabled") { Style = ControlStyle.Accent(), IsEnabled = false }, new FigureRect(0.68, 0.18, 0.25, 0.09));

            var input = figure.Input;
            Simulate.Move(input, new Pixel(318, 50));                    // over "Dark"
            input.Process(new LeftMouseDown(new Pixel(518, 50)));        // "Accent" held down
        }

        [Recipe("A button on the data", "A Button2D is a plottable: tied to a point of the data, it moves with pan and zoom and keeps its size on screen. Its Alignment says which part of it sits on the point (here LowerCenter, above the peak) and Clicked tells when it is clicked; the mouse is over it in the image.")]
        public static void ButtonOnData(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            double[] ys = SampleData.Sin(200, amplitude: 3);
            axes.Plot.Add.Signal(ys);
            axes.Plot.Axes.SetLimits(0, 200, -4, 5);

            var peak = new Button2D("Peak: 3.0", 50, 3)
            {
                Alignment = ScottPlot.Alignment.LowerCenter,
                OffsetY = -8,                         // a little above the point
                Style = ControlStyle.Accent(),
            };
            axes.Plot.Add.Plottable(peak);
            var marker = axes.Plot.Add.Marker(50, 3);
            marker.IsVisible = false;
            peak.Clicked += (sender, e) =>
            {
                marker.IsVisible = !marker.IsVisible;   // each click shows or hides a marker on the peak
                axes.Plot.Title(marker.IsVisible ? "marker on" : "marker off");
            };

            var input = figure.Input;
            Pixel onButton = axes.GetPixel(50, 3);
            onButton = new Pixel(onButton.X, onButton.Y - 25);   // the button is above the point
            Simulate.Click(input, onButton);
            Simulate.Move(input, onButton);
        }

        [Recipe("Clickable 3D objects", "Any 3D plottable becomes clickable by listening to its events: PointerEntered and PointerExited when the mouse comes and goes (here the sphere turns lighter), Clicked when it is pressed and released over it (here it turns orange and the title says which). Where another object covers it, the one in front gets the pointer.")]
        public static void Clickable3D(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            var normal = new Color(59, 130, 246);
            var hover = new Color(147, 197, 253);
            var chosen = new Color(249, 115, 22);
            ParametricSurface3D picked = null;
            for (int k = 0; k < 3; k++)
            {
                ParametricSurface3D ball = axes.Plot.Add.Sphere(new Coordinates3D(3 * k, 0, 0), 1, 32, 20);
                ball.SolidColor = normal;
                ball.ShowEdges = false;
                ball.LegendText = "sphere " + (k + 1);
                ball.PointerEntered += (sender, e) => { if (ball != picked) ball.SolidColor = hover; };
                ball.PointerExited += (sender, e) => { if (ball != picked) ball.SolidColor = normal; };
                ball.Clicked += (sender, e) =>
                {
                    if (picked != null) picked.SolidColor = normal;
                    picked = ball;
                    ball.SolidColor = chosen;
                    axes.Plot.Title("clicked " + ball.LegendText);
                };
            }
            axes.Plot.Axes.EqualScale = true;

            var input = figure.Input;
            Simulate.Click(input, axes.GetPixel(new Coordinates3D(0, 0, 0)));    // the first one is picked
            Simulate.Move(input, axes.GetPixel(new Coordinates3D(6, 0, 0)));     // the mouse over the third
        }

        [Recipe("A 3D push button and switch", "Game controls are 3D plottables listening to the pointer. The red button is a cylinder that sinks while pressed (Pressed and Released move its Transform, so nothing is rebuilt) and counts the clicks; the switch is a track and a knob, and a click on either flips it. In the image the switch is on and the button is held down.")]
        public static void PushButtonAndSwitch(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            axes.Plot.Axes.EqualScale = true;
            axes.Plot.Axes.SetLimits(-2, 6, -2, 2, 0, 2);

            // the push button: a dark base and a red cap on it
            var dark = new Color(55, 65, 81);
            axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0), 1.2, 0.3).SolidColor = dark;
            ParametricSurface3D cap = axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0.3), 0.9, 0.5);
            var red = new Color(220, 38, 38);
            var redLight = new Color(248, 113, 113);
            cap.SolidColor = red;
            int clicks = 0;
            cap.PointerEntered += (sender, e) => cap.SolidColor = redLight;
            cap.PointerExited += (sender, e) => cap.SolidColor = red;
            cap.Pressed += (sender, e) => cap.Transform.Translation = new Coordinates3D(0, 0, -0.3);   // sinks into the base
            cap.Released += (sender, e) => cap.Transform.Translation = new Coordinates3D(0, 0, 0);
            cap.Clicked += (sender, e) => axes.Plot.Title("clicks: " + ++clicks);

            // the switch: a track (a flattened cylinder) and a knob that slides along it
            ParametricSurface3D track = axes.Plot.Add.Cylinder(new Coordinates3D(0, 0, 0), 0.6, 0.3);
            track.Transform.Scale = new System.Numerics.Vector3(2, 1, 1);           // a stadium, 2.4 long
            track.Transform.Translation = new Coordinates3D(4, 0, 0);
            ParametricSurface3D knob = axes.Plot.Add.Sphere(new Coordinates3D(0, 0, 0.55), 0.5, 32, 20);
            knob.SolidColor = new Color(243, 244, 246);
            bool on = false;
            Action show = () =>
            {
                track.SolidColor = on ? new Color(22, 163, 74) : new Color(156, 163, 175);
                knob.Transform.Translation = new Coordinates3D(on ? 4.6 : 3.4, 0, 0);
            };
            EventHandler<ItemPointerEventArgs> flip = (sender, e) => { on = !on; show(); };
            track.Clicked += flip;
            knob.Clicked += flip;
            show();

            var input = figure.Input;
            Simulate.Click(input, axes.GetPixel(new Coordinates3D(3.4, 0, 0.6)));                    // switch on
            input.Process(new LeftMouseDown(axes.GetPixel(new Coordinates3D(0, 0, 0.8))));           // the button held down
        }
    }
}
