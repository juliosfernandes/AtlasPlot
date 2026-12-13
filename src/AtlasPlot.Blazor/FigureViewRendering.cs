namespace AtlasPlot.Blazor
{
    /// <summary>How a <see cref="FigureView"/> draws its figure.</summary>
    public enum FigureViewRendering
    {
        /// <summary>The 3D axes on the GPU with WebGL2 where the browser has it, otherwise Skia.</summary>
        Auto,

        /// <summary>
        /// The 3D axes on the GPU with WebGL2 (depth buffer, multisampling), everything else by Skia into layers shown
        /// as textures; Skia when WebGL2 fails (<see cref="FigureView.FallbackReason"/> says why).
        /// </summary>
        WebGL,

        /// <summary>Everything by Skia on the CPU, as in the exported images.</summary>
        Skia,
    }
}
