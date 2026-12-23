// Pages of XML read at run time (AxmlLoader): elements, attributes, content, markup extensions, errors.
using System;
using System.Globalization;
using System.Linq;
using AtlasPlot.Controls;
using AtlasPlot.Cookbook;
using AtlasPlot.Xml;

namespace AtlasPlot.Benchmark
{
    /// <summary>A code-behind for the tests: fields named as the elements, and handlers.</summary>
    public class AxmlTestPage
    {
        public TextBox name;
        public Slider level;
        public int clicks;
        private void OnSave(object sender, EventArgs e) { clicks++; }
    }

    /// <summary>A page that is a panel: Populate fills it.</summary>
    public class AxmlPanelPage : StackPanel
    {
        public Button ok;
        public int clicks;
        private void OnOk(object sender, EventArgs e) { clicks++; }
    }

    /// <summary>Values for {x:Static}.</summary>
    public static class AxmlTestValues
    {
        public static readonly IValueConverter Upper = new FuncValueConverter<string, string>(s => (s ?? "").ToUpperInvariant());
        public const string Title = "From a constant";
        public static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    }

    internal static class AxmlTests
    {
        private static int failed;

        private const string Head = "xmlns=\"https://github.com/juliosfernandes/AtlasPlot\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\"";

        public static int Run()
        {
            Test("a panel of controls, named fields and a handler", Controls);
            Test("Grid: definitions, property elements, attached properties", Grids);
            Test("values: colors, thicknesses, enums, flags", Values);
            Test("bindings: Mode, StringFormat, ElementName, RelativeSource, x:Static", Bindings);
            Test("items: texts, x:String, a tree, a menu", Items);
            Test("a figure as the page", FigurePage);
            Test("Populate fills an object of the page's type", Populate);
            Test("errors say where and what", Errors);
            Console.WriteLine(failed == 0 ? "axml: all passed" : "axml: " + failed + " failed");
            return failed;
        }

        private static void Test(string name, Action test)
        {
            try { test(); Console.WriteLine("ok    " + name); }
            catch (Exception ex) { failed++; Console.WriteLine("FAIL  " + name + ": " + ex.Message); }
        }

        private static void Check(bool ok, string what) { if (!ok) throw new Exception(what); }

        private static void Controls()
        {
            var page = new AxmlTestPage();
            var panel = AxmlLoader.Load<StackPanel>(@"
<StackPanel " + Head + @" Spacing='6' Orientation='Vertical'>
  <TextBlock>Settings of  the
     test</TextBlock>
  <TextBox x:Name='name' Text='Ada' />
  <Slider x:Name='level' Minimum='0' Maximum='10' Value='2.5' />
  <Button Click='OnSave' IsEnabled='True'>Save</Button>
</StackPanel>", page);
            Check(panel.Spacing == 6, "Spacing " + panel.Spacing);
            Check(panel.Children.Count == 4, "children " + panel.Children.Count);
            Check(((TextBlock)panel.Children[0]).Text == "Settings of the test", "text: " + ((TextBlock)panel.Children[0]).Text);
            Check(page.name != null && page.name.Text == "Ada" && page.name.Name == "name", "field name");
            Check(page.level != null && page.level.Value == 2.5 && page.level.Maximum == 10, "field level");
            var save = (Button)panel.Children[3];
            Check(save.Content == "Save", "button text " + save.Content);
            save.PerformClick();
            Check(page.clicks == 1, "handler called " + page.clicks);
        }

        private static void Grids()
        {
            var grid = AxmlLoader.Load<Grid>(@"
<Grid " + Head + @" ColumnDefinitions='Auto,*'>
  <Grid.RowDefinitions>
    <RowDefinition Height='Auto' />
    <RowDefinition Height='2*' MinHeight='40' />
  </Grid.RowDefinitions>
  <TextBlock Grid.Row='1' Grid.Column='1'>Value</TextBlock>
  <DockPanel Grid.Row='0'>
    <TextBlock DockPanel.Dock='Top'>Top</TextBlock>
  </DockPanel>
</Grid>");
            Check(grid.ColumnDefinitions.Count == 2 && grid.ColumnDefinitions[0].Width.GridUnitType == GridUnitType.Auto, "columns from text");
            Check(grid.RowDefinitions.Count == 2 && grid.RowDefinitions[1].MinHeight == 40 && grid.RowDefinitions[1].Height.Value == 2, "rows from elements");
            Check(Grid.GetRow(grid.Children[0]) == 1 && Grid.GetColumn(grid.Children[0]) == 1, "Grid.Row, Grid.Column");
            var dock = (DockPanel)grid.Children[1];
            Check(DockPanel.GetDock(dock.Children[0]) == Dock.Top, "DockPanel.Dock");
        }

        private static void Values()
        {
            var border = AxmlLoader.Load<Border>(@"
<Border " + Head + @" Padding='8,4' Background='#FF8800' BorderBrush='Orange'>
  <TextBlock Foreground='#102030' />
</Border>");
            Check(border.Padding.Left == 8 && border.Padding.Top == 4, "thickness " + border.Padding.Left + "," + border.Padding.Top);
            Check(border.Background.ToHex().StartsWith("#FF8800", StringComparison.OrdinalIgnoreCase), "hex color " + border.Background.ToHex());
            Check(border.BorderBrush.ToHex() == ScottPlot.Colors.Orange.ToHex(), "named color");
            Check(((TextBlock)border.Children[0]).Foreground.ToHex().StartsWith("#102030", StringComparison.OrdinalIgnoreCase), "child color");
        }

        public class Model : System.ComponentModel.INotifyPropertyChanged
        {
            private string name = "Ada";
            public event System.ComponentModel.PropertyChangedEventHandler PropertyChanged;
            public string Name { get { return name; } set { name = value; PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Name))); } }
            public double Height { get; set; } = 1.8;
        }

        private static void Bindings()
        {
            var figure = new Figure();
            var model = new Model();
            figure.DataContext = model;
            var panel = AxmlLoader.Load<StackPanel>(@"
<StackPanel " + Head + @" xmlns:t='clr-namespace:AtlasPlot.Benchmark;assembly=AtlasPlot.Benchmark' Name='side'>
  <TextBox Text='{Binding Name, Mode=TwoWay}' />
  <TextBlock Text=""{Binding Height, StringFormat='{0:F2} m', ConverterCulture={x:Static t:AxmlTestValues.Invariant}}"" />
  <TextBlock Text='{Binding Height, StringFormat={}{0:F1}, ConverterCulture={x:Static t:AxmlTestValues.Invariant}}' />
  <Slider Name='level' Minimum='0' Maximum='10' Value='3' />
  <TextBlock Text='{Binding Value, ElementName=level}' />
  <TextBlock Text='{Binding Name, RelativeSource={RelativeSource FindAncestor, AncestorType={x:Type StackPanel}}}' />
  <TextBlock Text='{Binding Name, Converter={x:Static t:AxmlTestValues.Upper}}' />
  <TextBlock Text='{x:Static t:AxmlTestValues.Title}' />
  <TextBlock Text='{x:Null}' />
</StackPanel>");
            figure.Content = panel;
            var box = (TextBox)panel.Children[0];
            Check(box.Text == "Ada", "two-way shown: " + box.Text);
            box.Text = "Grace";
            Check(model.Name == "Grace", "two-way written: " + model.Name);
            Check(((TextBlock)panel.Children[1]).Text == "1.80 m", "quoted StringFormat: " + ((TextBlock)panel.Children[1]).Text);
            Check(((TextBlock)panel.Children[2]).Text == "1.8", "{} StringFormat: " + ((TextBlock)panel.Children[2]).Text);
            Check(((TextBlock)panel.Children[4]).Text == "3", "ElementName: " + ((TextBlock)panel.Children[4]).Text);
            Check(((TextBlock)panel.Children[5]).Text == "side", "RelativeSource: " + ((TextBlock)panel.Children[5]).Text);
            Check(((TextBlock)panel.Children[6]).Text == "GRACE", "Converter: " + ((TextBlock)panel.Children[6]).Text);
            Check(((TextBlock)panel.Children[7]).Text == "From a constant", "x:Static");
            Check(((TextBlock)panel.Children[8]).Text == null, "x:Null");
        }

        private static void Items()
        {
            var panel = AxmlLoader.Load<StackPanel>(@"
<StackPanel " + Head + @">
  <ComboBox Items='Apples, Pears, Plums' SelectedIndex='1' />
  <ComboBox>
    <x:String>Red</x:String>
    <x:String>Green</x:String>
  </ComboBox>
  <TreeView>
    <TreeViewItem Header='Fruit' IsExpanded='True'>
      <TreeViewItem Header='Apples' />
      <TreeViewItem Header='Pears' />
    </TreeViewItem>
  </TreeView>
  <Menu>
    <MenuItem Header='File'>
      <MenuItem Header='Open' />
    </MenuItem>
  </Menu>
</StackPanel>");
            var first = (ComboBox)panel.Children[0];
            Check(first.Items.SequenceEqual(new[] { "Apples", "Pears", "Plums" }) && first.SelectedIndex == 1, "items from text: " + string.Join("|", first.Items));
            Check(((ComboBox)panel.Children[1]).Items.SequenceEqual(new[] { "Red", "Green" }), "x:String items");
            var tree = (TreeView)panel.Children[2];
            Check(tree.Items.Count == 1 && tree.Items[0].Items.Count == 2 && tree.Items[0].Items[1].Text == "Pears", "tree");
            var menu = (Menu)panel.Children[3];
            Check(menu.Items.Count == 1 && menu.Items[0].Items.Count == 1 && menu.Items[0].Items[0].Header == "Open", "menu");
        }

        private static void FigurePage()
        {
            var figure = AxmlLoader.Load<Figure>(@"
<Figure " + Head + @">
  <DockPanel>
    <TextBlock DockPanel.Dock='Top' Name='title'>Title</TextBlock>
    <Axes2D />
  </DockPanel>
</Figure>");
            Check(figure.Content is DockPanel, "content " + figure.Content);
            Check(figure.FindName("title") is TextBlock, "FindName");
            Check(figure.Elements.OfType<Axes2D>().Count() == 1, "the axes in the figure");
        }

        private static void Populate()
        {
            var page = new AxmlPanelPage();
            AxmlLoader.Populate(page, @"
<StackPanel " + Head + @" Spacing='3'>
  <Button x:Name='ok' Click='OnOk'>OK</Button>
</StackPanel>");
            Check(page.Spacing == 3, "root property");
            Check(page.ok != null && page.Children.Count == 1, "field and child");
            page.ok.PerformClick();
            Check(page.clicks == 1, "handler of the page");
        }

        private static AxmlError FirstError(string xml, object codeBehind = null)
        {
            try { AxmlLoader.Load(xml, codeBehind); }
            catch (AxmlException ex) { return ex.Errors[0]; }
            throw new Exception("no error for " + xml);
        }

        private static void Errors()
        {
            AxmlError e = FirstError("<StackPanel " + Head + ">\n  <Button Contnet='x' />\n</StackPanel>");
            Check(e.Code == "AXML002" && e.Line == 2 && e.Column == 11 && e.Message.Contains("Did you mean Content?"), "misspelled property: " + e);
            e = FirstError("<StackPanel " + Head + ">\n  <Buton />\n</StackPanel>");
            Check(e.Code == "AXML003" && e.Line == 2 && e.Message.Contains("Did you mean Button?"), "misspelled element: " + e);
            e = FirstError("<StackPanel " + Head + " Orientation='Sideways' />");
            Check(e.Code == "AXML008" && e.Message.Contains("Vertical"), "bad enum: " + e);
            e = FirstError("<StackPanel " + Head + " Spacing='wide' />");
            Check(e.Code == "AXML008", "bad number: " + e);
            e = FirstError("<StackPanel " + Head + "><TextBox Text='{Binding Name, Mode=TwoWay' /></StackPanel>");
            Check(e.Code == "AXML007" && e.Message.Contains("not closed"), "markup: " + e);
            e = FirstError("<StackPanel " + Head + "><TextBox Text='{Binding Name, Mood=TwoWay}' /></StackPanel>");
            Check(e.Code == "AXML007" && e.Message.Contains("Did you mean Mode?"), "markup property: " + e);
            e = FirstError("<StackPanel " + Head + "><Button Click='OnGo' /></StackPanel>");
            Check(e.Code == "AXML006", "a handler without a code-behind: " + e);
            e = FirstError("<StackPanel " + Head + "><Button Click='OnGo' /></StackPanel>", new AxmlTestPage());
            Check(e.Code == "AXML006" && e.Message.Contains("OnGo"), "a missing handler: " + e);
            e = FirstError("<StackPanel " + Head + "><TextBlock>a<Button/></TextBlock></StackPanel>");
            Check(e.Code == "AXML009", "text and elements: " + e);
            e = FirstError("<StackPanel " + Head + "><Slider><Button/></Slider></StackPanel>");
            Check(e.Code == "AXML009", "no content: " + e);
            e = FirstError("<StackPanel " + Head + "><TextBlock Grid.Rwo='1' /></StackPanel>");
            Check(e.Code == "AXML002" && e.Message.Contains("Grid"), "attached: " + e);
            e = FirstError("<StackPanel " + Head + "><Border Background='Nocolor' /></StackPanel>");
            Check(e.Code == "AXML008" && e.Line == 1, "a value that throws: " + e);
            e = FirstError("<StackPanel " + Head + "><Button x:Name='a'/><Button x:Name='a'/></StackPanel>");
            Check(e.Code == "AXML013", "a name twice: " + e);
            e = FirstError("<StackPanel " + Head + "><TextBlock>unclosed</StackPanel>");
            Check(e.Code == "AXML001", "not XML: " + e);
        }
    }
}
