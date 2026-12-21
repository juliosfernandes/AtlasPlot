using System;
using System.Diagnostics;
using System.Linq;
using AtlasPlot.Avalonia;
using AtlasPlot.Cookbook;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Widgets;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Color = ScottPlot.Color;
using Key = AtlasPlot.Interactivity.Key;
using KeyDown = AtlasPlot.Interactivity.UserActions.KeyDown;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Avalonia.Tests
{
    /// <summary>The keyboard focus, themes, text areas and data binding: what they do, without looking at pixels.</summary>
    internal static class ControlTests
    {
        private static int failed;

        private static void Check(bool ok, string what)
        {
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + what);
            if (!ok) failed++;
        }

        private static void Run(string name, Action test)
        {
            try { test(); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex); }
        }

        public static int All()
        {
            failed = 0;
            Run("dialog", DialogWithTheKeyboard);
            Run("focus", FocusAndShortcuts);
            Run("combo", ComboWithTheKeyboard);
            Run("scroll", TabScrolls);
            Run("view", RealKeysInAView);
            Run("theme", Themes);
            Run("text", TextEditing);
            Run("log", LongLog);
            Run("log before a frame", LogFilledFirst);
            Run("binding", Bindings);
            return failed;
        }

        private static void Press(Figure figure, Key key, Key held = null)
        {
            if (held != null) figure.Input.Process(new KeyDown(held));
            figure.Input.Process(new KeyDown(key));
            figure.Input.Process(new KeyUp(key));
            if (held != null) figure.Input.Process(new KeyUp(held));
        }

        private static readonly Key Tab = new Key("Tab");

        private static void Type(Figure figure, string text) { foreach (char c in text) figure.Input.Process(new TextInput(c.ToString())); }

        private static Pixel Center(FigureElement e) { return e.LastRect.Center; }

        private static void DialogWithTheKeyboard()
        {
            var figure = new Figure();
            var outside = figure.Add(new Button("outside"), new FigureRect(0, 0, 0.2, 0.1));
            Press(figure, Tab);
            Check(outside.IsFocused, "Tab focuses the first control");
            var dialog = new Dialog("Title", null, "OK", "Cancel");
            var name = dialog.Add(new TextField("Name"));
            var kind = dialog.Add(new ComboBox("a", "b", "c"));
            var on = dialog.Add(new ToggleSwitch("on"));
            dialog.Show(figure);
            Press(figure, Tab);
            Check(name.IsFocused, "Tab goes into the dialog");
            Type(figure, "abc");
            Press(figure, Tab);
            Press(figure, Key.Down);
            Press(figure, Tab);
            Press(figure, Key.Space);
            Check(name.Text == "abc" && kind.SelectedIndex == 1 && on.IsOn, "a field, a combo box and a switch with the keyboard");
            Press(figure, Tab);   // OK
            Press(figure, Tab);   // Cancel
            Press(figure, Tab);
            Check(name.IsFocused, "the focus stays in the dialog and wraps");
            Press(figure, Tab, Key.Shift);
            Press(figure, Tab, Key.Shift);
            Press(figure, Key.Enter);
            Check(!dialog.IsOpen && dialog.Result == "OK", "Enter on the OK button closes it (" + dialog.Result + ")");
            Check(outside.IsFocused, "the focus goes back to where it was");

            dialog = Dialog.Show(figure, "Again", null, "Yes", "No");
            var slider = dialog.Add(new Slider("x", 0, 10, 5));
            Press(figure, Tab);
            Check(slider.IsFocused, "a control added to an open dialog");
            Press(figure, Key.Enter);
            Check(dialog.Result == "Yes", "Enter on a slider presses the default button");
            dialog = Dialog.Show(figure, "Again", null, "Yes", "No");
            Press(figure, Tab);
            Press(figure, Tab);
            Press(figure, Key.Space);
            Check(dialog.Result == "No", "Space on the second button");
        }

        private static void FocusAndShortcuts()
        {
            var figure = new Figure();
            var ribbon = figure.Add(new Ribbon(), DockPlacement.Top);
            int saved = 0, clicked = 0;
            ribbon.AddTab("Home").AddGroup("File").AddLarge(new FigureCommand("Save", () => saved++) { Shortcut = "Ctrl+S" });
            Axes2D axes = figure.AddAxes2D();
            axes.Plot.Add.Signal(SampleData.Sin(50));
            var slider = figure.Add(new Slider(null, 0, 10, 5) { Step = 1 }, new FigureRect(0.1, 0.3, 0.3, 0.1));
            var button = figure.Add(new Button("b"), new FigureRect(0.1, 0.5, 0.3, 0.1));
            button.Clicked += (s, e) => clicked++;
            var disabled = figure.Add(new Button("d") { IsEnabled = false }, new FigureRect(0.1, 0.7, 0.3, 0.1));
            int got = 0, lost = 0;
            slider.GotFocus += (s, e) => got++;
            slider.LostFocus += (s, e) => lost++;

            Simulate.Move(figure.Input, new Pixel(1, 1));
            Simulate.Click(figure.Input, Center(slider));
            Check(slider.IsFocused && !figure.Input.ShowsFocusRing, "a click focuses, without a ring");
            double value = slider.Value;
            Simulate.Move(figure.Input, Center(button));
            Press(figure, Key.Right);
            Check(slider.Value == value + 1, "the arrows go to the focused slider, not under the mouse");
            Press(figure, Key.Character('S'), Key.Control);
            Check(saved == 1, "a shortcut runs while a slider has the focus");
            Press(figure, Tab);
            Check(button.IsFocused && got == 1 && lost == 1 && figure.Input.ShowsFocusRing, "Tab to the button, with a ring and the events");
            Press(figure, Key.Space);
            Press(figure, Key.Enter);
            Check(clicked == 2, "Space and Enter click");
            Press(figure, Tab);
            Check(slider.IsFocused, "a disabled control is skipped");
            Simulate.Click(figure.Input, new Pixel(axes.LastRect.Right - 60, axes.LastRect.Center.Y));
            Check(!slider.IsFocused, "a click on the plot lets the focus go");
            slider.TabIndex = -1;
            button.TabIndex = 2;
            Press(figure, Tab);
            Check(button.IsFocused, "a negative TabIndex is skipped");
            figure.Remove(button);
            Press(figure, Key.Space);
            Check(clicked == 2 && figure.Input.KeyboardFocus == null, "a removed control has no focus");
            Check(!disabled.IsFocused, "a disabled control never had it");

            Dialog modal = Dialog.Show(figure, "modal");
            Press(figure, Key.Character('S'), Key.Control);
            Check(saved == 1, "no shortcut under a dialog");
            modal.Close();
        }

        private static void ComboWithTheKeyboard()
        {
            var figure = new Figure();
            var combo = figure.Add(new ComboBox("a", "b", "c") { SelectedIndex = 1 }, new FigureRect(0.1, 0.1, 0.3, 0.1));
            var date = figure.Add(new DatePicker(new DateTime(2026, 12, 21)), new FigureRect(0.1, 0.3, 0.3, 0.1));
            var range = figure.Add(new RangeSlider(null, 0, 10) { Step = 1 }, new FigureRect(0.1, 0.5, 0.5, 0.1));
            var chips = figure.Add(new ChipGroup("x", "y"), new FigureRect(0.1, 0.7, 0.5, 0.1));
            Press(figure, Tab);
            Press(figure, Key.Space);
            Check(combo.IsOpen, "Space opens the menu");
            Press(figure, Key.Down);
            Press(figure, Key.Enter);
            Check(!combo.IsOpen && combo.SelectedIndex == 2 && combo.IsFocused, "the arrows start from the choice (" + combo.SelectedIndex + ")");
            Press(figure, Tab);
            Press(figure, Key.Enter);
            Check(date.IsOpen, "Enter opens the calendar");
            Press(figure, Key.Right);
            Press(figure, Key.Enter);
            Check(!date.IsOpen && date.Value.Day == 22 && date.IsFocused, "a day with the keyboard");
            Press(figure, Tab);
            Press(figure, Key.Right);
            Press(figure, Tab);
            Press(figure, Key.Left);
            Check(range.LowerValue == 1 && range.UpperValue == 9, "each thumb is a stop");
            Press(figure, Tab);
            Press(figure, Key.Right);
            Press(figure, Key.Space);
            Check(!chips.Chips[0].IsSelected && chips.Chips[1].IsSelected, "chips with the arrows and Space");
            // a click on the box of an open calendar closes it
            Simulate.Click(figure.Input, Center(date));
            bool opened = date.IsOpen;
            Simulate.Click(figure.Input, Center(date));
            Check(opened && !date.IsOpen, "a click opens the calendar, another closes it");
        }

        private static void TabScrolls()
        {
            var figure = new Figure();
            var panel = figure.Add(new ScrollPanel(), new FigureRect(0, 0, 0.5, 0.4));
            Button last = null;
            for (int i = 0; i < 20; i++) last = panel.Add(new Button("b" + i));
            Press(figure, Tab, Key.Shift);
            Check(last.IsFocused && panel.ScrollOffset > 0 && last.LastRect.Bottom <= panel.LastRect.Bottom, "the panel scrolls to the focused control");
            Press(figure, Tab);
            Check(panel.ScrollOffset < 5, "and back (" + panel.ScrollOffset + ")");
        }

        // keys through the Avalonia view: Tab, and the native text box
        private static void RealKeysInAView()
        {
            var figure = new Figure();
            var first = figure.Add(new TextField(null, "one"), new FigureRect(0.1, 0.1, 0.4, 0.1));
            var second = figure.Add(new ToggleSwitch("two"), new FigureRect(0.1, 0.3, 0.4, 0.1));
            var area = figure.Add(new TextArea(), new FigureRect(0.1, 0.5, 0.4, 0.3));
            var view = new FigureView(FigureRendering.Skia) { Figure = figure };
            var window = new global::Avalonia.Controls.Window { Width = 640, Height = 480, Content = view };
            window.Show();
            view.Focus();
            Dispatcher.UIThread.RunJobs();
            window.CaptureRenderedFrame();
            Action<PhysicalKey, RawInputModifiers> press = (key, m) =>
            {
                window.KeyPressQwerty(key, m);
                window.KeyReleaseQwerty(key, m);
                for (int i = 0; i < 3; i++) Dispatcher.UIThread.RunJobs();
            };
            press(PhysicalKey.Tab, RawInputModifiers.None);
            Check(first.IsFocused, "Tab in a view");
            press(PhysicalKey.Tab, RawInputModifiers.None);
            Check(second.IsFocused, "Tab from the native text box");
            press(PhysicalKey.Space, RawInputModifiers.None);
            Check(second.IsOn, "Space in a view");
            press(PhysicalKey.Tab, RawInputModifiers.None);
            window.KeyTextInput("hello");
            press(PhysicalKey.Enter, RawInputModifiers.None);
            window.KeyTextInput("world");
            Check(area.Text == "hello\nworld", "typing in a text area (" + area.Text.Replace("\n", "|") + ")");
            window.Close();
        }

        private static void Themes()
        {
            var figure = new Figure();
            var before = figure.Add(new Button("a"));
            var mine = figure.Add(new Button("b") { Style = ControlStyle.Light() });
            var changed = figure.Add(new Slider());
            changed.Style.TrackThickness = 9;
            var purple = new Color(128, 0, 128);
            Axes2D axes = figure.AddAxes2D();
            Axes2D red = figure.AddAxes2D();
            red.Plot.Axes.Bottom.Label.ForeColor = purple;
            figure.Theme = Theme.Dark();
            var after = figure.Add(new Button("c"));
            Check(Same(before.Style.FillColor, Theme.Dark().Surface) && Same(after.Style.FillColor, Theme.Dark().Surface), "controls before and after");
            Check(Same(mine.Style.FillColor, new Color(255, 255, 255)), "a style set by hand stays");
            Check(changed.Style.TrackThickness == 9, "a style changed in place stays");
            Check(Same(figure.Background, Theme.Dark().Background) && Same(axes.Plot.DataBackground.Color, Theme.Dark().Surface), "the background and the axes");
            Check(Same(axes.Plot.Axes.Bottom.Label.ForeColor, Theme.Dark().Text) && Same(red.Plot.Axes.Bottom.Label.ForeColor, purple), "axis labels, except the ones colored by hand");
            figure.Theme = new Theme { Accent = purple, FontName = "Arial", FontSize = 26 };
            Check(Same(before.Style.FillColor, new Color(255, 255, 255)) && Same(axes.Plot.DataBackground.Color, new Color(255, 255, 255)), "back to light");
            Check(before.Style.FontName == "Arial" && before.Style.FontSize == 26, "the font");
            Check(Same(figure.Add(new Slider()).Style.FillColor, purple) && Same(figure.Add(new TextField()).FocusColor, purple), "the accent");
            var ring = figure.Add(new ProgressBar { Style = ProgressStyle.Ring() });
            Check(ring.Style.Kind == ProgressKind.Ring, "a ring stays a ring");
            figure.ApplyWidgetTheme(WidgetTheme.Dark);
            Check(Same(mine.Style.FillColor, Theme.Dark().Surface) && Same(axes.Plot.DataBackground.Color, new Color(255, 255, 255)), "ApplyWidgetTheme: every control, not the axes");
        }

        private static bool Same(Color a, Color b) { return a.R == b.R && a.G == b.G && a.B == b.B && a.A == b.A; }

        private static void TextEditing()
        {
            var figure = new Figure();
            var area = figure.Add(new TextArea("first\r\nsecond"), new FigureRect(0.1, 0.1, 0.4, 0.4));
            var next = figure.Add(new Button("next"), new FigureRect(0.1, 0.7, 0.4, 0.1));
            Check(area.LineCount == 2 && area.Text == "first\nsecond" && !area.CanUndo, "line ends");
            Press(figure, Tab);
            Press(figure, Key.End, Key.Control);
            Press(figure, Key.Enter);
            Type(figure, "third line");
            Check(area.Text == "first\nsecond\nthird line", "typing (" + area.Text.Replace("\n", "|") + ")");
            Press(figure, Key.Character('Z'), Key.Control);
            Check(area.Text == "first\nsecond\nthird", "undo a word (" + area.Text.Replace("\n", "|") + ")");
            area.Undo();
            area.Undo();
            Check(area.Text == "first\nsecond" && !area.CanUndo, "undo all");
            area.Redo();
            area.Redo();
            area.Redo();
            Check(area.Text == "first\nsecond\nthird line" && !area.CanRedo, "redo all");
            Press(figure, Key.Home, Key.Control);
            Press(figure, Key.Down, Key.Shift);
            Check(area.SelectedText == "first\n", "select a line with Shift");
            Press(figure, Key.Character('X'), Key.Control);
            Press(figure, Key.End, Key.Control);
            Press(figure, Key.Enter);
            Press(figure, Key.Character('V'), Key.Control);
            Check(area.Text == "second\nthird line\nfirst\n", "cut and paste (" + area.Text.Replace("\n", "|") + ")");
            Press(figure, Key.Back);
            Press(figure, Key.Back, Key.Control);
            Check(area.Text == "second\nthird line\n", "Backspace, and a word with Ctrl (" + area.Text.Replace("\n", "|") + ")");
            Press(figure, Tab);
            Check(next.IsFocused, "Tab leaves the text area");

            area.Text = string.Join(" ", Enumerable.Repeat("word", 200));
            area.Focus();
            Press(figure, Key.Home, Key.Control);
            for (int i = 0; i < 3; i++) Press(figure, Key.Down, Key.Shift);
            int rows = area.SelectedText.Length;
            Check(rows > 60 && rows < 300 && rows % 5 == 0, "↓ goes by wrapped rows, broken between words (" + rows + " characters in 3)");
            Press(figure, Key.End);
            Press(figure, Key.Home, Key.Shift);
            Check(area.SelectedText.Length > 10 && area.SelectedText.Length < 100, "Home and End of a row");
            Press(figure, Key.End, Key.Control);
            Press(figure, Key.Home, Key.Control);
            area.SelectAll();
            Type(figure, "x");
            Check(area.Text == "x", "typing over the selection");
            area.Text = "a 😀 b";
            Press(figure, Key.Home);
            for (int i = 0; i < 3; i++) Press(figure, Key.Right);
            Press(figure, Key.Back);
            Check(area.Text == "a  b", "a character of two halves goes whole");
        }

        private static void LongLog()
        {
            var figure = new Figure();
            var log = figure.Add(new TextArea { IsReadOnly = true, MaxLines = 10000 }, new FigureRect(0, 0, 1, 1));
            figure.ToSvg(640, 480);
            for (int i = 0; i < 12000; i++) log.AppendLine("line " + i + " with some text in it, long enough to wrap in a narrow box or to be measured slowly");
            Check(log.LineCount == 10000 && log.Text.StartsWith("line 2000 "), "MaxLines drops the first lines");
            Press(figure, Tab);
            string svg = figure.ToSvg(640, 480);
            Check(svg.Contains("11999") && !svg.Contains("line 11000"), "it follows its end and draws only what is seen");
            Type(figure, "x");
            Press(figure, Key.Back);
            Check(log.LineCount == 10000, "read only");
            Press(figure, Key.Character('A'), Key.Control);
            Press(figure, Key.Character('C'), Key.Control);
            string copied = null;
            figure.Input.Clipboard.GetText(t => copied = t);
            Check(copied == log.Text, "copy all");
            var watch = Stopwatch.StartNew();
            for (int i = 0; i < 100; i++)
            {
                figure.Input.Process(new MouseWheelUp(new Pixel(100, 100)));
                figure.SavePngBytes();
            }
            double ms = watch.Elapsed.TotalMilliseconds / 100;
            Check(ms < 60, "scrolling 10,000 lines: " + ms.ToString("0.0") + " ms a frame, PNG included");
            log.AppendLine("new");
            Check(!figure.ToSvg(640, 480).Contains(">new<"), "scrolled up, it stays where the user reads");
        }

        private static void LogFilledFirst()
        {
            var figure = new Figure();
            var log = figure.Add(new TextArea { IsReadOnly = true, MaxLines = 500 }, new FigureRect(0, 0, 1, 0.5));
            for (int i = 0; i < 1000; i++) log.AppendLine("line " + i);
            string svg = figure.ToSvg(640, 480);
            Check(svg.Contains("line 999") && !svg.Contains("line 500"), "a log filled before the first frame shows its end");
        }

        private static void SavePngBytes(this Figure figure)
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "atlasplot-log.png");
            figure.SavePng(path, 640, 480);
        }

        private static void Bindings()
        {
            var figure = new Figure();
            var s = new SampleSettings();
            var slider = figure.Add(new Slider(null, 0, 4));
            var box = figure.Add(new NumericBox(null, 0, 0, 1000));
            var toggle = figure.Add(new ToggleSwitch());
            var field = figure.Add(new TextField());
            var segments = figure.Add(new SegmentedControl());
            var label = figure.Add(new TextLabel(""));
            Binding amplitude = slider.Bind(s, m => m.Amplitude);
            box.Bind(s, m => m.Points);
            toggle.Bind(s, m => m.ShowGrid);
            field.Bind(s, m => m.Name);
            segments.Bind(s, m => m.Look);
            label.Bind(s, m => m.Summary);
            Check(slider.Value == 2 && box.Value == 200 && toggle.IsOn && field.Text == "Signal 1" && segments.Options.Count == 3, "the controls show the object");
            slider.Value = 3;
            box.Value = 12.6;
            toggle.IsOn = false;
            field.Text = "x";
            segments.SelectedIndex = 2;
            Check(s.Amplitude == 3 && s.Points == 13 && !s.ShowGrid && s.Name == "x" && s.Look == LineLook.Dotted, "the object follows the controls");
            Check(box.Value == 13, "the box shows what the object kept");
            Check(label.Text == s.Summary, "a property that depends on others: " + label.Text);
            s.Amplitude = 9;
            Check(slider.Value == 4 && s.Amplitude == 9, "a value out of the slider's range is not written back");
            s.Look = LineLook.Solid;
            Check(segments.SelectedIndex == 0, "an enum");
            var command = new FigureCommand("c");
            command.BindCanExecute(s, m => m.ShowGrid);
            Check(!command.CanExecute, "a command");
            s.ShowGrid = true;
            Check(command.CanExecute, "a command follows");
            label.BindVisible(s, m => m.ShowGrid);
            amplitude.Dispose();
            s.Amplitude = 1;
            slider.Value = 2;
            Check(slider.Value == 2 && s.Amplitude == 1, "a binding disposed");
            bool refused = false;
            try { slider.Bind(s, m => m.Name.Length); } catch (ArgumentException) { refused = true; }
            Check(refused, "a property of a property is refused");
        }
    }
}
