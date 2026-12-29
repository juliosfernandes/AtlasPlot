using AtlasPlot.Automation;
using AtlasPlot.Controls;
using AtlasPlot.Icons;
using SkiaSharp;
using Xunit;
using Image = AtlasPlot.Controls.Image;

namespace AtlasPlot.Tests
{
    /// <summary>The size an Image wants, where its picture goes in its room, and a picture that is missing or broken.</summary>
    public class ImageTests
    {
        // an SVG of 40 × 20
        private static IconSource Wide() { return IconSource.FromSvg("<svg xmlns='http://www.w3.org/2000/svg' width='40' height='20'><rect width='40' height='20'/></svg>"); }

        private static Image Laid(Image image, float width = 400, float height = 300)
        {
            var panel = new StackPanel();
            panel.Children.Add(image);
            var figure = new Figure { Content = panel };
            figure.Layout(width, height);
            return image;
        }

        [Fact]
        public void With_no_size_it_wants_its_pictures()
        {
            var image = new Image(Wide());
            Assert.Equal(40, image.DesiredSize.Width, 1);
            Assert.Equal(20, image.DesiredSize.Height, 1);
            Assert.Equal(20, image.WantedSize().Height, 1);
        }

        [Fact]
        public void Given_a_width_its_height_keeps_the_proportions_and_back()
        {
            Assert.Equal(60, new Image(Wide()) { Width = 120 }.WantedSize().Height, 1);
            Assert.Equal(160, new Image(Wide()) { Height = 80 }.WantedSize().Width, 1);
            Assert.Equal(55, new Image(Wide()) { Width = 120, Height = 55 }.WantedSize().Height, 1);   // both given: as given
            Assert.Equal(60, new Image(Wide()) { Width = 120, Stretch = Stretch.Fill }.WantedSize().Height, 1);   // Fill too, as Avalonia's
            ScottPlot.PixelSize held = new Image(Wide()) { MaxWidth = 20 }.WantedSize();   // a limit on one side: both by the same factor
            Assert.Equal(20, held.Width, 1);
            Assert.Equal(10, held.Height, 1);
            Assert.Equal(0, new Image(IconSource.FromStream(new System.IO.MemoryStream(new byte[] { 1, 2, 3 }))).WantedSize().Height, 1);   // not a picture: no room
            Image laid = Laid(new Image(Wide()) { Width = 120 });
            Assert.Equal(60, laid.LastRect.Height, 1);   // in a stack, the height it wants
        }

        [Fact]
        public void Where_its_picture_goes_by_stretch_and_direction()
        {
            var room = new ScottPlot.PixelRect(0, 100, 100, 0);
            ScottPlot.PixelRect r = new Image(Wide()).PictureRect(room);
            Assert.Equal(100, r.Width, 1); Assert.Equal(50, r.Height, 1); Assert.Equal(25, r.Top, 1);
            r = new Image(Wide()) { Stretch = Stretch.Fill }.PictureRect(room);
            Assert.Equal(100, r.Width, 1); Assert.Equal(100, r.Height, 1);
            r = new Image(Wide()) { Stretch = Stretch.UniformToFill }.PictureRect(room);
            Assert.Equal(200, r.Width, 1); Assert.Equal(100, r.Height, 1); Assert.Equal(-50, r.Left, 1);
            r = new Image(Wide()) { Stretch = Stretch.None }.PictureRect(room);
            Assert.Equal(40, r.Width, 1); Assert.Equal(20, r.Height, 1); Assert.Equal(30, r.Left, 1);
            r = new Image(Wide()) { StretchDirection = StretchDirection.DownOnly }.PictureRect(room);   // would grow: stays
            Assert.Equal(40, r.Width, 1);
            r = new Image(Wide()) { StretchDirection = StretchDirection.UpOnly }.PictureRect(new ScottPlot.PixelRect(0, 20, 20, 0));   // would shrink: stays
            Assert.Equal(40, r.Width, 1);
            r = new Image(Wide()) { StretchDirection = StretchDirection.DownOnly }.PictureRect(new ScottPlot.PixelRect(0, 20, 20, 0));
            Assert.Equal(20, r.Width, 1); Assert.Equal(10, r.Height, 1);
        }

        [Fact]
        public void Its_stretch_is_its_own_and_leaves_the_source_as_it_is()
        {
            IconSource icon = Wide();
            icon.Stretch = Stretch.None;
            var image = new Image(icon) { Stretch = Stretch.Fill };
            Assert.Equal(100, image.PictureRect(new ScottPlot.PixelRect(0, 100, 100, 0)).Height, 1);
            Assert.Equal(Stretch.None, icon.Stretch);
        }

        [Fact]
        public void No_picture_or_a_broken_one_takes_no_room_and_draws_nothing()
        {
            var empty = new Image();
            Assert.Equal(0, empty.DesiredSize.Width, 1);
            Assert.Equal(0, Laid(empty).LastRect.Height, 1);
            var broken = new Image(new Broken()) { Width = 50 };
            Assert.Equal(0, broken.DesiredSize.Height, 1);
            using (var surface = SKSurface.Create(new SKImageInfo(100, 100)))
            {
                empty.Render(surface.Canvas, new ScottPlot.PixelRect(0, 100, 100, 0), null);
                broken.Render(surface.Canvas, new ScottPlot.PixelRect(0, 100, 100, 0), null);
            }
        }

        private sealed class Broken : IconSource
        {
            public override float AspectRatio { get { throw new System.IO.InvalidDataException("not a picture"); } }
            public override SKSize NaturalSize { get { throw new System.IO.InvalidDataException("not a picture"); } }
            protected override void DrawFitted(SKCanvas canvas, SKRect rect, ScottPlot.Color color) { throw new System.IO.InvalidDataException("not a picture"); }
        }

        [Fact]
        public void A_screen_reader_hears_a_picture_named_by_its_tooltip()
        {
            var image = new Image(Wide()) { ToolTip = "The logo" };
            var peer = new AutomationPeer(image);
            Assert.Equal(AutomationControlType.Image, peer.GetAutomationControlType());
            Assert.Equal("The logo", peer.GetName());
            AutomationProperties.SetName(image, "Company logo");
            Assert.Equal("Company logo", peer.GetName());
        }
    }
}
