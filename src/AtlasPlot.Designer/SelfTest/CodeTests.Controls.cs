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
            this.icon = new System.Windows.Forms.PictureBox();",
                @"        private System.Windows.Forms.PictureBox logo;
        private System.Windows.Forms.PictureBox photo;
        private System.Windows.Forms.PictureBox thumb;
        private System.Windows.Forms.PictureBox icon;",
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
            this.Controls.Add(this.icon);");
            WinFormsImportResult r = WinFormsImport.Convert(form, "Demo", "NewView");
            DesignDocument d = r.Document;
            Func<string, DesignNode> f = name => d.Find(name);
            Check(f("logo") != null && f("logo").TypeName == "Image" && f("logo").Get("Stretch") == null && f("logo").Get("Width") == "100f",
                "a PictureBox in Zoom: an Image, Uniform (the default), its size kept");
            Check(f("photo").TypeName == "Image" && f("photo").Get("Stretch") == "AtlasPlot.Icons.Stretch.Fill", "StretchImage: Fill");
            Check(f("thumb").TypeName == "Image" && f("thumb").Get("Stretch") == "AtlasPlot.Icons.Stretch.None", "Normal: None, at its own size");
            Check(f("icon").TypeName == "Image" && f("icon").Get("Stretch") == "AtlasPlot.Icons.Stretch.None" && f("icon").Get("Width") == null, "AutoSize: None, the size of its picture");
            Check(r.Report.Any(x => x.Contains("logo") && x.Contains("resources")) && !r.Report.Any(x => x.Contains("SizeMode left out")),
                "its picture in the resources reported, SizeMode understood: " + string.Join(" | ", r.Report));
            string text = DesignerFile.Write(d);
            Check(text == DesignerFile.Write(DesignerFile.Read(text)), "a designer file read back the same");
        }
    }
}
