using System.Collections.ObjectModel;
using System.ComponentModel;

namespace AtlasPlot.Cookbook
{
    /// <summary>
    /// A run of a simulation, as the recipes of ItemsSource show it: an object of the application, which knows nothing of
    /// lists, says when a property changes (<see cref="INotifyPropertyChanged"/>) and holds the runs made from it.
    /// </summary>
    public class SampleRun : INotifyPropertyChanged
    {
        private string name;
        private int steps;
        private double error;

        /// <summary>A run named <paramref name="name"/>.</summary>
        public SampleRun(string name, int steps, double error)
        {
            this.name = name;
            this.steps = steps;
            this.error = error;
        }

        /// <summary>Raised when a property changes.</summary>
        public event PropertyChangedEventHandler PropertyChanged;

        /// <summary>Its name.</summary>
        public string Name { get { return name; } set { name = value; Changed(nameof(Name)); } }

        /// <summary>How many steps it took.</summary>
        public int Steps { get { return steps; } set { steps = value; Changed(nameof(Steps)); } }

        /// <summary>Its error at the end.</summary>
        public double Error { get { return error; } set { error = value; Changed(nameof(Error)); } }

        /// <summary>The runs started from this one.</summary>
        public ObservableCollection<SampleRun> Children { get; } = new ObservableCollection<SampleRun>();

        private void Changed(string property)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(property));
        }
    }

    /// <summary>A group of runs, of another class: a tree shows both kinds with the same columns.</summary>
    public class SampleStudy
    {
        /// <summary>A study named <paramref name="name"/>.</summary>
        public SampleStudy(string name) { Name = name; }

        /// <summary>Its name.</summary>
        public string Name { get; set; }

        /// <summary>Its runs.</summary>
        public ObservableCollection<SampleRun> Children { get; } = new ObservableCollection<SampleRun>();
    }
}
