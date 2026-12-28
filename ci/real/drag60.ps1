# a film of the natural drag alone, at 60 frames a second if the runner keeps up
param([string]$Name = "main")
. ci\real\common.ps1
Launch $Name
& $d click 1067 812
Start-Sleep 1
$ff = Recorder "drag.mkv" 60
& $d natural 1067 812 -600 380 690 820 250 auto "data\nat-film" | ForEach-Object { "  $_" }
Start-Sleep 1
StopRecorder $ff
ffmpeg -y -loglevel error -i drag.mkv -c copy drag.mp4
$frames = ffprobe -v error -count_frames -select_streams v:0 -show_entries stream=nb_read_frames,r_frame_rate,duration -of csv=p=0 drag.mp4
Write-Host "drag.mp4: $frames (frames read, frame rate, seconds)"
# frames that repeat the one before: what the encoder got late
ffmpeg -i drag.mp4 -vf mpdecimate -loglevel debug -f null - 2>&1 | Select-String "drop_count" | Select-Object -Last 1 | ForEach-Object { Write-Host ("repeated frames: " + $_.Line) }
