using System;
using SkiaSharp;
using Pixel = ScottPlot.Pixel;

namespace AtlasPlot.Native
{
    /// <summary>Files dropped on a <see cref="FigureForm"/> from the Explorer.</summary>
    public sealed class NativeFilesEventArgs : EventArgs
    {
        /// <summary>The files and folders dropped, and where.</summary>
        public NativeFilesEventArgs(string[] paths, Pixel point)
        {
            Paths = paths ?? new string[0];
            Point = point;
        }

        /// <summary>The full paths of the files and folders.</summary>
        public string[] Paths { get; private set; }

        /// <summary>Where they were dropped, in figure pixels (<c>figure.AxesAt(e.Point)</c> tells on which axes).</summary>
        public Pixel Point { get; private set; }
    }

    /// <summary>What the clipboard held when Ctrl+V was pressed in a <see cref="FigureForm"/> (any part may be null).</summary>
    public sealed class NativePasteEventArgs : EventArgs
    {
        /// <summary>The clipboard's contents.</summary>
        public NativePasteEventArgs(string text, SKImage image, string[] files)
        {
            Text = text;
            Image = image;
            Files = files;
        }

        /// <summary>The text, or null.</summary>
        public string Text { get; private set; }

        /// <summary>The image (a screenshot, a picture copied from a program), or null. It is disposed after the event: copy what you keep.</summary>
        public SKImage Image { get; private set; }

        /// <summary>The files copied in the Explorer, or null.</summary>
        public string[] Files { get; private set; }
    }
}
