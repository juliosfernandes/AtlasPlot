using AtlasPlot.Xml;

namespace AtlasPlot.Controls
{
    /// <summary>
    /// The root of a control of your own, as Avalonia's: a page of XML whose root is a UserControl (with x:Class) becomes
    /// a class you create and use as any control, its properties and events in the code-behind. It holds one element,
    /// <see cref="Content"/>, usually a panel; it is a <see cref="Border"/>, so it can have a background, a border and
    /// padding.
    /// </summary>
    public class UserControl : Border
    {
        /// <summary>The element inside (the same as <see cref="Border.Child"/>).</summary>
        [Content]
        public FigureElement Content
        {
            get { return Child; }
            set { Child = value; }
        }
    }
}
