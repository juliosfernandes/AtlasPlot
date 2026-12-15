[Home](README.md) · [Getting started](getting-started.md) · [Cookbook](cookbook/README.md) · [Figures](figures.md) · [Axes](axes.md) · [Layout](layout.md) · [Plottables](plottables.md) · [Interaction](interaction.md) · [Controls](controls.md) · **Colors & themes** · [Rendering & export](rendering.md) · [Architecture](architecture.md)

# Colors & themes

Colors, colormaps and palettes are ScottPlot's, in 2D and in 3D: `ScottPlot.Color`, `ScottPlot.Colors`, the
colormaps of `ScottPlot.Colormaps` and the palettes of `ScottPlot.Palettes`. Add `using ScottPlot;` next to
`using AtlasPlot;` to name them.

- **Colors**: `new Color(255, 127, 14)`, `Color.FromHex("#ff7f0e")`, `Colors.Orange`. For transparency use
  `color.WithOpacity(0.4)` (0 to 1) or `color.WithAlpha((byte)100)` (0 to 255); avoid `WithAlpha` with a number
  literal, whose meaning depends on its type and size.
- **Colormaps** map a value to a color (`new Viridis()`, `new Turbo()`, `new Reversed(new Inferno())`,
  `Colormap.FromColors(colors, smooth: false)`). 3D surfaces use Viridis unless their `Colormap` is set.
- **Palettes** give distinct colors to series; 3D plottables take theirs from `plot.Add.Palette`
  (Category10 unless set).
