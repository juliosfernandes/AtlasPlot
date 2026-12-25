# Opens a program and asks its windows what a screen reader would, from this process, through Active Accessibility; then checks
# the names expected. In Windows PowerShell: it needs .NET Framework's Accessibility.dll.
param([Parameter(Mandatory = $true)][string]$Program, [string[]]$Arguments = @(), [Parameter(Mandatory = $true)][string[]]$Expect)
$ErrorActionPreference = 'Stop'
Add-Type -ReferencedAssemblies Accessibility -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Accessibility;

public static class Reader
{
    delegate bool Found(IntPtr window, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumWindows(Found found, IntPtr data);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, Found found, IntPtr data);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr window, int id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IAccessible found);

    public class Item { public string Name, Value, Description; public object Role; public int X, Y, Width, Height; }

    public static List<Item> Read(int process)
    {
        var windows = new List<IntPtr>();
        EnumWindows((w, d) =>
        {
            int owner;
            GetWindowThreadProcessId(w, out owner);
            if (owner != process || !IsWindowVisible(w)) return true;
            windows.Add(w);
            EnumChildWindows(w, (c, e) => { windows.Add(c); return true; }, IntPtr.Zero);
            return true;
        }, IntPtr.Zero);
        var items = new List<Item>();
        foreach (IntPtr w in windows)
        {
            Guid iid = typeof(IAccessible).GUID;
            IAccessible a;
            if (AccessibleObjectFromWindow(w, -4, ref iid, out a) != 0 || a == null) continue;
            int count = a.accChildCount;
            for (int i = 0; i <= count; i++)
            {
                IAccessible of = a;
                object child = i;
                try
                {
                    var own = i == 0 ? null : a.get_accChild(i) as IAccessible;
                    if (own != null) { of = own; child = 0; }
                    int x, y, width, height;
                    of.accLocation(out x, out y, out width, out height, child);
                    items.Add(new Item { Name = of.get_accName(child), Value = of.get_accValue(child), Description = of.get_accDescription(child), Role = of.get_accRole(child), X = x, Y = y, Width = width, Height = height });
                }
                catch (Exception e) { if (!(e is COMException || e is NotImplementedException || e is ArgumentException)) throw; }   // it went, or says nothing
            }
        }
        return items;
    }
}
'@
$start = @{ FilePath = $Program; PassThru = $true }
if ($Arguments.Count) { $start.ArgumentList = $Arguments }
$p = Start-Process @start
try {
  foreach ($try in 1..30) {
    Start-Sleep -Milliseconds 1000
    if ($p.HasExited) { throw "$Program exited with $($p.ExitCode)" }
    $items = [Reader]::Read($p.Id)
    $missing = $Expect | Where-Object { @($items | ForEach-Object { $_.Name }) -notcontains $_ }
    if (-not $missing) { break }
  }
  $items | Where-Object Name | Format-Table Role, Name, Value, X, Y, Width, Height, Description -AutoSize | Out-String -Width 220 | Write-Host
  if ($missing) { throw "a screen reader does not find: $($missing -join ', ')" }
}
finally { if (-not $p.HasExited) { $p.Kill() } }
