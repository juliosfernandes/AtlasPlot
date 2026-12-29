using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AtlasPlot.Designer.Code;

namespace AtlasPlot.Designer.SelfTest
{
    // the controls added to the library: what the designer does with them
    public sealed partial class CodeTests
    {
        // a view of a grid in a file that also uses System.Drawing (a project of Windows Forms), where Image is two types
        private static string DrawingView(string folder, string name)
        {
            ProjectFiles(folder);   // the folder of a project of its own
            string file = Path.Combine(folder, name + ".Designer.cs");
            File.WriteAllText(file, @"using System.Drawing;
using AtlasPlot;
using AtlasPlot.Controls;

namespace Demo
{
    partial class " + name + @"
    {
        private StackPanel root;
        private Button ok;

        private void InitializeComponent()
        {
            this.root = new StackPanel();
            this.ok = new Button();

            // root
            this.root.Children.Add(this.ok);

            // ok
            this.ok.Content = ""OK"";

            // " + name + @"
            this.Content = this.root;
        }
    }
}
");
            return file;
        }

        private void Pictures(string folder)
        {
            string file = DrawingView(folder, "PictureView");
            string svg = Path.Combine(folder, "sun.svg");
            File.WriteAllText(svg, "<svg xmlns='http://www.w3.org/2000/svg' width='32' height='24' viewBox='0 0 32 24'><circle cx='16' cy='12' r='8' fill='orange'/></svg>");
            var s = new DesignSession();
            s.Open(file);
            DesignNode picture = s.Insert(typeof(AtlasPlot.Controls.Image), s.Doc.Root);
            bool drawingLoaded = Type.GetType("System.Drawing.Image, System.Drawing") != null || AppDomain.CurrentDomain.GetAssemblies().Any(a => a.GetType("System.Drawing.Image") != null);
            Check(picture.Field == "image1" && (!drawingLoaded || picture.TypeName == "AtlasPlot.Controls.Image"),
                "an image inserted, its type written so as not to be System.Drawing.Image: " + picture.TypeName + (drawingLoaded ? "" : " (System.Drawing not loaded here)"));
            PropertyDescription source = s.Host.Describe(picture.Field, s.FilePath).Properties.FirstOrDefault(p => p.Name == "Source");
            Check(source != null && source.Kind == PropertyKind.Icon && (source.ValueCode == null || source.ValueCode == "null") && source.FileCode == null,
                "with no picture: Source in the inspector, with the icon picker, and empty (the outline of the page is not its value): " + (source == null ? "none" : source.ValueCode));

            s.SetIcon(picture, "Source", new ProjectImage { FullPath = svg, RelativePath = "sun.svg" });
            s.SetValue(picture, "Stretch", AtlasPlot.Icons.Stretch.Fill);
            string code = picture.Get("Source");
            Check(code != null && code.Contains("sun.svg") && picture.Get("Stretch") != null && picture.Get("Stretch").EndsWith("Stretch.Fill", StringComparison.Ordinal), "its picture and its Stretch set: " + code);
            source = s.Host.Describe(picture.Field, s.FilePath).Properties.First(p => p.Name == "Source");
            Check(source.FileCode == code, "the picture chosen is its Source in the inspector");

            s.Save();
            string saved = File.ReadAllText(file);
            var again = new DesignSession();
            again.Open(file);
            DesignNode read = again.Doc.Find("image1");
            Check(read != null && read.Get("Source") == code && read.Get("Stretch") == picture.Get("Stretch") && DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc),
                "saved and read again, nothing lost");

            string copied = s.Copy(new[] { picture });
            List<DesignNode> pasted = s.Paste(copied, s.Doc.Root);
            Check(pasted.Count == 1 && pasted[0].Field == "image2" && pasted[0].Get("Source") == code && pasted[0].Get("Stretch") == picture.Get("Stretch"), "copied and pasted with its picture and its Stretch");
            s.Undo();
            Check(s.Doc.Find("image2") == null && s.Doc.Find("image1") != null, "the paste undone");
            s.Undo();
            s.Undo();
            Check(s.Doc.Find("image1") != null && s.Doc.Find("image1").Get("Source") == null, "its picture undone");
            s.Undo();
            Check(s.Doc.Find("image1") == null && File.ReadAllText(file) == saved, "the image undone (the file as saved until saved again)");
        }

        private void Wraps(string folder)
        {
            string file = DrawingView(folder, "WrapView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode wrap = s.Insert(typeof(AtlasPlot.Controls.WrapPanel), s.Doc.Root);
            DesignNode a = s.Insert(typeof(AtlasPlot.Controls.Button), wrap), b = s.Insert(typeof(AtlasPlot.Controls.Button), wrap);
            s.SetValue(wrap, "ItemSpacing", 8f);
            s.SetValue(wrap, "Orientation", AtlasPlot.Controls.Orientation.Vertical);
            Check(wrap.Field == "wrapPanel1" && wrap.Slot == "Children" && wrap.Children.Count == 2 && wrap.Get("ItemSpacing") == "8f", "a WrapPanel takes controls: " + wrap.Slot);
            Check(s.Host.Describe(wrap.Field, s.FilePath).Properties.Select(p => p.Name).Intersect(new[] { "Orientation", "ItemWidth", "ItemHeight", "ItemSpacing", "LineSpacing" }).Count() == 5,
                "its properties in the inspector");
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc) && again.Doc.Find("wrapPanel1").Children.Count == 2, "saved and read again with its controls");
            List<DesignNode> pasted = s.Paste(s.Copy(new[] { wrap }), s.Doc.Root);
            Check(pasted.Count == 1 && pasted[0].TypeName == "WrapPanel" && pasted[0].Children.Count == 2 && pasted[0].Get("ItemSpacing") == "8f", "copied and pasted with its controls");
            s.Undo();
            Check(s.Doc.Find("wrapPanel2") == null, "the paste undone");

            DesignNode stack = s.Insert(typeof(AtlasPlot.Controls.StackPanel), s.Doc.Root);
            s.Insert(typeof(AtlasPlot.Controls.Button), stack);
            s.SetValue(stack, "Spacing", 12f);
            s.ChangeType(stack, typeof(AtlasPlot.Controls.WrapPanel));
            Check(stack.TypeName == "WrapPanel" && stack.Get("ItemSpacing") == "12f" && stack.Get("Spacing") == null && stack.Children.Count == 1, "a StackPanel changed to a WrapPanel: its spacing that of the items");
            s.ChangeType(stack, typeof(AtlasPlot.Controls.StackPanel));
            Check(stack.TypeName == "StackPanel" && stack.Get("Spacing") == "12f", "and back");
            s.Undo();
            s.Undo();
            Check(stack.TypeName == "StackPanel" && stack.Get("Spacing") == "12f", "both undone");
            DesignNode put = s.Wrap(new[] { s.Doc.Find("ok") }, typeof(AtlasPlot.Controls.WrapPanel));
            Check(put.TypeName == "WrapPanel" && put.Children.Count == 1 && put.Children[0].Field == "ok", "a control put in a WrapPanel");
            s.Undo();
            Check(s.Doc.Find("ok").Parent == s.Doc.Root, "undone");
        }

        private void Passwords(string folder)
        {
            string file = DrawingView(folder, "PasswordView");
            var s = new DesignSession();
            s.Open(file);
            DesignNode box = s.Insert(typeof(AtlasPlot.Controls.TextBox), s.Doc.Root);
            s.SetValue(box, "PasswordChar", '*');
            Check(box.Get("PasswordChar") == "'*'", "PasswordChar written as a char: " + box.Get("PasswordChar"));
            Check(s.Host.Describe(box.Field, s.FilePath).Properties.Select(p => p.Name).Intersect(new[] { "PasswordChar", "RevealPassword" }).Count() == 2,
                "its properties in the inspector");
            Check(!s.FindProblems().Any(x => x.Text.Contains("password")), "an empty password field is no problem");
            s.SetValue(box, "Text", "hunter2");
            Check(s.FindProblems().Any(x => x.Field == box.Field && x.Text.Contains("password field with a Text")), "a Text on a password field: a problem");
            s.Undo();
            Check(!s.FindProblems().Any(x => x.Text.Contains("password")), "undone, no problem");
            s.Save();
            var again = new DesignSession();
            again.Open(file);
            Check(DesignerFile.Write(again.Doc) == DesignerFile.Write(s.Doc) && again.Doc.Find(box.Field).Get("PasswordChar") == "'*'", "saved and read again");
            List<DesignNode> pasted = s.Paste(s.Copy(new[] { s.Doc.Find(box.Field) }), s.Doc.Root);   // an undo made the nodes again
            Check(pasted.Count == 1 && pasted[0].Get("PasswordChar") == "'*'", "copied and pasted");
            s.Undo();
            Check(s.Doc.Nodes.Count(n => n.TypeName == "TextBox") == 1, "the paste undone");
        }

        // a form with the controls of Windows Forms that became new controls
        private static string NewControlsForm(string controls, string fields, string settings)
        {
            return @"namespace LegacyApp
{
    partial class Form2
    {
        private void InitializeComponent()
        {
" + controls + @"
            this.SuspendLayout();
" + settings + @"
            this.ClientSize = new System.Drawing.Size(400, 300);
            this.Text = ""New"";
            this.ResumeLayout(false);
        }

" + fields + @"
    }
}
";
        }

        private void NewControlsImported()
        {
            string form = NewControlsForm(
                @"            this.logo = new System.Windows.Forms.PictureBox();
            this.photo = new System.Windows.Forms.PictureBox();
            this.thumb = new System.Windows.Forms.PictureBox();
            this.icon = new System.Windows.Forms.PictureBox();
            this.tiles = new System.Windows.Forms.FlowLayoutPanel();
            this.row = new System.Windows.Forms.FlowLayoutPanel();
            this.column = new System.Windows.Forms.FlowLayoutPanel();
            this.first = new System.Windows.Forms.Button();
            this.pin = new System.Windows.Forms.TextBox();
            this.secret = new System.Windows.Forms.TextBox();
            this.plain = new System.Windows.Forms.TextBox();",
                @"        private System.Windows.Forms.PictureBox logo;
        private System.Windows.Forms.PictureBox photo;
        private System.Windows.Forms.PictureBox thumb;
        private System.Windows.Forms.PictureBox icon;
        private System.Windows.Forms.FlowLayoutPanel tiles;
        private System.Windows.Forms.FlowLayoutPanel row;
        private System.Windows.Forms.FlowLayoutPanel column;
        private System.Windows.Forms.Button first;
        private System.Windows.Forms.TextBox pin;
        private System.Windows.Forms.TextBox secret;
        private System.Windows.Forms.TextBox plain;",
                @"            this.logo.Image = ((System.Drawing.Image)(resources.GetObject(""logo.Image"")));
            this.logo.Location = new System.Drawing.Point(10, 10);
            this.logo.Name = ""logo"";
            this.logo.Size = new System.Drawing.Size(100, 50);
            this.logo.SizeMode = System.Windows.Forms.PictureBoxSizeMode.Zoom;
            this.photo.Location = new System.Drawing.Point(10, 70);
            this.photo.Name = ""photo"";
            this.photo.Size = new System.Drawing.Size(100, 50);
            this.photo.SizeMode = System.Windows.Forms.PictureBoxSizeMode.StretchImage;
            this.thumb.Location = new System.Drawing.Point(10, 130);
            this.thumb.Name = ""thumb"";
            this.thumb.Size = new System.Drawing.Size(100, 50);
            this.icon.Location = new System.Drawing.Point(10, 190);
            this.icon.Name = ""icon"";
            this.icon.Size = new System.Drawing.Size(100, 50);
            this.icon.SizeMode = System.Windows.Forms.PictureBoxSizeMode.AutoSize;
            this.Controls.Add(this.logo);
            this.Controls.Add(this.photo);
            this.Controls.Add(this.thumb);
            this.tiles.Controls.Add(this.first);
            this.tiles.Location = new System.Drawing.Point(120, 10);
            this.tiles.Name = ""tiles"";
            this.tiles.Size = new System.Drawing.Size(200, 100);
            this.first.Name = ""first"";
            this.first.Text = ""First"";
            this.row.Location = new System.Drawing.Point(120, 120);
            this.row.Name = ""row"";
            this.row.Size = new System.Drawing.Size(200, 40);
            this.row.WrapContents = false;
            this.column.FlowDirection = System.Windows.Forms.FlowDirection.TopDown;
            this.column.Location = new System.Drawing.Point(120, 170);
            this.column.Name = ""column"";
            this.column.Size = new System.Drawing.Size(200, 100);
            this.Controls.Add(this.icon);
            this.Controls.Add(this.tiles);
            this.Controls.Add(this.row);
            this.Controls.Add(this.column);
            this.pin.Location = new System.Drawing.Point(330, 10);
            this.pin.Name = ""pin"";
            this.pin.PasswordChar = '*';
            this.pin.Text = ""1234"";
            this.secret.Location = new System.Drawing.Point(330, 40);
            this.secret.Name = ""secret"";
            this.secret.UseSystemPasswordChar = true;
            this.plain.Location = new System.Drawing.Point(330, 70);
            this.plain.Name = ""plain"";
            this.plain.Text = ""hello"";
            this.Controls.Add(this.pin);
            this.Controls.Add(this.secret);
            this.Controls.Add(this.plain);");
            WinFormsImportResult r = WinFormsImport.Convert(form, "Demo", "NewView");
            DesignDocument d = r.Document;
            Func<string, DesignNode> f = name => d.Find(name);
            Check(f("logo") != null && f("logo").TypeName == "Image" && f("logo").Get("Stretch") == null && f("logo").Get("Width") == "100f",
                "a PictureBox in Zoom: an Image, Uniform (the default), its size kept");
            Check(f("photo").TypeName == "Image" && f("photo").Get("Stretch") == "AtlasPlot.Icons.Stretch.Fill", "StretchImage: Fill");
            Check(f("thumb").TypeName == "Image" && f("thumb").Get("Stretch") == "AtlasPlot.Icons.Stretch.None", "Normal: None, at its own size");
            Check(f("icon").TypeName == "Image" && f("icon").Get("Stretch") == "AtlasPlot.Icons.Stretch.None" && f("icon").Get("Width") == null, "AutoSize: None, the size of its picture");
            Check(f("tiles").TypeName == "WrapPanel" && f("tiles").Get("Orientation") == null && f("tiles").Children.Count == 1 && f("tiles").Children[0].Field == "first",
                "a FlowLayoutPanel that wraps (by default): a WrapPanel, across, with its controls");
            Check(f("row").TypeName == "StackPanel" && f("row").Get("Orientation") == "Orientation.Horizontal", "one that does not wrap: a StackPanel across");
            Check(f("column").TypeName == "WrapPanel" && f("column").Get("Orientation") == "Orientation.Vertical", "TopDown: a WrapPanel down");
            Check(r.Report.Any(x => x.Contains("logo") && x.Contains("resources")) && !r.Report.Any(x => x.Contains("SizeMode left out") || x.Contains("WrapContents left out")),
                "its picture in the resources reported, SizeMode understood: " + string.Join(" | ", r.Report));
            Check(f("pin").TypeName == "TextBox" && f("pin").Get("PasswordChar") == "'*'" && f("pin").Get("Text") == null, "PasswordChar: a password field, its Text left out");
            Check(f("secret").Get("PasswordChar") == "'\\u25CF'", "UseSystemPasswordChar: a dot: " + f("secret").Get("PasswordChar"));
            Check(f("plain").Get("PasswordChar") == null && f("plain").Get("Text") == "\"hello\"", "a plain TextBox keeps its text");
            Check(r.Report.Any(x => x.Contains("pin") && x.Contains("password")) && !r.Report.Any(x => x.Contains("PasswordChar left out") || x.Contains("UseSystemPasswordChar left out")),
                "the password's Text reported: " + string.Join(" | ", r.Report));
            string text = DesignerFile.Write(d);
            Check(text == DesignerFile.Write(DesignerFile.Read(text)), "a designer file read back the same");
        }
    }
}
