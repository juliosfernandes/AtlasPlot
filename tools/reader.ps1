# Opens a program, finds in its window what a screen reader would (UI Automation, from this process) and checks the names expected.
param([Parameter(Mandatory)][string]$Program, [string[]]$Arguments = @(), [Parameter(Mandatory)][string[]]$Expect)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
$start = @{ FilePath = $Program; PassThru = $true }
if ($Arguments.Count) { $start.ArgumentList = $Arguments }
$p = Start-Process @start
try {
  $own = [System.Windows.Automation.PropertyCondition]::new([System.Windows.Automation.AutomationElement]::ProcessIdProperty, $p.Id)
  $names = @()
  foreach ($try in 1..30) {
    Start-Sleep -Milliseconds 1000
    if ($p.HasExited) { throw "$Program exited with $($p.ExitCode)" }
    $names = @()
    foreach ($window in [System.Windows.Automation.AutomationElement]::RootElement.FindAll('Children', $own)) {
      foreach ($e in $window.FindAll('Descendants', [System.Windows.Automation.Condition]::TrueCondition)) {
        try { $names += [pscustomobject]@{ Kind = $e.Current.LocalizedControlType; Name = $e.Current.Name; Help = $e.Current.HelpText } } catch { }
      }
    }
    $missing = $Expect | Where-Object { $names.Name -notcontains $_ }
    if (-not $missing) { break }
  }
  $names | Format-Table -AutoSize | Out-String -Width 160 | Write-Host
  if ($missing) { throw "a screen reader does not find: $($missing -join ', ')" }
}
finally { if (-not $p.HasExited) { $p.Kill() } }
