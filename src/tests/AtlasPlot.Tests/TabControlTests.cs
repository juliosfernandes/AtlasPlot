using System.Collections.Generic;
using System.Linq;
using AtlasPlot.Automation;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;
using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot.Tests
{
    /// <summary>A TabControl: which page is shown, its tabs under the mouse and the keyboard, and where they are.</summary>
    public class TabControlTests
    {
        private static void Draw(Figure figure) { figure.GetImage(400, 300, 1).Dispose(); }

        private static TabControl Three(Figure figure)
        {
            var tabs = new TabControl(new TabItem("One", new Button("1")), new TabItem("Two", new Button("2")), new TabItem("Three", new Button("3")));
            figure.Content = tabs;
            Draw(figure);
            return tabs;
        }

        private static void Click(Figure figure, PixelRect at)
        {
            var p = new Pixel((at.Left + at.Right) / 2, (at.Top + at.Bottom) / 2);
            figure.Input.Process(new LeftMouseDown(p));
            figure.Input.Process(new LeftMouseUp(p));
            Draw(figure);
        }

        [Fact]
        public void A_click_shows_the_page_of_a_tab_alone()
        {
            var figure = new Figure();
            TabControl tabs = Three(figure);
            int changes = 0;
            tabs.SelectionChanged += (s, e) => changes++;
            Assert.Equal(0, tabs.SelectedIndex);
            Click(figure, tabs.TabRect(tabs.Items[1]));
            Assert.Equal(1, tabs.SelectedIndex);
            Assert.Equal(1, changes);
            FigureElement one = ((TabItem)tabs.Items[0]).Content, two = ((TabItem)tabs.Items[1]).Content;
            Assert.True(figure.LastLayout.Any(l => l.Element == two));
            Assert.False(figure.LastLayout.Any(l => l.Element == one));
            Assert.True(two.LastRect.Top > tabs.TabRect(tabs.Items[1]).Bottom);
        }

        [Fact]
        public void The_keyboard_goes_over_the_tabs_that_can_be_chosen()
        {
            var figure = new Figure();
            TabControl tabs = Three(figure);
            ((TabItem)tabs.Items[1]).IsEnabled = false;
            tabs.Focus();
            figure.Input.Process(new KeyDown(Key.Right));
            Assert.Equal(2, tabs.SelectedIndex);
            figure.Input.Process(new KeyDown(Key.Right));
            Assert.Equal(2, tabs.SelectedIndex);
            figure.Input.Process(new KeyDown(Key.Home));
            Assert.Equal(0, tabs.SelectedIndex);
            Click(figure, tabs.TabRect(tabs.Items[1]));
            Assert.Equal(0, tabs.SelectedIndex);
        }

        [Fact]
        public void The_page_chosen_follows_what_is_added_and_taken_out()
        {
            var tabs = new TabControl { SelectedIndex = 2 };   // before its pages, as a designer file may set it
            Assert.Equal(-1, tabs.SelectedIndex);
            foreach (string s in new[] { "a", "b", "c", "d" }) tabs.Items.Add(new TabItem(s));
            Assert.Equal(2, tabs.SelectedIndex);
            var chosen = (TabItem)tabs.SelectedItem;
            Assert.True(chosen.IsSelected);
            tabs.Items.Insert(0, new TabItem("first"));
            Assert.Equal(3, tabs.SelectedIndex);
            Assert.Same(chosen, tabs.SelectedItem);
            tabs.Items.Remove(chosen);
            Assert.Equal("d", ((TabItem)tabs.SelectedItem).Header);
            tabs.Items.RemoveAt(3);
            Assert.Equal("b", ((TabItem)tabs.SelectedItem).Header);
            tabs.Items.Clear();
            Assert.Null(tabs.SelectedItem);
            Assert.Equal(-1, tabs.SelectedIndex);
        }

        [Theory]
        [InlineData(Dock.Top)]
        [InlineData(Dock.Bottom)]
        [InlineData(Dock.Left)]
        [InlineData(Dock.Right)]
        public void Tabs_that_do_not_fit_scroll_to_the_one_chosen(Dock side)
        {
            var figure = new Figure();
            figure.Input.SetSize(400, 300);
            var tabs = new TabControl { TabStripPlacement = side };
            for (int i = 0; i < 30; i++) tabs.Items.Add(new TabItem("Page " + i));
            figure.Content = tabs;
            Draw(figure);
            Assert.False(Inside(figure, tabs.TabRect(tabs.Items[20])));
            tabs.SelectedIndex = 20;
            Draw(figure);
            Assert.True(Inside(figure, tabs.TabRect(tabs.Items[20])));
            PixelRect before = tabs.TabRect(tabs.Items[20]);
            figure.Input.Process(new MouseWheelUp(new Pixel((before.Left + before.Right) / 2, (before.Top + before.Bottom) / 2)));
            Draw(figure);
            PixelRect after = tabs.TabRect(tabs.Items[20]);
            Assert.True(after.Left > before.Left || after.Top > before.Top);
            Assert.Equal(20, tabs.SelectedIndex);
        }

        private static bool Inside(Figure figure, PixelRect r) { return r.Left >= 0 && r.Top >= 0 && r.Right <= 400 && r.Bottom <= 300; }

        [Fact]
        public void A_screen_reader_finds_the_tabs()
        {
            var figure = new Figure();
            TabControl tabs = Three(figure);
            var peer = new AutomationPeer(tabs);
            Assert.Equal("One", peer.GetValue());
            var parts = peer.GetChildren();
            Assert.Equal(new[] { "One", "Two", "Three" }, parts.Select(p => p.GetName()));
            Assert.True(parts[2].Invoke());
            Assert.Equal(2, tabs.SelectedIndex);
        }

        private static TabControl Documents(Figure figure)
        {
            var tabs = new TabControl(new TabItem("One") { CanClose = true }, new TabItem("Two") { CanClose = true, IsModified = true }, new TabItem("Three") { CanClose = true })
            {
                Style = TabStyle.Documents(), CanReorderTabs = true,
            };
            figure.Content = tabs;
            Draw(figure);
            return tabs;
        }

        private static Pixel Middle(PixelRect r) { return new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); }

        [Fact]
        public void The_cross_of_a_tab_closes_it_unless_the_program_keeps_it()
        {
            var figure = new Figure();
            TabControl tabs = Documents(figure);
            FigureElement two = tabs.Items[1];
            Assert.True(tabs.CloseRect(two).Width > 0);
            Assert.True(tabs.CloseRect(two).Right <= tabs.TabRect(two).Right);
            bool keep = true;
            int closed = 0;
            tabs.TabClosing += (s, e) => { Assert.Same(two, e.Item); e.Cancel = keep; };
            tabs.TabClosed += (s, e) => closed++;
            Click(figure, tabs.CloseRect(two));
            Assert.Equal(3, tabs.Items.Count);
            Assert.Equal(0, tabs.SelectedIndex);   // a click on the cross does not choose the tab
            keep = false;
            Click(figure, tabs.CloseRect(two));
            Assert.Equal(2, tabs.Items.Count);
            Assert.DoesNotContain(two, tabs.Items);
            Assert.Equal(1, closed);
        }

        [Fact]
        public void The_middle_button_closes_a_tab_that_can_close()
        {
            var figure = new Figure();
            TabControl tabs = Documents(figure);
            ((TabItem)tabs.Items[0]).CanClose = false;
            Draw(figure);
            Pixel first = Middle(tabs.TabRect(tabs.Items[0])), last = Middle(tabs.TabRect(tabs.Items[2]));
            figure.Input.Process(new MiddleMouseDown(first));
            figure.Input.Process(new MiddleMouseUp(first));
            Assert.Equal(3, tabs.Items.Count);
            figure.Input.Process(new MiddleMouseDown(last));
            figure.Input.Process(new MiddleMouseUp(last));
            Assert.Equal(2, tabs.Items.Count);
            Assert.Equal(new[] { "One", "Two" }, tabs.Items.Select(TabControl.HeaderOf));
        }

        [Fact]
        public void A_tab_dragged_goes_where_it_is_let_go()
        {
            var figure = new Figure();
            TabControl tabs = Documents(figure);
            FigureElement three = tabs.Items[2];
            TabMovedEventArgs moved = null;
            tabs.TabMoved += (s, e) => moved = e;
            Pixel from = Middle(tabs.TabRect(three)), to = new Pixel(tabs.TabRect(tabs.Items[0]).Left + 3, from.Y);
            figure.Input.Process(new MouseMove(from));
            figure.Input.Process(new LeftMouseDown(from));
            figure.Input.Process(new MouseMove(new Pixel(from.X - 20, from.Y)));
            figure.Input.Process(new MouseMove(to));
            figure.Input.Process(new LeftMouseUp(to));
            Assert.Equal(new[] { "Three", "One", "Two" }, tabs.Items.Select(TabControl.HeaderOf));
            Assert.NotNull(moved);
            Assert.Equal(2, moved.OldIndex);
            Assert.Equal(0, moved.NewIndex);
            Assert.Same(three, tabs.SelectedItem);
            tabs.CanReorderTabs = false;
            Pixel again = Middle(tabs.TabRect(three)), end = new Pixel(tabs.TabRect(tabs.Items[2]).Right - 3, again.Y);
            figure.Input.Process(new LeftMouseDown(again));
            figure.Input.Process(new MouseMove(new Pixel(again.X + 20, again.Y)));
            figure.Input.Process(new MouseMove(end));
            figure.Input.Process(new LeftMouseUp(end));
            Assert.Equal(new[] { "Three", "One", "Two" }, tabs.Items.Select(TabControl.HeaderOf));
        }

        [Fact]
        public void The_menu_of_a_tab_closes_it_and_the_program_adds_its_items()
        {
            var figure = new Figure();
            TabControl tabs = Documents(figure);
            List<string> headers = null;
            tabs.TabMenuOpening += (s, e) => { e.Items.Add(new MenuItem("Copy Path", () => { })); headers = e.Items.Select(i => i.Header).ToList(); };
            Pixel at = Middle(tabs.TabRect(tabs.Items[1]));
            figure.Input.Process(new RightMouseDown(at));
            figure.Input.Process(new RightMouseUp(at));
            Assert.Equal(new[] { "Close", "Close Others", "Close All", "Copy Path" }, headers);
            ContextMenu menu = figure.Elements.OfType<ContextMenu>().Single();
            menu.Items[1].Invoke();
            Assert.Equal(new[] { "Two" }, tabs.Items.Select(TabControl.HeaderOf));
        }

        [Fact]
        public void A_strip_alone_has_no_page()
        {
            var figure = new Figure();
            var tabs = new TabControl(new TabItem("One"), new TabItem("Two")) { Style = TabStyle.Documents(true), Height = 35 };
            var stack = new StackPanel();
            stack.Children.Add(tabs);
            figure.Content = stack;
            Draw(figure);
            Assert.Equal(35, tabs.LastRect.Height, 1);
            Assert.True(tabs.TabRect(tabs.Items[1]).Width >= 120);   // as wide as the tabs of documents at least
            Click(figure, tabs.TabRect(tabs.Items[1]));
            Assert.Equal(1, tabs.SelectedIndex);
        }

        [Fact]
        public void The_look_of_documents_is_flat_in_light_and_dark()
        {
            foreach (bool dark in new[] { false, true })
            {
                TabStyle s = TabStyle.Documents(dark);
                Assert.True(s.Flat);
                Assert.False(s.BoldSelected);
                Assert.NotEqual(s.StripColor, s.FillColor);
            }
        }
    }
}
