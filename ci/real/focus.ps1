# where the keyboard goes after a window of the designer closes
param([string]$Name = "main")
. ci\real\common.ps1
Launch $Name
$status = @(930, 932, 760, 26)   # the status bar of the designer
$n = 0
function Look($name) {
  $script:n++
  & $d shot ("shots\f{0:00}-{1}.png" -f $script:n, $name)
  & $d zoom ("zoom\zf{0:00}-{1}.png" -f $script:n, $name) @status 2
  $fg = (& $d fg | Select-String "foreground").Line
  Write-Host ("LOOK {0:00} {1}: {2}" -f $script:n, $name, $fg)
}
# the keys tried after each close, without a click: Ctrl+Z undoes the move made before it, Alt+Up moves the control again
function Keys($name) {
  & $d keys "d1D t2C u1D w900"; Look "$name-ctrl-z"
  & $d keys "d38 tE048 u38 w900"; Look "$name-alt-up"
  & $d keys "t0F w900"; Look "$name-tab"
}
function Edit { & $d click 1141 812; Start-Sleep 1; & $d keys "d38 tE048 u38 w900" }

Edit; Look "edited"
# 1 the file picker closed with Esc
& $d click 388 234; Start-Sleep 3; Look "picker-open"
& $d keys "t01 w1500"; Look "picker-esc"
Keys "picker-esc"
# 2 the window of F5 closed with Alt+F4
Edit
& $d keys "t3F"; Start-Sleep 7; Look "f5-open"
& $d keys "d38 t3E u38 w1500"; Look "f5-alt-f4"
Keys "f5-alt-f4"
# 3 the window of F5 closed by its X
Edit
& $d keys "t3F"; Start-Sleep 7; Look "f5-open-again"
$r = ((& $d rect "SettingsView (") -split " ")
Write-Host ("  run window " + ($r -join " "))
if ($r[1] -ne "0" -or $r[3] -ne "0") { & $d slowclick ([int]$r[3] - 22) ([int]$r[2] + 16); Start-Sleep 2 }
Look "f5-x"
Keys "f5-x"
# 4 the file picker: a file chosen (MainView.Designer.cs, its path pasted into the name)
Set-Clipboard -Value "C:\real\$Name\Example\Views\MainView.Designer.cs"
& $d click 388 234; Start-Sleep 3; Look "picker-open-again"
& $d keys "d1D t2F u1D w500 t1C"; Start-Sleep 8; Look "picker-chosen"
& $d keys "t0F w900"; Look "picker-chosen-tab"
& $d keys "d38 tE048 u38 w900"; Look "picker-chosen-alt-up"
& $d keys "d1D t2C u1D w900"; Look "picker-chosen-ctrl-z"
foreach ($f in Get-ChildItem zoom\zf*.png) { & $d b64 $f.FullName 760 }
foreach ($f in Get-ChildItem shots\f*.png | Where-Object { $_.Name -match "f5-x|f5-open-again|picker-chosen\.|picker-esc\.|f5-alt-f4\." }) { & $d b64 $f.FullName 1280 }
