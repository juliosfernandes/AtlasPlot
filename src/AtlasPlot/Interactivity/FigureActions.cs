using System;

namespace AtlasPlot.Interactivity
{
    /// <summary>
    /// What a gesture means: the same intents in every figure, whatever its axes. The built-in intents are the static
    /// fields; an application adds its own with <c>new FigureIntent("Name")</c>, registers what it does in
    /// <see cref="UserInputProcessor.DefaultActions"/> and maps a gesture to it in <see cref="UserInputProcessor.Responses"/>.
    /// </summary>
    public sealed class FigureIntent
    {
        /// <summary>
        /// A new intent. Keep the instance (a static field) and use it as the key of
        /// <see cref="UserInputProcessor.DefaultActions"/> and in the responses that perform it.
        /// </summary>
        /// <param name="name">A name, for messages and debugging.</param>
        /// <param name="hitPurpose">
        /// When set, the processor hit-tests the target axes at the action's pixel before the handlers run and puts the
        /// result in <see cref="FigureActionEventArgs.Hit"/>, considering the plottables that take this purpose.
        /// </param>
        public FigureIntent(string name, HitTestPurpose? hitPurpose = null)
        {
            Name = name;
            HitPurpose = hitPurpose;
        }

        public string Name { get; private set; }

        /// <summary>Which plottables the automatic hit test considers, or null for no hit test.</summary>
        public HitTestPurpose? HitPurpose { get; private set; }

        public override string ToString() { return Name; }

        /// <summary>Move the view by <see cref="FigureActionEventArgs.Delta"/> pixels (default: middle drag).</summary>
        public static readonly FigureIntent Pan = new FigureIntent("Pan");
        /// <summary>Zoom by <see cref="FigureActionEventArgs.Factor"/> around <see cref="FigureActionEventArgs.Pixel"/> (default: wheel).</summary>
        public static readonly FigureIntent Zoom = new FigureIntent("Zoom");
        /// <summary>Rotate a 3D view by <see cref="FigureActionEventArgs.Delta"/> degrees (default: right drag).</summary>
        public static readonly FigureIntent Rotate = new FigureIntent("Rotate");
        /// <summary>Zoom so that <see cref="FigureActionEventArgs.Rectangle"/> fills the view (default: left drag, left to right).</summary>
        public static readonly FigureIntent ZoomToRectangle = new FigureIntent("ZoomToRectangle");
        /// <summary>Fit the view to the content (default: left drag right to left, middle click, the A key).</summary>
        public static readonly FigureIntent AutoScale = new FigureIntent("AutoScale");
        /// <summary>Select the item under <see cref="FigureActionEventArgs.Pixel"/> (default: left click; Ctrl adds).</summary>
        public static readonly FigureIntent SelectItem = new FigureIntent("SelectItem", HitTestPurpose.Select);
        /// <summary>Select the items inside <see cref="FigureActionEventArgs.Rectangle"/> (default: Ctrl + left drag, left to right).</summary>
        public static readonly FigureIntent SelectRegion = new FigureIntent("SelectRegion");
        /// <summary>Deselect the items inside <see cref="FigureActionEventArgs.Rectangle"/> (default: Ctrl + left drag, right to left).</summary>
        public static readonly FigureIntent DeselectRegion = new FigureIntent("DeselectRegion");
        /// <summary>Open the context menu at <see cref="FigureActionEventArgs.Pixel"/> (default: right click).</summary>
        public static readonly FigureIntent ContextMenu = new FigureIntent("ContextMenu", HitTestPurpose.Any);
        /// <summary>Highlight the item under <see cref="FigureActionEventArgs.Pixel"/> (default: moving the mouse with no button held).</summary>
        public static readonly FigureIntent Hover = new FigureIntent("Hover", HitTestPurpose.Highlight);
        /// <summary>
        /// Drag a plottable or one of its items (default: left drag that starts on something draggable). Performed
        /// once per <see cref="DragPhase"/>: Begin at the start pixel (cancel it to leave the drag to the zoom
        /// rectangle), Move as the mouse moves (change <see cref="FigureActionEventArgs.Pixel"/> to constrain it),
        /// End on release.
        /// </summary>
        public static readonly FigureIntent DragItem = new FigureIntent("DragItem", HitTestPurpose.Drag);
        /// <summary>
        /// Delete (default: the Delete key). The default action does nothing: the application decides what deleting
        /// means, in <see cref="UserInputProcessor.ActionStarting"/> or by replacing the default action.
        /// </summary>
        public static readonly FigureIntent Delete = new FigureIntent("Delete");

        /// <summary>Deselect everything in every axes of the figure (default: Escape).</summary>
        public static readonly FigureIntent ClearSelection = new FigureIntent("ClearSelection");

        /// <summary>
        /// Show a 3D axes from a preset direction, <see cref="FigureActionEventArgs.View"/> (default: the keys 0
        /// isometric, 1 XY, 2 XZ, 3 YZ, over the axes).
        /// </summary>
        public static readonly FigureIntent SetView = new FigureIntent("SetView");
    }

    /// <summary>The stage of a <see cref="FigureIntent.DragItem"/> action.</summary>
    public enum DragPhase { Begin, Move, End }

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

        /// <summary>The stage of a <see cref="FigureIntent.DragItem"/> action.</summary>
        public DragPhase Phase { get; set; }

        /// <summary>
        /// What is under <see cref="Pixel"/>, for SelectItem, Hover, ContextMenu and the Begin of DragItem (null:
        /// nothing). Filled in before <see cref="UserInputProcessor.ActionStarting"/>; a handler can replace it.
        /// </summary>
        public HitTestResult Hit { get; set; }

        /// <summary>For <see cref="FigureIntent.SetView"/>: the direction to show.</summary>
        public ViewPreset View { get; set; }

        /// <summary>For <see cref="FigureIntent.DragItem"/>: where the drag started, in figure pixels.</summary>
        public Pixel Start { get; set; }

        /// <summary>
        /// Set in ActionStarting to stop the action: no default action, no ActionCompleted, and the gesture is used
        /// up (a cancelled click does not go on to the next response).
        /// </summary>
        public bool Cancel { get; set; }

        /// <summary>Set by the default action: true if it changed something (the figure must be redrawn).</summary>
        public bool Changed { get; set; }

        public override string ToString()
        {
            return Intent + (Target != null ? " on " + Target : "");
        }
    }
}
