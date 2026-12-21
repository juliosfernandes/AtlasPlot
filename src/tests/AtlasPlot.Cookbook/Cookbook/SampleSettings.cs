using System.ComponentModel;

namespace AtlasPlot.Cookbook
{
    /// <summary>How a recipe draws its line.</summary>
    public enum LineLook
    {
        /// <summary>A line.</summary>
        Solid,
        /// <summary>Dashes.</summary>
        Dashed,
        /// <summary>Dots.</summary>
        Dotted,
    }

    /// <summary>
    /// The settings a data binding recipe shows and changes: an object of the application, which knows nothing of
    /// controls and says when a property changes (<see cref="INotifyPropertyChanged"/>).
    /// </summary>
    public class SampleSettings : INotifyPropertyChanged
    {
        private double amplitude = 2;
        private int points = 200;
        private bool showGrid = true;
        private string name = "Signal 1";
        private LineLook look = LineLook.Solid;

        /// <summary>Raised when a property changes.</summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>The height of the curve.</summary>
        public double Amplitude { get { return amplitude; } set { amplitude = value; Changed(nameof(Amplitude)); Changed(nameof(Summary)); } }

        /// <summary>How many points it has.</summary>
        public int Points { get { return points; } set { points = value; Changed(nameof(Points)); Changed(nameof(Summary)); } }

        /// <summary>Whether the grid is shown.</summary>
        public bool ShowGrid { get { return showGrid; } set { showGrid = value; Changed(nameof(ShowGrid)); } }

        /// <summary>Its name.</summary>
        public string Name { get { return name; } set { name = value; Changed(nameof(Name)); Changed(nameof(Summary)); } }

        /// <summary>How the line is drawn.</summary>
        public LineLook Look { get { return look; } set { look = value; Changed(nameof(Look)); } }

        /// <summary>A line that describes the settings (it cannot be written).</summary>
        public string Summary { get { return name + ": " + points + " points, amplitude " + amplitude.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture); } }

        private void Changed(string property)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(property));
        }
    }
}
