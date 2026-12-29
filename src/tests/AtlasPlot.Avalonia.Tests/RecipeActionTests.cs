using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using AtlasPlot.Controls;
using AtlasPlot.Cookbook;
using AtlasPlot.Interactivity;
using AtlasPlot.Plottables;

namespace AtlasPlot.Avalonia.Tests
{
    /// <summary>
    /// The controls of the recipes do what they say: every enabled button, menu item and ribbon item runs something, and
    /// somebody listens to every control that sets a value (or it is bound). The fields of a dialog are left out: its buttons
    /// read them.
    /// </summary>
    internal static class RecipeActionTests
    {
        public static int All()
        {
            int failed = SelfTest();
            foreach (Recipe recipe in Recipes.All)
            {
                try
                {
                    List<string> dead = Dead(recipe.CreateFigure());
                    if (dead.Count == 0) continue;
                    failed++;
                    Console.WriteLine("FAIL  " + recipe.Slug + ": these do nothing: " + string.Join(", ", dead));
                }
                catch (Exception ex)
                {
                    failed++;
                    Console.WriteLine("FAIL  " + recipe.Slug + ": " + ex);
                }
            }
            if (failed == 0) Console.WriteLine("ok    every control of the recipes does something");
            return failed;
        }

        // the check itself: it finds what does nothing, and only that
        private static int SelfTest()
        {
            var figure = new Figure();
            figure.Add(new Button("dead"), new FigureRect(0, 0, 0.1, 0.1));
            figure.Add(new Button("disabled") { IsEnabled = false }, new FigureRect(0, 0, 0.1, 0.1));
            var alive = figure.Add(new Button("alive"), new FigureRect(0, 0, 0.1, 0.1));
            alive.Click += (sender, e) => alive.Content = "clicked";
            var empty = figure.Add(new Button("empty"), new FigureRect(0, 0, 0.1, 0.1));
            empty.Click += (sender, e) => { };
            var panel = figure.Add(new StackPanel(), new FigureRect(0, 0, 0.1, 0.1));
            panel.Children.Add(new Slider("dead slider"));
            figure.Add(new Menu(MenuItem.Submenu("File", new MenuItem("dead item"), new MenuItem("live item", () => alive.PerformClick()))), DockPlacement.Top);
            var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
            ribbon.AddTab("Home").AddGroup("View").AddLarge("dead ribbon button");
            string found = string.Join(", ", Dead(figure).OrderBy(s => s, StringComparer.Ordinal));
            const string expected = "Button dead, Button empty, Slider dead slider, menu item dead item, ribbon button dead ribbon button";
            bool ok = found == expected;
            Console.WriteLine(ok ? "ok    controls that do nothing are found" : "FAIL  controls that do nothing: found " + found + ", expected " + expected);
            return ok ? 0 : 1;
        }

        /// <summary>The enabled controls of <paramref name="figure"/> that do nothing.</summary>
        private static List<string> Dead(Figure figure)
        {
            var dead = new List<string>();
            foreach (FigureElement element in figure.Elements)
            {
                var control = element as Control;
                if (control != null && !control.IsEnabled) continue;
                var menu = element as Menu;
                var popup = element as ContextMenu;
                var drop = element as DropDownButton;
                var ribbon = element as Ribbon;
                if (menu != null) Items(menu.Items, dead);
                else if (popup != null) Items(popup.Items, dead);
                else if (ribbon != null) OfRibbon(ribbon, dead);
                else if (drop != null && !(element is ComboBox)) Items(drop.MenuItems, dead);
                else if (element.GetType() == typeof(Button))
                {
                    var button = (Button)element;
                    if (button.Command != null ? !Runs(button.Command as FigureCommand) : !Listened(button, "Click")) dead.Add("Button " + button.Content);
                }
                else
                {
                    string change = ChangeOf(element);
                    if (change == null || IsInDialog(element) || Listened(element, change) || IsBound(element)) continue;
                    PropertyInfo label = element.GetType().GetProperty("Label") ?? element.GetType().GetProperty("Content");
                    dead.Add(element.GetType().Name + " " + (label == null ? "" : label.GetValue(element)));
                }
            }
            foreach (Axes2D axes in figure.Elements.OfType<Axes2D>())
                foreach (Button2D button in axes.Plot.GetPlottables().OfType<Button2D>())
                    if (!Listened(button, "Clicked")) dead.Add("Button2D " + button.Text);
            return dead;
        }

        // the event that tells of a new value, for the controls that set one
        private static string ChangeOf(FigureElement element)
        {
            if (element is ToggleSwitch || element is RadioButton) return "IsCheckedChanged";
            if (element is Slider || element is Knob || element is NumericUpDown) return "ValueChanged";
            if (element is ComboBox || element is SegmentedControl || element is RadioGroup) return "SelectionChanged";
            if (element is RangeSlider) return "RangeChanged";
            if (element is ColorPicker || element is ColorView) return "ColorChanged";
            if (element is CalendarDatePicker) return "SelectedDateChanged";
            if (element is TextBox) return Listened(element, "Submitted") ? "Submitted" : "TextChanged";
            return null;
        }

        private static void Items(IEnumerable<MenuItem> items, List<string> dead)
        {
            foreach (MenuItem item in items)
            {
                if (item.IsSeparator || !item.IsEnabled) continue;
                if (item.HasSubMenu) Items(item.Items, dead);
                else if (item.OnClick != null ? IsEmpty(item.OnClick) : !Listened(item, "Click") && !Runs(item.Command)) dead.Add("menu item " + item.Header);
            }
        }

        private static void OfRibbon(Ribbon ribbon, List<string> dead)
        {
            Items(ribbon.ApplicationMenu, dead);
            dead.AddRange(ribbon.QuickAccess.Where(c => c.CanExecute && !Runs(c)).Select(c => "quick access " + c.Text));
            foreach (RibbonGroup group in ribbon.Tabs.SelectMany(t => t.Groups))
            {
                if (group.Launcher != null && IsEmpty(group.Launcher)) dead.Add("launcher of " + group.Header);
                foreach (RibbonItem item in group.Items.Where(i => i.IsEnabled))
                {
                    var button = item as RibbonButton;
                    var gallery = item as RibbonGallery;
                    if (button != null)
                    {
                        Items(button.Items, dead);
                        if (button.Kind != RibbonButtonKind.DropDown && !Runs(button.Command) && !Listened(button, "Click")) dead.Add("ribbon button " + button.Text);
                    }
                    else if (gallery != null && !Listened(gallery, "SelectionChanged") && gallery.Items.Any(i => i.OnClick == null && !Listened(i, "Click")))
                        dead.Add("gallery " + gallery.Text);
                }
            }
        }

        private static bool Runs(FigureCommand command) { return command != null && command.Execute != null && !IsEmpty(command.Execute); }

        private static bool Listened(object source, string name)
        {
            Delegate handlers = Handlers(source, name);
            return handlers != null && handlers.GetInvocationList().Any(h => !IsEmpty(h));
        }

        private static bool IsBound(FigureElement element)
        {
            // a binding of the library listens to the property
            Delegate handlers = Handlers(element, "PropertyChanged");
            return handlers != null && handlers.GetInvocationList().Any(h => h.Method.DeclaringType.Assembly == typeof(BindingExpression).Assembly);
        }

        private static bool IsInDialog(FigureElement element)
        {
            for (FigureElement e = element; e != null; e = e.Parent) if (e is Dialog) return true;
            return false;
        }

        // the handlers of an event: the field the compiler keeps them in
        private static Delegate Handlers(object source, string name)
        {
            for (Type type = source.GetType(); type != null; type = type.BaseType)
            {
                FieldInfo field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                if (field != null) return field.GetValue(source) as Delegate;
            }
            throw new InvalidOperationException(source.GetType().Name + " has no event " + name);
        }

        // () => { }: a return, after a no-op in a debug build
        private static bool IsEmpty(Delegate action)
        {
            MethodBody body = action.Method.GetMethodBody();
            return body != null && body.GetILAsByteArray().Length <= 2;
        }
    }
}
