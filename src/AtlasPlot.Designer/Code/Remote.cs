using System;
using System.Collections.Generic;

namespace AtlasPlot.Designer.Code
{
    // What crosses between the designer and the AppDomain of the project: plain data, copied, no object of the project.

    /// <summary>What the designer asks the preview for: the designer file as it is now, and how to show it.</summary>
    [Serializable]
    public sealed class PreviewRequest
    {
        /// <summary>The text of the designer file.</summary>
        public string DesignerText;

        /// <summary>The path of the designer file (for the code-behind and the project).</summary>
        public string DesignerPath;

        /// <summary>The size of the page, in pixels of the view.</summary>
        public int Width, Height;

        /// <summary>Pixels of the picture for each pixel of the view.</summary>
        public float Scale = 1;

        /// <summary>The page in the dark theme.</summary>
        public bool Dark;

        /// <summary>The field of the node whose properties to describe ("this" for the view, null for none).</summary>
        public string Selected;

        /// <summary>The fields of the tabs each ribbon shows (the one of <see cref="Selected"/> first; else its first tab).</summary>
        public string[] ShownTabs;

        /// <summary>For <see cref="PreviewWorker.Run"/>: the view has changes not saved (the build cannot have them).</summary>
        public bool Unsaved;
    }

    /// <summary>What <see cref="PreviewWorker.Run"/> did: a window with the view, made from the build or from the file.</summary>
    [Serializable]
    public sealed class RunResult
    {
        /// <summary>True when a window shows the view.</summary>
        public bool Shown;

        /// <summary>True when it is the class of the build, its code-behind running; false: made from the designer file.</summary>
        public bool FromBuild;

        /// <summary>Why the view was made from the designer file, or why no window shows it.</summary>
        public string Message;
    }

    /// <summary>Where a node of the view is and what it is, as the preview made it.</summary>
    [Serializable]
    public sealed class NodeInfo
    {
        /// <summary>What it is, for what may hold it: "Element", "RibbonTab", "RibbonGroup", "RibbonItem", "MenuItem", "TabItem".</summary>
        public string Kind;

        /// <summary>The kind of node it holds (see <see cref="Kind"/>), or null.</summary>
        public string Accepts;

        /// <summary>Its field ("this" for the view).</summary>
        public string Field;

        /// <summary>The full name of its type, and its name.</summary>
        public string TypeFullName, TypeName;

        /// <summary>False when its type is not found (the project not built, a using missing).</summary>
        public bool TypeFound;

        /// <summary>True for a view (a UserControl) of the project.</summary>
        public bool IsProjectView;

        /// <summary>How it holds its children: "Children", "Child", "Content" or null.</summary>
        public string Slot;

        /// <summary>The types (as code) whose values its children can have: "Grid" for Grid.SetRow, "DockPanel".</summary>
        public string[] ChildAttachedOwners = new string[0];

        /// <summary>True when it is drawn on the page.</summary>
        public bool Shown;

        /// <summary>True when Tab goes to it (focusable, a tab stop); its <see cref="TabIndex"/>.</summary>
        public bool TabStop;

        /// <summary>Its turn when Tab moves through the view.</summary>
        public int TabIndex;

        /// <summary>Its rectangle in pixels of the view.</summary>
        public float Left, Top, Right, Bottom;

        /// <summary>For a StackPanel: 0 down, 1 across; -1 for other nodes.</summary>
        public int StackOrientation = -1;

        /// <summary>For a WrapPanel: 0 its lines go down (vertical), 1 across; -1 for anything else.</summary>
        public int WrapOrientation = -1;

        /// <summary>For a child of a WrapPanel: the line the panel put it on, from 0; -1 for anything else.</summary>
        public int WrapLine = -1;

        /// <summary>For a Grid: the start and end of each column and row, in pixels of the view; null for other nodes.</summary>
        public float[] GridColumns, GridRows;

        /// <summary>For a grid, the length each column and row asks for, as written: "Auto", "*", "2*", "120".</summary>
        public string[] GridColumnLengths, GridRowLengths;

        /// <summary>
        /// For a list, a tree or a grid with columns: the left and right of each column's header, in the order of Columns
        /// ([left0, right0, left1, right1...]; NaN for a hidden one), in pixels of the view; null for other nodes.
        /// </summary>
        public float[] ColumnHeaders;

        /// <summary>The top and bottom of the header of <see cref="ColumnHeaders"/>.</summary>
        public float HeaderTop, HeaderBottom;

        /// <summary>What went wrong making it.</summary>
        public string[] Problems = new string[0];
    }

    /// <summary>What an editor of a property is.</summary>
    public enum PropertyKind
    {
        /// <summary>Any other value: edited as C# code.</summary>
        Code,
        /// <summary>true or false.</summary>
        Bool,
        /// <summary>A whole number.</summary>
        Integer,
        /// <summary>A float ("f").</summary>
        Float,
        /// <summary>A double.</summary>
        Double,
        /// <summary>Text.</summary>
        Text,
        /// <summary>A value of an enum.</summary>
        Enum,
        /// <summary>A color.</summary>
        Color,
        /// <summary>A margin or a padding.</summary>
        Thickness,
        /// <summary>The rows of a grid.</summary>
        Rows,
        /// <summary>The columns of a grid.</summary>
        Columns,
        /// <summary>An icon.</summary>
        Icon,
        /// <summary>An address (a link's NavigateUri).</summary>
        Uri,
        /// <summary>The formatted text of a TextBlock (its Inlines).</summary>
        Inlines,
    }

    /// <summary>A property of the node selected, as the inspector shows it.</summary>
    [Serializable]
    public sealed class PropertyDescription
    {
        /// <summary>Its name.</summary>
        public string Name;

        /// <summary>Its editor.</summary>
        public PropertyKind Kind;

        /// <summary>The name of its type, to show.</summary>
        public string TypeName;

        /// <summary>Its value now as code (null when it cannot be written as code).</summary>
        public string ValueCode;

        /// <summary>Its value now as text: a number, a text, the name of an enum value, "#RRGGBB", "1, 2, 3, 4", "Auto,*".</summary>
        public string ValueText;

        /// <summary>Its value on a new object, as code: what the file need not write.</summary>
        public string DefaultCode;

        /// <summary>Its code in the file, or null when the file does not set it.</summary>
        public string FileCode;

        /// <summary>For an enum: its values as code ("Orientation.Horizontal") and their names.</summary>
        public string[] EnumCodes, EnumNames;

        /// <summary>The namespaces its code needs in the usings of the file.</summary>
        public string[] Usings = new string[0];

        /// <summary>True when the file sets it with code the designer would not write that way (a field, a call, a style): edited as code.</summary>
        public bool IsOwnCode;

        /// <summary>Its group in the inspector ([Category], or the designer's own for the controls of AtlasPlot).</summary>
        public string Category;

        /// <summary>What it is ([Description]), shown as a tip.</summary>
        public string Description;

        /// <summary>The name shown ([DisplayName]; null: its name).</summary>
        public string DisplayName;

        /// <summary>The editor asked for ([DesignerEditor]: "MultilineText", "FilePath", "Code"; null: that of its type).</summary>
        public string Editor;

        /// <summary>The filter of the dialog of a file path.</summary>
        public string Filter;

        /// <summary>The pieces of formatted text (<see cref="PropertyKind.Inlines"/>).</summary>
        public InlinePiece[] Pieces;

        /// <summary>True when the formatted text has more than the editor of pieces edits (a size, a background…).</summary>
        public bool PiecesBeyondEditor;
    }

    /// <summary>An event of the node selected.</summary>
    [Serializable]
    public sealed class EventDescription
    {
        /// <summary>Its name.</summary>
        public string Name;

        /// <summary>The parameters of a handler, written for the code-behind: "object sender, EventArgs e".</summary>
        public string HandlerParameters;

        /// <summary>The namespaces those parameters need in the code-behind.</summary>
        public string[] Usings = new string[0];

        /// <summary>What it is ([Description]), shown as a tip.</summary>
        public string Description;
    }

    /// <summary>A value the panel of the node selected keeps for it (Grid.Row, DockPanel.Dock).</summary>
    [Serializable]
    public sealed class AttachedDescription
    {
        /// <summary>The panel type as code ("Grid"), and the name ("Row").</summary>
        public string Owner, Name;

        /// <summary>Integer or Enum.</summary>
        public PropertyKind Kind;

        /// <summary>Its value now as text, and its default as code.</summary>
        public string ValueText, DefaultCode;

        /// <summary>For an enum: its values as code and their names.</summary>
        public string[] EnumCodes, EnumNames;
    }

    /// <summary>A control the toolbox offers.</summary>
    [Serializable]
    public sealed class ToolboxEntry
    {
        /// <summary>Its full name, and its name.</summary>
        public string FullName, Name;

        /// <summary>Its group: Layout, Controls, Plots or the name of its assembly.</summary>
        public string Group;

        /// <summary>Its type as the designer file writes it, and the namespace that needs (or null).</summary>
        public string TypeCode, Namespace;

        /// <summary>How it holds children (null: none).</summary>
        public string Slot;

        /// <summary>The property showing its name until it is set ("Content", "Text"), or null.</summary>
        public string Caption;

        /// <summary>True for a view (a UserControl) of the project.</summary>
        public bool IsProjectView;

        /// <summary>What it is, for what may hold it: "Element", "RibbonTab", "RibbonGroup", "RibbonItem", "MenuItem", "TabItem".</summary>
        public string Kind = "Element";

        /// <summary>Its own icon ([ToolboxIcon]): the bytes of the SVG or PNG.</summary>
        public byte[] IconBytes;

        /// <summary>The name of the resource of <see cref="IconBytes"/>.</summary>
        public string IconName;

        /// <summary>What it is ([Description] of the class), shown as a tip.</summary>
        public string Description;

        /// <summary>The full name of the type of axes its constructor takes (a ViewCube: AtlasPlot.Axes3D); null: none.</summary>
        public string LinkedTo;

        /// <summary>
        /// For a group of controls saved in the toolbox by the user: the designer code copied (as Ctrl+C makes it), pasted
        /// where the entry is put. Null for a control.
        /// </summary>
        public string Snippet;

        /// <inheritdoc/>
        public override string ToString() { return Name; }
    }

    /// <summary>What the preview made: the picture of the page, where each node is, and the node selected described.</summary>
    /// <summary>A library the project refers to, as the preview found it.</summary>
    [Serializable]
    public sealed class ReferenceStatus
    {
        /// <summary>Its name.</summary>
        public string Name;

        /// <summary>The DLL, or null.</summary>
        public string Path;

        /// <summary>What happened to it: "loaded", "the designer's own", "not built"...</summary>
        public string Status;

        /// <summary>How many controls of it the toolbox offers.</summary>
        public int Controls;
    }

    /// <summary>The items of the node selected, when it is a list the designer edits (ListBox, ComboBox, SegmentedControl, RadioGroup).</summary>
    [Serializable]
    public sealed class ItemsDescription
    {
        /// <summary>"Strings" (a List of string: ComboBox...), "ViewItems" (rows: ListBox) or "Tree" (rows holding rows: TreeView).</summary>
        public string Kind;

        /// <summary>The texts of the items, as the control has them now.</summary>
        public string[] Texts = new string[0];

        /// <summary>The class of a row, as written in the file (ListBoxItem).</summary>
        public string ItemTypeCode;

        /// <summary>For rows: the values of each, in the columns after the first (<see cref="ViewItem.Values"/>).</summary>
        public string[][] Values = new string[0][];

        /// <summary>For a list of two columns or more: the header of each; else null.</summary>
        public string[] Headers;

        /// <summary>For a tree: how deep each of <see cref="Texts"/> is (0: a row of the tree itself), the rows in the order they are shown.</summary>
        public int[] Depths;
    }

    [Serializable]
    public sealed class PreviewResult
    {
        /// <summary>The picture: BGRA pixels, premultiplied, row by row.</summary>
        public byte[] Pixels;

        /// <summary>Its size in pixels.</summary>
        public int PixelWidth, PixelHeight;

        /// <summary>The scale it was made at.</summary>
        public float Scale = 1;

        /// <summary>Every node ("this" first).</summary>
        public NodeInfo[] Nodes = new NodeInfo[0];

        /// <summary>The properties, events and panel values of the node selected.</summary>
        public PropertyDescription[] Properties = new PropertyDescription[0];

        /// <summary>The events of the node selected.</summary>
        public EventDescription[] Events = new EventDescription[0];

        /// <summary>The values its panel keeps for the node selected.</summary>
        public AttachedDescription[] Attached = new AttachedDescription[0];

        /// <summary>What went wrong with the whole preview, or null.</summary>
        public string Error;

        /// <summary>The build of the project loaded (its file), or null.</summary>
        public string Build;

        /// <summary>A problem loading the build, or null.</summary>
        public string BuildProblem;

        /// <summary>The designer files of the views of the project drawn in the page (nested ones too).</summary>
        public string[] ViewFiles = new string[0];

        /// <summary>The items of the node described, or null when it has none the designer edits.</summary>
        public ItemsDescription Items;

        /// <summary>The libraries the project refers to, and what the preview did with each.</summary>
        public ReferenceStatus[] References = new ReferenceStatus[0];

        /// <summary>The node of a field, or null.</summary>
        public NodeInfo Node(string field)
        {
            foreach (NodeInfo n in Nodes) if (n.Field == field) return n;
            return null;
        }
    }
}
