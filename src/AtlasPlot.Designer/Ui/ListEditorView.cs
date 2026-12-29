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

        /// <summary>Adds the columns the data makes (shown when the view has a data type).</summary>
        public Button FromDataButton { get { return fromDataButton; } }

        /// <summary>The type of the column selected (Text, Text column, Check box, List, Number, Date).</summary>
        public ComboBox ColumnType { get { return columnType; } }

        /// <summary>The property each object shows in the column selected.</summary>
        public AutoCompleteBox ColumnBinding { get { return columnBinding; } }

        /// <summary>The options of a check box column.</summary>
        public StackPanel CheckOptions { get { return checkOptions; } }

        /// <summary>The third state of a check box column.</summary>
        public CheckBox ThreeState { get { return threeState; } }

        /// <summary>The options of a list column.</summary>
        public StackPanel ListOptions { get { return listOptions; } }

        /// <summary>The options a list column offers, separated by commas.</summary>
        public TextBox ListItems { get { return listItems; } }

        /// <summary>What each option of a list column shows.</summary>
        public TextBox ListDisplay { get { return listDisplay; } }

        /// <summary>The options of a number column.</summary>
        public StackPanel NumberOptions { get { return numberOptions; } }

        /// <summary>The smallest number (empty: none).</summary>
        public TextBox NumberMinimum { get { return numberMinimum; } }

        /// <summary>The largest number (empty: none).</summary>
        public TextBox NumberMaximum { get { return numberMaximum; } }

        /// <summary>What ↑ and ↓ add.</summary>
        public NumericUpDown NumberIncrement { get { return numberIncrement; } }

        /// <summary>The digits after the point (-1: as the number has).</summary>
        public NumericUpDown NumberDecimals { get { return numberDecimals; } }

        /// <summary>The unit after the number.</summary>
        public TextBox NumberUnit { get { return numberUnit; } }

        /// <summary>The options of a date column.</summary>
        public StackPanel DateOptions { get { return dateOptions; } }

        /// <summary>The hour and minutes too.</summary>
        public CheckBox ShowTime { get { return showTime; } }

        /// <summary>How the dates are written.</summary>
        public TextBox DateFormat { get { return dateFormat; } }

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
