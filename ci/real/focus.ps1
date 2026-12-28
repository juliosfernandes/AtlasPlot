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
# the keys tried after each close, without a click: does what is shown in the designer change? Ctrl+Z (the move made
# before), Alt+Up (moves the control selected), Ctrl+F and two letters (the box that finds a control shows them)
$area = @(300, 130, 1390, 830)
function Hash { ((& $d hash @area) -split " ")[1] }
function TryKeys($name, $keys) {
  $before = Hash
  & $d keys $keys
  Start-Sleep -Milliseconds 900
  $after = Hash
  Look $name
  Write-Host ("  KEY {0}: the designer {1}" -f $name, ($(if ($before -ne $after) { "CHANGED" } else { "did not change" })))
}
function Keys($name) {
  TryKeys "$name-ctrl-z" "d1D t2C u1D"
  TryKeys "$name-alt-up" "d38 tE048 u38"
  TryKeys "$name-ctrl-f" "d1D t21 u1D w300 t2C t2C"
  & $d zoom ("zoom\zq{0:00}-{1}-find.png" -f $script:n, $name) 1320 350 370 30 3
  & $d keys "t0E t0E t01 w300"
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
Keys "picker-chosen"
foreach ($f in Get-ChildItem zoom\zq*.png) { & $d b64 $f.FullName 560 }
foreach ($f in Get-ChildItem zoom\zf*.png) { & $d b64 $f.FullName 760 }
foreach ($f in Get-ChildItem shots\f*.png | Where-Object { $_.Name -match "f5-x|f5-open-again|picker-chosen\.|picker-esc\.|f5-alt-f4\." }) { & $d b64 $f.FullName 1280 }
