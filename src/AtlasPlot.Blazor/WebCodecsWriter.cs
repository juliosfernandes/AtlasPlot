using System;
using System.Runtime.InteropServices;
using AtlasPlot.Animations;
using Microsoft.JSInterop;

namespace AtlasPlot.Blazor
{
    /// <summary>
    /// The encoder of a browser export to MP4: each frame goes to the browser's own video encoder (WebCodecs, in
    /// wwwroot/atlasplot-video.js), which reads the pixels straight from the WebAssembly memory. The encoder is
    /// started and finished (the file downloaded) by <see cref="FigureView"/>, which awaits the browser for both.
    /// </summary>
    internal sealed class WebCodecsWriter : VideoWriter
    {
        private readonly IJSInProcessObjectReference encoder;

        public WebCodecsWriter(IJSInProcessObjectReference encoder, int width, int height, double fps) : base(width, height, fps)
        {
            this.encoder = encoder;
        }

        public override void AddFrame(byte[] rgba)
        {
            GCHandle pin = GCHandle.Alloc(rgba, GCHandleType.Pinned);
            try { encoder.InvokeVoid("add", pin.AddrOfPinnedObject().ToInt32()); }
            finally { pin.Free(); }
        }

        public override void Dispose() { }
    }
}
