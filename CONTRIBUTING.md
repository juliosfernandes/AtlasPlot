# Contributing

## Code

- Everything in the repository is in English: code, comments, docs, commit messages.
- The libraries target .NET Framework 4.6.1 with C# 7.3, so that Visual Studio 2017 (Express included) builds them.
  The core (`AtlasPlot`) holds 2D and 3D plotting and the Skia renderer; it uses no System.Drawing and no OpenGL.
- After adding or removing a `.cs` file, run `python tools/gen_csproj.py` (the old-style projects list every file).
- The Avalonia and Blazor libraries, their demos and the headless tests are SDK-style .NET 8 projects outside
  AtlasPlot.sln (they need the dotnet SDK; the Blazor demo also the `wasm-tools-net8` workload). They pick up their
  files themselves.
- What computes has unit tests: `dotnet test src/tests/AtlasPlot.Tests` (triangulation, ticks, expressions, coordinates, hit
  tests, contours, volumes, logarithmic axes) and what must not break: bad data, code that throws, other threads, bindings of
  controls that went (`RobustnessTests`), what a screen reader is told. A fixed bug or a new algorithm comes with a test. The
  CI prints how much of the code the tests run.
- The public API is written down in `src/tests/AtlasPlot.Tests/PublicApi`: a change to it fails a test until the file changes too.
  When it is meant, run `ATLASPLOT_UPDATE_API=1 dotnet test src/tests/AtlasPlot.Tests` and look at the difference: a line that
  goes breaks the programs that use it. What only the library uses is `internal`.
- What a user of the library notices goes in `CHANGELOG.md`, under "Unreleased".
- Rendering speed: `dotnet run -c Release --project src/tests/AtlasPlot.Benchmark` prints the milliseconds per frame
  of a few recipes while a 3D view turns or an animation plays, per element and per stage of a 3D axes (the CI prints
  it too, and the browser's frame rate in the Blazor smoke test). Check it before and after a change to the renderer.

## What the CI runs

A push to main (and to ci-test) runs everything. A pull request runs what its change needs (`tools/ci_scope.sh`): the jobs
`windows`, `linux` and `avalonia-windows` always run and end, and only their steps are skipped.

| The pull request changes | It runs |
|---|---|
| `src/AtlasPlot.Designer`, `src/AtlasPlot.VSCode`, the designer's example or `ci/` (and docs) | the build, the designer's self-tests and test of use, the extension in VS Code stable, the unit tests (they read the designer's texts too) and the check of the docs |
| only `docs/` or `.md` files | the check of the docs |
| anything else (the library, `tools/`, the workflows), or files it cannot tell | everything |

The extension is tested in VS Code 1.85.0 too on main. The test with a real keyboard and mouse (`ci/real`, a filmed
VS Code on a Windows runner) runs only by hand: the workflow `real-input`.

## Documentation

The goal: a reader learns the API from short, runnable examples, and every picture in the docs comes from the code
next to it.

### Where things go

| Kind | Place | Purpose |
|---|---|---|
| Getting started | `docs/getting-started.md` | the first figure in a few minutes |
| Cookbook recipe | `src/tests/AtlasPlot.Cookbook/Cookbook/*.cs` | one task, one figure, one short code block |
| Guide | `docs/*.md` | one concept explained (figures, axes, layout, ...), linking to recipes |
| Example program | `src/examples/*` | a complete program (a window, a headless renderer, ...) |
| API reference | XML comments | every public type and member |

### Rules

1. **Every feature gets a recipe.** A new plottable, option or interaction is not done until a recipe shows it.
2. **Recipes are short and complete.** The method body is all the reader sees: it must make sense on its own and be
   copy-pasteable. Take data from `SampleData` rather than generating it inline, and simulate the mouse and keyboard with `Simulate`. Aim for under 15 lines.
3. **One idea per recipe.** Its title names the task ("Logarithmic axis"), its description says what the reader learns
   in one or two sentences.
4. **What a recipe shows works.** The recipes run live in the demos: a button, a menu item, a slider or a list in one does what it
   says, or it is disabled or left out. A test (`RecipeActionTests`) finds those that do nothing.
5. **Never paste code into a page by hand.** Recipes are copied by `tools/make_docs.py`; complete programs go in
   `src/examples` and into a page with `<!-- include: path -->` ... `<!-- /include -->`.
6. **Guides explain, recipes show.** A guide links to the recipes for each idea instead of repeating their code.
7. **Every public member has an XML comment** that says what it does and, where useful, its default value and unit. The
   libraries do not build otherwise: a missing comment, a parameter without its `param` tag or a broken `cref` is an
   error. An override or an interface implementation can take its comment from there with `<inheritdoc/>`.
8. **Everything renders to SVG.** A plottable or decoration draws only through the Skia canvas it is given (no
   GPU-only path, no raster shortcuts for shapes), so SVG export keeps working. Mark recipes whose SVG is worth
   linking with `Svg = true`.
9. **Say how it compares to matplotlib** where a reader would look for it: guides end with a matplotlib → AtlasPlot
   table.

### Adding a recipe

1. Add a `public static void Name(Figure figure)` method with `[Recipe("Title", "Description")]` to a class marked
   `[CookbookCategory(order, "slug", "Title", "Description", Section = "...")]` in `src/tests/AtlasPlot.Cookbook/Cookbook`.
   A new class is a new cookbook page, or joins one with `[CookbookPart(order, "slug", "page")]`; one recipe goes on another
   page with `[Recipe("...", "...", Page = "page")]`. Look first for a recipe that a line more would make show it: a
   recipe that only changes a value of another, or shows a step of it, belongs in that one.
2. Run `python tools/gen_csproj.py` if you added a file.
3. Run `python tools/make_docs.py` and commit the pages it writes: the CI fails when they are not what the sources say. The figures are
   not committed. The CI draws them on every push to main and puts them in the branch `docs-images`, one commit it replaces, where
   the pages look for them (a new recipe has its figure there once it is on main). To see the figures of a change: run
   `AtlasPlot.RenderTests.exe render-output`, or take the artifact `docs` of the CI.

## Changes to main

main takes changes by pull request only, once the jobs `windows`, `linux` and `avalonia-windows` have passed.

## Releases

A tag `v<version>` on main (`v0.1.0`, `v0.2.0-preview.1`) publishes the packages to nuget.org: `release.yml` builds them,
draws a figure with each in a new program and pushes them, with nuget.org's trusted publishing instead of a stored key. A
published version cannot be replaced or deleted, only unlisted. Give the section "Unreleased" of `CHANGELOG.md` the version
first. To try the packages without publishing, on Windows after a
Release build of the solution: `nuget/pack.ps1 -Version 0.0.0-test`, then `nuget/test.ps1 -Version 0.0.0-test`.

A tag `designer-v<version>` on main (`designer-v0.2.0`) publishes the extension for VS Code on the Visual Studio
Marketplace: `release-designer.yml` checks that the version is that of `src/AtlasPlot.VSCode/package.json` and has its
section in the extension's `CHANGELOG.md`, builds the `.vsix`, runs its tests in VS Code and publishes that `.vsix` with
the Marketplace's trusted publishing (a policy of the publisher `JulioCesarSantanaFernandes`, the publisher of `package.json`, for this repository and that
workflow file) instead of a
stored token. A version published on the Marketplace cannot be published again: raise the version for the next one.
