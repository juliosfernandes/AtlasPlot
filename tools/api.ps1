# Compares the public API of AtlasPlot.WinForms (net461, built by the solution) with src/tests/AtlasPlot.Tests/PublicApi, as the
# unit tests do for the libraries they can load. -Update writes the file.
param([switch]$Update)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
$tool = Add-Type -Path "$root/src/tests/AtlasPlot.Tests/PublicApi.cs" -PassThru | Where-Object Name -eq 'PublicApi'
$assembly = [System.Reflection.Assembly]::LoadFrom("$root/src/AtlasPlot.WinForms/bin/Release/AtlasPlot.WinForms.dll")
$now = $tool.GetMethod('Of').Invoke($null, @($assembly))
$file = "$root/src/tests/AtlasPlot.Tests/PublicApi/AtlasPlot.WinForms.txt"
if ($Update) { [System.IO.File]::WriteAllText($file, $now); return }
$before = if (Test-Path $file) { [System.IO.File]::ReadAllText($file).Replace("`r`n", "`n") } else { '' }
if ($before -ceq $now) { Write-Host 'the public API is the one written down'; return }
$changes = Compare-Object ($before -split "`n") ($now -split "`n") -CaseSensitive | ForEach-Object { ($_.SideIndicator -eq '<=' ? '- ' : '+ ') + $_.InputObject }
$changes | Write-Host
throw 'The public API of AtlasPlot.WinForms changed. If it is meant, run tools/api.ps1 -Update and say so in CHANGELOG.md.'
