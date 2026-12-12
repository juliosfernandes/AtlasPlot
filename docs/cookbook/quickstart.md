[Home](../README.md) · [Getting started](../getting-started.md) · **[Cookbook](README.md)** · [Figures](../figures.md) · [Axes](../axes.md) · [Layout](../layout.md) · [Plottables](../plottables.md) · [Interaction](../interaction.md) · [Colors & themes](../colors-and-themes.md) · [Rendering & export](../rendering.md) · [Architecture](../architecture.md)

# Quickstart

The smallest figures: what every AtlasPlot program starts with.

Recipes on this page:

- [An empty figure](#quickstart-empty-figure)

Every recipe starts from `var figure = new Figure();` and runs the code below. The figures on this page are rendered from exactly this code.

<a id="quickstart-empty-figure"></a>

## An empty figure

A figure is what a control shows or an image file holds. This one has no axes yet: the next recipes add them.

<img src="../images/cookbook/quickstart-empty-figure.png" alt="An empty figure">

<sub>[PNG](../images/cookbook/quickstart-empty-figure.png) · [SVG](../images/cookbook/quickstart-empty-figure.svg) · source: [`Quickstart.cs`](../../src/tests/AtlasPlot.Cookbook/Cookbook/Quickstart.cs) → `Quickstart.EmptyFigure`</sub>

```cs
figure.Title = "My first figure";
```

---

[Cookbook index](README.md)
