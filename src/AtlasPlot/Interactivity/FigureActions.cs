using System;

namespace AtlasPlot.Interactivity
{
    /// <summary>What a gesture means: the same intents in every figure, whatever its axes.</summary>
    public enum FigureIntent
    {
        /// <summary>Move the view by <see cref="FigureActionEventArgs.Delta"/> pixels (default: middle drag).</summary>
        Pan,

        /// <summary>Zoom by <see cref="FigureActionEventArgs.Factor"/> around <see cref="FigureActionEventArgs.Pixel"/> (default: wheel).</summary>
        Zoom,

        /// <summary>Rotate a 3D view by <see cref="FigureActionEventArgs.Delta"/> degrees (default: right drag).</summary>
        Rotate,

        /// <summary>Zoom so that <see cref="FigureActionEventArgs.Rectangle"/> fills the view (default: left drag, left to right).</summary>
        ZoomToRectangle,

        /// <summary>Fit the view to the content (default: left drag right to left, middle click, the A key).</summary>
        AutoScale,

        /// <summary>Select the item under <see cref="FigureActionEventArgs.Pixel"/> (default: left click; Ctrl adds).</summary>
        SelectItem,

        /// <summary>Select the items inside <see cref="FigureActionEventArgs.Rectangle"/> (default: Ctrl + left drag, left to right).</summary>
        SelectRegion,

        /// <summary>Deselect the items inside <see cref="FigureActionEventArgs.Rectangle"/> (default: Ctrl + left drag, right to left).</summary>
        DeselectRegion,

        /// <summary>Open the context menu at <see cref="FigureActionEventArgs.Pixel"/> (default: right click).</summary>
        ContextMenu,

        /// <summary>Highlight the item under <see cref="FigureActionEventArgs.Pixel"/> (default: moving the mouse with no button held).</summary>
        Hover,
    }

    /// <summary>
    /// One action about to happen or just done. Handlers of <see cref="UserInputProcessor.ActionStarting"/> may
    /// change <see cref="Intent"/>, <see cref="Target"/> and the values, or set <see cref="Cancel"/>; handlers of
    /// <see cref="UserInputProcessor.ActionCompleted"/> see what was done.
    /// </summary>
    public class FigureActionEventArgs : EventArgs
    {
        public FigureActionEventArgs(FigureIntent intent, Axes target)
        {
            Intent = intent;
            Target = target;
            Factor = 1;
        }

        /// <summary>What the action does. Changing it in ActionStarting runs another default action instead.</summary>
        public FigureIntent Intent { get; set; }

        /// <summary>The axes the action applies to (the topmost one under the mouse when the gesture began), or null.</summary>
        public Axes Target { get; set; }

        /// <summary>The mouse position, in figure pixels.</summary>
        public Pixel Pixel { get; set; }

        /// <summary>A movement: pixels for <see cref="FigureIntent.Pan"/>, degrees (azimuth, elevation) for <see cref="FigureIntent.Rotate"/>.</summary>
        public Pixel Delta { get; set; }

        /// <summary>Zoom factor: above 1 zooms in, below 1 zooms out.</summary>
        public double Factor { get; set; }

        /// <summary>A rectangle drawn with the mouse, in figure pixels.</summary>
        public PixelRect Rectangle { get; set; }

        /// <summary>For selections: add to the current selection instead of replacing it (Ctrl held).</summary>
        public bool AddToSelection { get; set; }

        /// <summary>Set in ActionStarting to stop the action: no default action, no ActionCompleted.</summary>
        public bool Cancel { get; set; }

        /// <summary>Set by the default action: true if it changed something (the figure must be redrawn).</summary>
        public bool Changed { get; set; }

        public override string ToString()
        {
            return Intent + (Target != null ? " on " + Target : "");
        }
    }
}
