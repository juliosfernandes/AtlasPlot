using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using AtlasPlot.Automation;
using AtlasPlot.Controls;
using AtlasPlot.Controls.Documents;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>Formatted text in a TextBlock: its pieces, how it is laid out, its links, what a reader and an SVG get.</summary>
    public class TextBlockInlinesTests
    {
        private static TextBlock Placed(TextBlock block, float width = 300, float height = 120)
        {
            var figure = new Figure();
            figure.Add(block, new PixelPlacement(new ScottPlot.PixelRect(10, 10 + width, 10 + height, 10)));
            figure.Layout(400, 300);
            using (SkiaSharp.SKImage image = figure.GetImage(400, 300, 1)) { }   // drawn once: its links are where they are drawn
            return block;
        }

        private static string Seen(RichTextLayout.Line line) { return string.Concat(line.Visual.Select(i => i.Text)); }

        [Fact]
        public void Inlines_take_the_place_of_text_and_a_text_alone_keeps_its_one_line_path()
        {
            var plain = new TextBlock("Amplitude");
            Assert.False(plain.IsFormatted);                           // as fast as before: one line drawn as it always was
            var rich = new TextBlock("ignored");
            rich.Inlines.Add(new Run("Peak "));
            rich.Inlines.Add(new Bold(new Run("3.2")));
            rich.Inlines.Add(new LineBreak());
            rich.Inlines.Add(new Italic(new Run("volts")));
            Assert.True(rich.IsFormatted);
            Assert.Equal("Peak 3.2\nvolts", rich.PlainText);
            Assert.Equal("Peak 3.2\nvolts", new AutomationPeer(rich).GetName());
            RichTextLayout laid = rich.LayoutFor(300, float.PositiveInfinity);
            Assert.Equal(2, laid.Lines.Count);
            Assert.True(laid.Lines[0].Visual.Any(i => i.Look.Bold && i.Text == "3.2"));
            Assert.True(laid.Lines[1].Visual.All(i => i.Look.Italic));
        }

        [Fact]
        public void A_piece_takes_what_it_does_not_set_from_its_span_and_the_text_block()
        {
            var block = new TextBlock { FontSize = 15, Foreground = new ScottPlot.Color(10, 20, 30) };
            var red = new ScottPlot.Color(200, 0, 0);
            block.Inlines.Add(new Span(new Run("a"), new Run("b") { FontSize = 30 }) { Foreground = red, TextDecorations = TextDecorations.Strikethrough });
            block.Inlines.Add(new Run("c"));
            RichTextLayout laid = block.LayoutFor(300, float.PositiveInfinity);
            var items = laid.Lines[0].Visual;
            Assert.Equal(red, items[0].Look.Fore);
            Assert.True(items[0].Look.Strike);
            Assert.Equal(15, items[0].Look.Size);
            Assert.Equal(30, items[1].Look.Size);
            Assert.Equal(new ScottPlot.Color(10, 20, 30), items[2].Look.Fore);
            Assert.False(items[2].Look.Strike);
        }

        [Fact]
        public void Wrapped_lines_of_mixed_sizes_stay_in_their_room_on_one_baseline()
        {
            var block = new TextBlock { TextWrapping = TextWrapping.Wrap };
            block.Inlines.Add(new Run("The quick brown fox jumps "));
            block.Inlines.Add(new Run("over") { FontSize = 28 });
            block.Inlines.Add(new Run(" the lazy dog, and then runs far away into the hills."));
            RichTextLayout laid = block.LayoutFor(120, float.PositiveInfinity);
            Assert.True(laid.Lines.Count >= 3);
            foreach (RichTextLayout.Line l in laid.Lines) Assert.True(l.Width <= 120.5f, "a line of " + l.Width);
            RichTextLayout.Line big = laid.Lines.First(l => l.Visual.Any(i => i.Look.Size == 28));
            RichTextLayout.Line small = laid.Lines.First(l => l.Visual.All(i => i.Look.Size != 28));
            Assert.True(big.Height > small.Height);                    // its line as high as its largest text
            Assert.True(big.Baseline - big.Top > small.Baseline - small.Top);
            block.LineHeight = 40;
            laid = block.LayoutFor(120, float.PositiveInfinity);
            Assert.True(laid.Lines.All(l => l.Height == 40));
            block.TextAlignment = TextAlignment.Right;
            laid = block.LayoutFor(120, float.PositiveInfinity);
            Assert.True(laid.Lines.All(l => Math.Abs(l.Left + l.Width - 120) < 0.5f));
        }

        [Fact]
        public void An_ellipsis_ends_a_line_that_has_no_room_and_the_last_line_that_fits()
        {
            var one = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
            one.Inlines.Add(new Run("A very long label that cannot fit in the room it has"));
            RichTextLayout laid = one.LayoutFor(100, 30);
            Assert.Single(laid.Lines);
            Assert.EndsWith("…", Seen(laid.Lines[0]));
            Assert.True(laid.Lines[0].Width <= 100.5f);
            var wrapped = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis, TextWrapping = TextWrapping.Wrap };
            wrapped.Inlines.Add(new Run("One two three four five six seven eight nine ten eleven twelve thirteen fourteen"));
            laid = wrapped.LayoutFor(90, 40);
            Assert.True(laid.Height <= 40.5f);
            Assert.EndsWith("…", Seen(laid.Lines[laid.Lines.Count - 1]));
        }

        [Fact]
        public void Right_to_left_words_accents_and_emoji_are_kept_whole_and_in_reading_order()
        {
            var block = new TextBlock();
            block.Inlines.Add(new Run("abc שלום עולם def"));
            RichTextLayout.Line line = block.LayoutFor(400, float.PositiveInfinity).Lines[0];
            List<string> words = line.Visual.Select(i => i.Text.Trim()).Where(t => t.Length > 0).ToList();
            Assert.Equal(new[] { "abc", "עולם", "שלום", "def" }, words.ToArray());   // the Hebrew turned round, among Latin
            var hebrew = new TextBlock();
            hebrew.Inlines.Add(new Run("שלום 123"));
            line = hebrew.LayoutFor(400, float.PositiveInfinity).Lines[0];
            Assert.True(line.Rtl);
            Assert.Equal("123", line.Visual[0].Text.Trim());           // the number at the left, read left to right
            var accents = new TextBlock { TextWrapping = TextWrapping.Wrap };
            accents.Inlines.Add(new Run("cafe\u0301 a\u0300 la\u0300 😀👍🏽 fin"));
            RichTextLayout laid = accents.LayoutFor(20, float.PositiveInfinity);   // so narrow it breaks inside words
            string all = string.Concat(laid.Lines.SelectMany(l => l.Logical).Select(i => i.Text));
            Assert.Equal("cafe\u0301 a\u0300 la\u0300 😀👍🏽 fin", all);
            foreach (RichTextLayout.Item i in laid.Lines.SelectMany(l => l.Logical))
            {
                Assert.False(i.Text.Length > 0 && (char.IsLowSurrogate(i.Text[0]) || i.Text[0] == '\u0301' || i.Text[0] == '\u0300'), "a character cut from what it belongs to: " + i.Text);
                Assert.False(i.Text.StartsWith("🏽"), "a skin tone cut from its hand");
            }
        }

        public sealed class Station : INotifyPropertyChanged
        {
            private string name = "North";
            public string Name { get { return name; } set { name = value; Changed(); } }
            private ScottPlot.Color color = new ScottPlot.Color(200, 0, 0);
            public ScottPlot.Color Color { get { return color; } set { color = value; Changed(); } }
            public event PropertyChangedEventHandler PropertyChanged;
            private void Changed([CallerMemberName] string n = null) { if (PropertyChanged != null) PropertyChanged(this, new PropertyChangedEventArgs(n)); }
        }

        [Fact]
        public void The_text_of_a_run_follows_a_binding()
        {
            var station = new Station();
            var block = new TextBlock { DataContext = station };
            var name = new Run();
            name.Bind("Text", new Binding("Name"));
            block.Inlines.Add(new Run("Station: "));
            block.Inlines.Add(new Bold(name));
            Placed(block);
            Assert.Equal("Station: North", block.PlainText);
            station.Name = "South";
            Assert.Equal("Station: South", block.PlainText);
        }

        private static TextBlock WithLinks(List<Uri> opened, out Hyperlink docs, out Hyperlink file, float width = 300)
        {
            var block = new TextBlock { TextWrapping = TextWrapping.Wrap };
            docs = new Hyperlink(new Run("the documentation of the whole library")) { NavigateUri = new Uri("https://example.org/docs") };
            file = new Hyperlink(new Run("a file")) { NavigateUri = new Uri("file:///C:/notes.txt") };
            block.Inlines.Add(new Run("Read "));
            block.Inlines.Add(docs);
            block.Inlines.Add(new Run(" or open "));
            block.Inlines.Add(file);
            block.Inlines.Add(new Run("."));
            var figure = new Figure();
            figure.UriLauncher = uri => { opened.Add(uri); return true; };
            figure.Add(block, new PixelPlacement(new ScottPlot.PixelRect(10, 10 + width, 130, 10)));
            figure.Layout(400, 300);
            using (SkiaSharp.SKImage image = figure.GetImage(400, 300, 1)) { }
            return block;
        }

        [Fact]
        public void A_link_in_the_text_opens_with_a_click_even_broken_across_lines()
        {
            var opened = new List<Uri>();
            Hyperlink docs, file;
            TextBlock block = WithLinks(opened, out docs, out file, 120);
            var rects = block.LinkRects.Where(r => r.Key == docs).Select(r => r.Value).ToList();
            Assert.True(rects.Count >= 2, "the link broken across lines: " + rects.Count);
            Hyperlink clicked = null;
            block.LinkClicked += (s, e) => clicked = e.Link;
            SkiaSharp.SKRect second = rects[1];
            var at = new ScottPlot.Pixel(second.MidX, second.MidY);
            block.Figure.Input.Process(new MouseMove(at));
            block.Figure.Input.Process(new LeftMouseDown(at));
            block.Figure.Input.Process(new LeftMouseUp(at));
            Assert.Same(docs, clicked);
            Assert.Equal(new[] { "https://example.org/docs" }, opened.Select(u => u.AbsoluteUri).ToArray());
            Assert.True(docs.IsVisited);
            SkiaSharp.SKRect f = block.LinkRects.First(r => r.Key == file).Value;
            at = new ScottPlot.Pixel(f.MidX, f.MidY);
            block.Figure.Input.Process(new LeftMouseDown(at));
            block.Figure.Input.Process(new LeftMouseUp(at));
            Assert.Same(file, clicked);                                // clicked, but a file address does not open
            Assert.Single(opened);
            Assert.False(file.IsVisited);
        }

        [Fact]
        public void Tab_goes_through_each_link_Enter_opens_it_and_a_reader_hears_each_as_a_link()
        {
            var opened = new List<Uri>();
            Hyperlink docs, file;
            TextBlock block = WithLinks(opened, out docs, out file);
            Assert.True(block.Focusable);
            Assert.Equal(2, block.FocusParts);
            Figure figure = block.Figure;
            figure.Input.Process(new KeyDown(new Key("Tab")));
            Assert.True(block.IsFocused);
            Assert.Equal(0, block.FocusPart);
            figure.Input.Process(new KeyDown(new Key("Tab")));
            Assert.Equal(1, block.FocusPart);
            block.FocusPart = 0;
            figure.Input.Process(new KeyDown(Key.Enter));
            Assert.Equal(new[] { "https://example.org/docs" }, opened.Select(u => u.AbsoluteUri).ToArray());
            var peer = new AutomationPeer(block);
            Assert.Equal("Read the documentation of the whole library or open a file.", peer.GetName());
            IReadOnlyList<AutomationPeer> parts = peer.GetChildren();
            Assert.Equal(2, parts.Count);
            Assert.True(parts.All(p => p.GetAutomationControlType() == AutomationControlType.Hyperlink));
            Assert.Equal("a file", parts[1].GetName());
            Assert.False(new TextBlock("no links").Focusable);         // a text with no link takes no keyboard
        }

        [Fact]
        public void An_svg_keeps_the_text_as_text()
        {
            var block = new TextBlock();
            block.Inlines.Add(new Run("Plain "));
            block.Inlines.Add(new Bold(new Run("Strong")));
            block.Inlines.Add(new Hyperlink(new Run("Linked")) { NavigateUri = new Uri("https://example.org") });
            var figure = new Figure();
            figure.Add(block, new PixelPlacement(new ScottPlot.PixelRect(10, 310, 50, 10)));
            string svg = figure.ToSvg(400, 100);
            Assert.Contains("<text", svg);
            foreach (string word in new[] { "Plain", "Strong", "Linked" }) Assert.Contains(word, svg);
        }

        [Fact]
        public void A_link_takes_the_color_of_the_theme()
        {
            var block = new TextBlock();
            block.Inlines.Add(new Hyperlink(new Run("here")));
            var figure = new Figure { Theme = new Theme(true) { Link = new ScottPlot.Color(255, 160, 0) } };
            figure.Add(block, new PixelPlacement(new ScottPlot.PixelRect(10, 310, 50, 10)));
            Assert.Equal(new ScottPlot.Color(255, 160, 0), block.LayoutFor(300, 40).Lines[0].Visual[0].Look.Fore);
            Assert.True(block.LayoutFor(300, 40).Lines[0].Visual[0].Look.Under);
        }

        [Fact]
        public void A_wrapped_text_in_a_panel_is_as_high_as_its_lines()
        {
            var block = new TextBlock("A text long enough to need three or four lines in a narrow panel of a form") { TextWrapping = TextWrapping.Wrap };
            var panel = new StackPanel { Width = 160 };
            panel.Children.Add(block);
            var figure = new Figure { Content = panel };
            figure.Layout(400, 300);
            float lines = block.LayoutFor(block.LastRect.Width - 2, float.PositiveInfinity).Lines.Count;
            Assert.True(lines >= 3, lines + " lines");
            Assert.True(block.LastRect.Height >= lines * block.FontSize * 1.2f, "its height " + block.LastRect.Height + " for " + lines + " lines");
        }

        [Fact]
        public void A_run_bound_to_any_property_is_bound_once_and_follows_its_source()
        {
            var station = new Station();
            var block = new TextBlock { DataContext = station };
            var name = new Run();
            name.Bind("Text", new Binding("Name"));
            name.Bind("Foreground", new Binding("Color"));   // a setter that raised Changed bound it again, forever
            block.Inlines.Add(new Run("Station: "));
            block.Inlines.Add(new Bold(name));
            Assert.Equal(2, block.Bindings.Count);
            Assert.Equal("Station: North", block.PlainText);
            Assert.Equal(new ScottPlot.Color(200, 0, 0), name.Foreground);
            for (int i = 0; i < 5; i++) { station.Name = "S" + i; station.Color = new ScottPlot.Color((byte)0, (byte)(10 * i), (byte)0); }
            Assert.Equal(2, block.Bindings.Count);                     // none left behind
            Assert.Equal("Station: S4", block.PlainText);
            Assert.Equal(new ScottPlot.Color((byte)0, (byte)40, (byte)0), name.Foreground);
            block.Inlines.Clear();
            Assert.Empty(block.Bindings);
        }

        [Fact]
        public void A_piece_is_in_one_text_at_a_time()
        {
            var run = new Run("once");
            var first = new TextBlock();
            first.Inlines.Add(run);
            Assert.Throws<InvalidOperationException>(() => new TextBlock().Inlines.Add(run));
            Assert.Throws<InvalidOperationException>(() => first.Inlines.Add(run));
            first.Inlines.Remove(run);
            var second = new TextBlock();
            second.Inlines.Add(run);
            first.Inlines.Add(new Run("other"));
            first.Inlines[0] = new Run("again");
            Assert.Equal("once", second.PlainText);
        }

        [Fact]
        public void A_long_word_of_several_pieces_wraps_whole_whatever_piece_meets_the_edge()
        {
            foreach (float width in new[] { 0f, 8, 13, 21, 34, 55 })
            {
                var block = new TextBlock { TextWrapping = TextWrapping.Wrap };
                block.Inlines.Add(new Run("abc"));
                block.Inlines.Add(new Bold(new Run("d")));
                block.Inlines.Add(new Run("efghijklmnop"));
                block.Inlines.Add(new Italic(new Run("q")));
                block.Inlines.Add(new Run("rstuvwxyz \U0001F600x \u05E9\u05DC\u05D5\u05DD1\u05E2\u05D5\u05DC\u05DD"));
                RichTextLayout laid = block.LayoutFor(width, float.PositiveInfinity);
                string all = string.Concat(laid.Lines.SelectMany(l => l.Logical).Select(it => it.Text)).Replace(" ", "");
                Assert.Equal(block.PlainText.Replace(" ", ""), all);
                Assert.True(laid.Lines.Count > 1);
            }
        }

        [Fact]
        public void Text_cut_in_the_middle_of_an_emoji_is_laid_out_and_drawn()
        {
            string face = "smile \U0001F600 end";
            var block = new TextBlock { TextWrapping = TextWrapping.Wrap };
            block.Inlines.Add(face.Substring(0, 7));                    // a high surrogate alone
            block.Inlines.Add(face.Substring(7));                       // a low one alone
            block.Inlines.Add("\uD800x");
            RichTextLayout laid = Placed(block).LayoutFor(60, float.PositiveInfinity);
            Assert.Contains("\uFFFD", string.Concat(laid.Lines.SelectMany(l => l.Logical).Select(it => it.Text)));
            var plain = new TextBlock("cut \uD83D") { TextWrapping = TextWrapping.Wrap };
            Placed(plain);
        }

        [Fact]
        public void A_wrapped_text_aligned_left_is_measured_at_the_room_it_gets()
        {
            var block = new TextBlock("A text long enough to need three or four lines in a narrow panel of a form")
            {
                TextWrapping = TextWrapping.Wrap,
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            var panel = new StackPanel { Width = 160 };
            panel.Children.Add(block);
            var figure = new Figure { Content = panel };
            figure.Layout(400, 300);
            Assert.True(block.LastRect.Width <= 160.5f, "its width " + block.LastRect.Width);
            float lines = block.LayoutFor(block.LastRect.Width - 2, float.PositiveInfinity).Lines.Count;
            Assert.True(lines >= 3, lines + " lines");
            Assert.True(block.LastRect.Height >= lines * block.FontSize * 1.2f, "its height " + block.LastRect.Height + " for " + lines + " lines");
            Assert.False(block.WantsAnotherHeight(block.LastRect.Width));   // settled: no more layouts
        }

        [Fact]
        public void A_link_that_ends_a_line_right_to_left_is_underlined_where_its_letters_are()
        {
            var block = new TextBlock { TextWrapping = TextWrapping.Wrap };
            var link = new Hyperlink(new Run("\u05E9\u05DC\u05D5\u05DD \u05E2\u05D5\u05DC\u05DD     ")) { NavigateUri = new Uri("https://example.org") };
            block.Inlines.Add(link);
            block.Inlines.Add(new Run("\u05D5\u05E2\u05D5\u05D3 \u05DE\u05D9\u05DC\u05D9\u05DD"));
            RichTextLayout laid = block.LayoutFor(75, float.PositiveInfinity);
            RichTextLayout.Line first = laid.Lines[0];
            RichTextLayout.Item last = first.Logical[first.Logical.Count - 1];
            Assert.True(last.Rtl && last.Trail > 0, "a word right to left that ends in spaces");
            RichTextLayout.LinkArea area = laid.LinkAreas.First(a => a.Rect.Top < first.Top + first.Height);
            Assert.Equal(first.Left + last.X + last.Trail, area.Rect.Left, 1);  // the spaces, at the left, left out
            Assert.True(area.Rect.Right >= first.Left + last.X + last.Width - 0.5f, "its letters, to their right end");
        }

        [Fact]
        public void A_comma_and_a_space_between_words_right_to_left_and_left_to_right_are_drawn_left_to_right()
        {
            var block = new TextBlock();
            block.Inlines.Add(new Run("Results \u05E9\u05DC\u05D5\u05DD, caf\u00E9 \u05E9\u05DC\u05D5\u05DD, \u05E2\u05D5\u05DC\u05DD"));
            RichTextLayout.Line line = block.LayoutFor(600, float.PositiveInfinity).Lines[0];
            RichTextLayout.Item hebrew = line.Logical.First(it => it.Rtl);
            Assert.Equal("\u05E9\u05DC\u05D5\u05DD", hebrew.Text);                            // its comma and space are not in it
            Assert.False(line.Logical.First(it => it.Text.StartsWith(",")).Rtl);
            Assert.True(line.Logical.Any(it => it.Rtl && it.Text == "\u05E9\u05DC\u05D5\u05DD, "));   // before words right to left, they stay
        }

        [Fact]
        public void Formatted_text_goes_to_the_top_of_a_tall_room_when_told_so()
        {
            var top = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Top };
            top.Inlines.Add(new Run("At the top"));
            var middle = new TextBlock { TextWrapping = TextWrapping.Wrap };
            middle.Inlines.Add(new Run("In the middle"));
            var figure = new Figure();
            figure.Add(top, new PixelPlacement(new ScottPlot.PixelRect(10, 190, 210, 10)));
            figure.Add(middle, new PixelPlacement(new ScottPlot.PixelRect(200, 390, 210, 10)));
            figure.Layout(400, 300);
            using (SkiaSharp.SKImage image = figure.GetImage(400, 300, 1))
            {
                var linkless = typeof(TextBlock).GetField("originY", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
                Assert.Equal(top.LastRect.Top, (float)linkless.GetValue(top), 1);
                Assert.True((float)linkless.GetValue(middle) > middle.LastRect.Top + 50);
            }
        }
    }
}
