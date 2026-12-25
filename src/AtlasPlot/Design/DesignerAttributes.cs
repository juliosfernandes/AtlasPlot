using System;

namespace AtlasPlot.Design
{
    // What a control tells AtlasPlot.Designer about itself, besides the attributes of System.ComponentModel it also reads
    // (Browsable, Category, Description, DisplayName, DefaultValue, ToolboxItem, DesignerSerializationVisibility). They cost
    // nothing at run time: only the designer looks at them.

    /// <summary>The group of the designer's toolbox a control is offered in (by default: its assembly).</summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ToolboxGroupAttribute : Attribute
    {
        /// <summary>A control offered in the group <paramref name="group"/>.</summary>
        public ToolboxGroupAttribute(string group) { Group = group; }

        /// <summary>The name of the group.</summary>
        public string Group { get; private set; }
    }

    /// <summary>
    /// The icon of a control in the designer's toolbox and outline: an SVG or a PNG embedded in the control's assembly, by
    /// its resource name or the end of it ("Icons.badge.svg").
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false)]
    public sealed class ToolboxIconAttribute : Attribute
    {
        /// <summary>The icon embedded as <paramref name="resource"/>.</summary>
        public ToolboxIconAttribute(string resource) { Resource = resource; }

        /// <summary>The name of the resource, or its end.</summary>
        public string Resource { get; private set; }
    }

    /// <summary>
    /// The text property a control dropped in the designer gets its name in (button1), as in Windows Forms, until the user
    /// sets it. Without it the designer picks Content, Text, Header or Label for buttons, toggles and texts.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = true)]
    public sealed class DesignerCaptionAttribute : Attribute
    {
    }

    /// <summary>How the designer's inspector edits a property.</summary>
    public enum DesignerEditorKind
    {
        /// <summary>The editor of its type.</summary>
        Default,
        /// <summary>A text of several lines.</summary>
        MultilineText,
        /// <summary>The path of a file, typed or chosen in a dialog.</summary>
        FilePath,
        /// <summary>C# code, written as it is.</summary>
        Code,
    }

    /// <summary>The editor the designer's inspector uses for a property, when that of its type does not fit.</summary>
    [AttributeUsage(AttributeTargets.Property, Inherited = true)]
    public sealed class DesignerEditorAttribute : Attribute
    {
        /// <summary>A property edited with <paramref name="kind"/>.</summary>
        public DesignerEditorAttribute(DesignerEditorKind kind) { Kind = kind; }

        /// <summary>The editor.</summary>
        public DesignerEditorKind Kind { get; private set; }

        /// <summary>For <see cref="DesignerEditorKind.FilePath"/>: the filter of the dialog ("CSV files|*.csv").</summary>
        public string Filter { get; set; }
    }
}
