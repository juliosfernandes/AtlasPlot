using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Linq;
using System.Threading;
using AtlasPlot.Controls;
using AtlasPlot.Interactivity;
using AtlasPlot.Interactivity.UserActions;
using Xunit;

namespace AtlasPlot.Tests
{
    /// <summary>Where the errors of a value come from: bindings, data annotations, INotifyDataErrorInfo, the field's own checks.</summary>
    public class ValidationTests
    {
        public sealed class Form
        {
            private double positive = 3;
            public double Steps { get; set; } = 3;
            public double Positive { get { return positive; } set { if (value <= 0) throw new ArgumentOutOfRangeException(nameof(value), "Must be more than zero"); positive = value; } }
            [Range(1, 10, ErrorMessage = "From 1 to 10")]
            public int Level { get; set; } = 5;
            [Required(ErrorMessage = "A name is needed")]
            public string Name { get; set; } = "x";
        }

        // a class that tells its errors itself: its rules are the only ones, whatever its attributes say
        public sealed class Told : INotifyDataErrorInfo
        {
            private readonly Dictionary<string, List<string>> errors = new Dictionary<string, List<string>>();
            [Range(1, 10, ErrorMessage = "never shown")]
            public int Level { get; set; } = 50;
            public bool HasErrors { get { return errors.Count > 0; } }
            public event EventHandler<DataErrorsChangedEventArgs> ErrorsChanged;
            public IEnumerable GetErrors(string propertyName) { List<string> list; return propertyName != null && errors.TryGetValue(propertyName, out list) ? list : new List<string>(); }
            public void Say(string property, string message)
            {
                if (message == null) errors.Remove(property); else errors[property] = new List<string> { message };
                EventHandler<DataErrorsChangedEventArgs> h = ErrorsChanged;
                if (h != null) h(this, new DataErrorsChangedEventArgs(property));
            }
        }

        private sealed class Invariant : IDisposable
        {
            private readonly CultureInfo was = CultureInfo.CurrentCulture;
            public Invariant() { CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; }
            public void Dispose() { CultureInfo.CurrentCulture = was; }
        }

        private static TextBox Bound(object source, string path, Figure figure = null)
        {
            var box = new TextBox();
            box.Bind("Text", new Binding(path) { Source = source });
            if (figure != null) figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            return box;
        }

        private static string[] Errors(Control c) { return DataValidationErrors.GetErrors(c).Select(DataValidationErrors.MessageOf).ToArray(); }

        [Fact]
        public void A_text_that_does_not_convert_stays_and_says_what_the_source_keeps()
        {
            using (new Invariant())
            {
                var form = new Form();
                TextBox box = Bound(form, "Steps");
                box.Text = "12a";
                Assert.Equal(3, form.Steps);
                Assert.Equal("12a", box.Text);                     // the text typed stays in the field
                Assert.Equal(new[] { "Not a number: it stays 3" }, Errors(box));
                box.Text = "5";
                Assert.Equal(5, form.Steps);
                Assert.Empty(Errors(box));
            }
        }

        [Fact]
        public void A_setter_that_throws_is_an_error_and_the_source_keeps_its_value()
        {
            using (new Invariant())
            {
                var form = new Form();
                TextBox box = Bound(form, "Positive");
                box.Text = "-1";
                Assert.Equal(3, form.Positive);
                string error = Errors(box).Single();
                Assert.Contains("Must be more than zero", error);
                Assert.EndsWith("it stays 3", error);
            }
        }

        [Fact]
        public void The_data_annotations_of_the_property_are_checked_and_the_value_is_taken()
        {
            var form = new Form();
            TextBox level = Bound(form, "Level"), name = Bound(form, "Name");
            level.Text = "20";
            Assert.Equal(20, form.Level);
            Assert.Equal(new[] { "From 1 to 10" }, Errors(level));
            name.Text = "";
            Assert.Equal(new[] { "A name is needed" }, Errors(name));
            level.Text = "7";
            Assert.Empty(Errors(level));
        }

        [Fact]
        public void A_class_with_INotifyDataErrorInfo_has_only_its_own_rules()
        {
            var told = new Told();
            TextBox level = Bound(told, "Level", new Figure());
            level.Text = "60";
            Assert.Empty(Errors(level));                           // its Range attribute is not looked at
            told.Say("Level", "Too high for this run");
            Assert.Equal(new[] { "Too high for this run" }, Errors(level));
            told.Say("Level", null);
            Assert.Empty(Errors(level));
        }

        [Fact]
        public void Errors_told_on_another_thread_are_shown_on_the_thread_that_shows_the_figure()
        {
            var told = new Told();
            var figure = new Figure();
            TextBox level = Bound(told, "Level", figure);
            var host = new FigureHost(figure);
            host.Tick();
            var t = new Thread(() => told.Say("Level", "From the server"));
            t.Start();
            t.Join();
            Assert.Empty(Errors(level));                           // not on the worker
            host.Tick();
            Assert.Equal(new[] { "From the server" }, Errors(level));
        }

        [Fact]
        public void A_pattern_matches_the_whole_text_lets_an_empty_one_pass_and_shows_once_the_field_was_left()
        {
            var box = new TextBox { Pattern = @"\d{5}-\d{3}", PatternMessage = "A postal code: 12345-678" };
            var figure = new Figure();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            box.Text = "";
            Assert.False(DataValidationErrors.GetHasErrors(box));
            box.Text = "12345-6789";
            Assert.True(DataValidationErrors.GetHasErrors(box));       // the whole text, not a part of it
            Assert.Empty(box.ValidationOrNull.Shown);                  // not shown while it is typed the first time
            box.Focus();
            box.Unfocus();
            Assert.Equal(new[] { "A postal code: 12345-678" }, box.ValidationOrNull.Shown.ToArray());
            box.Text = "12345-678";
            Assert.Empty(box.ValidationOrNull.Shown);                  // once shown, checked at each letter
            Assert.Throws<ArgumentException>(() => box.Pattern = "(unclosed");
        }

        [Fact]
        public void A_pattern_that_takes_too_long_gives_up_and_says_so()
        {
            var box = new TextBox { Pattern = "(a+)+$" };
            box.Text = new string('a', 40) + "!";
            Assert.Contains("took too long", Errors(box).Single());
        }

        [Fact]
        public void A_required_field_shows_nothing_before_it_is_touched()
        {
            var box = new TextBox { IsRequired = true };
            var figure = new Figure();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            Assert.True(DataValidationErrors.GetHasErrors(box));
            Assert.Empty(box.ValidationOrNull.Shown);
            box.Focus();
            box.Unfocus();
            Assert.Equal(new[] { "Required" }, box.ValidationOrNull.Shown.ToArray());
            box.Text = "Ana";
            Assert.False(DataValidationErrors.GetHasErrors(box));
        }

        [Fact]
        public void Allowed_characters_leave_the_others_out_of_what_is_typed_or_pasted()
        {
            var box = new TextBox { AllowedCharacters = "0-9.-" };
            var figure = new Figure();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            box.Focus();
            figure.Input.Process(new TextInput("a1b2.5-c"));
            Assert.Equal("12.5-", box.Text);
            box.Text = "set by code";                                  // the program's text is not filtered
            Assert.Equal("set by code", box.Text);
        }

        [Fact]
        public void The_errors_of_the_application_are_set_read_and_cleared()
        {
            var box = new TextBox();
            DataValidationErrors.SetError(box, new InvalidOperationException("Taken by another user"));
            Assert.True(DataValidationErrors.GetHasErrors(box));
            Assert.Equal(new[] { "Taken by another user" }, Errors(box));
            DataValidationErrors.SetErrors(box, new object[] { "one", "two" });
            Assert.Equal(new[] { "one", "two" }, Errors(box));
            DataValidationErrors.ClearErrors(box);
            Assert.False(DataValidationErrors.GetHasErrors(box));
        }

        [Fact]
        public void A_panel_knows_it_has_errors_and_Validate_checks_everything_and_goes_to_the_first()
        {
            var form = new Form { Name = "" };
            var panel = new StackPanel();
            var name = new TextBox();
            name.Bind("Text", new Binding("Name") { Source = form });
            var code = new TextBox { IsRequired = true };
            panel.Children.Add(name);
            panel.Children.Add(code);
            var figure = new Figure { Content = panel };
            int changes = 0;
            panel.HasErrorsChanged += (s, e) => changes++;
            Assert.False(panel.HasErrors);                             // the errors not shown yet do not count: OK runs Validate
            Assert.False(panel.Validate());
            Assert.True(panel.HasErrors);
            Assert.Equal(new[] { "A name is needed" }, name.ValidationOrNull.Shown.ToArray());
            Assert.True(name.IsFocused);
            code.Text = "x";
            name.Text = "Ana";
            Assert.False(panel.HasErrors);
            Assert.True(changes >= 1);
            Assert.True(panel.Validate());
        }

        public sealed class Run : INotifyDataErrorInfo
        {
            public string Name { get; set; }
            [Range(0, 100, ErrorMessage = "From 0 to 100")]
            public double Steps { get; set; } = 10;
            public bool HasErrors { get { return Name == "bad"; } }
            public event EventHandler<DataErrorsChangedEventArgs> ErrorsChanged { add { } remove { } }
            public IEnumerable GetErrors(string propertyName) { return propertyName == "Name" && Name == "bad" ? new[] { "Not a good name" } : new string[0]; }
        }

        public sealed class Plain
        {
            [Range(0, 100, ErrorMessage = "From 0 to 100")]
            public double Steps { get; set; } = 10;
        }

        [Fact]
        public void A_cell_refused_keeps_its_value_and_says_so_and_a_rule_broken_says_why()
        {
            using (new Invariant())
            {
                var rows = new List<Plain> { new Plain() };
                var grid = new DataGrid(new DataGridColumn("Name"), new DataGridNumericColumn("Steps") { Binding = new Binding("Steps") });
                grid.Columns[0].Binding = new Binding("Steps");
                grid.ItemsSource = rows;
                Assert.False(grid.CommitCell(grid.Items[0], 1, "lots"));
                Assert.Equal("Not a number: it stays 10", grid.Items[0].CellError(1));
                Assert.True(grid.CommitCell(grid.Items[0], 1, "200"));
                Assert.Equal(200, rows[0].Steps);
                Assert.Equal("From 0 to 100", grid.Items[0].CellError(1));
                Assert.True(grid.CommitCell(grid.Items[0], 1, "50"));
                Assert.Null(grid.Items[0].CellError(1));
            }
        }

        [Fact]
        public void The_errors_a_row_object_tells_show_in_its_cells()
        {
            var rows = new List<Run> { new Run { Name = "bad" }, new Run { Name = "good" } };
            var grid = new DataGrid(new DataGridColumn("Name") { Binding = new Binding("Name") }, new DataGridNumericColumn("Steps") { Binding = new Binding("Steps") });
            grid.ItemsSource = rows;
            string read = grid.Items[0].Text + grid.Items[1].Text;   // drawn: read
            Assert.Equal("Not a good name", grid.Items[0].CellError(0));
            Assert.Null(grid.Items[1].CellError(0));
            Assert.True(grid.HasAnyErrors);
        }
        [Fact]
        public void The_panels_above_follow_a_control_in_error_that_goes()
        {
            var outer = new StackPanel();
            var inner = new StackPanel();
            var box = new TextBox();
            inner.Children.Add(box);
            outer.Children.Add(inner);
            var figure = new Figure { Content = outer };
            DataValidationErrors.SetError(box, new Exception("wrong"));
            Assert.True(outer.HasErrors);
            inner.Children.Remove(box);
            Assert.False(inner.HasErrors);
            Assert.False(outer.HasErrors);
        }

        [Fact]
        public void A_row_of_your_own_with_an_error_counts()
        {
            var grid = new DataGrid(new DataGridColumn("Name"), new DataGridNumericColumn("Steps"));
            grid.Items.Add(new ListBoxItem("a", "3"));
            Assert.False(grid.CommitCell(grid.Items[0], 1, "abc"));
            Assert.True(grid.HasShownErrors);
            Assert.True(grid.CommitCell(grid.Items[0], 1, "4"));
            Assert.False(grid.HasShownErrors);
            Assert.False(grid.CommitCell(grid.Items[0], 1, "abc"));
            grid.Items.Clear();
            grid.ShownItemsForTests();
            Assert.False(grid.HasShownErrors);                         // gone with its row
        }

        [Fact]
        public void A_paste_left_out_entirely_keeps_the_selection()
        {
            var box = new TextBox { AllowedCharacters = "0-9", Text = "123" };
            var figure = new Figure();
            figure.Add(box, new PixelPlacement(new ScottPlot.PixelRect(0, 200, 30, 0)));
            box.Focus();
            box.SelectAll();
            figure.Input.Process(new TextInput("abc"));
            Assert.Equal("123", box.Text);
        }
    }
}
