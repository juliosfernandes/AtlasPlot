# Working on AtlasPlot

- Everything in the repository is in English: code, comments, docs, commit messages.
- The libraries must build in Visual Studio 2017 Express: .NET Framework 4.6.1, C# 7.3, old-style projects.
  After adding or removing a `.cs` file, run `python tools/gen_csproj.py`.
- The core project `AtlasPlot` holds figures, axes, 2D (ScottPlot) and 3D plotting and the Skia renderer. It uses no
  System.Drawing and no OpenGL (OpenGL is `AtlasPlot.OpenGL`), and also builds as netstandard2.0
  (`AtlasPlot.Standard.csproj`, with ScottPlot from `libs/ScottPlot/netstandard2.0`).
- `AtlasPlot.Avalonia`, `AtlasPlot.Blazor` and the tests and demos under them are SDK-style (.NET 8) projects outside
  AtlasPlot.sln, built and tested by the CI's linux job. Controls share `FigureHost` (input, menu, players, export).
- Code layout (see docs/architecture.md): shared types at the top of `src/AtlasPlot` (`Primitives/`, `Interfaces/`,
  `Colormaps/`, `Palettes/`, `Expressions/`, `Triangulation/`, `Axes/`, `Layout/`, `Overlays/`, `Controls/`,
  `Interactivity/`, `Animations/`, `Skia/`); everything in a figure derives from `FigureElement`; `Plot3D/` keeps only
  what is specific to the 3D engine. The types every user touches (figure, layout, axes, capabilities, primitives,
  hit tests, `figure.Save…`) are in the `AtlasPlot` namespace; every other folder has its own namespace (see the
  table in docs/architecture.md).
- ScottPlot is used only as the prebuilt binaries in `libs/ScottPlot` (net461, SkiaSharp 2.88.9). Never add its
  sources; rebuild with the `scottplot` workflow.
- **Every new feature comes with a cookbook recipe** showing how to use it (`src/tests/AtlasPlot.Cookbook/Cookbook`,
  rules in CONTRIBUTING.md). A feature is not done until its recipe exists and renders. Extend a
  recipe that is close to it rather than add a similar one.
- A control or panel that Avalonia has too is named as there: type, properties, methods and events; what changes when moving
  is in the table of docs/controls.md.
- Algorithms (triangulation, ticks, coordinates, hit tests) have unit tests in `src/tests/AtlasPlot.Tests` (xunit, .NET 8).
- 3D meshes are built in mesh units (`Axes.ToMesh`) and drawn with `MeshToClip`, so they work on logarithmic axes and far
  from zero.
- Everything draws through the Skia canvas it is given, so SVG export keeps working.
- Never paste code into docs by hand: recipes and `<!-- include: -->` blocks are copied by `tools/make_docs.py`;
  run it after changing a recipe or an included example and commit the pages (the CI fails when they are out of date).
- The figures of the docs are in no commit of main: the CI draws them and replaces the branch `docs-images` on every push to
  main. Never add pictures under `docs/`.
- **main is protected**: no direct or forced push. Work on a branch from an up-to-date `origin/main`, open a pull request
  (`gh api repos/juliosfernandes/AtlasPlot/pulls -f title=… -f head=… -f base=main`), wait for the jobs `windows`, `linux` and
  `avalonia-windows`, then merge it (`gh api -X PUT …/pulls/<n>/merge -f merge_method=merge`). Several sessions
  work here at once: look at the files of the pull request before merging, and never undo a change that is not yours.
- A text the library shows (a menu, a tip) goes through `Localization.Get("…")`, and into `Localization/PortugueseTexts.cs`: a
  unit test looks for those left out.
- No roadmap or plan in the docs: plans live outside the repository.
