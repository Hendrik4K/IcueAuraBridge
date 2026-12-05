param([string]$Out, [int]$Seconds = 240)
# Records the setup window from the screen (works for the elevated window too), but only while it is the
# foreground window, so nothing else on the screen ends up in the frames. Files are named <ms>_<pid>.png.
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class R {
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int s);
  public struct RECT { public int L, T, R, B; }
}
"@
[R]::SetProcessDPIAware() | Out-Null
New-Item -ItemType Directory -Force $Out | Out-Null
$setupPids = @{}
$sw = [Diagnostics.Stopwatch]::StartNew(); $n = 0
while ($sw.Elapsed.TotalSeconds -lt $Seconds) {
  $h = [R]::GetForegroundWindow(); $id = 0; [R]::GetWindowThreadProcessId($h, [ref]$id) | Out-Null
  if (-not $setupPids.ContainsKey($id)) { $setupPids[$id] = ((Get-Process -Id $id -ErrorAction SilentlyContinue).Name -eq 'IcueAuraBridge-Setup') }
  if ($setupPids[$id]) {
    $r = New-Object R+RECT
    if ([R]::DwmGetWindowAttribute($h, 9, [ref]$r, 16) -eq 0) {
      $w = $r.R - $r.L; $hh = $r.B - $r.T
      if ($w -gt 200 -and $hh -gt 200) {
        $bmp = New-Object Drawing.Bitmap $w, $hh
        $g = [Drawing.Graphics]::FromImage($bmp); $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $g.Dispose()
        $bmp.Save((Join-Path $Out ("{0:D6}_{1}.png" -f [int]$sw.Elapsed.TotalMilliseconds, $id)), [Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose(); $n++
      }
    }
  }
  Start-Sleep -Milliseconds 100
}
"$n frames"
