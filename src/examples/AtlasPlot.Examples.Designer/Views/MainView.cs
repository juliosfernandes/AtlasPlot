using System;
using AtlasPlot;
using AtlasPlot.Controls;
using AtlasPlot.Examples.Controls;

namespace AtlasPlot.Examples.Designer.Views
{
    public partial class MainView : UserControl
    {
        public MainView()
        {
            InitializeComponent();
        }

        private void startButton_Click(object sender, EventArgs e)
        {
            status.Status = RunStatus.Running;
            status.Text = "Running";
        }

        private void stopButton_Click(object sender, EventArgs e)
        {
            status.Status = RunStatus.Failed;
            status.Text = "Stopped";
        }

        private void runs_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            // the view of the runs drives the view of the settings in it
            ViewItem run = runs.SelectedItem;
            if (run == null) return;
            settingsView.ShowRun(run.Text, 1000 * (runs.Items.IndexOf(run) + 1));
            status.Status = RunStatus.Running;
            status.Text = run.Text + " selected";
        }
    }
}
