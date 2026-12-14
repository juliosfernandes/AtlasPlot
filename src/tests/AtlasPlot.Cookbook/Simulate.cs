using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// Mouse and keyboard actions for recipes that show an interaction. In an application the control (WinForms,
    /// Avalonia...) passes the real actions to <see cref="UserInputProcessor.Process"/>; a recipe has no user, so it
    /// passes these.
    /// </summary>
    public static class Simulate
    {
        /// <summary>Presses the left button at <paramref name="from"/>, moves to <paramref name="to"/> and releases, with <paramref name="key"/> held (null: none).</summary>
        public static void Drag(UserInputProcessor input, Pixel from, Pixel to, Key key = null)
        {
            if (key != null) input.Process(new KeyDown(key));
            input.Process(new LeftMouseDown(from));
            input.Process(new MouseMove(new Pixel((from.X + to.X) / 2, (from.Y + to.Y) / 2)));
            input.Process(new MouseMove(to));
            input.Process(new LeftMouseUp(to));
            if (key != null) input.Process(new KeyUp(key));
        }

        /// <summary>A left click at <paramref name="pixel"/>, with <paramref name="key"/> held (null: none).</summary>
        public static void Click(UserInputProcessor input, Pixel pixel, Key key = null)
        {
            if (key != null) input.Process(new KeyDown(key));
            input.Process(new LeftMouseDown(pixel));
            input.Process(new LeftMouseUp(pixel));
            if (key != null) input.Process(new KeyUp(key));
        }

        /// <summary>A right click at <paramref name="pixel"/> (the context menu).</summary>
        public static void RightClick(UserInputProcessor input, Pixel pixel)
        {
            input.Process(new RightMouseDown(pixel));
            input.Process(new RightMouseUp(pixel));
        }

        /// <summary>Moves the mouse to <paramref name="pixel"/> with no button held (hover).</summary>
        public static void Move(UserInputProcessor input, Pixel pixel)
        {
            input.Process(new MouseMove(pixel));
        }

        /// <summary>Presses and releases <paramref name="key"/> with the mouse at <paramref name="pixel"/>.</summary>
        public static void Key(UserInputProcessor input, Key key, Pixel pixel)
        {
            input.Process(new MouseMove(pixel));
            input.Process(new KeyDown(key));
            input.Process(new KeyUp(key));
        }
    }
}
