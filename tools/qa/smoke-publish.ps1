param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"))
# Teste rápido do app publicado (artifacts\publish, o que o instalador copia): abre com pasta de dados temporária,
# memória -sim e servidor desligado; confere a janela, a versão e o log; fotografa a janela; fecha.
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
if (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) { "PitWall HUD já aberto: feche-o antes"; return }
New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Z31 {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }
"@
[Z31]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$exe = Join-Path $Root "artifacts\publish\PitWallHUD.exe"
if (-not (Test-Path $exe)) { "não existe: $exe (rode build\publish.ps1 antes)"; return }
"arquivo: $exe"
"versão do arquivo: $((Get-Item $exe).VersionInfo.FileVersion) · produto: $((Get-Item $exe).VersionInfo.ProductVersion)"
$data = Join-Path $env:TEMP ("pitwall-smoke-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force $data | Out-Null
[IO.File]::WriteAllText((Join-Path $data "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true }', (New-Object System.Text.UTF8Encoding($false)))
$env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $data; $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
$p = Start-Process $exe -PassThru
Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL
try {
  Start-Sleep -Seconds 8
  $p.Refresh()
  "processo vivo após 8 s: $(-not $p.HasExited)"
  foreach ($w in $AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $p.Id)))) {
    $h = [IntPtr]$w.Current.NativeWindowHandle
    $r = New-Object Z31+RECT; [Z31]::GetWindowRect($h, [ref]$r) | Out-Null
    "janela: [$($w.Current.Name)] $($r.R - $r.L)x$($r.B - $r.T)"
    if ($w.Current.Name -eq "PitWall HUD" -and $r.R - $r.L -gt 200) {
      $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T); $g = [System.Drawing.Graphics]::FromImage($bmp)
      $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $bmp.Save("$S\smoke-publish.png")
    }
  }
  "--- log:"
  Get-ChildItem (Join-Path $data "logs") -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Encoding UTF8 }
}
finally {
  if (-not $p.HasExited) { $p.Kill(); $p.WaitForExit(5000) | Out-Null }
  Start-Sleep -Milliseconds 500
  Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue
}
