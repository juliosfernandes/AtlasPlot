using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Overlays;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Interactivity.Responses;
using AtlasPlot.Controls;
using AtlasPlot.Plottables;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    // These recipes feed mouse actions to the figure's UserInputProcessor by hand, as a control does, so the docs can
    // show each step. In an application the control (FigureControl) owns the processor and passes it the real mouse.
    [CookbookCategory(5, "interaction", "Mouse and keyboard", "One UserInputProcessor per figure turns mouse and keyboard actions into intents (pan, zoom, rotate, zoom to a rectangle, select, ...) for the axes under the mouse. Every step can be intercepted or replaced.")]
    public static class Interaction
    {
        [Recipe("Menus in another language", "The library's own texts (the menus, the tips of its toolbars, the titles of its dialogs, what a screen reader says) are in the language of the program, CultureInfo.CurrentUICulture, or in Localization.Culture. Portuguese comes with it; Localization.Add brings the texts of another language, by their English ones (Localization.Texts lists them). What is not translated stays in English.")]
        public static void Translation(Figure figure)
        {
            Localization.Add("fr", new Dictionary<string, string>
            {
                { "Autoscale", "Mise à l'échelle" },
                { "Autoscale all axes", "Mettre tous les axes à l'échelle" },
            });
            Localization.Culture = new System.Globalization.CultureInfo("fr");

            figure.AddAxes2D().Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            Simulate.RightClick(figure.Input, new Pixel(250, 150));

            Localization.Culture = null;   // here only: the other recipes are in the language of the program
        }

        [Recipe("Zoom rectangle", "Drag with the left button from left to right: a translucent green rectangle follows the mouse, and releasing zooms to it.")]
        public static void ZoomRectangle(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            var input = figure.Input;
            input.Process(new LeftMouseDown(new Pixel(220, 120)));
            input.Process(new MouseMove(new Pixel(430, 330)));   // still dragging: the rectangle is shown
        }

        [Recipe("Zoomed to the rectangle", "Releasing the button ends the gesture: the rectangle disappears and the axes shows what was inside it.")]
        public static void ZoomedIn(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            var input = figure.Input;
            input.Process(new LeftMouseDown(new Pixel(220, 120)));
            input.Process(new MouseMove(new Pixel(430, 330)));
            input.Process(new LeftMouseUp(new Pixel(430, 330)));
        }

        [Recipe("Reset rectangle", "The same drag from right to left draws a red rectangle; releasing it resets the view (autoscale).")]
        public static void ResetRectangle(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            var input = figure.Input;
            input.Process(new LeftMouseDown(new Pixel(430, 330)));
            input.Process(new MouseMove(new Pixel(220, 120)));
        }

        [Recipe("Selection rectangle", "With Ctrl held the rectangle selects what is inside it (left to right, blue) or deselects it (right to left, gray), in axes whose items support it.")]
        public static void SelectionRectangle(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.ScatterPoints(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));

            var input = figure.Input;
            input.Process(new KeyDown(Key.Control));
            input.Process(new LeftMouseDown(new Pixel(250, 150)));
            input.Process(new MouseMove(new Pixel(420, 320)));
        }

        [Recipe("Zoom to a rectangle in 3D", "In a 3D axes the rectangle zoom centers the view on the rectangle and fits its larger side to the view.")]
        public static void ZoomRectangle3D(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 50, 50);

            var input = figure.Input;
            input.Process(new LeftMouseDown(new Pixel(280, 100)));
            input.Process(new MouseMove(new Pixel(420, 230)));
            input.Process(new LeftMouseUp(new Pixel(420, 230)));
        }

        [Recipe("Cancel an action", "ActionStarting runs before every action: setting Cancel stops it. Here the right drag that would rotate the 3D view does nothing.")]
        public static void CancelAction(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            axes.Plot.Add.Function(SampleData.Peaks, -3, 3, -3, 3, 40, 40);

            var input = figure.Input;
            input.ActionStarting += (sender, e) =>
            {
                if (e.Intent == FigureIntent.Rotate) e.Cancel = true;
            };

            input.Process(new RightMouseDown(new Pixel(300, 240)));
            input.Process(new MouseMove(new Pixel(500, 240)));
            input.Process(new RightMouseUp(new Pixel(500, 240)));
        }

        [Recipe("Replace what an intent does", "DefaultActions maps each intent to the code that does it. Replacing AutoScale makes the middle click (and the reset rectangle) go to fixed limits instead.")]
        public static void ReplaceDefaultAction(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            var input = figure.Input;
            input.SetDefaultAction(FigureIntent.AutoScale, e =>
            {
                axes.Plot.Axes.SetLimits(0, 100, -5, 5);
                e.Changed = true;
            });

            input.Process(new MiddleMouseDown(new Pixel(320, 240)));
            input.Process(new MiddleMouseUp(new Pixel(320, 240)));   // a middle click
        }

        [Recipe("React after an action", "ActionCompleted reports every action that was done: its intent, its axes and its values. Here it writes the zoom rectangle into the title.")]
        public static void AfterAction(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            var input = figure.Input;
            input.ActionCompleted += (sender, e) =>
            {
                if (e.Intent == FigureIntent.ZoomToRectangle)
                    axes.Plot.Title(string.Format("zoomed to a {0:0} x {1:0} px rectangle", e.Rectangle.Width, e.Rectangle.Height));
            };

            input.Process(new LeftMouseDown(new Pixel(150, 150)));
            input.Process(new MouseMove(new Pixel(400, 300)));
            input.Process(new LeftMouseUp(new Pixel(400, 300)));
        }
    
        [Recipe("A button in the figure", "Everything in a figure is a FigureElement: axes, overlays and widgets. A Button is placed like an axes, drawn over it, and gets the clicks over it before any gesture.")]
        public static void ButtonInFigure(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            axes.Plot.Axes.SetLimits(40, 90, 0, 4);   // zoomed in

            var reset = figure.Add(new Button("Reset view"), new FigureRect(0.8, 0.02, 0.17, 0.07));
            reset.Click += (sender, e) =>
            {
                axes.AutoScale();
                axes.Plot.Title("the button reset the view");
            };

            var input = figure.Input;
            input.Process(new LeftMouseDown(new Pixel(570, 33)));   // on the button
            input.Process(new LeftMouseUp(new Pixel(570, 33)));
        }

        [Recipe("A new intent: a button in the axes", "An application can add intents. Here PressButton is bound to the left click, before selection: its action hit-tests a rectangle drawn with ScottPlot and counts the clicks on it. A click elsewhere changes nothing, so it goes on to the next binding and selects as usual.")]
        public static void NewIntent(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Rectangle(2, 6, 2, 4);
            var label = axes.Plot.Add.Text("clicked 0 times", 4, 3);
            label.LabelAlignment = ScottPlot.Alignment.MiddleCenter;
            axes.Plot.Axes.SetLimits(0, 8, 0, 6);

            var pressButton = new FigureIntent("PressButton");
            var input = figure.Input;
            input.Bindings.BindFirst(Gesture.Click(MouseButton.Left), pressButton);   // before SelectItem
            int clicks = 0;
            input.SetDefaultAction(pressButton, e =>
            {
                ScottPlot.Coordinates c = axes.GetCoordinates(e.Pixel);
                if (e.Target != axes || c.X < 2 || c.X > 6 || c.Y < 2 || c.Y > 4) return;   // not on the button
                label.LabelText = "clicked " + (++clicks) + " times";
                e.Changed = true;
            });

            for (int i = 0; i < 3; i++) Simulate.Click(input, axes.GetPixel(4, 3));
        }

        [Recipe("An intent that cancels others", "A click on the lock (a new intent, ToggleLock) locks the view; while it is locked, ActionStarting cancels every intent that would move it. Here the wheel zoom after the click does nothing.")]
        public static void LockView(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));
            var lockText = axes.Plot.Add.Text("unlocked", 5, 1.6);
            bool locked = false;

            var toggleLock = new FigureIntent("ToggleLock");
            var input = figure.Input;
            input.Bindings.BindFirst(Gesture.Click(MouseButton.Left), toggleLock);
            input.SetDefaultAction(toggleLock, e =>
            {
                if (axes.GetPixel(5, 1.6).DistanceFrom(e.Pixel) > 30) return;   // not on the lock
                locked = !locked;
                lockText.LabelText = locked ? "locked" : "unlocked";
                e.Changed = true;
            });
            var moves = new[] { FigureIntent.Pan, FigureIntent.Zoom, FigureIntent.ZoomToRectangle, FigureIntent.AutoScale };
            input.ActionStarting += (sender, e) =>
            {
                if (!locked || !moves.Contains(e.Intent)) return;
                e.Cancel = true;
                axes.Plot.Title(e.Intent + " cancelled: the view is locked");
            };

            Simulate.Click(input, axes.GetPixel(5, 1.6));
            input.Process(new MouseWheelUp(axes.GetPixel(50, 0)));   // cancelled: the view stays as it was
        }

        [Recipe("The gestures and their intents", "input.Bindings lists which gesture performs which intent; these are the defaults. Each line is a GestureBinding: a gesture (button or key, with Ctrl, Shift or Alt) and an intent.")]
        public static void ListBindings(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            var input = figure.Input;
            axes.Plot.Add.Annotation(string.Join("\n", input.Bindings.Select(binding => binding.ToString())));
        }

        [Recipe("Zoom, pan and select buttons, for a phone", "An AxesToolbar puts buttons in the corner of the axes, as MATLAB's axes toolbar: select, pan and zoom to a rectangle are modes, what a drag does with the mouse and with one finger (UserInputProcessor.DragMode), shown pressed while on and turned off by a second press; the house fits the view to the data. On a phone a finger alone cannot hold Ctrl or a second button, so the modes give it every drag; two fingers still pinch and pan. ButtonSize 44 makes the buttons as large as a fingertip. Here the select mode is on and a drag selected the points in its rectangle.")]
        public static void PhoneToolbar(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            Scatter2D points = axes.Plot.Add.Scatter2D(SampleData.RandomNormal(1, 300), SampleData.RandomNormal(2, 300));
            points.SelectionChanged += (s, e) => axes.Plot.Title(points.SelectedIndices.Count + " points selected");
            AxesToolbar toolbar = AxesToolbar.AddTo(axes);
            toolbar.ButtonSize = 44;

            toolbar.Press(AxesToolbarButtons.Select);   // as a tap on the first button
            Simulate.Drag(figure.Input, axes.GetPixel(-1.2, 1.5), axes.GetPixel(0.8, -0.5));   // a drag across the cloud
        }

        [Recipe("Change which gesture does what", "Bind any gesture to any intent: here Shift + left drag pans, a double click autoscales and so does the R key, while the left drag keeps its zoom rectangle. The image shows the view after a Shift + left drag.")]
        public static void Rebind(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));

            var input = figure.Input;
            input.Bindings.Bind(Gesture.Drag(MouseButton.Left, Modifiers.Shift), FigureIntent.Pan);
            input.Bindings.Bind(Gesture.DoubleClick(MouseButton.Left), FigureIntent.AutoScale);
            input.Bindings.Bind(Gesture.KeyPress('R'), FigureIntent.AutoScale);

            Simulate.Drag(input, new Pixel(420, 240), new Pixel(260, 240), Key.Shift);
        }

        [Recipe("A drag intent of your own", "An intent says what kind of drag it is: continuous (like Pan), a rectangle (like ZoomToRectangle) or an item (like DragItem). Measure is a rectangle intent on Shift + left drag, with its own rectangle style; its action writes the size of the rectangle in data units.")]
        public static void MeasureIntent(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(100, amplitude: 2));

            var measure = new FigureIntent("Measure", drag: DragKind.Rectangle);
            var input = figure.Input;
            input.Bindings.Bind(Gesture.Drag(MouseButton.Left, Modifiers.Shift), measure);
            input.SetRectangleStyle(measure, new RectangleStyle(new Color(255, 140, 0, 40), new Color(255, 140, 0), 2));
            input.SetDefaultAction(measure, e =>
            {
                ScottPlot.Coordinates a = axes.GetCoordinates(new Pixel(e.Rectangle.Left, e.Rectangle.Bottom));
                ScottPlot.Coordinates b = axes.GetCoordinates(new Pixel(e.Rectangle.Right, e.Rectangle.Top));
                axes.Plot.Title(string.Format("width = {0:0.0}   height = {1:0.00}", b.X - a.X, b.Y - a.Y));
                e.Changed = true;
            });

            Simulate.Drag(input, axes.GetPixel(20, 0), axes.GetPixel(45, 1.5), Key.Shift);
        }

        [Recipe("Zoom one axis with the wheel", "The wheel over the data area zooms both axes around the mouse; over an axis (its tick labels or its label) it zooms that axis only, as MATLAB and many plotting tools do, also a second Y axis on the right. PartAt tells which part of an axes is under a pixel: the data area, the tick labels or the label of an axis (and which axis), the title, or a margin. Here three notches over the left axis: only Y zoomed in.")]
        public static void ZoomOneAxis(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            axes.Plot.Axes.Left.Label.Text = "amplitude";

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
            Pixel overLeftAxis = new Pixel(axes.LastRect.Left + 32, axes.LastRect.Top + axes.LastRect.Height / 2);
            for (int i = 0; i < 3; i++) input.Process(new MouseWheelUp(overLeftAxis));
            axes.Plot.Title("wheel over: " + axes.PartAt(overLeftAxis));
        }

        [Recipe("Pan one axis", "A pan (middle drag) begun over an axis, on its tick labels or its label, moves that axis only, along its own direction; begun in the data area it moves them all. Here a drag down and to the right from the left axis: only Y moved.")]
        public static void PanOneAxis(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            axes.Plot.Axes.Left.Label.Text = "amplitude";

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
            Pixel from = new Pixel(axes.LastRect.Left + 32, axes.LastRect.Top + axes.LastRect.Height / 2);
            input.Process(new MiddleMouseDown(from));
            // down and to the right: only Y follows, the axis's own direction
            for (int k = 1; k <= 10; k++) input.Process(new MouseMove(new Pixel(from.X + 15 * k, from.Y + 12 * k)));
            input.Process(new MiddleMouseUp(new Pixel(from.X + 150, from.Y + 120)));
        }

        [Recipe("Autoscale one axis", "A middle click (or the A key) over an axis, on its tick labels or its label, fits that axis only to the data; anywhere else it fits them all. Here both axes were zoomed in, then a middle click on the left axis: Y shows all the data again, X stays zoomed.")]
        public static void AutoScaleOneAxis(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            axes.Plot.Axes.Left.Label.Text = "amplitude";
            axes.Plot.Axes.SetLimits(60, 110, 0.5, 2);

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
            Pixel overLeftAxis = new Pixel(axes.LastRect.Left + 32, axes.LastRect.Top + axes.LastRect.Height / 2);
            input.Process(new MiddleMouseDown(overLeftAxis));
            input.Process(new MiddleMouseUp(overLeftAxis));
        }

        [Recipe("Zoom in one direction", "A zoom rectangle drawn almost straight up or down (the same x within a few pixels) takes the whole width of the data area and zooms Y only; drawn almost level, it takes the whole height and zooms X only.")]
        public static void ZoomOneDirection(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));   // lays the figure out
            input.Process(new LeftMouseDown(new Pixel(300, 110)));
            input.Process(new MouseMove(new Pixel(303, 200)));
            input.Process(new MouseMove(new Pixel(304, 260)));   // still dragging: the rectangle spans the whole width
        }

        [Recipe("Turn gestures off in one axes", "Disable(intents) turns off what the user can do in one axes (FigureIntent.Pan, Zoom, Rotate, SelectRegion, DragItem...), as MATLAB's disableDefaultInteractivity; IsInteractive = false turns off every gesture but the context menu. Code can still change the axes. Here the same drag and wheel in both axes: the left one moved, the right one, with Pan and Zoom off, did not.")]
        public static void DisableGestures(Figure figure)
        {
            Axes2D[,] axes = figure.Subplots(1, 2, () => new Axes2D());
            Axes2D free = axes[0, 0], locked = axes[0, 1];
            free.Plot.Add.Signal(SampleData.Sin(100, amplitude: 3));
            locked.Plot.Add.Signal(SampleData.Sin(100, amplitude: 3));
            free.Plot.Title("pan and zoom");
            locked.Plot.Title("Pan and Zoom disabled");
            locked.Disable(FigureIntent.Pan, FigureIntent.Zoom);

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));
            foreach (Axes2D a in new[] { free, locked })
            {
                Pixel mid = new Pixel(a.LastRect.Left + a.LastRect.Width / 2, a.LastRect.Top + a.LastRect.Height / 2);
                input.Process(new MiddleMouseDown(mid));   // the middle button pans
                input.Process(new MouseMove(new Pixel(mid.X + 30, mid.Y + 20)));
                input.Process(new MouseMove(new Pixel(mid.X + 60, mid.Y + 40)));
                input.Process(new MiddleMouseUp(new Pixel(mid.X + 60, mid.Y + 40)));
                for (int i = 0; i < 2; i++) input.Process(new MouseWheelUp(mid));
            }
        }
    }
}
