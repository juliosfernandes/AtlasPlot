namespace AtlasPlot.Controls
{
    /// <summary>
    /// The base of a control of your own made of other controls, as Avalonia's: derive from it, build the controls in the
    /// constructor and add the properties and events it needs. It holds one element, <see cref="Content"/>, usually a
    /// panel; it is a <see cref="Border"/>, so it can have a background, a border and padding.
    /// </summary>
    public class UserControl : Border
    {
        /// <summary>The element inside (the same as <see cref="Border.Child"/>).</summary>
        public FigureElement Content
        {
            get { return Child; }
            set { Child = value; }
        }
    }
}
