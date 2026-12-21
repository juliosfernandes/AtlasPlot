using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;

namespace AtlasPlot.Interactivity
{
    /// <summary>One entry of <see cref="InputBindings"/>: a gesture, the intent it performs and an optional setup.</summary>
    public sealed class GestureBinding
    {
        /// <summary>A binding of <paramref name="gesture"/> to <paramref name="intent"/>; <paramref name="setup"/> may be null.</summary>
        public GestureBinding(Gesture gesture, FigureIntent intent, Action<FigureActionEventArgs> setup)
        {
            if (gesture == null) throw new ArgumentNullException(nameof(gesture));
            if (intent == null) throw new ArgumentNullException(nameof(intent));
            Gesture = gesture;
            Intent = intent;
            Setup = setup;
        }

        /// <summary>The gesture.</summary>
        public Gesture Gesture { get; private set; }

        /// <summary>The intent the gesture performs.</summary>
        public FigureIntent Intent { get; private set; }

        /// <summary>Sets values of the action before it is performed (such as AddToSelection or View), or null.</summary>
        public Action<FigureActionEventArgs> Setup { get; private set; }

        /// <summary>Such as "Ctrl+Left drag: SelectRegion".</summary>
        public override string ToString() { return Gesture + ": " + Intent; }
    }

    /// <summary>
    /// Which gesture performs which intent: the table a figure's <see cref="UserInputProcessor"/> reads. A gesture can
    /// have several bindings, tried in order until one acts: a click or key goes on while an intent changes nothing;
    /// a drag goes to the first intent that takes it (an <see cref="DragKind.Item"/> intent takes it only when something
    /// draggable is under the mouse). <see cref="Bind"/> adds a binding after the others of its gesture,
    /// <see cref="BindFirst"/> before them.
    /// </summary>
    public class InputBindings : IEnumerable<GestureBinding>
    {
        private readonly List<GestureBinding> bindings = new List<GestureBinding>();

        /// <summary>A table with the default bindings (<see cref="RestoreDefaults"/>).</summary>
        public InputBindings()
        {
            RestoreDefaults();
        }

        /// <summary>Makes <paramref name="gesture"/> perform <paramref name="intent"/>, after the gesture's other bindings.</summary>
        /// <param name="gesture">The gesture.</param>
        /// <param name="intent">The intent it performs.</param>
        /// <param name="setup">Sets values of the action before it runs, such as <c>e =&gt; e.AddToSelection = true</c>.</param>
        public GestureBinding Bind(Gesture gesture, FigureIntent intent, Action<FigureActionEventArgs> setup = null)
        {
            var binding = new GestureBinding(gesture, intent, setup);
            bindings.Add(binding);
            return binding;
        }

        /// <summary>Makes <paramref name="gesture"/> perform <paramref name="intent"/>, before the gesture's other bindings.</summary>
        public GestureBinding BindFirst(Gesture gesture, FigureIntent intent, Action<FigureActionEventArgs> setup = null)
        {
            var binding = new GestureBinding(gesture, intent, setup);
            int i = bindings.FindIndex(b => b.Gesture.Equals(gesture));
            bindings.Insert(i < 0 ? bindings.Count : i, binding);
            return binding;
        }

        /// <summary>Removes every binding of <paramref name="gesture"/>. Returns how many.</summary>
        public int Unbind(Gesture gesture)
        {
            return bindings.RemoveAll(b => b.Gesture.Equals(gesture));
        }

        /// <summary>Removes every binding of <paramref name="intent"/>, whatever the gesture. Returns how many.</summary>
        public int Unbind(FigureIntent intent)
        {
            return bindings.RemoveAll(b => b.Intent == intent);
        }

        /// <summary>Removes the binding of <paramref name="gesture"/> to <paramref name="intent"/>. Returns how many.</summary>
        public int Unbind(Gesture gesture, FigureIntent intent)
        {
            return bindings.RemoveAll(b => b.Gesture.Equals(gesture) && b.Intent == intent);
        }

        /// <summary>The bindings of <paramref name="gesture"/>, in the order they are tried.</summary>
        public IReadOnlyList<GestureBinding> this[Gesture gesture]
        {
            get { return bindings.Where(b => b.Gesture.Equals(gesture)).ToList(); }
        }

        /// <summary>The gestures that perform <paramref name="intent"/> (for menus, tooltips and help).</summary>
        public IReadOnlyList<Gesture> GesturesFor(FigureIntent intent)
        {
            return bindings.Where(b => b.Intent == intent).Select(b => b.Gesture).ToList();
        }

        /// <summary>Removes every binding: no gesture does anything.</summary>
        public void Clear()
        {
            bindings.Clear();
        }

        /// <summary>
        /// The AtlasPlot defaults: left drag drags an item, or draws a rectangle (left to right zooms, right to left
        /// autoscales; an almost vertical or level one zooms one direction); Ctrl + left drag selects (right to left deselects); left click selects (Ctrl adds); right drag
        /// rotates (3D); right click opens the context menu; middle drag pans (begun on an axis: that axis); middle click autoscales (over an axis: that axis); the wheel zooms;
        /// moving the mouse highlights; A autoscales, Delete deletes, Escape clears the selection, 0 to 3 set a 3D view.
        /// </summary>
        public void RestoreDefaults()
        {
            bindings.Clear();
            Bind(Gesture.Drag(MouseButton.Left), FigureIntent.DragItem);
            Bind(Gesture.Drag(MouseButton.Left), FigureIntent.ZoomToRectangle);
            Bind(Gesture.Drag(MouseButton.Left, Modifiers.Control), FigureIntent.SelectRegion);
            Bind(Gesture.Click(MouseButton.Left), FigureIntent.SelectItem);
            Bind(Gesture.Click(MouseButton.Left, Modifiers.Control), FigureIntent.SelectItem, e => e.AddToSelection = true);
            Bind(Gesture.Drag(MouseButton.Right), FigureIntent.Rotate);
            Bind(Gesture.Click(MouseButton.Right), FigureIntent.ContextMenu);
            Bind(Gesture.Drag(MouseButton.Middle), FigureIntent.Pan);
            Bind(Gesture.Click(MouseButton.Middle), FigureIntent.AutoScale);
            Bind(Gesture.Wheel(), FigureIntent.Zoom);
            Bind(Gesture.Move(), FigureIntent.Hover);
            Bind(Gesture.KeyPress('A'), FigureIntent.AutoScale);
            Bind(Gesture.KeyPress(Key.Delete), FigureIntent.Delete);
            Bind(Gesture.KeyPress(Key.Escape), FigureIntent.ClearSelection);
            Bind(Gesture.KeyPress('0'), FigureIntent.SetView, e => e.View = ViewPreset.Isometric);
            Bind(Gesture.KeyPress('1'), FigureIntent.SetView, e => e.View = ViewPreset.XY);
            Bind(Gesture.KeyPress('2'), FigureIntent.SetView, e => e.View = ViewPreset.XZ);
            Bind(Gesture.KeyPress('3'), FigureIntent.SetView, e => e.View = ViewPreset.YZ);
        }

        /// <inheritdoc/>
        public IEnumerator<GestureBinding> GetEnumerator() { return bindings.GetEnumerator(); }

        IEnumerator IEnumerable.GetEnumerator() { return GetEnumerator(); }
    }
}
