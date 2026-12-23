using System;

namespace AtlasPlot.Examples.Xml
{
    /// <summary>
    /// The code-behind of MainWindow.axml: the page gives the base class (Figure), a field per x:Name (nameBox,
    /// amplitude, reset, axes) and InitializeComponent; this part has the data and the handlers.
    /// </summary>
    public partial class MainWindow
    {
        private readonly Settings settings = new Settings();

        public MainWindow()
        {
            InitializeComponent();
            DataContext = settings;   // what {Binding ...} reads
            settings.PropertyChanged += (sender, e) => Draw();
            Draw();
        }

        public Settings Settings { get { return settings; } }

        private void Draw()
        {
            axes.Plot.Clear();
            axes.Plot.Add.Signal(ScottPlot.Generate.Sin(200, settings.Amplitude));
            axes.Plot.Grid.IsVisible = settings.ShowGrid;
            axes.Plot.Title(settings.Name);
            axes.Invalidate();
        }

        private void OnReset(object sender, EventArgs e)
        {
            settings.Name = "Signal";
            settings.Amplitude = 1;
            settings.ShowGrid = true;
        }
    }
}
