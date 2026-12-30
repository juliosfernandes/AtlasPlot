using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SkiaSharp;
using SkiaSharp.HarfBuzz;
using Color = ScottPlot.Color;

namespace AtlasPlot.Controls.Documents
{
    /// <summary>How a piece of formatted text looks, everything resolved (what it did not set taken from its spans and the TextBlock).</summary>
    internal sealed class TextLook
    {
        public string Family;
        public float Size;
        public bool Bold;
        public bool Italic;
        public Color Fore;
        public Color? Back;
        public bool Under;
        public bool Strike;
        public Hyperlink Link;

        public bool SameAs(TextLook o)
        {
            return o != null && Family == o.Family && Size == o.Size && Bold == o.Bold && Italic == o.Italic && Fore.Equals(o.Fore)
                && Nullable.Equals(Back, o.Back) && Under == o.Under && Strike == o.Strike && Link == o.Link;
        }
    }

    /// <summary>A stretch of text in one look; "\n" ends a paragraph.</summary>
    internal struct TextPiece
    {
        public string Text;
        public TextLook Look;
    }

    /// <summary>
    /// Formatted text laid out in lines: words broken where there is no more room (or not), the sizes of a line on one baseline,
    /// each part in a font that has its characters (the look's, else one of the system's: an emoji, a script it lacks), shaped
    /// by HarfBuzz, the parts of a line put in the order they are read (a stretch right to left among others, or the other way
    /// round), an ellipsis where the room ends. Drawn as text, so SVG and PDF keep it as text.
    /// </summary>
    internal sealed class RichTextLayout : IDisposable
    {
        internal sealed class Item
        {
            public string Text;
            public TextLook Look;
            public SKTypeface Face;
            public bool Rtl;        // a stretch read right to left
            public bool Neutral;    // spaces, punctuation, digits: the direction of what is around it
            public int Word;        // the word it belongs to (a line breaks between words)
            public float Width;     // with its trailing spaces
            public float Trail;     // the width of its trailing spaces
            public float Ascent;    // above the baseline (positive)
            public float Descent;
            public float X;         // in its line, once placed
        }

        internal sealed class Line
        {
            public List<Item> Logical = new List<Item>();
            public List<Item> Visual = new List<Item>();
            public bool Rtl;       // its paragraph starts right to left
            public float Width;    // without the spaces at its end
            public float Top, Height, Baseline;
        }

        /// <summary>A link where it is drawn: one rectangle per line it is on (in the coordinates of the layout).</summary>
        internal struct LinkArea
        {
            public Hyperlink Link;
            public SKRect Rect;
        }

        private readonly Dictionary<SKTypeface, SKShaper> shapers = new Dictionary<SKTypeface, SKShaper>();
        private readonly Dictionary<string, SKTypeface> faces = new Dictionary<string, SKTypeface>();
        private readonly Dictionary<long, SKTypeface> fallbacks = new Dictionary<long, SKTypeface>();

        public readonly List<Line> Lines = new List<Line>();

        /// <summary>
        /// The lines of a layout across a width: where each starts, and the rectangles of the links. Made by
        /// <see cref="Align"/> and never changed, so a layout read by several threads (the mouse, a reader, the render
        /// thread) is never written.
        /// </summary>
        internal sealed class Placement
        {
            public float[] Lefts;
            public List<LinkArea> LinkAreas = new List<LinkArea>();
        }

        /// <summary>The width of the widest line, and the height of them all.</summary>
        public float Width { get; private set; }
        public float Height { get; private set; }

        /// <summary>True when lines were left out, or cut with an ellipsis, for lack of room.</summary>
        public bool Trimmed { get; private set; }

        /// <summary>
        /// Lays out <paramref name="pieces"/> in <paramref name="width"/> (infinity: as long as they are), breaking between words
        /// when <paramref name="wrap"/>; <paramref name="lineHeight"/> (NaN: as the text needs) is the height of every line;
        /// with <paramref name="ellipsis"/>, a line longer than the room, or the last that fits in <paramref name="height"/> when
        /// more follow, ends with "…".
        /// </summary>
        public RichTextLayout(IList<TextPiece> pieces, TextLook empty, float width, bool wrap, float lineHeight, bool ellipsis, float height)
        {
            if (float.IsNaN(width) || width < 1) width = 1;
            var paragraph = new List<TextPiece>();
            foreach (TextPiece p in pieces)
            {
                string text = p.Text ?? "";
                int start = 0;
                for (int i = 0; i <= text.Length; i++)
                {
                    if (i < text.Length && text[i] != '\n') continue;
                    if (i > start) paragraph.Add(new TextPiece { Text = text.Substring(start, i - start).Replace("\r", ""), Look = p.Look });
                    if (i < text.Length) { LayParagraph(paragraph, empty, width, wrap, ellipsis); paragraph.Clear(); }
                    start = i + 1;
                }
            }
            LayParagraph(paragraph, empty, width, wrap, ellipsis);
            Stack(lineHeight);
            if (ellipsis && wrap && !float.IsInfinity(height) && Height > height + 0.5f) CutAt(height, width, lineHeight);
            Place();
        }

        // ---------------------------------------------------------------- items

        private SKTypeface FaceOf(TextLook look)
        {
            string family = string.IsNullOrEmpty(look.Family) ? ScottPlot.Fonts.Default : look.Family;
            string key = family + (look.Bold ? "|b" : "") + (look.Italic ? "|i" : "");
            SKTypeface face;
            if (faces.TryGetValue(key, out face)) return face;
            face = look.Italic ? ScottPlot.Fonts.GetTypeface(family, look.Bold, true) : ControlPainter.Face(family, look.Bold);
            return faces[key] = face ?? SKTypeface.Default;
        }

        // a face that has the character: the look's, else one of the system's
        private SKTypeface FaceFor(SKTypeface face, TextLook look, int codepoint)
        {
            if (face.ContainsGlyph(codepoint)) return face;
            long key = ((long)face.GetHashCode() << 32) ^ codepoint;
            SKTypeface other;
            if (fallbacks.TryGetValue(key, out other)) return other ?? face;
            var style = new SKFontStyle(look.Bold ? SKFontStyleWeight.Bold : SKFontStyleWeight.Normal, SKFontStyleWidth.Normal, look.Italic ? SKFontStyleSlant.Italic : SKFontStyleSlant.Upright);
            other = SKFontManager.Default.MatchCharacter(face.FamilyName, style, null, codepoint);
            fallbacks[key] = other;
            return other ?? face;
        }

        internal static bool IsRtl(int cp)
        {
            return (cp >= 0x0590 && cp <= 0x08FF) || (cp >= 0xFB1D && cp <= 0xFDFF) || (cp >= 0xFE70 && cp <= 0xFEFF)
                || (cp >= 0x10800 && cp <= 0x10FFF) || (cp >= 0x1E800 && cp <= 0x1EFFF);
        }

        // a mark, a joiner, a variation or a skin tone: it goes with the character before it
        private static bool Joins(int cp)
        {
            if (cp == 0x200D || cp == 0x200C || (cp >= 0xFE00 && cp <= 0xFE0F) || (cp >= 0x1F3FB && cp <= 0x1F3FF) || (cp >= 0xE0020 && cp <= 0xE007F) || (cp >= 0xE0100 && cp <= 0xE01EF)) return true;
            if (cp >= 0xD800 && cp <= 0xDFFF) return false;
            UnicodeCategory c = CharUnicodeInfo.GetUnicodeCategory(char.ConvertFromUtf32(cp), 0);
            return c == UnicodeCategory.NonSpacingMark || c == UnicodeCategory.SpacingCombiningMark || c == UnicodeCategory.EnclosingMark;
        }

        // a character after which a line may break by itself: an ideograph, a kana
        private static bool BreaksAround(int cp)
        {
            return (cp >= 0x2E80 && cp <= 0x9FFF) || (cp >= 0xAC00 && cp <= 0xD7AF) || (cp >= 0xF900 && cp <= 0xFAFF) || (cp >= 0x20000 && cp <= 0x3FFFF);
        }

        private SKPaint Paint(Item item)
        {
            var paint = new SKPaint { Typeface = item.Face, TextSize = item.Look.Size, IsAntialias = true, SubpixelText = true, Color = ControlPainter.Sk(item.Look.Fore) };
            if (item.Look.Italic && !item.Face.IsItalic) paint.TextSkewX = -0.22f;   // the font has no italic: slanted
            if (item.Look.Bold && item.Face.FontWeight < 600) paint.FakeBoldText = true;
            return paint;
        }

        private SKShaper ShaperOf(SKTypeface face)
        {
            lock (shapers)
            {
                if (IsDisposed) throw new ObjectDisposedException(nameof(RichTextLayout));   // a layout in use is never disposed
                SKShaper shaper;
                if (!shapers.TryGetValue(face, out shaper)) shapers[face] = shaper = new SKShaper(face);
                return shaper;
            }
        }

        private float Measure(Item item, string text)
        {
            if (text.Length == 0) return 0;
            using (SKPaint paint = Paint(item))
                return ShaperOf(item.Face).Shape(text, paint).Width;
        }

        private void Measure(Item item)
        {
            using (SKPaint paint = Paint(item))
            {
                SKFontMetrics m = paint.FontMetrics;
                item.Ascent = -m.Ascent;
                item.Descent = m.Descent;
            }
            item.Width = Measure(item, item.Text);
            string trimmed = item.Text.TrimEnd(' ', '\t', '\u3000');
            item.Trail = trimmed.Length == item.Text.Length ? 0 : item.Width - Measure(item, trimmed);
        }

        // the words of a paragraph, each in items of one look, one face and one direction
        private List<List<Item>> Words(List<TextPiece> paragraph)
        {
            var words = new List<List<Item>>();
            List<Item> word = null;
            Item item = null;
            bool afterSpace = false;
            string all = string.Concat(paragraph.Select(x => x.Text));
            int offset = 0;
            foreach (TextPiece piece in paragraph)
            {
                SKTypeface own = FaceOf(piece.Look);
                string text = piece.Text;
                item = null;   // a new look: a new item
                int at = offset;
                offset += text.Length;
                for (int i = 0; i < text.Length;)
                {
                    int from = at + i;
                    bool pair = char.IsSurrogatePair(text, i);
                    int n = pair ? 2 : 1;
                    int cp = pair ? char.ConvertToUtf32(text[i], text[i + 1]) : text[i];
                    string ch = text.Substring(i, n);
                    if (!pair && char.IsSurrogate(text[i])) { cp = 0xFFFD; ch = "\uFFFD"; }   // half of a pair (text cut in an emoji): a sign of a character missing
                    i += n;
                    bool space = cp == ' ' || cp == '\t' || cp == 0x3000;
                    if (item != null && Joins(cp)) { item.Text += ch; continue; }
                    bool breakHere = word == null || (afterSpace && !space) || (BreaksAround(cp) && !space) || (word.Count > 0 && BreaksAround(LastCodepoint(word)) && !space);
                    if (breakHere)
                    {
                        word = new List<Item>();
                        words.Add(word);
                        item = null;
                    }
                    afterSpace = space;
                    bool rtl = IsRtl(cp);
                    // digits read left to right, also among words right to left; spaces and punctuation take the direction around them
                    bool strong = !space && (rtl || char.IsLetterOrDigit(ch, 0));
                    SKTypeface face = space ? (item != null ? item.Face : own) : FaceFor(own, piece.Look, cp);
                    // a space or a comma after words right to left goes with them only when words right to left follow:
                    // before words left to right it is between the two, and drawn left to right
                    bool leaves = !strong && item != null && item.Rtl && !item.Neutral && NextStrongIsLtr(all, from + n);
                    bool needNew = item == null || item.Face != face || (strong && !item.Neutral && item.Rtl != rtl) || leaves;
                    if (leaves) { item = new Item { Text = ch, Look = piece.Look, Face = face, Rtl = false, Neutral = true, Word = words.Count - 1 }; word.Add(item); continue; }
                    if (needNew && item != null && space) { item.Text += ch; continue; }   // spaces stay with what they follow
                    if (needNew)
                    {
                        item = new Item { Text = ch, Look = piece.Look, Face = face, Rtl = strong && rtl, Neutral = !strong, Word = words.Count - 1 };
                        word.Add(item);
                    }
                    else
                    {
                        item.Text += ch;
                        if (strong && item.Neutral) { item.Neutral = false; item.Rtl = rtl; }
                    }
                }
            }
            foreach (List<Item> w in words) foreach (Item it in w) Measure(it);
            return words;
        }

        // true when the first letter or digit after position i of the paragraph reads left to right (false: right to left, or none)
        private static bool NextStrongIsLtr(string text, int i)
        {
            while (i < text.Length)
            {
                bool pair = char.IsSurrogatePair(text, i);
                int cp = pair ? char.ConvertToUtf32(text[i], text[i + 1]) : text[i];
                if (IsRtl(cp)) return false;
                if (char.IsLetterOrDigit(text, i)) return true;
                i += pair ? 2 : 1;
            }
            return false;
        }

        private static int LastCodepoint(List<Item> word)
        {
            string t = word[word.Count - 1].Text;
            if (t.Length == 0) return 0;
            int i = t.Length - 1;
            if (i > 0 && char.IsSurrogatePair(t, i - 1)) i--;
            return char.IsSurrogate(t[i]) ? 0xFFFD : char.ConvertToUtf32(t, i);
        }

        // ---------------------------------------------------------------- lines

        private void LayParagraph(List<TextPiece> paragraph, TextLook empty, float width, bool wrap, bool ellipsis)
        {
            List<List<Item>> words = Words(paragraph);
            bool rtl = false;
            foreach (List<Item> w in words) { Item strong = w.FirstOrDefault(it => !it.Neutral); if (strong != null) { rtl = strong.Rtl; break; } }
            var line = new Line { Rtl = rtl };
            float used = 0;
            foreach (List<Item> word in words)
            {
                float w = word.Sum(it => it.Width), trail = word[word.Count - 1].Trail;
                if (wrap && line.Logical.Count > 0 && used + w - trail > width)
                {
                    Lines.Add(line);
                    line = new Line { Rtl = rtl };
                    used = 0;
                }
                if (wrap && line.Logical.Count == 0 && w - trail > width)
                {
                    // a word longer than the line: broken where the room ends
                    var rest = new Queue<Item>(word);
                    while (rest.Count > 0)
                    {
                        Item it = rest.Dequeue();
                        if (used + it.Width - it.Trail <= width || (line.Logical.Count == 0 && TextElements(it.Text) <= 1)) { line.Logical.Add(it); used += it.Width; continue; }
                        Item head, tail;
                        Split(it, width - used, line.Logical.Count == 0, out head, out tail);
                        if (head != null) { line.Logical.Add(head); used += head.Width; }
                        if (tail == null) continue;   // all of it fit after all
                        Lines.Add(line);
                        line = new Line { Rtl = rtl };
                        used = 0;
                        var next = new List<Item> { tail };
                        next.AddRange(rest);
                        rest = new Queue<Item>(next);
                    }
                    continue;
                }
                line.Logical.AddRange(word);
                used += w;
            }
            if (line.Logical.Count == 0)
            {
                // an empty paragraph: a line of the TextBlock's height
                var blank = new Item { Text = "", Look = empty, Face = FaceOf(empty), Neutral = true };
                Measure(blank);
                line.Logical.Add(blank);
            }
            Lines.Add(line);
            if (ellipsis && !wrap)
                foreach (Line l in Lines.Skip(Lines.Count - 1))
                    if (Trailless(l) > width) { Cut(l, width); Trimmed = true; }
        }

        private static int TextElements(string s) { return new StringInfo(s).LengthInTextElements; }

        // the longest start of the item that fits in room (a character at least on an empty line: lineEmpty), and what is
        // left (null: all of it fits)
        private void Split(Item it, float room, bool lineEmpty, out Item head, out Item tail)
        {
            var info = new StringInfo(it.Text);
            int count = info.LengthInTextElements, lo = 0, hi = count;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (Measure(it, info.SubstringByTextElements(0, mid)) <= room) lo = mid; else hi = mid - 1;
            }
            if (lo == 0) { head = null; tail = it; if (!lineEmpty) return; lo = 1; }
            if (lo >= count) { head = it; tail = null; return; }
            head = Copy(it, info.SubstringByTextElements(0, lo));
            tail = Copy(it, info.SubstringByTextElements(lo));
        }

        private Item Copy(Item it, string text)
        {
            var copy = new Item { Text = text, Look = it.Look, Face = it.Face, Rtl = it.Rtl, Neutral = it.Neutral, Word = it.Word };
            Measure(copy);
            return copy;
        }

        private static float Trailless(Line l)
        {
            if (l.Logical.Count == 0) return 0;
            return l.Logical.Sum(it => it.Width) - l.Logical[l.Logical.Count - 1].Trail;
        }

        // the line cut where the room ends, with an ellipsis in the look of its last part
        private void Cut(Line line, float room)
        {
            Item last = line.Logical.LastOrDefault(it => it.Text.Length > 0) ?? line.Logical[line.Logical.Count - 1];
            var dots = new Item { Text = "…", Look = last.Look, Face = FaceFor(last.Face, last.Look, 0x2026), Neutral = true };
            Measure(dots);
            float left = room - dots.Width;
            var kept = new List<Item>();
            float used = 0;
            foreach (Item it in line.Logical)
            {
                if (used + it.Width - it.Trail <= left) { kept.Add(it); used += it.Width; continue; }
                Item head, tail;
                Split(it, left - used, false, out head, out tail);
                if (head != null && head.Width - head.Trail <= left - used + 0.5f)
                {
                    string t = head.Text.TrimEnd();
                    kept.Add(t.Length == head.Text.Length ? head : Copy(head, t));
                }
                break;
            }
            if (kept.Count > 0)
            {
                Item end = kept[kept.Count - 1];
                string t = end.Text.TrimEnd();
                if (t.Length != end.Text.Length) kept[kept.Count - 1] = Copy(end, t);
            }
            dots.Rtl = line.Rtl;
            kept.Add(dots);
            line.Logical = kept;
        }

        // the lines one below the other, each as high as its largest text (or the height asked)
        private void Stack(float lineHeight)
        {
            float top = 0;
            foreach (Line l in Lines)
            {
                float ascent = 0, descent = 0, natural = 0;
                foreach (Item it in l.Logical)
                {
                    ascent = Math.Max(ascent, it.Ascent);
                    descent = Math.Max(descent, it.Descent);
                    natural = Math.Max(natural, it.Look.Size * 1.25f);
                }
                float h = float.IsNaN(lineHeight) || lineHeight <= 0 ? Math.Max(natural, ascent + descent) : lineHeight;
                l.Top = top;
                l.Height = h;
                l.Baseline = top + (h - (ascent + descent)) / 2 + ascent;
                top += h;
            }
            Height = top;
        }

        // the lines that fit in height, the last of them ending with an ellipsis
        private void CutAt(float height, float width, float lineHeight)
        {
            int keep = 0;
            while (keep < Lines.Count && Lines[keep].Top + Lines[keep].Height <= height + 0.5f) keep++;
            keep = Math.Max(1, keep);
            if (keep >= Lines.Count) return;
            Line last = Lines[keep - 1];
            Line next = Lines[keep];
            Lines.RemoveRange(keep, Lines.Count - keep);
            // the words of the next line would follow: the ellipsis says so
            last.Logical.AddRange(next.Logical.Take(1));
            Cut(last, width);
            Trimmed = true;
            Stack(lineHeight);
        }

        // each line's parts in the order they are seen, and where they are
        private void Place()
        {
            Width = 0;
            foreach (Line l in Lines)
            {
                l.Visual = Reorder(l);
                l.Width = Trailless(l);
                Width = Math.Max(Width, l.Width);
                Item lastLogical = l.Logical[l.Logical.Count - 1];
                float x = l.Visual.Count > 0 && l.Visual[0] == lastLogical && lastLogical.Rtl ? -lastLogical.Trail : 0;   // its spaces hang outside
                foreach (Item it in l.Visual) { it.X = x; x += it.Width; }
            }
        }

        // the parts of a line as seen: a stretch of the other direction turned round (spaces and punctuation go with what is around them)
        private static List<Item> Reorder(Line l)
        {
            List<Item> items = l.Logical;
            int n = items.Count;
            var rtl = new bool[n];
            for (int i = 0; i < n; i++)
            {
                if (!items[i].Neutral) { rtl[i] = items[i].Rtl; continue; }
                bool? before = null, after = null;
                for (int k = i - 1; k >= 0 && before == null; k--) if (!items[k].Neutral) before = items[k].Rtl;
                for (int k = i + 1; k < n && after == null; k++) if (!items[k].Neutral) after = items[k].Rtl;
                rtl[i] = before.HasValue && after.HasValue && before == after ? before.Value : l.Rtl;
            }
            var order = Enumerable.Range(0, n).ToList();
            if (l.Rtl)
            {
                order.Reverse();
                ReverseRuns(order, i => !rtl[i]);
            }
            else ReverseRuns(order, i => rtl[i]);
            return order.Select(i => items[i]).ToList();
        }

        private static void ReverseRuns(List<int> order, Func<int, bool> inRun)
        {
            for (int i = 0; i < order.Count;)
            {
                if (!inRun(order[i])) { i++; continue; }
                int j = i;
                while (j < order.Count && inRun(order[j])) j++;
                order.Reverse(i, j - i);
                i = j;
            }
        }

        /// <summary>Where each line starts across <paramref name="width"/>, by the alignment, and where its links are.</summary>
        public Placement Align(float width, TextAlignment alignment)
        {
            var placed = new Placement { Lefts = new float[Lines.Count] };
            for (int n = 0; n < Lines.Count; n++)
            {
                Line l = Lines[n];
                float left = alignment == TextAlignment.Left ? 0 : alignment == TextAlignment.Right ? width - l.Width : (width - l.Width) / 2;
                placed.Lefts[n] = left;
                // the links, a rectangle per line (a link broken across lines has several)
                Hyperlink open = null;
                SKRect rect = SKRect.Empty;
                foreach (Item it in l.Visual)
                {
                    Hyperlink link = it.Look.Link;
                    float from, to;
                    Ink(l, it, out from, out to);
                    var r = new SKRect(left + it.X + from, l.Top, left + it.X + to, l.Top + l.Height);
                    if (link != null && link == open) { rect.Union(r); continue; }
                    if (open != null) placed.LinkAreas.Add(new LinkArea { Link = open, Rect = rect });
                    open = link;
                    rect = r;
                }
                if (open != null) placed.LinkAreas.Add(new LinkArea { Link = open, Rect = rect });
            }
            return placed;
        }

        // where the item has ink, from its X: the spaces that end the line left out (at the left of words right to left)
        private static void Ink(Line l, Item it, out float from, out float to)
        {
            bool last = it == l.Logical[l.Logical.Count - 1];
            from = last && it.Rtl ? it.Trail : 0;
            to = it.Width - (last && !it.Rtl ? it.Trail : 0);
        }

        /// <summary>Draws the text, placed by <paramref name="placed"/>, with its top left corner at (<paramref name="x"/>, <paramref name="y"/>).</summary>
        public void Draw(SKCanvas canvas, float x, float y, Placement placed)
        {
            for (int n = 0; n < Lines.Count; n++)
            {
                Line l = Lines[n];
                float baseline = y + l.Baseline;
                foreach (Item it in l.Visual)
                {
                    if (it.Text.Length == 0) continue;
                    float left = x + placed.Lefts[n] + it.X, from, to;
                    Ink(l, it, out from, out to);
                    if (it.Look.Back.HasValue)
                        using (SKPaint back = ControlPainter.Fill(it.Look.Back.Value))
                            canvas.DrawRect(new SKRect(left, baseline - it.Ascent, left + it.Width, baseline + it.Descent), back);
                    using (SKPaint paint = Paint(it))
                    {
                        canvas.DrawShapedText(ShaperOf(it.Face), it.Text, left, baseline, paint);
                        float thick = Math.Max(1, it.Look.Size / 14);
                        using (SKPaint line = ControlPainter.Stroke(it.Look.Fore, thick))
                        {
                            if (it.Look.Under) { float uy = baseline + Math.Max(1.5f, it.Descent * 0.4f); canvas.DrawLine(left + from, uy, left + to, uy, line); }
                            if (it.Look.Strike) { float sy = baseline - it.Look.Size * 0.3f; canvas.DrawLine(left + from, sy, left + to, sy, line); }
                        }
                    }
                }
            }
        }

        /// <summary>True once disposed: drawn no more (a test sees that none in use is).</summary>
        internal bool IsDisposed { get; private set; }

        public void Dispose()
        {
            lock (shapers)
            {
                IsDisposed = true;
                foreach (SKShaper s in shapers.Values) s.Dispose();
                shapers.Clear();
            }
        }
    }
}
