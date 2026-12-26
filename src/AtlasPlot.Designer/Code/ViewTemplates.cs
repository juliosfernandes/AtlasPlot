using System;
using System.Linq;

namespace AtlasPlot.Designer.Code
{
    /// <summary>What a new view can start from: an empty grid or stack, a window with a ribbon, a dialog, a form.</summary>
    public static class ViewTemplates
    {
        /// <summary>The templates, the first by default.</summary>
        public static readonly string[] Names = { "Grid", "Stack", "Window with a ribbon", "Window with a title bar", "Dialog", "Dialog with a title bar", "Form" };

        /// <summary>What each template gives, for a tooltip or a menu.</summary>
        public static string Description(string name)
        {
            switch (name)
            {
                case "Stack": return "A stack panel: controls one under the other";
                case "Window with a ribbon": return "A ribbon at the top, a line of status at the bottom, a grid between";
                case "Window with a title bar": return "AtlasPlot's title bar, a ribbon below it, a line of status at the bottom, a grid between";
                case "Dialog": return "A message, and OK and Cancel at the bottom right";
                case "Dialog with a title bar": return "A title bar with only its close button, a message, and OK and Cancel";
                case "Form": return "Labels and fields in two columns";
                default: return "An empty grid";
            }
        }

        /// <summary>
        /// The designer file of a new view <paramref name="className"/> in <paramref name="ns"/> made from the template
        /// <paramref name="name"/> (null or unknown: the empty grid).
        /// </summary>
        public static string Text(string name, string ns, string className)
        {
            string fields, body;
            switch (name)
            {
                case "Stack":
                    fields = "        private StackPanel root;\n";
                    body = "            this.root = new StackPanel();\n\n"
                         + "            // root\n            this.root.Spacing = 8f;\n            this.root.Margin = new Thickness(12f);\n";
                    break;
                case "Window with a ribbon":
                    fields = Fields("DockPanel root", "Ribbon ribbon", "RibbonTab homeTab", "RibbonGroup fileGroup", "RibbonButton openButton", "RibbonButton saveButton", "TextBlock statusText", "Grid content");
                    body = News("root DockPanel", "ribbon Ribbon", "homeTab RibbonTab", "fileGroup RibbonGroup", "openButton RibbonButton", "saveButton RibbonButton", "statusText TextBlock", "content Grid")
                         + "            // root\n            this.root.Children.Add(this.ribbon);\n            this.root.Children.Add(this.statusText);\n            this.root.Children.Add(this.content);\n\n"
                         + "            // ribbon\n            DockPanel.SetDock(this.ribbon, Dock.Top);\n            this.ribbon.Tabs.Add(this.homeTab);\n\n"
                         + "            // homeTab\n            this.homeTab.Header = \"Home\";\n            this.homeTab.Groups.Add(this.fileGroup);\n\n"
                         + "            // fileGroup\n            this.fileGroup.Header = \"File\";\n            this.fileGroup.Items.Add(this.openButton);\n            this.fileGroup.Items.Add(this.saveButton);\n\n"
                         + "            // openButton\n            this.openButton.Text = \"Open\";\n\n"
                         + "            // saveButton\n            this.saveButton.Text = \"Save\";\n\n"
                         + "            // statusText\n            DockPanel.SetDock(this.statusText, Dock.Bottom);\n            this.statusText.Text = \"Ready\";\n            this.statusText.Margin = new Thickness(8f, 4f, 8f, 4f);\n";
                    break;
                case "Window with a title bar":
                    fields = Fields("DockPanel root", "TitleBar titleBar", "Ribbon ribbon", "RibbonTab homeTab", "RibbonGroup fileGroup", "RibbonButton openButton", "RibbonButton saveButton", "TextBlock statusText", "Grid content");
                    body = News("root DockPanel", "titleBar TitleBar", "ribbon Ribbon", "homeTab RibbonTab", "fileGroup RibbonGroup", "openButton RibbonButton", "saveButton RibbonButton", "statusText TextBlock", "content Grid")
                         + "            // root\n            this.root.Children.Add(this.titleBar);\n            this.root.Children.Add(this.ribbon);\n            this.root.Children.Add(this.statusText);\n            this.root.Children.Add(this.content);\n\n"
                         + "            // titleBar\n            DockPanel.SetDock(this.titleBar, Dock.Top);\n            this.titleBar.Title = \"" + className + "\";\n\n"
                         + "            // ribbon\n            DockPanel.SetDock(this.ribbon, Dock.Top);\n            this.ribbon.Tabs.Add(this.homeTab);\n\n"
                         + "            // homeTab\n            this.homeTab.Header = \"Home\";\n            this.homeTab.Groups.Add(this.fileGroup);\n\n"
                         + "            // fileGroup\n            this.fileGroup.Header = \"File\";\n            this.fileGroup.Items.Add(this.openButton);\n            this.fileGroup.Items.Add(this.saveButton);\n\n"
                         + "            // openButton\n            this.openButton.Text = \"Open\";\n\n"
                         + "            // saveButton\n            this.saveButton.Text = \"Save\";\n\n"
                         + "            // statusText\n            DockPanel.SetDock(this.statusText, Dock.Bottom);\n            this.statusText.Text = \"Ready\";\n            this.statusText.Margin = new Thickness(8f, 4f, 8f, 4f);\n";
                    break;
                case "Dialog with a title bar":
                    fields = Fields("DockPanel root", "TitleBar titleBar", "Grid body", "TextBlock message", "StackPanel buttons", "Button okButton", "Button cancelButton");
                    body = News("root DockPanel", "titleBar TitleBar", "body Grid", "message TextBlock", "buttons StackPanel", "okButton Button", "cancelButton Button")
                         + "            // root\n            this.root.Children.Add(this.titleBar);\n            this.root.Children.Add(this.body);\n\n"
                         + "            // titleBar\n            DockPanel.SetDock(this.titleBar, Dock.Top);\n            this.titleBar.Title = \"" + className + "\";\n            this.titleBar.ShowMinimize = false;\n            this.titleBar.ShowMaximize = false;\n\n"
                         + "            // body\n            this.body.RowDefinitions = new RowDefinitions(\"*,Auto\");\n            this.body.Margin = new Thickness(16f);\n            this.body.RowSpacing = 12f;\n"
                         + "            this.body.Children.Add(this.message);\n            this.body.Children.Add(this.buttons);\n\n"
                         + "            // message\n            this.message.Text = \"Message\";\n\n"
                         + "            // buttons\n            Grid.SetRow(this.buttons, 1);\n            this.buttons.Orientation = Orientation.Horizontal;\n            this.buttons.HorizontalAlignment = HorizontalAlignment.Right;\n            this.buttons.Spacing = 8f;\n"
                         + "            this.buttons.Children.Add(this.okButton);\n            this.buttons.Children.Add(this.cancelButton);\n\n"
                         + "            // okButton\n            this.okButton.Content = \"OK\";\n            this.okButton.Width = 80f;\n\n"
                         + "            // cancelButton\n            this.cancelButton.Content = \"Cancel\";\n            this.cancelButton.Width = 80f;\n";
                    break;
                case "Dialog":
                    fields = Fields("Grid root", "TextBlock message", "StackPanel buttons", "Button okButton", "Button cancelButton");
                    body = News("root Grid", "message TextBlock", "buttons StackPanel", "okButton Button", "cancelButton Button")
                         + "            // root\n            this.root.RowDefinitions = new RowDefinitions(\"*,Auto\");\n            this.root.Margin = new Thickness(16f);\n            this.root.RowSpacing = 12f;\n"
                         + "            this.root.Children.Add(this.message);\n            this.root.Children.Add(this.buttons);\n\n"
                         + "            // message\n            this.message.Text = \"Message\";\n\n"
                         + "            // buttons\n            Grid.SetRow(this.buttons, 1);\n            this.buttons.Orientation = Orientation.Horizontal;\n            this.buttons.HorizontalAlignment = HorizontalAlignment.Right;\n            this.buttons.Spacing = 8f;\n"
                         + "            this.buttons.Children.Add(this.okButton);\n            this.buttons.Children.Add(this.cancelButton);\n\n"
                         + "            // okButton\n            this.okButton.Content = \"OK\";\n            this.okButton.Width = 80f;\n\n"
                         + "            // cancelButton\n            this.cancelButton.Content = \"Cancel\";\n            this.cancelButton.Width = 80f;\n";
                    break;
                case "Form":
                    fields = Fields("Grid root", "TextBlock nameLabel", "TextBox nameBox", "TextBlock emailLabel", "TextBox emailBox", "CheckBox newsCheck");
                    body = News("root Grid", "nameLabel TextBlock", "nameBox TextBox", "emailLabel TextBlock", "emailBox TextBox", "newsCheck CheckBox")
                         + "            // root\n            this.root.RowDefinitions = new RowDefinitions(\"Auto,Auto,Auto,*\");\n            this.root.ColumnDefinitions = new ColumnDefinitions(\"Auto,*\");\n"
                         + "            this.root.Margin = new Thickness(12f);\n            this.root.RowSpacing = 8f;\n            this.root.ColumnSpacing = 8f;\n"
                         + "            this.root.Children.Add(this.nameLabel);\n            this.root.Children.Add(this.nameBox);\n            this.root.Children.Add(this.emailLabel);\n            this.root.Children.Add(this.emailBox);\n            this.root.Children.Add(this.newsCheck);\n\n"
                         + "            // nameLabel\n            this.nameLabel.Text = \"Name\";\n            this.nameLabel.VerticalAlignment = VerticalAlignment.Center;\n\n"
                         + "            // nameBox\n            Grid.SetColumn(this.nameBox, 1);\n\n"
                         + "            // emailLabel\n            Grid.SetRow(this.emailLabel, 1);\n            this.emailLabel.Text = \"Email\";\n            this.emailLabel.VerticalAlignment = VerticalAlignment.Center;\n\n"
                         + "            // emailBox\n            Grid.SetRow(this.emailBox, 1);\n            Grid.SetColumn(this.emailBox, 1);\n\n"
                         + "            // newsCheck\n            Grid.SetRow(this.newsCheck, 2);\n            Grid.SetColumn(this.newsCheck, 1);\n            this.newsCheck.Content = \"Send me news\";\n";
                    break;
                default:
                    return DesignerFile.Write(DesignerFile.New(ns, className));
            }
            string text = "// <auto-generated>\n// Written by AtlasPlot.Designer: changes made here are lost when the designer saves.\n"
                + "// Write the code of " + className + " in " + className + ".cs.\n// DesignSize: 800 x 600\n// </auto-generated>\n"
                + "using AtlasPlot;\nusing AtlasPlot.Controls;\n\nnamespace " + ns + "\n{\n    partial class " + className + "\n    {\n" + fields + "\n"
                + "        private void InitializeComponent()\n        {\n" + body + "\n            // " + className + "\n            this.Content = this.root;\n        }\n    }\n}\n";
            // as the designer writes it
            return DesignerFile.Write(DesignerFile.Read(text.Replace("\n", "\r\n")));
        }

        private static string Fields(params string[] typeAndName)
        {
            return string.Concat(typeAndName.Select(f => "        private " + f + ";\n"));
        }

        private static string News(params string[] nameAndType)
        {
            return string.Concat(nameAndType.Select(f => { string[] p = f.Split(' '); return "            this." + p[0] + " = new " + p[1] + "();\n"; })) + "\n";
        }
    }
}
