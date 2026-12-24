# Uses the packages of nuget-output as a new program would: restores them from the folder, builds and draws a figure.
#   nuget/test.ps1 -Version 0.1.0-preview.1
param([Parameter(Mandatory = $true)][string]$Version, [string]$Packages = "nuget-output")
$ErrorActionPreference = "Stop"
$source = (Resolve-Path $Packages).Path
$work = Join-Path ([IO.Path]::GetTempPath()) "atlasplot-packages-test"
Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
New-Item -ItemType Directory $work | Out-Null
# packages of their own, so that a version packed again is not taken from the cache
$env:NUGET_PACKAGES = Join-Path $work "cache"
Set-Content "$work/NuGet.config" @"
<configuration><packageSources><clear />
  <add key="local" value="$source" /><add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
</packageSources></configuration>
"@

$draw = @'
        var figure = new AtlasPlot.Figure();
        AtlasPlot.GridSpec grid = figure.Grid(1, 2);
        AtlasPlot.FigureExtensions2D.AddAxes2D(figure, grid[0, 0]).Plot.Add.Signal(ScottPlot.Generate.Sin(100));
        AtlasPlot.FigureExtensions3D.AddAxes3D(figure, grid[0, 1]).Plot.Add.Function((x, y) => x * y, -1, 1, -1, 1);
        AtlasPlot.FigureExport.SavePng(figure, "figure.png", 800, 400);
        System.Console.WriteLine("drawn: " + new System.IO.FileInfo("figure.png").Length + " bytes");
'@

function Test($name, $framework, $ids, $code, $run) {
  Write-Host "== $name ($framework): $($ids -join ', ')"
  $folder = "$work/$name"
  New-Item -ItemType Directory $folder | Out-Null
  $references = ($ids | ForEach-Object { "<PackageReference Include=`"$_`" Version=`"$Version`" />" }) -join "`n    "
  Set-Content "$folder/$name.csproj" @"
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup><OutputType>Exe</OutputType><TargetFramework>$framework</TargetFramework></PropertyGroup>
  <ItemGroup>
    $references
    <PackageReference Include="Microsoft.NETFramework.ReferenceAssemblies" Version="1.0.3" PrivateAssets="all" />
  </ItemGroup>
</Project>
"@
  Set-Content "$folder/Program.cs" "static class Program`n{`n    [System.STAThread]`n    static void Main()`n    {`n$code`n    }`n}"
  dotnet build $folder -c Release -v:minimal
  if ($LASTEXITCODE -ne 0) { throw "$name does not build" }
  if (-not $run) { return }
  Push-Location "$folder/bin/Release/$framework"
  try {
    & "./$name.exe"
    if ($LASTEXITCODE -ne 0 -or -not (Test-Path figure.png)) { throw "$name does not run" }
  }
  finally { Pop-Location }
}

$control = "$draw`n        using (var control = new AtlasPlot.WinForms.FigureControl(AtlasPlot.WinForms.FigureRendering.Skia)) System.Console.WriteLine(control.Figure != null);"
Test 'Net461' 'net461' @('AtlasPlot.WinForms') $control $true
Test 'Net48' 'net48' @('AtlasPlot.WinForms') $control $true
Test 'Net8' 'net8.0' @('AtlasPlot') $draw $true
Test 'Net8Native' 'net8.0' @('AtlasPlot.Native') "$draw`n        System.Console.WriteLine(typeof(AtlasPlot.Native.FigureForm));" $true
Test 'Net8Avalonia' 'net8.0' @('AtlasPlot.Avalonia') "$draw`n        System.Console.WriteLine(typeof(AtlasPlot.Avalonia.FigureView));" $true
Test 'Net8Blazor' 'net8.0' @('AtlasPlot.Blazor') "        System.Console.WriteLine(typeof(AtlasPlot.Blazor.FigureView));" $false
Write-Host "the packages work"
