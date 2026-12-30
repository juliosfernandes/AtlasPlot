# The icon of AtlasPlot

A drafting compass, open as an A, over a map and a window. Each size is drawn for itself: a small one is not the large one
scaled down.

| File | For |
|---|---|
| `atlasplot-icon.svg` | 96 px and more |
| `atlasplot-icon-small.svg` | 48 to 64 px |
| `atlasplot-icon-32.svg` | 24 to 40 px |
| `atlasplot-icon-16.svg` | 16 to 20 px |
| `atlasplot.ico` | Windows and the browser: 16, 20, 24, 32, 40, 48, 64, 128 and 256 px |
| `png/` | the same drawings as images, from 16 to 1024 px |

The designer and the Windows Forms demo take `atlasplot.ico` from here (`tools/gen_csproj.py`), and the Blazor demo its
favicon (its `.csproj`). The NuGet packages show `png/atlasplot-icon-128.png`,
and the extension for VS Code has a copy of the image of 256 px (`src/AtlasPlot.VSCode/media/icon.png`): it takes only files of
its own folder.
