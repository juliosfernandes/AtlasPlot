using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace AtlasPlot.Examples.Designer
{
    public class RunsModel
    {
        public ObservableCollection<Run> Runs { get; } = new ObservableCollection<Run>();
        public Run Chosen { get; set; }
    }

    public enum Method { Euler, RungeKutta, Adaptive }

    public class Run
    {
        public string Name { get; set; }
        public bool Done { get; set; }
        public bool? Reviewed { get; set; }
        public Method Method { get; set; }
        public int Steps { get; set; }
        public double Error { get; set; }
        public DateTime Started { get; set; }
        public List<Run> Children { get; } = new List<Run>();
    }
}
