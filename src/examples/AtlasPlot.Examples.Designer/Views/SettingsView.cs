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
