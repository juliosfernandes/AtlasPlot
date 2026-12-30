using System;
namespace AtlasPlot.Controls
{
    /// <summary>Space around something, in pixels, side by side.</summary>
    public struct Thickness
    {
        /// <summary>The same on the four sides.</summary>
        public Thickness(float uniform) : this(uniform, uniform, uniform, uniform) { }

        /// <summary><paramref name="horizontal"/> at the left and the right, <paramref name="vertical"/> above and below.</summary>
        public Thickness(float horizontal, float vertical) : this(horizontal, vertical, horizontal, vertical) { }

        /// <summary>Each side its own.</summary>
        public Thickness(float left, float top, float right, float bottom) : this()
        {
            Left = left; Top = top; Right = right; Bottom = bottom;
        }

        /// <summary>At the left.</summary>
        public float Left { get; private set; }
        /// <summary>Above.</summary>
        public float Top { get; private set; }
        /// <summary>At the right.</summary>
        public float Right { get; private set; }
        /// <summary>Below.</summary>
        public float Bottom { get; private set; }

        /// <summary>A number is the same thickness on every side.</summary>
        public static implicit operator Thickness(float uniform) { return new Thickness(uniform); }

        /// <summary>A thickness written in a page: "4" (all sides), "8,4" (horizontal, vertical) or "1,2,3,4" (left, top, right, bottom).</summary>
        public static Thickness Parse(string text)
        {
            string[] parts = (text ?? "").Split(new[] { ',', ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            var v = new float[parts.Length];
            for (int i = 0; i < parts.Length; i++) v[i] = float.Parse(parts[i], System.Globalization.CultureInfo.InvariantCulture);
            if (v.Length == 1) return new Thickness(v[0]);
            if (v.Length == 2) return new Thickness(v[0], v[1]);
            if (v.Length == 4) return new Thickness(v[0], v[1], v[2], v[3]);
            throw new System.FormatException("A thickness is 1, 2 or 4 numbers: \"" + text + "\".");
        }
    }

    /// <summary>How an element sits across the room its panel gives it.</summary>
    public enum HorizontalAlignment
    {
        /// <summary>It fills the room.</summary>
        Stretch,
        /// <summary>At its size, at the left.</summary>
        Left,
        /// <summary>At its size, in the middle.</summary>
        Center,
        /// <summary>At its size, at the right.</summary>
        Right,
    }

    /// <summary>How an element sits down the room its panel gives it.</summary>
    public enum VerticalAlignment
    {
        /// <summary>It fills the room.</summary>
        Stretch,
        /// <summary>At its size, at the top.</summary>
        Top,
        /// <summary>At its size, in the middle.</summary>
        Center,
        /// <summary>At its size, at the bottom.</summary>
        Bottom,
    }

    /// <summary>Where a line of text sits in its box.</summary>
    public enum TextAlignment
    {
        /// <summary>At the left.</summary>
        Left,
        /// <summary>In the middle.</summary>
        Center,
        /// <summary>At the right.</summary>
        Right,
    }

    /// <summary>What a long line does.</summary>
    public enum TextWrapping
    {
        /// <summary>It runs on to the right.</summary>
        NoWrap,
        /// <summary>It goes on in the next row.</summary>
        Wrap,
    }

    /// <summary>What a line of text does where its room ends.</summary>
    public enum TextTrimming
    {
        /// <summary>It goes on over what is beside it.</summary>
        None,
        /// <summary>It is cut, and ends with an ellipsis.</summary>
        CharacterEllipsis,
    }

    /// <summary>How heavy a text is.</summary>
    public enum FontWeight
    {
        /// <summary>Ordinary text.</summary>
        Normal = 400,
        /// <summary>Bold text.</summary>
        Bold = 700,
    }

    /// <summary>Whether a text is upright or italic.</summary>
    public enum FontStyle
    {
        /// <summary>Upright.</summary>
        Normal,
        /// <summary>Italic (slanted, where the font has no italic).</summary>
        Italic,
    }

    /// <summary>The lines drawn with a text: under it, through it, or both.</summary>
    [Flags]
    public enum TextDecorations
    {
        /// <summary>None.</summary>
        None = 0,
        /// <summary>A line under the text.</summary>
        Underline = 1,
        /// <summary>A line through the text.</summary>
        Strikethrough = 2,
    }

    /// <summary>Where the tick marks of a <see cref="Slider"/> are.</summary>
    public enum TickPlacement
    {
        /// <summary>No tick marks.</summary>
        None,
        /// <summary>Above the track (at the left of a vertical one).</summary>
        TopLeft,
        /// <summary>Below the track (at the right of a vertical one).</summary>
        BottomRight,
        /// <summary>On both sides.</summary>
        Outside,
    }

    /// <summary>The side of the figure a <see cref="DockPlacement"/> keeps an element on.</summary>
    public enum Dock
    {
        /// <summary>Along the top, across the whole width.</summary>
        Top,
        /// <summary>Along the bottom, across the whole width.</summary>
        Bottom,
        /// <summary>Along the left side, from top to bottom.</summary>
        Left,
        /// <summary>Along the right side, from top to bottom.</summary>
        Right,
    }
}
