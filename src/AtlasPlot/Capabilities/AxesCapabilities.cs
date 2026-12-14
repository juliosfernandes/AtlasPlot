using Pixel = ScottPlot.Pixel;
using PixelRect = ScottPlot.PixelRect;

namespace AtlasPlot
{
    // What an axes can do when the user (or code) moves its view. Mouse and keyboard actions look for these
    // interfaces and do nothing on axes that lack them: rotating a 2D axes, for example. All pixels are figure pixels.

    /// <summary>The view can be moved by a pixel distance.</summary>
    public interface IPannable
    {
        /// <summary>Moves the view so that the content follows the mouse by (<paramref name="dx"/>, <paramref name="dy"/>) pixels.</summary>
        void Pan(float dx, float dy);
    }

    /// <summary>The view can be zoomed around a point.</summary>
    public interface IZoomable
    {
        /// <summary>Zooms in (<paramref name="factor"/> &gt; 1) or out (&lt; 1), keeping the content under <paramref name="center"/> fixed.</summary>
        void Zoom(double factor, Pixel center);
    }

    /// <summary>The view can be zoomed to show a rectangle drawn with the mouse.</summary>
    public interface IZoomToRectangle
    {
        /// <summary>Zooms so that the content inside <paramref name="rectangle"/> fills the view.</summary>
        void ZoomTo(PixelRect rectangle);
    }

    /// <summary>The view can be rotated (3D axes).</summary>
    public interface IRotatable
    {
        /// <summary>Rotates the view by the given azimuth and elevation steps, in degrees.</summary>
        void Rotate(double azimuth, double elevation);
    }



    /// <summary>The view can fit its content.</summary>
    public interface IAutoScalable
    {
        /// <summary>Sets the view so that all the content is visible.</summary>
        void AutoScale();
    }

}
