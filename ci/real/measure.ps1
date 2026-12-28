# The drag timed: the versions installed (names given to ci/real/launch.js install) in turn on the same runner, with or
# without a recording. Each move waits for a still picture; the natural drag: 125 moves a second, 600 pixels and back
param([int]$Rounds = 10, [switch]$Record, [string]$Versions = "v016,v017")
. ci\real\common.ps1
& $d grabtime 668 486 522 360
& $d grabtime 380 690 820 250
for ($i = 1; $i -le $Rounds; $i++) {
  foreach ($v in $Versions.Split(",")) {
    Launch $v
    if ($Record) { $ff = Recorder "rec-$v-$i.mkv" 30 }
    & $d click 1067 812
    Start-Sleep 1
    & $d natural 1067 812 -600 380 690 820 250 auto "data\nat-$v-$i" | ForEach-Object { "  $_" }
    Start-Sleep 1
    $r = & $d drag2 1067 812 827 812 40 668 486 522 360 "data\drag-$v-$i.csv"
    Write-Host ("RESULT $v round $i " + ($r -join " | "))
    if ($Record) { StopRecorder $ff }
  }
}
foreach ($v in $Versions.Split(",")) { Write-Host "---- $v"; python ci\real\analyze.py "data\nat-$v-" }
$py = @"
import glob, csv, statistics as st, math
def pct(v, p):
    v = sorted(v); return v[min(len(v) - 1, max(0, math.ceil(len(v) * p) - 1))]
for v in '$Versions'.split(','):
    runs = []
    for f in sorted(glob.glob('data/drag-%s-*.csv' % v), key=lambda f: int(f.split('-')[-1][:-4])):
        t = [float(r[1]) for r in csv.reader(open(f)) if float(r[1]) >= 0]
        runs.append(t); print('DRAG2 %s %s: median %.0f ms, p95 %.0f ms, %d moves' % (v, f.split('-')[-1][:-4], st.median(t), pct(t, .95), len(t)))
    allt = [x for r in runs for x in r]
    if allt: print('DRAG2 %s ALL: median %.0f ms, p95 %.0f ms, %d moves' % (v, st.median(allt), pct(allt, .95), len(allt)))
"@
$py | Set-Content dragstats.py; python dragstats.py
