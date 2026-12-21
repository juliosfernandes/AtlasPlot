using System;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    /// <summary>The edges an <see cref="AnchorPlacement"/> holds on to (combine them with |).</summary>
    [Flags]
    public enum AnchorEdges
    {
        /// <summary>None: centered both ways.</summary>
        None = 0,
        /// <summary>The left edge.</summary>
        Left = 1,
        /// <summary>The top edge.</summary>
        Top = 2,
        /// <summary>The right edge.</summary>
        Right = 4,
        /// <summary>The bottom edge.</summary>
        Bottom = 8,
        /// <summary>All four: it stretches with the area.</summary>
        All = Left | Top | Right | Bottom,
    }

    /// <summary>
    /// A place held at given distances from edges of the figure's area (or of another element), as WinForms anchors
    /// do: held at one edge of a direction it keeps its size there, held at both it stretches, held at neither it is
    /// centered. A button anchored Top | Right keeps its size in the top right corner whatever the figure's size; a
    /// toolbar anchored Left | Top | Right stretches across the top. Without a size (NaN) an element takes its
    /// <see cref="IDesiredSize"/>.
    /// </summary>
    public sealed class AnchorPlacement : Placement
    {
        /// <summary>Held at <paramref name="edges"/>, <paramref name="width"/> × <paramref name="height"/> pixels (NaN: the element's desired size).</summary>
        public AnchorPlacement(AnchorEdges edges, float width = float.NaN, float height = float.NaN)
        {
            Edges = edges;
            Width = width;
            Height = height;
        }

        /// <summary>The edges held.</summary>
        public AnchorEdges Edges { get; set; }
        /// <summary>Width in pixels where the left and right edges are not both held (NaN: desired size).</summary>
        public float Width { get; set; }
        /// <summary>Height in pixels where the top and bottom edges are not both held (NaN: desired size).</summary>
        public float Height { get; set; }
        /// <summary>Distance from the left edge, in pixels.</summary>
        public float MarginLeft { get; set; }
        /// <summary>Distance from the top edge, in pixels.</summary>
        public float MarginTop { get; set; }
        /// <summary>Distance from the right edge, in pixels.</summary>
        public float MarginRight { get; set; }
        /// <summary>Distance from the bottom edge, in pixels.</summary>
        public float MarginBottom { get; set; }

        /// <summary>The element whose rectangle it is anchored in (null: the figure's axes area).</summary>
        public FigureElement Parent { get; set; }

        /// <inheritdoc/>
        public override FigureElement Host { get { return Parent; } }

        /// <summary>The part of the figure's area it is anchored in, in fractions (when <see cref="Parent"/> is null).</summary>
        public FigureRect Region { get; set; } = FigureRect.Full;

        /// <summary>The same margin on every side.</summary>
        public AnchorPlacement WithMargin(float margin)
        {
            MarginLeft = MarginTop = MarginRight = MarginBottom = margin;
            return this;
        }

        /// <summary>Filling the area, <paramref name="margin"/> pixels in from every edge.</summary>
        public static AnchorPlacement Fill(float margin = 0) { return new AnchorPlacement(AnchorEdges.All).WithMargin(margin); }
        /// <summary>In the top left corner.</summary>
        public static AnchorPlacement TopLeft(float width = float.NaN, float height = float.NaN, float margin = 8) { return new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Left, width, height).WithMargin(margin); }
        /// <summary>In the top right corner.</summary>
        public static AnchorPlacement TopRight(float width = float.NaN, float height = float.NaN, float margin = 8) { return new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right, width, height).WithMargin(margin); }
        /// <summary>In the bottom left corner.</summary>
        public static AnchorPlacement BottomLeft(float width = float.NaN, float height = float.NaN, float margin = 8) { return new AnchorPlacement(AnchorEdges.Bottom | AnchorEdges.Left, width, height).WithMargin(margin); }
        /// <summary>In the bottom right corner.</summary>
        public static AnchorPlacement BottomRight(float width = float.NaN, float height = float.NaN, float margin = 8) { return new AnchorPlacement(AnchorEdges.Bottom | AnchorEdges.Right, width, height).WithMargin(margin); }
        /// <summary>A band across the top, <paramref name="height"/> pixels high.</summary>
        public static AnchorPlacement Top(float height = float.NaN, float margin = 8) { return new AnchorPlacement(AnchorEdges.Left | AnchorEdges.Top | AnchorEdges.Right, float.NaN, height).WithMargin(margin); }
        /// <summary>A band across the bottom, <paramref name="height"/> pixels high.</summary>
        public static AnchorPlacement Bottom(float height = float.NaN, float margin = 8) { return new AnchorPlacement(AnchorEdges.Left | AnchorEdges.Bottom | AnchorEdges.Right, float.NaN, height).WithMargin(margin); }
        /// <summary>A band down the left side, <paramref name="width"/> pixels wide.</summary>
        public static AnchorPlacement Left(float width = float.NaN, float margin = 8) { return new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Left | AnchorEdges.Bottom, width).WithMargin(margin); }
        /// <summary>A band down the right side, <paramref name="width"/> pixels wide.</summary>
        public static AnchorPlacement Right(float width = float.NaN, float margin = 8) { return new AnchorPlacement(AnchorEdges.Top | AnchorEdges.Right | AnchorEdges.Bottom, width).WithMargin(margin); }
        /// <summary>Centered, at its size.</summary>
        public static AnchorPlacement Center(float width = float.NaN, float height = float.NaN) { return new AnchorPlacement(AnchorEdges.None, width, height); }

        /// <inheritdoc/>
        public override PixelRect Resolve(PixelRect area, Func<FigureElement, PixelRect> rectOf) { return ResolveFor(null, area, rectOf); }

        /// <inheritdoc/>
        public override PixelRect ResolveFor(FigureElement element, PixelRect area, Func<FigureElement, PixelRect> rectOf)
        {
            PixelRect a = Parent != null && rectOf != null ? rectOf(Parent) : Region.Resolve(area, rectOf);
            ScottPlot.PixelSize wanted = element != null && element.HasWantedSize ? element.WantedSize() : new ScottPlot.PixelSize(120, 32);
            float w = !float.IsNaN(Width) ? Width : wanted.Width;
            float h = !float.IsNaN(Height) ? Height : wanted.Height;
            float left, right, top, bottom;
            Span(a.Left, a.Right, MarginLeft, MarginRight, w, (Edges & AnchorEdges.Left) != 0, (Edges & AnchorEdges.Right) != 0, out left, out right);
            Span(a.Top, a.Bottom, MarginTop, MarginBottom, h, (Edges & AnchorEdges.Top) != 0, (Edges & AnchorEdges.Bottom) != 0, out top, out bottom);
            var room = new PixelRect((float)Math.Round(left), (float)Math.Round(right), (float)Math.Round(bottom), (float)Math.Round(top));
            return element != null ? element.PlaceIn(room) : room;
        }

        private static void Span(float lo, float hi, float marginLo, float marginHi, float size, bool holdLo, bool holdHi, out float a, out float b)
        {
            if (holdLo && holdHi) { a = lo + marginLo; b = Math.Max(a, hi - marginHi); }
            else if (holdLo) { a = lo + marginLo; b = a + size; }
            else if (holdHi) { b = hi - marginHi; a = b - size; }
            else { a = (lo + hi - size) / 2 + (marginLo - marginHi) / 2; b = a + size; }
        }
    }
}
