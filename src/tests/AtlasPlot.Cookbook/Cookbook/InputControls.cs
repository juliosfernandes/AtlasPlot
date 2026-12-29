using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using AtlasPlot.Controls;
using AtlasPlot.Icons;
using Color = ScottPlot.Color;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Cookbook.Pages
{
    public static partial class Controls
    {
        [Recipe("Knobs and gauges", "Knob is a rotary control: drag it up or down, or use the wheel and the arrow keys; a double click goes back to DefaultValue. Gauge shows a value on a dial with colored Zones and a needle (ShowNeedle false fills the arc instead). Here the knobs drive the gauges.")]
        public static void KnobsAndGauges(Figure figure)
        {
            var table = new TableLayout(new[] { TableSize.Star(), TableSize.Star(), TableSize.Star() }, new[] { TableSize.Star(), TableSize.Star() });
            var speed = new Gauge("speed", 0, 240, 0) { Unit = " km/h" };
            speed.Zones.Add(new GaugeZone(0, 160, new Color(34, 197, 94)));
            speed.Zones.Add(new GaugeZone(160, 200, new Color(234, 179, 8)));
            speed.Zones.Add(new GaugeZone(200, 240, new Color(239, 68, 68)));
            var load = new Gauge("load", 0, 100, 0) { Unit = "%", ShowNeedle = false, NeedleColor = new Color(37, 99, 235), TickCount = 5 };
            var temperature = new Gauge("temperature", -20, 120, 0) { Unit = " °C" };
            temperature.Zones.Add(new GaugeZone(90, 120, new Color(239, 68, 68)));
            figure.Add(speed, table.Cell(0, 0));
            figure.Add(load, table.Cell(0, 1));
            figure.Add(temperature, table.Cell(0, 2));

            var throttle = new Knob("Throttle", 0, 240, 150) { Unit = "" };
            var cpu = new Knob("CPU", 0, 100, 64) { Step = 1, Unit = "%", FillColor = new Color(124, 58, 237) };
            var heat = new Knob("Heat", -20, 120, 72) { Step = 1, Unit = "°", FillColor = new Color(234, 88, 12) };
            throttle.ValueChanged += (s, e) => speed.Value = throttle.Value;
            cpu.ValueChanged += (s, e) => load.Value = cpu.Value;
            heat.ValueChanged += (s, e) => temperature.Value = heat.Value;
            speed.Value = throttle.Value; load.Value = cpu.Value; temperature.Value = heat.Value;
            figure.Add(throttle, table.Cell(1, 0, horizontal: CellAlignment.Center, vertical: CellAlignment.Center));
            figure.Add(cpu, table.Cell(1, 1, horizontal: CellAlignment.Center, vertical: CellAlignment.Center));
            figure.Add(heat, table.Cell(1, 2, horizontal: CellAlignment.Center, vertical: CellAlignment.Center));
        }

        [Recipe("A search box", "AutoCompleteBox suggests as it is typed in (autocomplete): the texts of ItemsSource that contain the text, matching part in bold, or what SuggestionProvider returns. ↑ and ↓ move through the list, Enter or a click chooses (SelectionChanged), Escape closes it; the × clears the text. Here \"te\" was typed and ↓ pressed twice.")]
        public static void SearchBoxRecipe(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
            ((AnchorPlacement)axes.Placement).MarginTop = 48;
            axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 3));
            var search = new AutoCompleteBox("Find a series…");
            search.ItemsSource.AddRange(new[] { "Pressure", "Temperature", "Tension", "Torque", "Turbidity", "Velocity", "Voltage", "Volume", "Water content" });
            search.SelectionChanged += (s, e) => axes.Plot.Title(e.Suggestion);
            figure.Add(search, AnchorPlacement.TopLeft(260, 34, 6));

            var input = figure.Input;
            Simulate.Move(input, new Pixel(1, 1));
            Simulate.Click(input, Center(search.LastRect));
            input.Process(new TextInput("t"));
            input.Process(new TextInput("e"));
            Simulate.Key(input, Key.Down, Center(search.LastRect));
            Simulate.Key(input, Key.Down, Center(search.LastRect));
        }

        [Recipe("A password field", "TextBox.PasswordChar hides what is typed behind that character; RevealPassword shows it as it is, for an eye button. A password field cannot be copied or cut, a screen reader is not told its text, and Ctrl with the arrows jumps to its ends, not to its words. Here two fields; the eye of the second was clicked, so it shows its text.")]
        public static void PasswordRecipe(Figure figure)
        {
            IconSource eye = IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 24 24' fill='none' stroke='currentColor' stroke-width='2'>"
                + "<path d='M2 12s4-7 10-7 10 7 10 7-4 7-10 7S2 12 2 12z'/><circle cx='12' cy='12' r='3'/></svg>");
            var user = new TextBox("User", "ana");
            var password = new TextBox("Password") { PasswordChar = '\u25CF' };
            var pin = new TextBox("PIN") { PasswordChar = '*' };
            var show = new Button(eye) { ToolTip = "Show the PIN" };
            show.Click += (s, e) => pin.RevealPassword = !pin.RevealPassword;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
            row.Add(pin);
            row.Add(show);
            var signIn = new Button("Sign in") { IsEnabled = false };
            var status = new TextBlock("");
            signIn.Click += (s, e) => status.Text = "Signed in as " + user.Text;   // the program reads Text: never shown
            EventHandler filled = (s, e) => signIn.IsEnabled = user.Text.Length > 0 && password.Text.Length > 0 && pin.Text.Length == 4;
            user.TextChanged += filled;
            password.TextChanged += filled;
            pin.TextChanged += filled;
            var form = new StackPanel { Spacing = 8, Margin = new Thickness(16), Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
            form.Add(user);
            form.Add(password);
            form.Add(row);
            form.Add(signIn);
            form.Add(status);
            figure.Content = form;

            var input = figure.Input;
            figure.Layout(640, 480);
            Simulate.Click(input, Center(password.LastRect));
            foreach (char c in "s3cret!") input.Process(new TextInput(c.ToString()));
            Simulate.Click(input, Center(pin.LastRect));
            foreach (char c in "4721") input.Process(new TextInput(c.ToString()));
            Simulate.Click(input, Center(show.LastRect));
        }

        /// <summary>The data of the form of a recipe: the rules of its values are attributes, which the fields check.</summary>
        public class SignUp
        {
            /// <summary>The name, which cannot be empty.</summary>
            [System.ComponentModel.DataAnnotations.Required(ErrorMessage = "A name is needed")]
            public string Name { get; set; } = "Ana";

            /// <summary>The age, from 1 to 120.</summary>
            [System.ComponentModel.DataAnnotations.Range(1, 120, ErrorMessage = "An age from 1 to 120")]
            public int Age { get; set; } = 30;

            /// <summary>The postal code, written as 12345-678.</summary>
            public string PostalCode { get; set; } = "";
        }

        [Recipe("A form that checks its values", "The errors of a value come from its binding (a text that does not convert, a setter that throws: the field keeps the text, the data keeps its value and the message says so), from the data annotations of the property (Required, Range, RegularExpression, StringLength, your own), or from the INotifyDataErrorInfo of its class; a TextBox checks itself too: Pattern (with PatternMessage) for a text written in a form, IsRequired, and AllowedCharacters, which leaves out the other characters as they are typed. A field shows its error with a red border and the message below it, which takes room; ErrorDisplay.Tip puts it in a tip with an icon instead. The panel's HasErrors keeps OK disabled while there is one; Validate() checks every field and goes to the first wrong one. Here the age broke its Range, and the postal code its pattern.")]
        public static void ValidatedFormRecipe(Figure figure)
        {
            var data = new SignUp();
            var name = new TextBox("Name");
            name.Bind("Text", new Binding("Name") { Source = data });
            var age = new TextBox("Age") { AllowedCharacters = "0-9" };
            age.Bind("Text", new Binding("Age") { Source = data });
            var postal = new TextBox("Postal code") { Pattern = @"\d{5}-\d{3}", PatternMessage = "Write it as 12345-678", IsRequired = true, AllowedCharacters = "0-9-" };
            postal.Bind("Text", new Binding("PostalCode") { Source = data });
            var ok = new Button("OK");
            var status = new TextBlock("");
            var form = new StackPanel { Spacing = 8, Margin = new Thickness(16), Width = 300, HorizontalAlignment = HorizontalAlignment.Left };
            form.Add(name);
            form.Add(age);
            form.Add(postal);
            form.Add(ok);
            form.Add(status);
            // OK waits for a form without errors; a click checks it all once more
            form.HasErrorsChanged += (s, e) => ok.IsEnabled = !form.HasErrors;
            ok.IsEnabled = !form.HasErrors;
            ok.Click += (s, e) => status.Text = form.Validate() ? "Sent: " + data.Name + ", " + data.Age + ", " + data.PostalCode : "Look at the fields in red";
            figure.Content = form;

            var input = figure.Input;
            figure.Layout(640, 480);
            Simulate.Click(input, Center(age.LastRect));
            age.SelectAll();
            foreach (char c in "200") input.Process(new TextInput(c.ToString()));
            figure.Layout(640, 480);   // the message of the age took room: the fields below moved
            Simulate.Click(input, Center(postal.LastRect));
            foreach (char c in "1234-56") input.Process(new TextInput(c.ToString()));
            Simulate.Click(input, Center(name.LastRect));   // the postal code was left: its pattern is checked
        }

        [Recipe("Chips", "ChipGroup shows chips (tags, filters) that flow in rows: a click selects or unselects one (SelectionMode), the × of a removable one removes it; SelectionChanged and ChipRemoved tell what happened. Here filters with colored dots select which series show, and removable tags below.")]
        public static void ChipsRecipe(Figure figure)
        {
            Axes2D axes = figure.AddAxes2D(AnchorPlacement.Fill(0));
            ((AnchorPlacement)axes.Placement).MarginTop = 92;
            var filters = new ChipGroup();
            for (int k = 0; k < 4; k++)
            {
                var signal = axes.Plot.Add.Signal(SampleData.Sin(200, amplitude: 1 + k * 0.6, phase: k * 0.7));
                Chip chip = filters.Add("Sensor " + (k + 1));
                chip.Swatch = signal.Color;
                chip.Tag = signal;
                chip.IsSelected = k != 1;
                signal.IsVisible = chip.IsSelected;
            }
            filters.SelectionChanged += (s, e) => { foreach (Chip c in filters.Chips) ((ScottPlot.IPlottable)c.Tag).IsVisible = c.IsSelected; };
            figure.Add(filters, AnchorPlacement.Top(float.NaN, 8));
            var tags = new ChipGroup { SelectionMode = SelectionMode.None };
            foreach (string t in new[] { "calibrated", "2026", "lab B", "draft" }) tags.Add(t, canRemove: true);
            var below = AnchorPlacement.Top(float.NaN, 8);
            below.MarginTop = 48;
            figure.Add(tags, below);
        }

        [Recipe("A date picker", "CalendarDatePicker shows a date (and with ShowTime a time) and opens a calendar: arrows to the months around, the days of the week of the culture, today ringed, the chosen day filled, and hours and minutes. A click on a day chooses it (SelectedDateChanged); the arrow keys move the day. Calendar is the calendar alone, to keep in a figure.")]
        public static void DatePickerRecipe(Figure figure)
        {
            var picker = new CalendarDatePicker(new DateTime(2026, 12, 15, 9, 30, 0)) { ShowTime = true };
            figure.Add(picker, AnchorPlacement.TopLeft(margin: 10));
            var calendar = new AtlasPlot.Controls.Calendar(new DateTime(2026, 12, 24)) { Culture = CultureInfo.GetCultureInfo("pt-BR") };
            figure.Add(calendar, AnchorPlacement.TopRight(margin: 10));
            picker.SelectedDateChanged += (s, e) => figure.Title = string.Format("Chosen: {0:yyyy-MM-dd HH:mm}", picker.SelectedDate);
            calendar.SelectedDatesChanged += (s, e) => figure.Title = string.Format("Chosen: {0:yyyy-MM-dd}", calendar.SelectedDate);
            Simulate.Move(figure.Input, new Pixel(1, 1));
            Simulate.Click(figure.Input, Center(picker.LastRect));   // opens the calendar
        }

        [Recipe("An editable grid", "DataGrid is a ListBox whose cells can be edited, each column as its type edits: a text (DataGridColumn, DataGridTextColumn) in a field over the cell; a check box (DataGridCheckBoxColumn) with one click or Space; a list (DataGridComboBoxColumn) from its options, here the values of the enum it is bound to; a number (DataGridNumericColumn) as a NumericUpDown edits it, within its Minimum and Maximum, rounded to its DecimalPlaces, ↑ and ↓ a step; a date (DataGridDateColumn) in the calendar of a CalendarDatePicker. A double click on a cell (or Enter on a row) starts the edit; Enter, Tab or a click elsewhere keeps it, Escape does not. Its ItemsSource here is a list of objects of the application: each column shows its Binding, and an edit is written to the object (a value refused shows the object's value again). Each type sorts and is found by its value, and Ctrl+C copies the rows selected. CellEditEnding can check a text first or refuse it; CellEditEnded tells it changed (here the total below follows). Columns with IsReadOnly are not edited. The start of the second run is being chosen.", Page = "lists")]
        public static void DataGridRecipe(Figure figure)
        {
            var runs = new List<SampleRun>
            {
                new SampleRun("coarse", 400, 0.08) { Done = true, Method = SampleMethod.Euler, Started = new DateTime(2026, 3, 2) },
                new SampleRun("medium", 1200, 0.02) { Done = true, Method = SampleMethod.RungeKutta, Started = new DateTime(2026, 3, 9) },
                new SampleRun("fine", 3200, 0.004) { Method = SampleMethod.Adaptive, Started = new DateTime(2026, 3, 16) },
                new SampleRun("finest", 9000, 0.001) { Method = SampleMethod.Adaptive, Started = new DateTime(2026, 3, 23) },
            };
            var grid = new DataGrid(
                new DataGridTextColumn("Run", 110) { Binding = new Binding("Name"), IsReadOnly = true },
                new DataGridCheckBoxColumn("Done", 60) { Binding = new Binding("Done") },
                new DataGridComboBoxColumn("Method", 120) { Binding = new Binding("Method") },
                new DataGridNumericColumn("Steps", 90) { Binding = new Binding("Steps"), Minimum = 0, Maximum = 100000, Increment = 100, DecimalPlaces = 0 },
                new DataGridNumericColumn("Error", 80) { Binding = new Binding("Error"), Minimum = 0, DecimalPlaces = 3 },
                new DataGridDateColumn("Started", 0) { Binding = new Binding("Started") });
            grid.ItemsSource = runs;
            var total = new TextBlock("Total: " + runs.Sum(r => r.Steps) + " steps");
            grid.CellEditEnded += (s, e) => total.Text = "Total: " + runs.Sum(r => r.Steps) + " steps";   // the objects have the new values
            figure.Add(grid, new FigureRect(0.02, 0.02, 0.96, 0.8));
            figure.Add(total, new FigureRect(0.02, 0.86, 0.96, 0.08));
            Simulate.Move(figure.Input, new Pixel(1, 1));
            grid.BeginEdit(grid.Items[1], 5);   // the calendar of the date
        }
    }
}
