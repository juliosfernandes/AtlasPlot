using AtlasPlot.Interactivity;

namespace AtlasPlot.Cookbook.Pages
{
    [CookbookCategory(28, "3d-games", "3D: Games", "Small games made of plottables: a response for the mouse and touch, and a frame update (figure.FrameUpdates) for what moves between frames.")]
    public static class Games
    {
        [Recipe("Golf on a surface", "Press on the ball, pull back and let go: the ball rolls on the peaks surface, pulled by its slopes and slowed by friction, until it drops in the hole. Three holes. SurfaceGolf (in the cookbook's examples) is both the response that aims and the frame update that moves the ball. Left or one-finger drags elsewhere turn the view.")]
        public static void Golf(Figure figure)
        {
            Axes3D axes = figure.AddAxes3D();
            var golf = new SurfaceGolf(axes, SampleData.Peaks);   // the course, the ball, the hole and the rules

            var input = new UserInputProcessor(figure);
            input.Bindings.Unbind(Gesture.Drag(MouseButton.Left));                  // the left button aims at the ball...
            input.Bindings.BindFirst(Gesture.Drag(MouseButton.Left), FigureIntent.Rotate);   // ...and turns the view elsewhere
            input.Responses.Insert(0, golf);
            figure.FrameUpdates.Add(golf);                         // the ball rolls between frames
        }
    }
}
