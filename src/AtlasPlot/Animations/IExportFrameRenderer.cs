using System;
using SkiaSharp;

namespace AtlasPlot.Animations
{
    /// <summary>
    /// Draws the frames of a video export: the figure as it is now, read into the encoder's buffer. Skia draws them by
    /// default; a control with a GPU gives its own (<see cref="Interactivity.FigureHost.ExportRenderer"/>), created and
    /// used on the export's drawing thread.
    /// </summary>
    internal interface IExportFrameRenderer : IDisposable
    {
        /// <summary>A short name for benchmarks and messages ("Skia", "OpenGL").</summary>
        string Name { get; }

        /// <summary>Draws the figure and reads the frame into <paramref name="pixels"/> (first row at the top, opaque, <paramref name="format"/>).</summary>
        void Render(byte[] pixels, SKColorType format);
    }
}
