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

        /// <summary>The boxes of the values of a row, one per column after the first (filled by the editor).</summary>
        public StackPanel CellsPanel { get { return cellsPanel; } }

        /// <summary>The editor of a column: its widths and its switches.</summary>
        public StackPanel ColumnPanel { get { return columnPanel; } }

        /// <summary>The width of the column selected (0: what is left).</summary>
        public NumericUpDown ColumnWidth { get { return columnWidth; } }

        /// <summary>The narrowest the column selected gets.</summary>
        public NumericUpDown ColumnMinWidth { get { return columnMinWidth; } }

        /// <summary>The texts at the right of the cells.</summary>
        public CheckBox AlignRight { get { return alignRight; } }

        /// <summary>Not edited in a DataGrid.</summary>
        public CheckBox ReadOnly { get { return readOnly; } }

        /// <summary>The user drags its line.</summary>
        public CheckBox Resizable { get { return resizable; } }

        /// <summary>Shown.</summary>
        public CheckBox ColumnVisible { get { return columnVisible; } }
    }
}
