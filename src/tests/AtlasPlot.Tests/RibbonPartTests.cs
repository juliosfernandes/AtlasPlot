using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity.UserActions;
using Xunit;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    /// <summary>Where the parts of a ribbon and of a menu bar are, for a designer.</summary>
    public class RibbonPartTests
    {
        [Fact]
        public void A_ribbon_tells_where_its_parts_are_and_what_is_under_a_pixel()
        {
            var ribbon = new Ribbon();
            var tab = new RibbonTab { Header = "Home" };
            var other = new RibbonTab { Header = "View" };
            var group = new RibbonGroup { Header = "File" };
            var open = new RibbonButton { Text = "Open" };
            var save = new RibbonButton { Text = "Save", Size = RibbonItemSize.Medium };
            group.Items.Add(open);
            group.Items.Add(save);
            tab.Groups.Add(group);
            ribbon.Tabs.Add(tab);
            ribbon.Tabs.Add(other);
            var figure = new Figure();
            figure.Add(ribbon, DockPlacement.Top);
            figure.Layout(900, 600);

            ScottPlot.PixelRect title = ribbon.PartRect(tab), box = ribbon.PartRect(group), button = ribbon.PartRect(open);
            Assert.True(title.Width > 0 && box.Width > 0 && button.Width > 0);
            Assert.True(button.Left >= box.Left && button.Right <= box.Right + 0.5f && button.Top >= box.Top);
            Assert.Same(open, ribbon.PartAt(new Pixel((button.Left + button.Right) / 2, (button.Top + button.Bottom) / 2)));
            Assert.Same(tab, ribbon.PartAt(new Pixel((title.Left + title.Right) / 2, (title.Top + title.Bottom) / 2)));
            Assert.Equal(0, ribbon.PartRect(new RibbonGroup()).Width);   // not in the ribbon
            Assert.True(ribbon.PartRect(other).Width > 0);               // the title of a tab not shown

            var empty = new RibbonGroup { Header = "New" };
            tab.Groups.Add(empty);
            ribbon.Refresh();
            figure.Layout(900, 601);
            Assert.Equal(0, ribbon.PartRect(empty).Width);               // left out, as in Office
            ribbon.ShowsEmptyGroups = true;
            figure.Layout(900, 600);
            Assert.True(ribbon.PartRect(empty).Width >= 56);             // shown, with room to drop in
        }

        [Fact]
        public void A_click_on_a_tab_shows_its_groups()
        {
            var ribbon = new Ribbon();
            var home = new RibbonTab { Header = "Home" };
            var view = new RibbonTab { Header = "View" };
            var files = new RibbonGroup { Header = "File" };
            var zoom = new RibbonGroup { Header = "Zoom" };
            files.Items.Add(new RibbonButton { Text = "Open" });
            zoom.Items.Add(new RibbonButton { Text = "Fit" });
            home.Groups.Add(files);
            view.Groups.Add(zoom);
            ribbon.Tabs.Add(home);
            ribbon.Tabs.Add(view);
            var figure = new Figure();
            figure.Add(ribbon, DockPlacement.Top);
            figure.Layout(900, 600);
            Assert.True(ribbon.PartRect(files).Width > 0 && ribbon.PartRect(zoom).Width == 0);

            ScottPlot.PixelRect title = ribbon.PartRect(view);
            var at = new Pixel((title.Left + title.Right) / 2, (title.Top + title.Bottom) / 2);
            figure.Input.Process(new MouseMove(at));
            figure.Input.Process(new LeftMouseDown(at));
            figure.Input.Process(new LeftMouseUp(at));
            figure.Layout(900, 600);
            Assert.Same(view, ribbon.SelectedTab);
            Assert.True(ribbon.PartRect(zoom).Width > 0 && ribbon.PartRect(files).Width == 0);
        }

        [Fact]
        public void A_key_tip_is_before_a_text_with_no_icon_and_over_an_icon()
        {
            var ribbon = new Ribbon();
            var group = new RibbonGroup { Header = "Surface" };
            var large = new RibbonButton { Text = "Colors" };
            var plain = new RibbonButton { Text = "Lit", Size = RibbonItemSize.Medium };
            var pictured = new RibbonButton { Text = "Zoom", Size = RibbonItemSize.Medium, Icon = Icons.IconSource.FromDrawing((canvas, r, color) => { }) };
            foreach (RibbonButton b in new[] { large, plain, pictured }) group.Items.Add(b);
            var tab = new RibbonTab { Header = "Home", KeyTip = "H" };
            tab.Groups.Add(group);
            ribbon.Tabs.Add(tab);
            var figure = new Figure();
            figure.Add(ribbon, DockPlacement.Top);
            figure.Layout(900, 600);
            ribbon.ShowKeyTips = true;
            figure.Input.Process(new KeyDown(Interactivity.Key.Character('H')));   // the tips of the items of the tab

            var tips = ribbon.KeyTipRects().ToDictionary(t => t.Key, t => t.Value);
            ScottPlot.PixelRect lit = ribbon.PartRect(plain), zoom = ribbon.PartRect(pictured), colors = ribbon.PartRect(large);
            Assert.True(tips["L"].Right <= lit.Left + 6);                                  // the text begins there
            Assert.True(tips["L"].Left >= colors.Right - 7);                               // nor over the text of the button before
            Assert.Equal((lit.Top + lit.Bottom) / 2, tips["L"].MidY, 1);
            Assert.True(tips["Z"].Left >= zoom.Left && tips["Z"].Right <= zoom.Left + 24);   // over the icon

            // under the text of the large button, and above the title of the group
            float title = ribbon.PartRect(group).Bottom - (ribbon.Style.FontSize + 6) / 2 - 2;
            Assert.True(tips["C"].Bottom <= title - ribbon.Style.FontSize / 2);
            Assert.True(tips["C"].Top >= colors.Top + 8 + ribbon.Style.LargeIconSize + ribbon.Style.FontSize);
        }

        [Fact]
        public void A_menu_bar_tells_where_its_items_are()
        {
            var menu = new Menu();
            var file = new MenuItem { Header = "File" };
            var edit = new MenuItem { Header = "Edit" };
            menu.Items.Add(file);
            menu.Items.Add(edit);
            var figure = new Figure();
            figure.Add(menu, DockPlacement.Top);
            figure.Layout(600, 400);
            ScottPlot.PixelRect a = menu.ItemRect(file), b = menu.ItemRect(edit);
            Assert.True(a.Width > 0 && b.Width > 0 && b.Left >= a.Right - 0.5f);
            Assert.Equal(0, menu.ItemRect(new MenuItem { Header = "Other" }).Width);
        }
    }
}
