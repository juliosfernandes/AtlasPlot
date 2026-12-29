using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace AtlasPlot.Examples.Designer
{
    public class RunsModel
    {
        public ObservableCollection<Run> Runs { get; } = new ObservableCollection<Run>();
        public Run Chosen { get; set; }
    }

    public class Run
    {
        public string Name { get; set; }
        public int Steps { get; set; }
        public double Error { get; set; }
        public List<Run> Children { get; } = new List<Run>();
    }
}
