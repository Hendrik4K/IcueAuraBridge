param([string]$Exe, [string]$A, [string]$Out, [double]$Seconds = 8, [int]$Every = 40)
# Films one setup window with PrintWindow (works without the window being in front). Files: <ms>.png
Add-Type -AssemblyName System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class W {
  [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  public struct RECT { public int L, T, R, B; }
}
"@
New-Item -ItemType Directory -Force $Out | Out-Null
$p = Start-Process -FilePath $Exe -ArgumentList $A -PassThru
$h = [IntPtr]::Zero
while ($h -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 10; $p.Refresh(); $h = $p.MainWindowHandle }
$sw = [Diagnostics.Stopwatch]::StartNew(); $n = 0
while ($sw.Elapsed.TotalSeconds -lt $Seconds -and -not $p.HasExited) {
  $t = $sw.ElapsedMilliseconds
  $r = New-Object W+RECT; [W]::GetWindowRect($h, [ref]$r) | Out-Null
  $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
  $g = [System.Drawing.Graphics]::FromImage($bmp); $dc = $g.GetHdc()
  [W]::PrintWindow($h, $dc, 2) | Out-Null
  $g.ReleaseHdc($dc); $g.Dispose(); $bmp.Save((Join-Path $Out ('{0:D6}.png' -f $t))); $bmp.Dispose(); $n++
  $wait = $Every - ($sw.ElapsedMilliseconds - $t); if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
}
$p.CloseMainWindow() | Out-Null; Start-Sleep -Milliseconds 400; if (-not $p.HasExited) { $p.Kill() }
"$n frames in $Out"
