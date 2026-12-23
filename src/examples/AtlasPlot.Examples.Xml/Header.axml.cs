namespace AtlasPlot.Examples.Xml
{
    /// <summary>The code-behind of Header.axml.</summary>
    public partial class Header
    {
        public Header()
        {
            InitializeComponent();
        }

        /// <summary>The text shown (the field <c>title</c> comes from x:Name in the page).</summary>
        public string Text { get { return title.Text; } }
    }
}
