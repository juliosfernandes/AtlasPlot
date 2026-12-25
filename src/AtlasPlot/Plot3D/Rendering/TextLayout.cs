using System;
using Pixel = ScottPlot.Pixel;
using PixelSize = ScottPlot.PixelSize;
using Alignment = ScottPlot.Alignment;

namespace AtlasPlot.Plot3D.Rendering
{
    /// <summary>
    /// Multi-line text for every backend: text with line breaks (<c>\n</c>, <c>\r\n</c> or <c>\r</c>) is measured as one
    /// block (width of the longest line, height of all lines) and drawn line by line, each line aligned like the block
    /// (left, centered or right). Backends call it from <c>MeasureText</c>, <c>DrawText</c> and <c>DrawTextInFrame</c>
    /// with their single-line measuring and drawing.
    /// </summary>
    internal static class TextLayout
    {
        private static float lineSpacing = 1.2f;

        /// <summary>Distance between the tops of consecutive lines, in font sizes (1.2 by default).</summary>
        public static float LineSpacing
        {
            get { return lineSpacing; }
            set
            {
                if (!(value > 0) || float.IsInfinity(value)) throw new ArgumentOutOfRangeException(nameof(value), "LineSpacing must be positive.");
                lineSpacing = value;
            }
        }

        /// <summary>True when the text has a line break.</summary>
        public static bool IsMultiline(string text)
        {
            return text != null && text.IndexOfAny(LineBreaks) >= 0;
        }

        private static readonly char[] LineBreaks = { '\n', '\r' };

        /// <summary>The lines of a text (\r\n, \r and \n all break a line).</summary>
        public static string[] SplitLines(string text)
        {
            if (string.IsNullOrEmpty(text)) return new[] { text ?? string.Empty };
            return text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
        }

        /// <summary>Box of the whole text, using <paramref name="measureLine"/> for each line.</summary>
        public static PixelSize Measure(string text, float fontSizePx, Func<string, float, PixelSize> measureLine)
        {
            if (!IsMultiline(text)) return measureLine(text, fontSizePx);
            string[] lines = SplitLines(text);
            float width = 0;
            foreach (string line in lines)
                if (line.Length > 0) width = Math.Max(width, measureLine(line, fontSizePx).Width);
            float lineHeight = measureLine("X", fontSizePx).Height;
            float height = (float)Math.Ceiling((lines.Length - 1) * lineSpacing * fontSizePx) + lineHeight;
            return new PixelSize(width, height);
        }

        /// <summary>
        /// Lays out screen text: calls <paramref name="drawLine"/> for each non-empty line with its anchor and
        /// alignment (an Upper* alignment). Single-line text is passed through unchanged.
        /// </summary>
        public static void DrawLines(string text, Pixel anchor, float fontSizePx, Alignment alignment,
            Func<string, float, PixelSize> measureLine, Action<string, Pixel, Alignment> drawLine)
        {
            if (!IsMultiline(text))
            {
                drawLine(text, anchor, alignment);
                return;
            }

            PixelSize box = Measure(text, fontSizePx, measureLine);
            float left, top;
            Alignment lineAlignment;
            Origin(alignment, box.Width, box.Height, out left, out top, out lineAlignment);
            float x = LineX(lineAlignment, anchor.X + left, box.Width);
            float advance = lineSpacing * fontSizePx;
            string[] lines = SplitLines(text);
            for (int i = 0; i < lines.Length; i++)
                if (lines[i].Length > 0) drawLine(lines[i], new Pixel(x, anchor.Y + top + i * advance), lineAlignment);
        }

        /// <summary>
        /// Lays out text in a frame (text on a 3D plane or a billboard): calls <paramref name="drawLine"/> for each
        /// non-empty line with a frame moved to that line and its alignment. Single-line text is passed through.
        /// </summary>
        public static void DrawLines(string text, TextFrame frame, Alignment alignment,
            Func<string, float, PixelSize> measureLine, Action<string, TextFrame, Alignment> drawLine)
        {
            if (!IsMultiline(text))
            {
                drawLine(text, frame, alignment);
                return;
            }

            const float reference = 64f;   // measured at this size, then converted to em
            PixelSize box = Measure(text, reference, measureLine);
            float w = box.Width / reference, h = box.Height / reference;
            float left, top;
            Alignment lineAlignment;
            Origin(alignment, w, h, out left, out top, out lineAlignment);
            float x = LineX(lineAlignment, left, w);
            string[] lines = SplitLines(text);
            for (int i = 0; i < lines.Length; i++)
            {
                if (lines[i].Length == 0) continue;
                var lineFrame = new TextFrame(frame.Map(x, top + i * lineSpacing), frame.EmRight, frame.EmDown, frame.Depth);
                drawLine(lines[i], lineFrame, lineAlignment);
            }
        }

        /// <summary>Top-left corner of the block relative to the anchor, and the alignment of each line.</summary>
        private static void Origin(Alignment alignment, float width, float height, out float left, out float top, out Alignment lineAlignment)
        {
            switch (alignment)
            {
                case Alignment.UpperCenter: case Alignment.MiddleCenter: case Alignment.LowerCenter:
                    left = -width / 2; lineAlignment = Alignment.UpperCenter; break;
                case Alignment.UpperRight: case Alignment.MiddleRight: case Alignment.LowerRight:
                    left = -width; lineAlignment = Alignment.UpperRight; break;
                default:
                    left = 0; lineAlignment = Alignment.UpperLeft; break;
            }
            switch (alignment)
            {
                case Alignment.MiddleLeft: case Alignment.MiddleCenter: case Alignment.MiddleRight: top = -height / 2; break;
                case Alignment.LowerLeft: case Alignment.LowerCenter: case Alignment.LowerRight: top = -height; break;
                default: top = 0; break;
            }
        }

        /// <summary>Anchor of each line in X: the block's left edge, center or right edge.</summary>
        private static float LineX(Alignment lineAlignment, float blockLeft, float width)
        {
            if (lineAlignment == Alignment.UpperCenter) return blockLeft + width / 2;
            if (lineAlignment == Alignment.UpperRight) return blockLeft + width;
            return blockLeft;
        }
    }
}
