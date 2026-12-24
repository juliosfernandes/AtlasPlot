# Packs the NuGet packages into nuget-output. Windows, after src/AtlasPlot.sln was built in Release.
#   nuget/pack.ps1 -Version 0.1.0-preview.1
param([Parameter(Mandatory = $true)][string]$Version, [string]$Output = "nuget-output")
$ErrorActionPreference = "Stop"
$root = Split-Path $PSScriptRoot -Parent
Push-Location $root
try {
  function Check($what) { if ($LASTEXITCODE -ne 0) { throw "$what failed" } }
  New-Item -ItemType Directory -Force $Output | Out-Null
  $commit = git rev-parse HEAD
  # the netstandard2.0 libraries (AtlasPlot and AtlasPlot.OpenGL are built along)
  dotnet build src/AtlasPlot.Native/AtlasPlot.Native.Standard.csproj -c Release -v:minimal; Check "the netstandard2.0 build"
  foreach ($id in 'AtlasPlot', 'AtlasPlot.OpenGL', 'AtlasPlot.WinForms', 'AtlasPlot.Native') {
    nuget pack "nuget/$id.nuspec" -BasePath . -OutputDirectory $Output -Version $Version -Properties "version=$Version;commit=$commit"; Check "packing $id"
  }
  # SDK-style: their dependencies are the packages above, by their project references
  foreach ($id in 'AtlasPlot.Avalonia', 'AtlasPlot.Blazor') {
    dotnet pack "src/$id" -c Release -o $Output -v:minimal "-p:Version=$Version" "-p:RepositoryCommit=$commit"; Check "packing $id"
  }
  Get-ChildItem $Output/*.nupkg | ForEach-Object { "{0}  {1:N0} KB" -f $_.Name, ($_.Length / 1KB) }
}
finally { Pop-Location }
