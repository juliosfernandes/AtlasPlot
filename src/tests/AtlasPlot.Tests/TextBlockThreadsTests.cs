using System;
using System.Diagnostics;
using System.Threading;
using AtlasPlot.Automation;
using AtlasPlot.Controls;
using AtlasPlot.Controls.Documents;
using AtlasPlot.Interactivity;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>
    /// Formatted text changed on one thread while another draws it (Avalonia's render thread), and inlines that would
    /// hold themselves.
    /// </summary>
    public class TextBlockThreadsTests
    {
        [Fact]
        public void A_text_changed_on_one_thread_while_others_draw_and_read_it_never_breaks()
        {
            var station = new TextBlockInlinesTests.Station();
            var block = new TextBlock { TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis, DataContext = station };
            var figure = new Figure();
            figure.Add(block, new PixelPlacement(new ScottPlot.PixelRect(10, 210, 130, 10)));
            Exception failed = null;
            int frames = 0, reads = 0;
            var stop = new ManualResetEventSlim(false);
            // the render thread: draws without stopping
            var drawer = new Thread(() =>
            {
                try
                {
                    while (!stop.IsSet)
                    {
                        using (SkiaSharp.SKImage image = figure.GetImage(240, 160, 1)) { }
                        frames++;
                    }
                }
                catch (Exception e) { failed = failed ?? e; }
            });
            // the mouse and a screen reader: the links where they are, the text
            var reader = new Thread(() =>
            {
                try
                {
                    while (!stop.IsSet)
                    {
                        foreach (var r in block.LinkRects) { }
                        new AutomationPeer(block).GetName();
                        block.FocusRing(block.LastRect);
                        reads++;
                    }
                }
                catch (Exception e) { failed = failed ?? e; }
            });
            drawer.Start();
            reader.Start();
            var watch = Stopwatch.StartNew();
            int i = 0;
            try
            {
                while (watch.Elapsed < TimeSpan.FromSeconds(3) && failed == null)
                {
                    block.Text = "A text " + i;
                    var name = new Run();
                    name.Bind("Text", new Binding("Name"));
                    var link = new Hyperlink(new Run("a link broken across lines " + i)) { NavigateUri = new Uri("https://example.org") };
                    block.Inlines = new InlineCollection { new Run("Station "), new Bold(name), new Run(" and "), link, new LineBreak(), new Run("more words to wrap " + i) };
                    station.Name = "N" + i;   // the bound run, from this thread
                    block.Inlines.Add(new Italic(new Run("then " + i)) { Foreground = new ScottPlot.Color(200, 0, 0) });
                    link.IsVisited = i % 2 == 0;
                    block.FontSize = 12 + i % 5;
                    if (i % 7 == 0) block.Inlines.Clear();
                    i++;
                }
            }
            finally
            {
                stop.Set();
                drawer.Join();
                reader.Join();
            }
            Assert.Null(failed);
            Assert.True(frames > 3 && reads > 3 && i > 3, frames + " frames, " + reads + " reads, " + i + " changes");
        }

        [Fact]
        public void A_span_cannot_hold_itself_nor_a_span_that_holds_it()
        {
            var self = new Span();
            Assert.Throws<InvalidOperationException>(() => self.Inlines.Add(self));
            Assert.Empty(self.Inlines);
            var outer = new Span();
            var inner = new Span();
            outer.Inlines.Add(inner);
            Assert.Throws<InvalidOperationException>(() => inner.Inlines.Add(outer));
            var deepest = new Bold();
            inner.Inlines.Add(deepest);
            Assert.Throws<InvalidOperationException>(() => deepest.Inlines.Add(outer));
            deepest.Inlines.Add(new Run("x"));
            Assert.Throws<InvalidOperationException>(() => deepest.Inlines[0] = outer);   // replaced: refused too
            Assert.Throws<InvalidOperationException>(() => deepest.Inlines[0] = deepest);
            var block = new TextBlock();
            block.Inlines.Add(outer);
            Assert.Equal("x", block.PlainText);
        }
    }
}
