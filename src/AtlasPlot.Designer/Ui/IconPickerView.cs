using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// What the picker of icons shows: where the icons come from (the project or the Visual Studio Image Library), a search
    /// and the icons found. Its layout is in IconPickerView.Designer.cs, made with the designer.
    /// </summary>
    public partial class IconPickerView : UserControl
    {
        /// <summary>An empty picker.</summary>
        public IconPickerView()
        {
            InitializeComponent();
        }

        /// <summary>Project or Visual Studio library.</summary>
        public SegmentedControl Source { get { return source; } }

        /// <summary>The search.</summary>
        public TextBox Filter { get { return filter; } }

        /// <summary>The icons found.</summary>
        public ListBox List { get { return list; } }
    }
}
