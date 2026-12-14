using System;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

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
        /// <param name="drag">What a drag bound to this intent does (default: continuous, like Pan).</param>
        /// <param name="reverse">For a rectangle intent: the intent of a rectangle drawn right to left (null: this one).</param>
        public FigureIntent(string name, HitTestPurpose? hitPurpose = null, DragKind drag = DragKind.Continuous, FigureIntent reverse = null)
        {
            Name = name;
            HitPurpose = hitPurpose;
            Drag = drag;
            Reverse = reverse;
        }

        /// <summary>The intent's name, for messages and debugging.</summary>
        public string Name { get; private set; }

        /// <summary>Which plottables the automatic hit test considers, or null for no hit test.</summary>
        public HitTestPurpose? HitPurpose { get; private set; }

        /// <summary>What happens when this intent is bound to a drag gesture (<see cref="DragKind"/>).</summary>
        public DragKind Drag { get; private set; }

        /// <summary>
        /// For a <see cref="DragKind.Rectangle"/> intent: the intent performed when the rectangle is drawn from right to
        /// left (null: the same intent both ways). ZoomToRectangle's is AutoScale, SelectRegion's is DeselectRegion.
        /// </summary>
        public FigureIntent Reverse { get; private set; }

        /// <inheritdoc/>
        public override string ToString() { return Name; }

        /// <summary>Move the view by <see cref="FigureActionEventArgs.Delta"/> pixels (default: middle drag).</summary>
        public static readonly FigureIntent Pan = new FigureIntent("Pan");
        /// <summary>Zoom by <see cref="FigureActionEventArgs.Factor"/> around <see cref="FigureActionEventArgs.Pixel"/> (default: wheel).</summary>
        public static readonly FigureIntent Zoom = new FigureIntent("Zoom");
        /// <summary>
        /// Rotate a 3D view as the mouse moves <see cref="FigureActionEventArgs.Delta"/> pixels, at
        /// <see cref="UserInputProcessor.RotationDegreesPerPixel"/> (default: right drag).
        /// </summary>
        public static readonly FigureIntent Rotate = new FigureIntent("Rotate");
        /// <summary>Fit the view to the content (default: left drag right to left, middle click, the A key).</summary>
        public static readonly FigureIntent AutoScale = new FigureIntent("AutoScale");
        /// <summary>Zoom so that <see cref="FigureActionEventArgs.Rectangle"/> fills the view (default: left drag, left to right; right to left autoscales).</summary>
        public static readonly FigureIntent ZoomToRectangle = new FigureIntent("ZoomToRectangle", null, DragKind.Rectangle, AutoScale);
        /// <summary>Select the item under <see cref="FigureActionEventArgs.Pixel"/> (default: left click; Ctrl + left click adds).</summary>
        public static readonly FigureIntent SelectItem = new FigureIntent("SelectItem", HitTestPurpose.Select);
        /// <summary>Deselect the items inside <see cref="FigureActionEventArgs.Rectangle"/> (default: Ctrl + left drag, right to left).</summary>
        public static readonly FigureIntent DeselectRegion = new FigureIntent("DeselectRegion", null, DragKind.Rectangle);
        /// <summary>Select the items inside <see cref="FigureActionEventArgs.Rectangle"/> (default: Ctrl + left drag, left to right; right to left deselects).</summary>
        public static readonly FigureIntent SelectRegion = new FigureIntent("SelectRegion", null, DragKind.Rectangle, DeselectRegion);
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
        public static readonly FigureIntent DragItem = new FigureIntent("DragItem", HitTestPurpose.Drag, DragKind.Item);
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

    /// <summary>What a drag gesture does with the intent bound to it.</summary>
    public enum DragKind
    {
        /// <summary>The intent is performed as the mouse moves, with <see cref="FigureActionEventArgs.Delta"/> (Pan, Rotate).</summary>
        Continuous,

        /// <summary>A rectangle is drawn while dragging; the intent (or its <see cref="FigureIntent.Reverse"/>) is performed on release.</summary>
        Rectangle,

        /// <summary>The drag moves the item under the mouse where it starts; with nothing there, the next binding of the gesture gets the drag.</summary>
        Item,
    }

    /// <summary>
    /// The stage of a drag: Begin where it starts, Move as the mouse moves, End on release. An action performed
    /// outside a drag is a Move.
    /// </summary>
    public enum DragPhase
    {
        /// <summary>The mouse moved during the drag (and any action outside a drag).</summary>
        Move,

        /// <summary>The drag starts, at <see cref="FigureActionEventArgs.Start"/>.</summary>
        Begin,

        /// <summary>The button was released.</summary>
        End,
    }

    /// <summary>
    /// One action about to happen or just done. Handlers of <see cref="UserInputProcessor.ActionStarting"/> may
    /// change <see cref="Intent"/>, <see cref="Target"/> and the values, or set <see cref="Cancel"/>; handlers of
    /// <see cref="UserInputProcessor.ActionCompleted"/> see what was done.
    /// </summary>
    public class FigureActionEventArgs : EventArgs
    {
        /// <summary>An action of <paramref name="intent"/> on <paramref name="target"/> (null: no axes), with a zoom factor of 1.</summary>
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

        /// <summary>The mouse movement since the previous Move of a drag, in pixels.</summary>
        public Pixel Delta { get; set; }

        /// <summary>Zoom factor: above 1 zooms in, below 1 zooms out.</summary>
        public double Factor { get; set; }

        /// <summary>A rectangle drawn with the mouse, in figure pixels.</summary>
        public PixelRect Rectangle { get; set; }

        /// <summary>For selections: add to the current selection instead of replacing it (Ctrl held).</summary>
        public bool AddToSelection { get; set; }

        /// <summary>The stage of a drag (Begin, Move, End); Move for an action outside a drag.</summary>
        public DragPhase Phase { get; set; }

        /// <summary>The modifier keys held when the gesture began.</summary>
        public Modifiers Modifiers { get; set; }

        /// <summary>
        /// What is under <see cref="Pixel"/>, for SelectItem, Hover, ContextMenu and the Begin of DragItem (null:
        /// nothing). Filled in before <see cref="UserInputProcessor.ActionStarting"/>; a handler can replace it.
        /// </summary>
        public HitTestResult Hit { get; set; }

        /// <summary>For <see cref="FigureIntent.SetView"/>: the direction to show.</summary>
        public ViewPreset View { get; set; }

        /// <summary>For a drag: where it started, in figure pixels.</summary>
        public Pixel Start { get; set; }

        /// <summary>
        /// Set in ActionStarting to stop the action: no default action, no ActionCompleted, and the gesture is used
        /// up (a cancelled click does not go on to the next response).
        /// </summary>
        public bool Cancel { get; set; }

        /// <summary>Set by the default action: true if it changed something (the figure must be redrawn).</summary>
        public bool Changed { get; set; }

        /// <inheritdoc/>
        public override string ToString()
        {
            return Intent + (Target != null ? " on " + Target : "");
        }
    }
}
