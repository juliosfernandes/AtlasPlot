[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · **Rendering & export** · [Architecture](architecture.md)

# Rendering & export

A figure is drawn by a backend:

- **Skia** (in `AtlasPlot`): every axes, to the screen or to PNG, PDF and SVG files. 2D axes are always drawn with Skia.
- **OpenGL** (`AtlasPlot.OpenGL`): 3D axes on the GPU, with 2D axes composited over them as textures.

## Image files

| Format | Call | Kind |
|---|---|---|
| PNG | `figure.SavePng(path, width, height)` | raster |
| JPEG | `figure.SaveJpeg(path, width, height, quality)` | raster |
| SVG | `figure.SaveSvg(path, width, height)`, or `figure.ToSvg(width, height)` for the text | vector |
| PDF | `figure.SavePdf(path, width, height)` | vector |

`figure.GetImage(width, height)` returns the image itself (a SkiaSharp `SKImage`). Raster images are drawn at twice
the size and scaled down, for smooth 3D surfaces. Exporting is always done on the figure; every call takes
`ExportOptions`:

- `Element`: save only one element, such as one axes of a grid, for a paper that needs one panel. The figure is laid
  out at the size given and the file is that element's rectangle.
- `TextAsPaths` (SVG): text written as glyph outlines instead of `<text>`, so the file looks the same on every machine,
  with or without its fonts. PDF files always embed their fonts.
- `Supersampling` (PNG, JPEG): how many times larger the image is drawn before it is scaled down (2 by default).
- `IncludeAllElements`: also draw the elements that are not exported (below), for a picture of the screen.

An element with `IsExported = false` is drawn on screen but left out of every saved file, of the image copied to the
clipboard and of exported videos; the rest of the figure keeps its place, and the elements in a container that is not
exported are left out with it. The animation player bar, tooltips, toasts and open popup menus are not exported by
default. Recipe: [Leave elements out of the file](cookbook/quickstart.md).

SVG export goes through the same Skia drawing code as the screen, through Skia's SVG canvas, so the file matches the
figure: lines, markers and text stay vector shapes, and images inside the figure (heatmaps, textures) are embedded.
It works for every axes, 2D (ScottPlot draws on the same Skia canvas) and 3D (the Plot3D Skia renderer), also when the
screen uses OpenGL.

## Animations and video

An `Animation` (namespace `AtlasPlot.Animations`) is a timeline for the whole figure: the camera of any 3D axes
(`animation.Camera(axes3D)`), the limits of 2D axes (`animation.Limits(axes2D)`), transforms of 3D bodies, any value
(`animation.Value(setter)`) and code per frame (`OnFrame`). A camera keyframe (`CameraPose`) can also aim the camera
at a point, so the camera can follow a moving body. `AnimationPlayer(figure, animation)` plays it: play,
pause, seek, loop, speed. The controls drive it through `FigureHost`: `Tick()` on a timer asks for a redraw while
it plays, and `PrepareFrame()` right before drawing sets the animation to that instant, so the motion stays even
when a frame takes longer than the timer (a host of its own calls `Update()` just before drawing). Things that move
without a player, such as a simulation or a game, go in `figure.FrameUpdates` (or `figure.OnEachFrame(time => ...)`):
`PrepareFrame()` runs them before each frame, and the controls keep drawing while one of them returns true. `PlayerOverlay` is
its control bar, a figure element over all the axes that takes the mouse and the player keys itself.
`player.ExportAsync(path, width, height)` writes the whole figure as an MP4 or a GIF, without the elements that are
not exported: without the bar, or with it drawn playing when `includePlayerBar` is true. GIF frames store only the rectangle that changed.
Recipes: [Animations](cookbook/animations.md).

## Controls

`FigureControl` (in `AtlasPlot.WinForms`) shows a figure in Windows Forms. It draws with OpenGL when the machine has
OpenGL 3.3: each 3D axes on the GPU, into its own multisampled framebuffer, and everything else (2D axes, controls,
player bars, the title) with Skia into layers uploaded as textures; layers and 3D axes are composited in the
figure's z-order, so insets work both ways. Without OpenGL 3.3 it draws everything with Skia, the same drawing as
the image files; `new FigureControl(FigureRendering.Skia)` asks for that directly, and `RendererInfo` and
`LastRenderError` tell what happened. The OpenGL surface is OpenTK's GLControl, a private child: an application
needs no reference to OpenTK, only its DLLs next to the executable.

`FigureInspector` (in `AtlasPlot.Controls`) is a property panel: a tree of the figure's elements, plottables and parts, and
an editor for every public property and field of the selected one: check boxes, lists, numbers, colors, fonts, line
patterns, structs part by part, and the implementations of an interface (colormaps, palettes, tick generators). It is
drawn in a figure with AtlasPlot's own controls, so it is the same in Windows Forms, a native window, Avalonia and
the browser. Dock it in the figure it inspects (`figure.Add(new FigureInspector(figure), new DockPlacement(Dock.Right, 330))`), or
show `FigureInspector.CreateFigure(figure)` in a control of its own; the demos open it with ⚙ Properties. The target is redrawn
after each change, and the values follow what the user or an animation does to it.

### What a frame draws

Frames are drawn on demand: when the input changed something, a player plays, a frame update asks for more, or the
code asks. The controls (`FigureControl`, `FigureForm`, both `FigureView`s) keep the last frame and draw only what changed
since it, with Skia and with OpenGL:

- **everything** after a refresh (`figure.Invalidate()`, the control's own refresh), an animation frame, the end of a
  drag, a new size or any change of the layout (an element added, removed, moved, shown or hidden);
- **the axes whose view moved**, when the user pans, zooms, rotates or autoscales one: that axes, those linked to it and
  the controls that show a view (a view cube, a status bar, an overview). The other axes are not drawn;
- **the regions of the elements that changed**, when only they did: a control whose hover or pressed state changed,
  a status bar following the pointer, a tooltip, the rows of a list. Those elements are drawn again; the others in
  those regions (a dense plot under a button) are played back from a recording of their drawing commands, made the
  first time it was needed and kept until the next frame that draws everything;
- **nothing**, when only a caret blinks: the kept frame is copied and the caret drawn on it.

An element says it changed with `Invalidate()`. The controls of the library call it themselves when only their own
look changes, and every property of an element does when it is set to a new value: `label.Text = "…"` or
`button.IsEnabled = false` shows at the next frame, without a refresh.
An object changed inside (the colors of a style, the items of a list, the data of a plot) is not seen: call the
element's `Invalidate()` after; for a plot, `axes.Invalidate()` draws that axes alone. When a control raises an event of yours, the
whole figure is drawn again, since your code may change anything. A control of your own does the same with
`SetProperty` in its setters and `RaiseChanged` for its events (see the recipe "A control of your own"). `figure.PartialRedraws =
false` draws the whole figure in every frame. So does a gesture when your code listens to `ActionStarting` or
`ActionCompleted`, or replaced the action, since it may change anything.

With OpenGL, a 3D axes that did not change is shown from the texture it was drawn into, and a layer of 2D axes and
controls draws and uploads only the regions that changed. The textures on the GPU are the only copy of those pixels;
in memory there are only the recordings of the drawing commands of the elements that something overlaps, as a dense
plot under a button. A host of your own gets the same with `GlFigureRenderer.Render(host, width, height)`, given a
`FigureHost`; `Render(figure, width, height)` draws everything.

The control sends mouse and keys to the figure's `UserInputProcessor` (`figure.Input`), shows the context menu
(the figure's items, then save image, copy image and, with a player, export animation), and drives every
`PlayerOverlay` of the figure: playback on a timer, export on a background thread with the progress over the frozen
frame, and fullscreen. A click on that progress, Escape or the control's `CancelExport()` stops the export and
deletes the file begun.

`DpiScale` is the screen's pixels per figure pixel: at 1.5 the control, a `RibbonHost`, a `ControlHost` or a
`TitleBarHost` is laid out at 100% and drawn at 150%, sharp, with OpenGL or Skia, and what it opens grows with it.
`DpiScaleMode` says where it comes from:

- `Automatic` (the default): the scale of the screen the control is on. It follows the window to another screen, and the
  setting of Windows while the program runs; `DpiScaleChanged` tells.
- `Manual`: the value given. Setting `DpiScale` changes to it; `DpiScaleMode = DpiScaleMode.Automatic` goes back.

Windows tells the scale only to a program that says it is DPI aware, in its manifest or before its first window
(`SetProcessDpiAwarenessContext`); for the others it stretches the window, blurred, and the scale here is 1. Windows Forms
of .NET Framework 4.6.1 does not resize its forms and native controls when the scale changes: a form does it in `WM_DPICHANGED`, as the example
does. Images and videos saved from the control have its size at 100%.
[`AtlasPlot.Examples.Dpi`](../src/examples/AtlasPlot.Examples.Dpi/Program.cs) is a window with a ribbon, a panel of
controls and axes, with a switch for the automatic scale and a slider for the manual one; the demo has a slider for every
recipe.

`FigureForm` (in the `AtlasPlot.Native` project and namespace) shows a figure in a window made with the Win32 API
alone, without Windows Forms or OpenTK, for .NET Framework and (as netstandard2.0) .NET 8: `NativeApplication.Run(form)` runs the message loop (with `BeginInvoke`, `Invoke`, `DoEvents` and a
synchronization context, so `await` comes back to the window's thread), `NativeForm` is the window (title, size,
state, `Closing`, `Closed`, `Resize`, and `WndProc` to override for any message) and `FigureForm` draws the figure
into it as the control does: with OpenGL 3.3 through a WGL context of its own (no OpenTK), else with Skia
(`FigureRendering`, `RendererInfo`, `FallbackReason`). Input, cursors, the figure's own context menu (save and copy
image through Windows' dialogs and clipboard), animation players, export (on the GPU with OpenGL) and fullscreen work
as in the control. Text fields are edited in Windows' RichEdit control laid over them, in their font and colors:
undo and redo in many steps, selection by word, Ctrl+Backspace, the clipboard as plain text, input methods
(`NativeTextEditing = false` lets the fields edit themselves). Its title bar is a `TitleBar` drawn in the figure
(`form.TitleBar`, styled like the rest), with the window's text and icon, while Windows still resizes, snaps and
minimizes the window; `UseNativeTitleBar()` gives it Windows' own bar instead. The frameless window keeps Windows'
shadow (`Shadow`) and has a 1-pixel border (`BorderColor`): Windows 11 draws it, with rounded corners; on Windows 10
the figure does. When `Figure.Background` is translucent (alpha below 255) and the window has the figure's title
bar, it becomes a layered window: see-through where the figure is, the screen behind it showing through, and the mouse
going through where nothing is drawn (`IsTranslucent`). Meanwhile it draws with Skia, has no shadow, and its text
fields edit themselves, since Windows shows no child window over a layered one. On a scaled screen
(125%, 150%) the program is DPI aware per monitor (`NativeApplication.HighDpi`): the figure is laid out at 100% and
drawn at the screen's resolution (`DpiScale`), following the window from one screen to another; sizes given in code
are at 100%. Touches become the figure's gestures as in the browser (a tap clicks, a long press opens the menu, a
drag rotates or pans, a pinch zooms; a quick swipe keeps the view going, slowing down, here and in the browser), a
pen is the mouse, a high-precision wheel adds up to whole steps, and the mouse's side buttons are the keys
`BrowserBack` and `BrowserForward`. `MaxLayerScale` (2) caps the resolution of what is drawn on the CPU: on a 4K
screen at 250% the Skia layers are drawn at twice the figure's size and stretched, while the 3D axes keep the
screen's full resolution on the GPU. `VSync` shows OpenGL frames at the screen's refresh. While a border is dragged the window paints each size at once
(about 60 times a second at most); `ResizeScale` can draw the CPU's part softer meanwhile, and
`LastFrameMilliseconds` tells what a frame costs. With `AllowFileDrop`,
files dropped from the Explorer raise `FilesDropped` (their paths and the figure pixel they fell on), and Ctrl+V
raises `Pasted` with the clipboard's text, image or files (`NativeDialogs.GetClipboardText`, `GetClipboardImage`
and `GetClipboardFiles` read it at any time). `NativeForm` also has an owner, modal use
(`ShowDialog`, `DialogResult`), centering and an `Icon` drawn from any `IconSource`.
`NativeDialogs` has the file dialogs, message boxes and the clipboard. The WinForms demo opens any recipe this way
with `--native [recipe-slug] [titlebar]`.

`FigureView` (in `AtlasPlot.Avalonia`) does the same in Avalonia 11: with OpenGL in Avalonia's OpenGL control (OpenGL
3.3, or OpenGL ES 3.0 such as ANGLE on Windows), else with Skia inside Avalonia's own drawing. The figure is laid out in
device-independent pixels, as the rest of the window, and drawn at the screen's resolution (what Skia draws for the
OpenGL layers, at most at twice the figure's size). `FallbackReason` tells why OpenGL was given up. It saves and copies images, exports animations
(on the GPU when it draws with OpenGL; `LastExport` says what the last one made), shows itself alone on the
screen (`ToggleFullscreen`), and turns fingers into mouse gestures (`TouchGestures`), as in the browser.

`FigureView` (in `AtlasPlot.Blazor`) is a Blazor component for the browser (WebAssembly). Where the browser has
WebGL2 (desktop and phone browsers today) it draws like the OpenGL controls: each 3D axes on the GPU, with a depth
buffer and multisampling at the full resolution of the screen (`GlFigureRenderer.PixelScale` = the page's
`devicePixelRatio`, 2 to 3 on phones), and everything else with Skia into layers shown as textures (`LayerScale`, at
most 2 there). The OpenGL calls of
`GlFigureRenderer` go to WebGL2 through an `IGlFunctions` (`GL.Use`), written into a command buffer that JavaScript
runs once per frame. Without WebGL2, or if it fails, everything is drawn with Skia on the CPU, as in the image
files; the `Rendering` parameter chooses (`Auto`, `WebGL`, `Skia`), `RendererInfo` says what draws and
`FallbackReason` why WebGL2 was given up. The context menu saves PNG or SVG files (always drawn with Skia), which
the browser downloads. Animations are exported as MP4 by the browser's own video encoder (WebCodecs: H.264, or VP9
where there is no H.264 encoder), or as GIF when it has none or `ExportGif` is set; the frames are drawn with WebGL2
when the view uses it. The browser has one thread, so the export draws a frame at a time, shows its progress and keeps
the page alive; `VideoMaxSize`, `VideoMaxFrameRate`, `GifMaxSize` and `GifMaxFrameRate` cap its size (1280 and 30 for a
video, 640 and 15 for a GIF, encoded in .NET), and `LastExport` says what the last one made. Call
`EmbeddedFonts.UseForScottPlot()` once at startup, since a browser has no fonts for the 2D axes (3D axes always use
the embedded Liberation Sans).

In the browser, publish the app with ahead-of-time compilation (`<RunAOTCompilation>true</RunAOTCompilation>` in the
project, as the demo does): without it .NET runs in an interpreter, several times slower. On the Skia path a 3D
axes sorts its triangles on the CPU every frame, which WebGL2 does not need. The cost of a 3D frame grows with the number of
triangles on screen, and more when several meshes overlap (each pair of overlapping triangles of different meshes
is put in order); a 2D axes costs little. `src/tests/AtlasPlot.Benchmark` times a few recipes frame by frame.

The three controls share `FigureHost` (in `AtlasPlot.Interactivity`): input, context menu items, players, export.
Other hosts can draw a figure in their own OpenGL context with `GlFigureRenderer` (in `AtlasPlot.OpenGL`).
Without a window, render with `figure.SavePng(path, width, height)` ([Getting started](getting-started.md)).
