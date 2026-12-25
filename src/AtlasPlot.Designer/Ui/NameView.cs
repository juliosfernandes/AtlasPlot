using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>The content of the dialogs that ask a name (of a new view, of a new folder). Its layout is in NameView.Designer.cs.</summary>
    public partial class NameView : UserControl
    {
        /// <summary>An empty name.</summary>
        public NameView()
        {
            InitializeComponent();
        }

        /// <summary>The box of the name.</summary>
        public TextBox NameBox { get { return nameBox; } }
    }
}
