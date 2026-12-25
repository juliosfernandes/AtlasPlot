using System;
using AtlasPlot;
using AtlasPlot.Controls;

namespace AtlasPlot.Examples.Designer.Views
{
    public partial class SettingsView : UserControl
    {
        public SettingsView()
        {
            InitializeComponent();
        }

        /// <summary>Shows the settings of a run (called by the view it is in).</summary>
        public void ShowRun(string name, int steps)
        {
            nameBox.Text = name;
            stepsBox.Value = steps;
            saveButton.Content = "Save";
        }

        private void saveButton_Click(object sender, ItemPointerEventArgs e)
        {
            saveButton.Content = "Saved " + (nameBox.Text.Length > 0 ? nameBox.Text : "the run");
        }

        private void cancelButton_Click(object sender, ItemPointerEventArgs e)
        {
            nameBox.Text = "";
            stepsBox.Value = 1000;
        }
    }
}
