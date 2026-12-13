# Builds the ScottPlot 5 core for .NET Framework 4.6.1 and for netstandard2.0 and collects the binaries into an output
# folder (net461 managed DLLs at the top, native libraries in x86\ x64\ arm64\, the netstandard2.0 ScottPlot.dll in
# netstandard2.0\ for the SDK-style projects: .NET 8, Avalonia, Blazor).
# Needs the dotnet SDK (8 or later) and git. Used by .github/workflows/scottplot.yml; also runs locally:
#   pwsh tools/scottplot/build.ps1 -ScottPlotTag 5.1.59 -SkiaSharpVersion 2.88.9 -Output libs/ScottPlot
param(
    [string]$ScottPlotTag = "5.1.59",
    [string]$SkiaSharpVersion = "2.88.9",
    [string]$Output = "libs/ScottPlot",
    [string]$WorkDir = "scottplot-build"
)
$ErrorActionPreference = "Stop"
$here = Split-Path -Parent $MyInvocation.MyCommand.Path
New-Item -ItemType Directory -Force $WorkDir | Out-Null
$WorkDir = (Resolve-Path $WorkDir).Path
$src = Join-Path $WorkDir "ScottPlot"

if (-not (Test-Path $src)) {
    git -c advice.detachedHead=false clone -q --depth 1 --branch $ScottPlotTag --filter=blob:none --sparse https://github.com/ScottPlot/ScottPlot.git $src
    if ($LASTEXITCODE) { throw "git clone failed" }
    git -C $src sparse-checkout set src/ScottPlot5/ScottPlot5  # cone mode: root files such as LICENSE come along
    if ($LASTEXITCODE) { throw "sparse checkout failed" }
}
$core = Join-Path $src "src/ScottPlot5/ScottPlot5"
$commit = (git -C $src rev-parse HEAD).Trim()

$bin = Join-Path $WorkDir "bin"
if (Test-Path $bin) { Remove-Item -Recurse -Force $bin }
dotnet build (Join-Path $here "ScottPlot.Net461.csproj") -c Release -o $bin `
    "-p:ScottPlotSrc=$core" "-p:ScottPlotVersion=$($ScottPlotTag.TrimStart('v'))" "-p:SkiaSharpVersion=$SkiaSharpVersion" `
    "-p:BaseIntermediateOutputPath=$WorkDir/obj/" -v:minimal -clp:NoSummary
if ($LASTEXITCODE) { throw "dotnet build failed" }

# the same sources for netstandard2.0 (SDK-style projects get SkiaSharp and its natives from NuGet themselves)
$binStd = Join-Path $WorkDir "bin-netstandard"
if (Test-Path $binStd) { Remove-Item -Recurse -Force $binStd }
dotnet build (Join-Path $here "ScottPlot.Net461.csproj") -c Release -o $binStd "-p:TargetFramework=netstandard2.0" `
    "-p:ScottPlotSrc=$core" "-p:ScottPlotVersion=$($ScottPlotTag.TrimStart('v'))" "-p:SkiaSharpVersion=$SkiaSharpVersion" `
    "-p:BaseIntermediateOutputPath=$WorkDir/obj-netstandard/" -v:minimal -clp:NoSummary
if ($LASTEXITCODE) { throw "dotnet build (netstandard2.0) failed" }

if (Test-Path $Output) { Remove-Item -Recurse -Force $Output }
New-Item -ItemType Directory -Force $Output | Out-Null
# only ScottPlot and its package dependencies; the netstandard facades (netstandard.dll, System.Runtime.dll, ...)
# that the SDK may copy are left out: VS2017 adds them itself to .NET Framework projects that use netstandard libraries
$keep = "ScottPlot", "SkiaSharp", "SkiaSharp.HarfBuzz", "HarfBuzzSharp", "System.Memory", "System.Buffers",
        "System.Numerics.Vectors", "System.Runtime.CompilerServices.Unsafe", "System.ValueTuple"
foreach ($f in Get-ChildItem -Path $bin -File) {
    if ($f.Extension -notin ".dll", ".xml", ".pdb") { continue }
    if ($keep -contains $f.BaseName) { Copy-Item $f.FullName $Output }
    elseif ($f.Extension -eq ".dll") { Write-Host "left out: $($f.Name)" }
}

New-Item -ItemType Directory -Force (Join-Path $Output "netstandard2.0") | Out-Null
foreach ($ext in ".dll", ".xml", ".pdb") { Copy-Item (Join-Path $binStd "ScottPlot$ext") (Join-Path $Output "netstandard2.0") }

# native libraries from the NuGet cache, in the versions the restore resolved
$assets = Get-Content -Raw (Join-Path $WorkDir "obj/project.assets.json") | ConvertFrom-Json
$nuget = $assets.project.restore.packagesPath
function Get-PackageDir([string]$id) {
    $name = $assets.libraries.PSObject.Properties.Name | Where-Object { $_ -like "$id/*" } | Select-Object -First 1
    if (-not $name) { throw "package $id not restored" }
    return Join-Path $nuget ($name.ToLowerInvariant())
}
$skiaNative = Get-PackageDir "SkiaSharp.NativeAssets.Win32"
$hbNative = Get-PackageDir "HarfBuzzSharp.NativeAssets.Win32"
foreach ($arch in "x86", "x64", "arm64") {
    New-Item -ItemType Directory -Force (Join-Path $Output $arch) | Out-Null
    Copy-Item (Join-Path $skiaNative "runtimes/win-$arch/native/libSkiaSharp.dll") (Join-Path $Output $arch)
    Copy-Item (Join-Path $hbNative "runtimes/win-$arch/native/libHarfBuzzSharp.dll") (Join-Path $Output $arch)
}
$hbPackage = Get-Item $hbNative

Copy-Item (Join-Path $src "LICENSE") (Join-Path $Output "LICENSE-ScottPlot.txt")
$managed = Get-ChildItem $Output -Filter *.dll | ForEach-Object { "| {0} | {1} |" -f $_.Name, $_.VersionInfo.FileVersion }
@"
# ScottPlot for .NET Framework 4.6.1 (and netstandard2.0)

Prebuilt binaries of the [ScottPlot](https://github.com/ScottPlot/ScottPlot) 5 core (MIT license, see
LICENSE-ScottPlot.txt), compiled from unchanged upstream sources for .NET Framework 4.6.1, so that projects
built with Visual Studio 2017 (C# 7.3) can reference them. Generated by tools/scottplot/build.ps1 (the scottplot workflow); do not edit.

- ScottPlot: $ScottPlotTag (commit $commit)
- SkiaSharp: $SkiaSharpVersion (HarfBuzzSharp native assets $($hbPackage.Name))

## Using it from a .NET Framework 4.6.1 project

1. Reference every DLL in this folder (Add Reference > Browse).
2. Copy the x86\, x64\ and arm64\ folders to the output folder (or link the files with "Copy if newer").
3. Before the first plot, load ``libSkiaSharp.dll`` and ``libHarfBuzzSharp.dll`` from the folder that matches the
   process (SkiaSharp's netstandard2.0 assembly only looks next to the executable); see
   tools/scottplot/smoke/Program.cs.

Types with ``required`` members (MeasuredText, LegendLayout, RenderDetails, ...) cannot be created from C# 7.3,
and ``init`` properties are read-only there; the rest of the API works as usual.

## netstandard2.0

``netstandard2.0\ScottPlot.dll`` is the same sources built for netstandard2.0, also against SkiaSharp $SkiaSharpVersion, for the
SDK-style projects (the netstandard2.0 core, .NET 8, Avalonia, Blazor). They take SkiaSharp, SkiaSharp.HarfBuzz and the
native libraries from NuGet.

## Files

| File | Version |
|---|---|
$($managed -join "`n")
"@ | Set-Content -Encoding utf8 (Join-Path $Output "README.md")

Write-Host "ScottPlot $ScottPlotTag / SkiaSharp $SkiaSharpVersion -> $Output"
Get-ChildItem $Output -Recurse -File | ForEach-Object { "{0,10}  {1}" -f $_.Length, $_.FullName.Substring((Resolve-Path $Output).Path.Length + 1) }
