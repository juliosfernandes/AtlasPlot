using System.Collections.Generic;
using AtlasPlot.Interactivity;
using Color = ScottPlot.Color;
using Coordinates = ScottPlot.Coordinates;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Shapes
{
    /// <summary>How a <see cref="ShapeHandle"/> looks.</summary>
    public enum ShapeHandleLook
    {
        /// <summary>A circle, as the library's handles.</summary>
        Circle,
        /// <summary>A square.</summary>
        Square,
        /// <summary>A diamond.</summary>
        Diamond,
    }

    /// <summary>
    /// A handle of a shape's own (<see cref="Shape2D.GetHandles"/>), besides those that resize, turn and adjust it: the mouse
    /// drags it, and <see cref="Shape2D.OnHandleDragged"/> says what that does.
    /// </summary>
    public sealed class ShapeHandle
    {
        /// <summary>A handle named <paramref name="name"/> at <paramref name="position"/> (local pixels, as <see cref="Shape2D.AddOutline"/>).</summary>
        public ShapeHandle(string name, Pixel position)
        {
            Name = name;
            Position = position;
        }

        /// <summary>Which one it is, for the shape.</summary>
        public string Name { get; private set; }

        /// <summary>Where it is, in local pixels.</summary>
        public Pixel Position { get; private set; }

        /// <summary>How it looks.</summary>
        public ShapeHandleLook Look { get; set; }

        /// <summary>Its color (null: the yellow of the adjustment handles, <see cref="ShapeHandleStyle.AdjustFill"/>).</summary>
        public Color? Fill { get; set; }

        /// <summary>Its outline (null: <see cref="ShapeHandleStyle.AdjustLine"/>).</summary>
        public Color? Line { get; set; }

        /// <summary>The cursor over it.</summary>
        public FigureCursor Cursor { get; set; } = FigureCursor.Hand;

        /// <summary>Anything the shape keeps with it.</summary>
        public object Tag { get; set; }
    }

    /// <summary>
    /// The mouse on a shape, as its own gestures get it. Local pixels are those of <see cref="Shape2D.AddOutline"/>: from the
    /// center of the shape's box, y down, before its rotation and flips.
    /// </summary>
    public sealed class ShapeGesture
    {
        internal ShapeGesture(Shape2D shape, ShapeMap map, Pixel start, Pixel pixel, Modifiers modifiers, ShapeHandle handle, IReadOnlyList<Pixel> path)
        {
            Map = map;
            Frame = shape.GetFrame(map);
            StartPixel = start;
            Pixel = pixel;
            Start = Frame.ToShape(start);
            Position = Frame.ToShape(pixel);
            Modifiers = modifiers;
            Handle = handle;
            Path = path ?? new[] { pixel };
        }

        /// <summary>Where the mouse is, in local pixels.</summary>
        public Pixel Position { get; private set; }

        /// <summary>Where the button was pressed, in local pixels.</summary>
        public Pixel Start { get; private set; }

        /// <summary>Where the mouse is, in figure pixels.</summary>
        public Pixel Pixel { get; private set; }

        /// <summary>Where the button was pressed, in figure pixels.</summary>
        public Pixel StartPixel { get; private set; }

        /// <summary>Where the mouse is, in the axes.</summary>
        public Coordinates Coordinates { get { return Map.ToUnits(Pixel, ShapeUnits.Data); } }

        /// <summary>Every place the mouse was at during the drag, in figure pixels.</summary>
        public IReadOnlyList<Pixel> Path { get; private set; }

        /// <summary>Half the width of the shape's box, in pixels.</summary>
        public float HalfWidth { get { return Frame.Width / 2; } }

        /// <summary>Half the height of the shape's box, in pixels.</summary>
        public float HalfHeight { get { return Frame.Height / 2; } }

        /// <summary>The handle dragged or double clicked, or null.</summary>
        public ShapeHandle Handle { get; private set; }

        /// <summary>The keys held.</summary>
        public Modifiers Modifiers { get; private set; }

        /// <summary>Shift is held.</summary>
        public bool Shift { get { return (Modifiers & Modifiers.Shift) != 0; } }

        /// <summary>Ctrl is held.</summary>
        public bool Control { get { return (Modifiers & Modifiers.Control) != 0; } }

        /// <summary>Alt is held.</summary>
        public bool Alt { get { return (Modifiers & Modifiers.Alt) != 0; } }

        /// <summary>The shape's box on screen.</summary>
        public ShapeFrame Frame { get; private set; }

        /// <summary>Between the axes' coordinates and pixels.</summary>
        public ShapeMap Map { get; private set; }
    }
}
