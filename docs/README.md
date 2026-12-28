**Home** · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · [Designer](designer.md) · [Designer code](writing-designer-code.md) · [Colors & themes](colors-and-themes.md) · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# AtlasPlot documentation 

AtlasPlot draws scientific figures with any number of axes (2D, 3D, polar and more) in one control or image. Its
structure follows matplotlib: a **Figure** holds **Axes**, and each axes holds **plottables**.

> AtlasPlot is in its early stages: pages marked *planned* describe the API being built.

## Where to start

| You want to | Read |
|---|---|
| draw your first figure in a few minutes | [Getting started](getting-started.md) |
| find how to do one specific thing, with a picture and its code | [Cookbook](cookbook/README.md) |
| understand a concept (figures, axes, layout, plottables, interaction, colors) | the guides below |
| see complete programs (WinForms, headless) | [`src/examples`](../src/examples) |
| look up a type or member | IntelliSense: every public member has XML documentation |

## Guides

- [Figures](figures.md): what a figure is and what it owns.
- [Axes](axes.md): coordinate systems (Cartesian 2D, polar, 3D, ...), scales, limits and cameras.
- [Layout](layout.md): grids of subplots, insets and overlays, z-order, linked axes.
- [Plottables](plottables.md): what can be drawn in which axes, and their shared capabilities.
- [Interaction](interaction.md): mouse and keyboard, and how to intercept or change any action.
- [Controls](controls.md): buttons, toggles, sliders, menus, lists, panels, dialogs and the other controls drawn in a
  figure, what they share, and their names in other libraries.
- [Designer](designer.md): AtlasPlot.Designer.exe, to lay out a view of controls with the mouse; it writes the code.
- [Writing code the designer can open](writing-designer-code.md): the rules for views written by hand or by an AI agent.
- [Colors & themes](colors-and-themes.md): colormaps, palettes and themes shared by 2D and 3D.
- [Rendering & export](rendering.md): controls, image files, the Skia and OpenGL backends.
- [Architecture](architecture.md): projects, dependencies and how a frame is drawn.
