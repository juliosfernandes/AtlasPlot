# shared by the tests with a real keyboard and mouse
$ErrorActionPreference = "Continue"
$d = (Resolve-Path .\drive.exe).Path
New-Item -ItemType Directory -Force shots, zoom, data | Out-Null
function Launch($name, $ref) {
  for ($try = 1; $try -le 2; $try++) {
    Get-Process Code, AtlasPlot.Designer -ErrorAction SilentlyContinue | Stop-Process -Force
    Start-Sleep 2
    node ci\real\launch.js start $name $ref | Out-Null
    if ($ref -eq "ref") { Start-Sleep 30; break }
    # the designer open in its tab: its log says so (VS Code may open the file as text when it starts badly)
    $opened = $false
    for ($s = 0; $s -lt 60 -and -not $opened; $s += 2) {
      Start-Sleep 2
      $log = Get-ChildItem "C:\real\$name\user\logs" -Recurse -Filter "*AtlasPlot*" -ErrorAction SilentlyContinue | Select-Object -First 1
      if ($log -and (Select-String -Path $log.FullName -Pattern "shows opened" -Quiet)) { $opened = $true }
    }
    if ($opened) { Start-Sleep 5; break }
    Write-Host "LAUNCH the designer did not open (try $try)"
  }
  & $d front | Out-Null
  & $d keys "d1D t30 u1D w800"   # the side bar closed (Ctrl+B): the window as the coordinates were read
  & $d place 232 90 1456 908 | Out-Null
  Start-Sleep 3
}
function Recorder($file, $fps) {
  $ff = New-Object System.Diagnostics.Process
  $ff.StartInfo.FileName = "ffmpeg"
  $ff.StartInfo.Arguments = "-y -loglevel error -f gdigrab -framerate $fps -draw_mouse 1 -i desktop -c:v libx264 -preset ultrafast -crf 26 -pix_fmt yuv420p $file"
  $ff.StartInfo.UseShellExecute = $false
  $ff.StartInfo.RedirectStandardInput = $true
  $ff.Start() | Out-Null
  Start-Sleep 2
  return $ff
}
function StopRecorder($ff) { $ff.StandardInput.Write("q"); $ff.StandardInput.Close(); $ff.WaitForExit(30000) | Out-Null }
