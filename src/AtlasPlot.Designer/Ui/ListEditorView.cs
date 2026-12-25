using AtlasPlot.Controls;

namespace AtlasPlot.Designer.Ui
{
    /// <summary>
    /// What a <see cref="ListEditor"/> shows: the list, its buttons, and below it the editor of a text or of the size of a row
    /// or column. Its layout is in ListEditorView.Designer.cs, made with the designer.
    /// </summary>
    public partial class ListEditorView : UserControl
    {
        /// <summary>An empty editor.</summary>
        public ListEditorView()
        {
            InitializeComponent();
        }

        /// <summary>The items.</summary>
        public ListBox List { get { return list; } }

        /// <summary>Adds an item after the one selected.</summary>
        public Button AddButton { get { return addButton; } }

        /// <summary>Removes the item selected.</summary>
        public Button RemoveButton { get { return removeButton; } }

        /// <summary>Moves the item selected up.</summary>
        public Button UpButton { get { return upButton; } }

        /// <summary>Moves the item selected down.</summary>
        public Button DownButton { get { return downButton; } }

        /// <summary>The text of the item selected.</summary>
        public TextBox TextBox { get { return textBox; } }

        /// <summary>The size of the row or column selected: its kind and its value.</summary>
        public StackPanel SizeRow { get { return sizeRow; } }

        /// <summary>Auto, pixels or a share (*).</summary>
        public ComboBox SizeKind { get { return sizeKind; } }

        /// <summary>The pixels or the share.</summary>
        public NumericUpDown SizeValue { get { return sizeValue; } }
    }
}
