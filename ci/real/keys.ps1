# The extension in VS Code with a real keyboard and mouse (SendInput, scan codes, the ABNT2 layout), filmed: text with
# dead keys and AltGr, shortcuts, the dialogs in front, Ctrl+C/X/V/D/Z in a field and on the page, a drag, the caret
. ci\real\common.ps1
Launch "main"
$n = 0
function Step($name) { $script:n++; $t = (Get-Date).ToString("HH:mm:ss.fff"); Write-Host ("STEP {0:00} {1} at {2}" -f $script:n, $name, $t); & $d shot ("shots\{0:00}-{1}.png" -f $script:n, $name) }
function Zoom($name, $x, $y, $w, $h) { & $d zoom ("zoom\z{0:00}-{1}.png" -f $script:n, $name) $x $y $w $h 4 }
function Fg { & $d fg | Select-String "foreground" | ForEach-Object { Write-Host ("  " + $_.Line) } }


# the troubleshooting log of VS Code's keyboard shortcuts on (prepared through the palette, before the test)
& $d keys "d1D d2A t19 u2A u1D w700"
& $d type "toggle keyboard shortcuts troubleshooting"
& $d keys "w900 t1C w1500"
& $d keys "d1D t24 u1D w800"   # the panel of the output it opened closed again (Ctrl+J): the designer at its full height
& $d layout 00010416
& $d chars "1E,27,28,1A,07,16,12,10,25"

# the film: 30 frames a second, the whole screen, the pointer drawn
$ff = New-Object System.Diagnostics.Process
$ff.StartInfo.FileName = "ffmpeg"
$ff.StartInfo.Arguments = "-y -loglevel error -f gdigrab -framerate 30 -draw_mouse 1 -i desktop -c:v libx264 -preset ultrafast -crf 26 -pix_fmt yuv420p film.mkv"   # 30 frames a second, the pointer drawn
$ff.StartInfo.UseShellExecute = $false
$ff.StartInfo.RedirectStandardInput = $true
$ff.Start() | Out-Null
Start-Sleep 2

# field: the search box of the toolbox
$fx = 420; $fy = 376
$box = @(305, 358, 236, 36)

# 7 (start) the caret in a field left alone 5 s
& $d click $fx $fy
Start-Sleep 1
Step "field-clicked"; Zoom "field-clicked" @box
& $d blink 310 360 60 32 5.5
Step "field-after-5s"; Zoom "field-after-5s" @box

# 1 accents with dead keys, and AltGr: "ação é ü /"
& $d keys "t1E t27 t28 t1E t18 t39 t1A t12 t39 d2A t07 u2A t16 t39 dE038 t10 uE038 w400"
Step "accents"; Zoom "accents" @box
# while typing: the caret on; then left alone: blinking again
$bl = Start-Process $d -ArgumentList "blink 310 360 236 32 4" -NoNewWindow -PassThru -RedirectStandardOutput blink-typing.txt
Start-Sleep -Milliseconds 300
& $d keys "t1E w250 t1E w250 t1E w250 t1E w250 t1E w250 t0E w250 t0E w250 t0E w250 t0E w250 t0E"
$bl.WaitForExit(); Write-Host ("  while typing then alone: " + (Get-Content blink-typing.txt))

# 2 left Ctrl+Alt+K in the same field
& $d keys "d1D d38 t25 u38 u1D w500"
Step "ctrl-alt-k"; Zoom "ctrl-alt-k" @box

# 7 (end) out of the field and back: a click on the empty part of the page, on a control of the page, in the outline
& $d click 1236 720
Start-Sleep 1
Step "field-left-empty"; Zoom "field-left-empty" @box
& $d blink 310 360 236 32 1.5
& $d click 1141 812
Start-Sleep 1
Step "field-left-control"; Zoom "field-left-control" @box
& $d blink 310 360 236 32 1.5
& $d click 520 376
Start-Sleep 1
Step "field-back"; Zoom "field-back" @box
& $d blink 310 360 236 32 2.5

# 5 in the field: Ctrl+C, X, V, D, Z
foreach ($k in @(@("C", "2E"), @("X", "2D"), @("V", "2F"), @("D", "20"), @("Z", "2C"))) {
  & $d keys ("d1D t" + $k[1] + " u1D w600")
  Step ("field-ctrl-" + $k[0]); Zoom ("field-ctrl-" + $k[0]) @box
}
& $d keys "d1D t1E u1D t0E w300"

# 5 on the page: Cancel selected, then Ctrl+C, V, D, X, Z
& $d click 1141 812
Start-Sleep 1
Step "page-cancel-selected"
foreach ($k in @(@("C", "2E"), @("V", "2F"), @("D", "20"), @("X", "2D"), @("Z", "2C"))) {
  & $d keys ("d1D t" + $k[1] + " u1D w900")
  Step ("page-ctrl-" + $k[0])
}

# 3 Alt+Up with a control selected on the page, then the Alt let go
& $d click 1067 812
Start-Sleep 1
& $d keys "d38 tE048 u38 w700"
Step "alt-up"; Fg
& $d keys "t01 w400"

# 4 the file picker (Open of the ribbon) and the window of F5
& $d click 388 234
Start-Sleep 3
Step "open-dialog"; Fg
& $d keys "t01 w800"
& $d windows | Select-String "Open a view" | ForEach-Object { Write-Host ("  after Esc: " + $_.Line) }
& $d windows | Select-String "Open" | ForEach-Object { Write-Host ("  " + $_.Line) }
& $d close "Open a view"
& $d click 1141 812
Start-Sleep 1
& $d keys "t3F"
Start-Sleep 8
Step "f5-window"; Fg
& $d windows | Select-String -NotMatch "Program Manager" | ForEach-Object { Write-Host ("  " + $_.Line) }
& $d all AtlasPlot.Designer | ForEach-Object { Write-Host ("  designer " + $_) }
& $d click 1141 812
& $d keys "d2A t3F u2A w1500"
& $d windows | Select-String "AtlasPlot.Designer" | ForEach-Object { Write-Host ("  after Shift+F5: " + $_.Line) }

# 6 drag the Save button on the page: from the move to the frame drawn
& $d drag 1067 812 820 812 40 668 486 522 360
Step "after-drag"
& $d keys "d1D t2C u1D w800"

Start-Sleep 1
$ff.StandardInput.Write("q"); $ff.StandardInput.Close()
$ff.WaitForExit(30000) | Out-Null
ffmpeg -y -loglevel error -i film.mkv -c copy data\film.mp4
Get-Item data\film.mp4 | ForEach-Object { "film: {0:N1} MB" -f ($_.Length / 1MB) }

# what VS Code did with the keys, and the extension's log
$logs = Get-ChildItem C:\real\main\user\logs -Directory | Sort-Object Name | Select-Object -Last 1
Get-ChildItem $logs.FullName -Recurse -Filter "renderer.log" | ForEach-Object { Get-Content $_.FullName | Select-String "KeybindingService|Invoking command|\[KeybindingDispatcher\]|keybinding" | Select-Object -Last 300 | ForEach-Object { "VSCODE " + $_.Line } }
Get-ChildItem $logs.FullName -Recurse -Filter "*AtlasPlot*" | ForEach-Object { Get-Content $_.FullName | ForEach-Object { "EXT " + $_ } }


