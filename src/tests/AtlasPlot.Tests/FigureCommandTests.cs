using AtlasPlot.Controls;
using AtlasPlot.Icons;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>A command shown in several places: what a button and a menu item take of it, and its shortcut anywhere in the figure.</summary>
    public class FigureCommandTests
    {
        private static IconSource Disk() { return IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 16 16'><rect x='2' y='2' width='12' height='12'/></svg>"); }

        [Fact]
        public void A_button_and_a_menu_item_show_the_text_and_icon_of_their_command_unless_they_have_their_own()
        {
            var save = new FigureCommand("Save") { Icon = Disk(), Shortcut = "Ctrl+S" };
            var plain = new Button { Command = save };
            Assert.Equal("Save", plain.ShownContent);
            Assert.Same(save.Icon, plain.ShownIcon);
            var own = new Button("Store") { Command = save };
            Assert.Equal("Store", own.ShownContent);
            Assert.Null(own.ShownIcon);                                // a text of its own: no picture added to it
            var item = new MenuItem { Command = save };
            Assert.Equal("Save", item.Header);
            Assert.Equal("Ctrl+S", item.InputGesture);
            Assert.NotNull(item.Icon);                                 // set after it was made, the command's picture too
            Assert.Equal("Save", new Automation.AutomationPeer(plain).GetName());
        }

        [Fact]
        public void The_shortcut_of_a_command_of_a_button_or_a_menu_bar_runs_anywhere_in_the_figure()
        {
            int saved = 0, opened = 0;
            var save = new FigureCommand("Save", () => saved++) { Shortcut = "Ctrl+S" };
            var open = new FigureCommand("Open", () => opened++) { Shortcut = "Ctrl+O" };
            var figure = new Figure();
            figure.Add(new Button { Command = save }, new PixelPlacement(new ScottPlot.PixelRect(0, 100, 30, 0)));
            var bar = new Menu();
            bar.Items.Add(MenuItem.Submenu("File", new MenuItem(open)));
            figure.Add(bar, new PixelPlacement(new ScottPlot.PixelRect(0, 300, 70, 40)));
            var box = new TextBox();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 110, 80)));
            figure.Input.Process(new KeyDown(Key.Control));
            figure.Input.Process(new KeyDown(new Key("S")));
            figure.Input.Process(new KeyUp(new Key("S")));
            figure.Input.Process(new KeyDown(new Key("O")));
            figure.Input.Process(new KeyUp(new Key("O")));
            figure.Input.Process(new KeyUp(Key.Control));
            Assert.Equal(1, saved);                                     // a button's command
            Assert.Equal(1, opened);                                    // an item of a menu bar
            save.CanExecute = false;
            figure.Input.Process(new KeyDown(Key.Control));
            figure.Input.Process(new KeyDown(new Key("S")));
            figure.Input.Process(new KeyUp(Key.Control));
            Assert.Equal(1, saved);                                     // a command that cannot run does nothing
        }
    }
}
