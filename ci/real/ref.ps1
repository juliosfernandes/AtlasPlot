# the floor of VS Code here: a webview that only moves a red rectangle with the mouse
. ci\real\common.ps1
Launch "ref" "ref"
& $d shot shots\ref-open.png
& $d b64 shots\ref-open.png 960
& $d grabtime 700 450 700 300
for ($i = 1; $i -le 10; $i++) {
  & $d natural 900 600 600 800 500 800 200 255,0,0 "data\nat-ref-$i" | ForEach-Object { "  $_" }
  Start-Sleep 1
  $r = & $d drag2 900 600 1140 600 40 700 450 700 300 "data\drag-ref-$i.csv"
  Write-Host ("RESULT ref round $i " + ($r -join " | "))
}
python ci\real\analyze.py "data\nat-ref-"
python ci\real\stages.py C:\real\ref-timing.log "data\nat-ref-"
