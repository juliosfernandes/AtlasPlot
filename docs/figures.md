[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · **Figures** · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Figures

A `Figure` is what a control displays or an image file holds. Everything in it is a `FigureElement`: axes, overlays
(such as the rectangle of a mouse drag) and controls (such as a `Button`). Every element has a `Placement`, a
`ZIndex` and a visibility, and can take the mouse (`IInputElement`). The figure owns:

- its **axes**, any number of them, each with a rectangle in the figure and a z-order ([Layout](layout.md));
- the **theme** shared by every axes ([Colors & themes](colors-and-themes.md));
- **input**: mouse and keyboard go to the topmost axes under the cursor that can respond ([Interaction](interaction.md));
- **commands**: autoscale, reset view, save image (PNG, SVG), copy, context menu.

```cs
var figure = new Figure();
figure.Title = "Results";
Axes2D left = figure.AddAxes2D(figure.Grid(1, 2)[0, 0]);
Axes2D right = figure.AddAxes2D(figure.Grid(1, 2)[0, 1]);
```

- `figure.Add(element, placement)` adds any element (`figure.Elements` lists them all, `figure.Axes` the axes); `Remove` takes one out (with the insets that sit in it).
- `figure.Layout(width, height)` returns every visible axes with its pixel rectangle, back to front;
  `figure.AxesAt(pixel)` finds the topmost axes under a point in that layout.
- `Title`, `Background` and `Padding` style the figure itself.

Recipes: [Quickstart](cookbook/quickstart.md), [Layout](cookbook/layout.md).

## When something fails

A plottable or an element that throws while it is drawn does not take the figure with it: the rest is drawn, with a note in its
place, and `figure.RenderFailed` tells which one and why, once for each error. Without a handler the error goes to
`System.Diagnostics.Trace`, and saving the figure throws it, so that no file is saved with something missing unnoticed
([recipe](cookbook/2d-plots.md#2d-plots-render-failed)).

## Threads

Another thread may add and remove elements (`figure.Add`, `Remove`, the `Children` of a panel) and plottables
(`axes.Add`, `axes.Plot.Add` in 3D) while the figure is drawn: a frame shows the figure before or after the change. What
changes the inside of something shown (the data of a plottable, the items of a list, ScottPlot's own `axes.Plot.Add` in 2D) is done
on the thread that draws, or inside `lock (axes.Plot.Sync)` for what is in an axes. Properties and bindings
belong to the thread of the user interface.

There is no 2D control and 3D control: a figure with one 2D axes is a 2D plot, one with a 3D axes is a 3D plot, and a
figure can mix them.

| matplotlib | AtlasPlot |
|---|---|
| `Figure` | `Figure` |
| `fig.add_subplot(...)`, `plt.subplots(2, 2)` | creating axes in a figure ([Layout](layout.md)) |
| `fig.savefig("a.png")`, `fig.savefig("a.svg")` | `figure.SavePng`, `figure.SaveSvg`, `figure.SavePdf` ([Rendering & export](rendering.md)) |
