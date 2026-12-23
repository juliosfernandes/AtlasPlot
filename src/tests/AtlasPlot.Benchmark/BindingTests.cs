// DataContext and Binding: inheritance, modes, paths, conversions and sources.
using System;
using System.ComponentModel;
using System.Globalization;
using AtlasPlot.Controls;
using AtlasPlot.Cookbook;

namespace AtlasPlot.Benchmark
{
    internal static class BindingTests
    {
        private static int failed;

        public static int Run()
        {
            Test("the figure's data context reaches the controls of a panel", Inherited);
            Test("a panel's data context wins over the figure's", PanelContext);
            Test("bound before it is in the figure", BoundBeforeAdded);
            Test("a slider goes both ways by default", TwoWayDefault);
            Test("a text block only shows", OneWayDefault);
            Test("OneTime and OneWayToSource", OneTimeAndToSource);
            Test("a dotted path follows the objects on the way", DottedPath);
            Test("StringFormat, Converter, FallbackValue, TargetNullValue", Shaping);
            Test("ElementName and RelativeSource", Sources);
            Test("Explicit and LostFocus", Triggers);
            Test("text written to a number", TextToNumber);
            Test("Dispose unties them", Dispose);
            Test("the old Bind(source, property) still works", OldBind);
            Console.WriteLine(failed == 0 ? "binding: all passed" : "binding: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex.Message); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        private class Address : INotifyPropertyChanged
        {
            private string street = "Rua A";
            public event PropertyChangedEventHandler PropertyChanged;
            public string Street { get { return street; } set { street = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Street))); } }
        }

        private class Person : INotifyPropertyChanged
        {
            private Address address = new Address();
            private string nickname;
            public event PropertyChangedEventHandler PropertyChanged;
            public Address Address { get { return address; } set { address = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Address))); } }
            public string Nickname { get { return nickname; } set { nickname = value; PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Nickname))); } }
            public double Height { get; set; } = 1.8;
        }

        private static void Inherited()
        {
            var figure = new Figure();
            var settings = new SampleSettings();
            figure.DataContext = settings;
            var panel = figure.Add(new StackPanel(), new FigureRect(0, 0, 0.3, 1));
            TextBlock label = panel.Add(new TextBlock(""));
            label.Bind(t => t.Text, new Binding("Name"));
            Check(label.Text == "Signal 1", "shown: " + label.Text);
            Check(label.DataContext == settings, "inherited data context");
            var other = new SampleSettings { Name = "Other" };
            figure.DataContext = other;
            Check(label.Text == "Other", "after the figure's changed: " + label.Text);
            settings.Name = "x";
            Check(label.Text == "Other", "the old object is not followed");
        }

        private static void PanelContext()
        {
            var figure = new Figure { DataContext = new SampleSettings { Name = "figure" } };
            var panel = figure.Add(new StackPanel(), new FigureRect(0, 0, 0.3, 1));
            TextBlock label = panel.Add(new TextBlock(""));
            label.Bind(t => t.Text, new Binding("Name"));
            int heard = 0;
            label.DataContextChanged += (s, e) => heard++;
            panel.DataContext = new SampleSettings { Name = "panel" };
            Check(label.Text == "panel", "the panel's: " + label.Text);
            Check(heard == 1, "DataContextChanged raised " + heard);
            panel.ClearDataContext();
            Check(label.Text == "figure", "back to the figure's: " + label.Text);
        }

        private static void BoundBeforeAdded()
        {
            var label = new TextBlock("");
            label.Bind(t => t.Text, new Binding("Name"));
            var figure = new Figure { DataContext = new SampleSettings { Name = "later" } };
            figure.Add(label, new FigureRect(0, 0, 0.3, 0.1));
            Check(label.Text == "later", "shown once added: " + label.Text);
        }

        private static void TwoWayDefault()
        {
            var figure = new Figure();
            var settings = new SampleSettings();
            figure.DataContext = settings;
            Slider slider = figure.Add(new Slider("a", 0, 10), new FigureRect(0, 0, 0.3, 0.1));
            BindingExpression e = slider.Bind(s => s.Value, new Binding("Amplitude"));
            Check(e.Mode == BindingMode.TwoWay, "mode " + e.Mode);
            Check(slider.Value == 2, "shown " + slider.Value);
            slider.Value = 7;
            Check(settings.Amplitude == 7, "written back " + settings.Amplitude);
            settings.Amplitude = 3;
            Check(slider.Value == 3, "follows " + slider.Value);
        }

        private static void OneWayDefault()
        {
            var figure = new Figure();
            var settings = new SampleSettings();
            figure.DataContext = settings;
            TextBlock label = figure.Add(new TextBlock(""), new FigureRect(0, 0, 0.3, 0.1));
            BindingExpression e = label.Bind(t => t.Text, new Binding("Name"));
            Check(e.Mode == BindingMode.OneWay, "mode " + e.Mode);
            label.Text = "typed";
            Check(settings.Name == "Signal 1", "not written back");
        }

        private static void OneTimeAndToSource()
        {
            var figure = new Figure();
            var settings = new SampleSettings();
            figure.DataContext = settings;
            TextBox once = figure.Add(new TextBox(""), new FigureRect(0, 0, 0.3, 0.1));
            once.Bind(t => t.Text, new Binding("Name", BindingMode.OneTime));
            settings.Name = "changed";
            Check(once.Text == "Signal 1", "OneTime does not follow: " + once.Text);
            once.Text = "typed";
            Check(settings.Name == "changed", "OneTime does not write");

            TextBox source = figure.Add(new TextBox("from box"), new FigureRect(0, 0.2, 0.3, 0.1));
            source.Text = "from box";
            source.Bind(t => t.Text, new Binding("Name", BindingMode.OneWayToSource));
            Check(settings.Name == "from box", "written at once: " + settings.Name);
            settings.Name = "code";
            Check(source.Text == "from box", "not shown: " + source.Text);
            source.Text = "again";
            Check(settings.Name == "again", "written as typed: " + settings.Name);
        }

        private static void DottedPath()
        {
            var person = new Person();
            var figure = new Figure { DataContext = person };
            TextBox box = figure.Add(new TextBox(""), new FigureRect(0, 0, 0.3, 0.1));
            box.Bind(t => t.Text, new Binding("Address.Street"));
            Check(box.Text == "Rua A", "shown " + box.Text);
            person.Address.Street = "Rua B";
            Check(box.Text == "Rua B", "the last object followed: " + box.Text);
            var old = person.Address;
            person.Address = new Address { Street = "Rua C" };
            Check(box.Text == "Rua C", "the new object on the way: " + box.Text);
            old.Street = "ignored";
            Check(box.Text == "Rua C", "the old one is not followed");
            box.Text = "Rua D";
            Check(person.Address.Street == "Rua D", "written to the last object: " + person.Address.Street);
        }

        private static void Shaping()
        {
            var person = new Person();
            var figure = new Figure { DataContext = person };
            TextBlock a = figure.Add(new TextBlock(""), new FigureRect(0, 0, 0.3, 0.1));
            a.Bind(t => t.Text, new Binding("Height") { StringFormat = "{0:F2} m", ConverterCulture = CultureInfo.InvariantCulture });
            Check(a.Text == "1.80 m", "StringFormat: " + a.Text);
            TextBlock b = figure.Add(new TextBlock(""), new FigureRect(0, 0, 0.3, 0.1));
            b.Bind(t => t.Text, new Binding("Height") { StringFormat = "F1", ConverterCulture = CultureInfo.InvariantCulture });
            Check(b.Text == "1.8", "bare format: " + b.Text);
            TextBlock c = figure.Add(new TextBlock(""), new FigureRect(0, 0, 0.3, 0.1));
            c.Bind(t => t.Text, new Binding("Height") { Converter = new FuncValueConverter<double, string>(h => h > 1.7 ? "tall" : "short") });
            Check(c.Text == "tall", "Converter: " + c.Text);
            TextBlock d = figure.Add(new TextBlock(""), new FigureRect(0, 0, 0.3, 0.1));
            d.Bind(t => t.Text, new Binding("Missing") { FallbackValue = "?" });
            Check(d.Text == "?", "FallbackValue: " + d.Text);
            TextBlock e = figure.Add(new TextBlock(""), new FigureRect(0, 0, 0.3, 0.1));
            e.Bind(t => t.Text, new Binding("Nickname") { TargetNullValue = "(none)" });
            Check(e.Text == "(none)", "TargetNullValue: " + e.Text);
            person.Nickname = "Ju";
            Check(e.Text == "Ju", "then the value: " + e.Text);
        }

        private static void Sources()
        {
            var figure = new Figure();
            Slider slider = figure.Add(new Slider("a", 0, 10, 4) { Name = "level" }, new FigureRect(0, 0, 0.3, 0.1));
            TextBlock label = figure.Add(new TextBlock(""), new FigureRect(0, 0.2, 0.3, 0.1));
            label.Bind(t => t.Text, new Binding("Value") { ElementName = "level", StringFormat = "{0:F0}" });
            Check(label.Text == "4", "ElementName: " + label.Text);
            slider.Value = 9;
            Check(label.Text == "9", "follows the element: " + label.Text);
            Check(figure.FindName("level") == slider, "FindName");

            var panel = figure.Add(new StackPanel { Name = "side" }, new FigureRect(0.5, 0, 0.3, 1));
            TextBlock inner = panel.Add(new TextBlock(""));
            inner.Bind(t => t.Text, new Binding("Name") { RelativeSource = new RelativeSource(RelativeSourceMode.FindAncestor) { AncestorType = typeof(StackPanel) } });
            Check(inner.Text == "side", "FindAncestor: " + inner.Text);
            inner.Name = "me";
            TextBlock self = panel.Add(new TextBlock("") { Name = "self" });
            self.Bind(t => t.Text, new Binding("Name") { RelativeSource = new RelativeSource(RelativeSourceMode.Self) });
            Check(self.Text == "self", "Self: " + self.Text);
        }

        private static void Triggers()
        {
            var settings = new SampleSettings();
            var figure = new Figure { DataContext = settings };
            TextBox box = figure.Add(new TextBox(""), new FigureRect(0, 0, 0.3, 0.1));
            BindingExpression e = box.Bind(t => t.Text, new Binding("Name") { UpdateSourceTrigger = UpdateSourceTrigger.Explicit });
            box.Text = "typed";
            Check(settings.Name == "Signal 1", "Explicit waits");
            e.UpdateSource();
            Check(settings.Name == "typed", "UpdateSource writes: " + settings.Name);

            TextBox lazy = figure.Add(new TextBox(""), new FigureRect(0, 0.2, 0.3, 0.1));
            lazy.Bind(t => t.Text, new Binding("Name") { UpdateSourceTrigger = UpdateSourceTrigger.LostFocus });
            lazy.Focus();
            lazy.Text = "on leave";
            Check(settings.Name == "typed", "LostFocus waits");
            box.Focus();
            Check(settings.Name == "on leave", "written on leaving: " + settings.Name);
        }

        private static void TextToNumber()
        {
            var settings = new SampleSettings();
            var figure = new Figure { DataContext = settings };
            TextBox box = figure.Add(new TextBox(""), new FigureRect(0, 0, 0.3, 0.1));
            box.Bind(t => t.Text, new Binding("Points") { Mode = BindingMode.TwoWay });
            Check(box.Text == "200", "shown " + box.Text);
            box.Text = "350";
            Check(settings.Points == 350, "parsed " + settings.Points);
            box.Text = "abc";
            Check(settings.Points == 350, "not a number: kept " + settings.Points);
        }

        private static void Dispose()
        {
            var settings = new SampleSettings();
            var figure = new Figure { DataContext = settings };
            Slider slider = figure.Add(new Slider("a", 0, 10), new FigureRect(0, 0, 0.3, 0.1));
            BindingExpression e = slider.Bind(s => s.Value, new Binding("Amplitude"));
            e.Dispose();
            settings.Amplitude = 5;
            Check(slider.Value == 2, "not followed");
            slider.Value = 8;
            Check(settings.Amplitude == 5, "not written");
        }

        private static void OldBind()
        {
            var settings = new SampleSettings();
            var figure = new Figure();
            Slider slider = figure.Add(new Slider("a", 0, 10), new FigureRect(0, 0, 0.3, 0.1));
            BindingExpression e = slider.Bind(settings, s => s.Amplitude);
            Check(slider.Value == 2, "shown");
            slider.Value = 6;
            Check(settings.Amplitude == 6, "written");
            figure.DataContext = new SampleSettings();   // a source given in code is not the data context
            settings.Amplitude = 1;
            Check(slider.Value == 1, "still follows its source");
            e.Dispose();
        }
    }
}
