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

        private sealed class Actions
        {
            public string Name { get { return "row 7"; } }
            public Relay Rename { get; } = new Relay();
            public FigureCommand Delete { get; private set; }
            public int Deleted;
            public Actions() { Delete = new FigureCommand("Delete", () => Deleted++); }
        }

        // a button whose menu has: an ICommand bound, a FigureCommand bound, a Click that reads the data context, a check mark;
        // and the same four in a submenu
        private static Button Menued(Actions data, Action<string> heard)
        {
            Func<string, MenuItem[]> four = suffix =>
            {
                var rename = new MenuItem("Rename" + suffix) { CommandParameter = 42 };
                rename.Bind("Command", new Binding("Rename"));
                var delete = new MenuItem("Delete" + suffix);
                delete.Bind("Command", new Binding("Delete"));
                var show = new MenuItem("Show" + suffix);
                show.Click += (sender, e) => heard(((Actions)((MenuItem)sender).DataContext).Name + " via " + ((MenuItem)sender).Header);
                var check = new MenuItem("Check" + suffix) { IsChecked = false };
                check.Click += (sender, e) => heard("checked " + ((MenuItem)sender).IsChecked);
                return new[] { rename, delete, show, check };
            };
            var items = four("").ToList();
            items.Add(MenuItem.Submenu("More", four(" more")));
            return new Button("Run") { DataContext = data, ContextMenu = new ContextMenu(items) };
        }

        private static void ClickItem(Figure figure, string header)
        {
            ContextMenu menu = Open(figure);
            Pixel at = Middle(menu.ItemRect(header));
            figure.Input.Process(new MouseMove(at));
            figure.Input.Process(new LeftMouseDown(at));
            figure.Input.Process(new LeftMouseUp(at));
        }

        private static void Press(Figure figure, Key key)
        {
            figure.Input.Process(new KeyDown(key));
            figure.Input.Process(new KeyUp(key));
        }

        [Fact]
        public void A_chosen_item_runs_with_its_command_and_data_by_the_mouse_and_by_Enter_in_the_menu_and_a_submenu()
        {
            foreach (bool deferred in new[] { false, true })
            {
                var data = new Actions();
                string heard = null;
                Button button = Menued(data, h => heard = h);
                var stack = new StackPanel();
                stack.Children.Add(button);
                Figure figure = Laid(stack);
                figure.Input.DefersMenuActions = deferred;
                Action run = () => { foreach (Action a in figure.Input.TakeMenuActions()) a(); };
                Action openMenu = () => RightClick(figure, Middle(button));

                // by the mouse, in the menu
                openMenu();
                Assert.Same(button, Open(figure).PlacementTarget);
                ClickItem(figure, "Rename"); run();
                Assert.Equal(42, data.Rename.Ran);
                openMenu(); ClickItem(figure, "Delete"); run();
                Assert.Equal(1, data.Deleted);
                openMenu(); ClickItem(figure, "Show"); run();
                Assert.Equal("row 7 via Show", heard);
                openMenu(); ClickItem(figure, "Check"); run();
                Assert.Equal("checked True", heard);
                Assert.Null(button.ContextMenu.PlacementTarget);   // done with: let go

                // by the mouse, in the submenu
                data.Rename.Ran = null;
                openMenu();
                Open(figure).PointAt(Middle(Open(figure).ItemRect("More")));
                ClickItem(figure, "Rename more"); run();
                Assert.Equal(42, data.Rename.Ran);
                openMenu(); Open(figure).PointAt(Middle(Open(figure).ItemRect("More")));
                ClickItem(figure, "Show more"); run();
                Assert.Equal("row 7 via Show more", heard);

                // by Enter: the first item (an ICommand), then Delete through the submenu
                data.Rename.Ran = null;
                button.Focus();
                Press(figure, Key.Apps);
                Press(figure, Key.Down);
                Press(figure, Key.Enter); run();
                Assert.Equal(42, data.Rename.Ran);
                Press(figure, Key.Apps);
                for (int i = 0; i < 5; i++) Press(figure, Key.Down);   // More
                Press(figure, Key.Right);              // the submenu, its first item highlighted
                Press(figure, Key.Down);
                Press(figure, Key.Enter); run();   // Delete more
                Assert.Equal(2, data.Deleted);
                Assert.Null(Open(figure));
            }
        }

        [Fact]
        public void A_right_click_chooses_the_row_of_a_list_a_tree_or_a_grid_and_the_keys_open_by_the_current_row()
        {
            var kinds = new Func<ItemsControl>[] { () => new ListBox(), () => new TreeView(), () => new DataGrid(new DataGridColumn("Name")) };
            foreach (Func<ItemsControl> make in kinds)
            {
                ItemsControl list = make();
                list.SelectionMode = SelectionMode.Multiple;
                list.Height = 200;
                for (int i = 0; i < 5; i++) list.Items.Add(list is TreeView ? (ViewItem)new TreeViewItem("row " + i) : new ListBoxItem("row " + i));
                list.ContextMenu = new ContextMenu(new[] { new MenuItem("Open") });
                var stack = new StackPanel();
                stack.Children.Add(list);
                Figure figure = Laid(stack);
                figure.GetImage(400, 300, 1).Dispose();   // its rows laid out
                Func<int, Pixel> row = i => Middle(list.ItemRect(list.Items[i]));
                RightClick(figure, row(2));
                Assert.Equal(new[] { "row 2" }, list.SelectedItems.Select(x => x.Text).ToArray());
                Open(figure).Close();
                list.SelectedItems = new[] { list.Items[1], list.Items[3] };
                RightClick(figure, row(3));
                Assert.Equal(new[] { "row 1", "row 3" }, list.SelectedItems.Select(x => x.Text).OrderBy(x => x).ToArray());   // in the selection: kept
                Open(figure).Close();
                RightClick(figure, new Pixel(row(4).X, list.LastRect.Bottom - 3));   // below the rows
                Assert.Equal(2, list.SelectedItems.Count());
                Assert.Same(list.ContextMenu, Open(figure));
                Open(figure).Close();
                list.Focus();
                figure.Input.Process(new KeyDown(Key.Apps));
                figure.Input.Process(new KeyUp(Key.Apps));
                ContextMenu open = Open(figure);
                Assert.Same(list.ContextMenu, open);
                Assert.True(open.Anchor.Y < list.LastRect.Bottom - 20, list.GetType().Name + ": below the current row, not the list: " + open.Anchor.Y);
                open.Close();
            }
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
