using System;
using System.Collections.Generic;
using AtlasPlot.Automation;
using AtlasPlot.Controls;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>A link: which addresses it opens, how, and what it tells a screen reader.</summary>
    public class HyperlinkButtonTests
    {
        private static Figure FigureOpening(List<Uri> opened, params FigureElement[] elements)
        {
            var figure = new Figure();
            figure.UriLauncher = uri => { opened.Add(uri); return true; };
            float top = 0;
            foreach (FigureElement e in elements)
            {
                figure.Add(e, new PixelPlacement(new ScottPlot.PixelRect(0, 200, top + 30, top)));
                top += 40;
            }
            return figure;
        }

        [Fact]
        public void A_click_opens_http_https_and_mailto_only_and_marks_it_visited_once_opened()
        {
            var opened = new List<Uri>();
            var web = new HyperlinkButton("Docs", new Uri("https://example.org/docs"));
            var mail = new HyperlinkButton("Write", new Uri("mailto:someone@example.org"));
            var file = new HyperlinkButton("File", new Uri("file:///C:/Windows/notepad.exe"));
            var none = new HyperlinkButton("Nothing");
            FigureOpening(opened, web, mail, file, none);
            int clicks = 0;
            foreach (HyperlinkButton link in new[] { web, mail, file, none }) link.Click += (s, e) => clicks++;
            web.PerformClick();
            mail.PerformClick();
            file.PerformClick();
            none.PerformClick();
            Assert.Equal(4, clicks);                                   // every one raises Click
            Assert.Equal(new[] { "https://example.org/docs", "mailto:someone@example.org" }, opened.ConvertAll(u => u.AbsoluteUri).ToArray());
            Assert.True(web.IsVisited);
            Assert.False(file.IsVisited);                              // not opened: not visited, as in Avalonia
            Assert.False(HyperlinkButton.Opens(new Uri("docs/page.html", UriKind.Relative)));
            Assert.False(HyperlinkButton.Opens(new Uri("javascript:alert(1)")));
        }

        [Fact]
        public void Enter_and_a_screen_reader_open_it_too_and_it_is_a_link_to_the_reader()
        {
            var opened = new List<Uri>();
            var link = new HyperlinkButton("Docs", new Uri("http://example.org/"));
            Figure figure = FigureOpening(opened, link);
            link.Focus();
            figure.Input.Process(new AtlasPlot.Interactivity.UserActions.KeyDown(AtlasPlot.Interactivity.Key.Enter));
            Assert.Single(opened);
            var peer = new AutomationPeer(link);
            Assert.Equal(AutomationControlType.Hyperlink, peer.GetAutomationControlType());
            Assert.Equal("Docs", peer.GetName());
            Assert.True(peer.Invoke());
            Assert.Equal(2, opened.Count);
            link.IsEnabled = false;
            link.PerformClick();
            Assert.Equal(2, opened.Count);                             // a disabled link opens nothing
        }

        [Fact]
        public void It_takes_the_link_color_of_the_theme_and_not_the_look_of_a_button()
        {
            var link = new HyperlinkButton("Docs");
            var figure = new Figure();
            figure.Add(link, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            Assert.Equal(0, link.Style.FillColor.A);
            figure.Theme = new Theme(true) { Link = new ScottPlot.Color(255, 160, 0) };
            Assert.Equal(new ScottPlot.Color(255, 160, 0), link.Style.TextColor);
            Assert.Equal(0, link.Style.FillColor.A);                   // still a link, in a dark theme
        }
    }
}
