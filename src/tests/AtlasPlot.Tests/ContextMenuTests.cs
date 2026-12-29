using System;
using System.Linq;
using System.Windows.Input;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;
using Key = AtlasPlot.Interactivity.Key;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Tests
{
    /// <summary>FigureElement.ContextMenu: what opens it, where, and what its items read.</summary>
    public class ContextMenuTests
    {
        private static Pixel Middle(FigureElement e) { return Middle(e.LastRect); }

        private static Pixel Middle(ScottPlot.PixelRect r) { return new Pixel((r.Left + r.Right) / 2, (r.Top + r.Bottom) / 2); }

        private static void RightClick(Figure figure, Pixel at)
        {
            figure.Input.Process(new MouseMove(at));
            figure.Input.Process(new RightMouseDown(at));
            figure.Input.Process(new RightMouseUp(at));
        }

        private static ContextMenu Open(Figure figure) { return figure.Elements.OfType<ContextMenu>().SingleOrDefault(); }

        private static Figure Laid(FigureElement content)
        {
            var figure = new Figure { Content = content };
            figure.Input.SetSize(400, 300);
            figure.Layout(400, 300);
            return figure;
        }

        private sealed class Relay : ICommand
        {
            public object Ran;
            public bool Can = true;
            public event EventHandler CanExecuteChanged;
            public bool CanExecute(object parameter) { return Can; }
            public void Execute(object parameter) { Ran = parameter; }
            public void Changed() { if (CanExecuteChanged != null) CanExecuteChanged(this, EventArgs.Empty); }
        }

        private sealed class Model
        {
            public string Title { get { return "Rename"; } }
            public Relay Rename { get; } = new Relay();
        }

        [Fact]
        public void A_right_click_opens_the_menu_of_the_control_at_the_mouse()
        {
            var button = new Button("Run") { ContextMenu = new ContextMenu(new[] { new MenuItem("Copy") }) };
            var stack = new StackPanel();
            stack.Children.Add(button);
            Figure figure = Laid(stack);
            Pixel at = Middle(button);
            RightClick(figure, at);
            ContextMenu open = Open(figure);
            Assert.Same(button.ContextMenu, open);
            Assert.Equal(at.X, open.Anchor.X, 1);
            open.Close();
            Assert.Null(Open(figure));
        }

        [Fact]
        public void A_control_with_none_passes_the_click_to_the_panel_around_it_but_a_text_field_does_not()
        {
            var plain = new Button("Plain");
            var field = new TextBox(null, "text");
            var stack = new StackPanel { ContextMenu = new ContextMenu(new[] { new MenuItem("Panel item") }) };
            stack.Children.Add(plain);
            stack.Children.Add(field);
            Figure figure = Laid(stack);
            RightClick(figure, Middle(plain));
            Assert.Same(stack.ContextMenu, Open(figure));
            Open(figure).Close();
            RightClick(figure, Middle(field));
            Assert.NotSame(stack.ContextMenu, Open(figure));   // as before (the figure's own menu): not the panel's
        }

        [Fact]
        public void An_axes_shows_its_own_menu_unless_one_is_set_on_it()
        {
            var figure = new Figure();
            Axes2D axes = figure.AddAxes2D();
            figure.Input.SetSize(400, 300);
            figure.Layout(400, 300);
            RightClick(figure, Middle(axes));
            ContextMenu builtIn = Open(figure);
            Assert.NotNull(builtIn);
            Assert.True(builtIn.Items.Any(i => i.Header == Localization.Get("Autoscale")));
            builtIn.Close();
            axes.ContextMenu = new ContextMenu(new[] { new MenuItem("Mine") });
            RightClick(figure, Middle(axes));
            Assert.Same(axes.ContextMenu, Open(figure));
        }

        [Fact]
        public void The_menu_key_and_Shift_F10_open_it_beside_the_control_with_the_keyboard()
        {
            var button = new Button("Run") { ContextMenu = new ContextMenu(new[] { new MenuItem("Copy") }) };
            var stack = new StackPanel();
            stack.Children.Add(button);
            Figure figure = Laid(stack);
            button.Focus();
            figure.Input.Process(new KeyDown(Key.Apps));
            figure.Input.Process(new KeyUp(Key.Apps));
            ContextMenu open = Open(figure);
            Assert.Same(button.ContextMenu, open);
            Assert.Equal(button.LastRect.Bottom, open.Anchor.Y, 1);
            open.Close();
            figure.Input.Process(new KeyDown(Key.Shift));
            figure.Input.Process(new KeyDown(new Key("F10")));
            figure.Input.Process(new KeyUp(new Key("F10")));
            figure.Input.Process(new KeyUp(Key.Shift));
            Assert.Same(button.ContextMenu, Open(figure));
        }

        [Fact]
        public void A_tab_keeps_its_own_menu_and_a_right_drag_is_no_click()
        {
            var tabs = new TabControl(new TabItem("One"), new TabItem("Two"));
            var stack = new StackPanel { ContextMenu = new ContextMenu(new[] { new MenuItem("Panel item") }) };
            stack.Children.Add(tabs);
            var below = new Border { Height = 40, Background = new ScottPlot.Color(200, 200, 200) };
            stack.Children.Add(below);
            Figure figure = Laid(stack);
            RightClick(figure, Middle(tabs.TabRect(tabs.Items[0])));
            Assert.NotSame(stack.ContextMenu, Open(figure));   // the tab's menu, not the panel's
            if (Open(figure) != null) Open(figure).Close();
            Pixel at = Middle(below);
            figure.Input.Process(new MouseMove(at));
            figure.Input.Process(new RightMouseDown(at));
            figure.Input.Process(new MouseMove(new Pixel(at.X + 40, at.Y)));
            figure.Input.Process(new RightMouseUp(new Pixel(at.X + 40, at.Y)));
            Assert.Null(Open(figure));
            RightClick(figure, at);
            Assert.Same(stack.ContextMenu, Open(figure));
        }

        [Fact]
        public void Shift_F10_opens_the_menu_beside_a_ribbon_and_the_keys_go_to_it_over_a_text_field()
        {
            var field = new TextBox(null, "text") { ContextMenu = new ContextMenu(new[] { new MenuItem("First"), new MenuItem("Second") }) };
            var root = new DockPanel();
            var ribbon = new Ribbon();
            ribbon.AddTab("Home").AddGroup("View").AddLarge("Fit");
            DockPanel.SetDock(ribbon, Dock.Top);
            root.Children.Add(ribbon);
            root.Children.Add(field);
            Figure figure = Laid(root);
            field.Focus();
            figure.Input.Process(new KeyDown(Key.Shift));
            figure.Input.Process(new KeyDown(new Key("F10")));
            figure.Input.Process(new KeyUp(new Key("F10")));
            figure.Input.Process(new KeyUp(Key.Shift));
            ContextMenu open = Open(figure);
            Assert.Same(field.ContextMenu, open);
            figure.Input.Process(new KeyDown(Key.Escape));
            figure.Input.Process(new KeyUp(Key.Escape));
            Assert.Null(Open(figure));   // Escape went to the menu
            Assert.Equal("text", field.Text);
        }

        [Fact]
        public void Its_items_read_the_data_context_of_the_control_and_run_its_commands()
        {
            var model = new Model();
            var item = new MenuItem();
            item.Bind("Header", new Binding("Title"));
            item.Bind("Command", new Binding("Rename"));
            item.CommandParameter = 7;
            var button = new Button("Run") { DataContext = model, ContextMenu = new ContextMenu(new[] { item }) };
            var stack = new StackPanel();
            stack.Children.Add(button);
            Figure figure = Laid(stack);
            RightClick(figure, Middle(button));
            Assert.Same(model, item.DataContext);
            Assert.Equal("Rename", item.Header);
            Assert.True(item.IsEnabled);
            item.Invoke();
            Assert.Equal(7, model.Rename.Ran);
            model.Rename.Can = false;
            model.Rename.Changed();
            Assert.False(item.IsEnabled);
            Open(figure).Close();
            Assert.Null(item.Command);   // the command of the data let go with the menu
            Assert.Null(button.ContextMenu.DataContext);
        }
    }
}
