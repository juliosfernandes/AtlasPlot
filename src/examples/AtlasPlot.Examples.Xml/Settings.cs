using System.ComponentModel;

namespace AtlasPlot.Examples.Xml
{
    /// <summary>The data of the window: the bindings of MainWindow.axml read and write it.</summary>
    public class Settings : INotifyPropertyChanged
    {
        private string name = "Signal";
        private double amplitude = 1;
        private bool showGrid = true;

        public event PropertyChangedEventHandler PropertyChanged;

        public string Name { get { return name; } set { name = value; Changed(nameof(Name)); } }
        public double Amplitude { get { return amplitude; } set { amplitude = value; Changed(nameof(Amplitude)); } }
        public bool ShowGrid { get { return showGrid; } set { showGrid = value; Changed(nameof(ShowGrid)); } }

        private void Changed(string property)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(property));
        }
    }
}
