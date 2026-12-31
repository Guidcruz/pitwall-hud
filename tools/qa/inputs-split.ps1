param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Config = "Debug")
# Inputs separado (docs/04 §4) no modo edição, sem o jogo: com "Separados", o Inputs inteiro some e aparecem as três
# partes (gráfico, pedais, volante), lado a lado onde o Inputs estava; arrastar uma salva só a posição dela no perfil.
# Depois volta para "Juntos": o Inputs inteiro volta. Pasta de dados temporária, servidor desligado. Usa o mouse e o
# teclado de verdade: não mexa neles.
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere): numa versão antiga, a migração
# mudaria os padrões de fábrica (a v4 liga a conta do Combustível).
$profileSchema = 5
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
if (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) { "PitWall HUD já aberto: feche-o antes"; return }
# Compila o app no -Config antes de abrir (L.37, decisão 1 da auditoria de 2026-11-27): um build velho testa outra coisa.
"compilando o app ($Config)..."
foreach ($project in @("src\PitWall.App\PitWall.App.csproj")) {
  $build = & dotnet build (Join-Path $Root $project) -c $Config --nologo -v q 2>&1
  if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou: abortado"; "RESULTADO: FALHOU (build)"; return }
}
New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Z43 {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
 [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }
"@
[Z43]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
function Key([byte]$vk, [bool]$down) { [Z43]::keybd_event($vk, 0, $(if ($down) { 0 } else { 2 }), [UIntPtr]::Zero) }
function Hotkey([byte[]]$mods, [byte]$vk) { foreach ($m in $mods) { Key $m $true }; Key $vk $true; Start-Sleep -Milliseconds 60; Key $vk $false; foreach ($m in $mods) { Key $m $false } }
function Win($procId, [string]$name) { $AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $procId))) | Where-Object { $_.Current.Name -eq $name } | Select-Object -First 1 }
function Rect($el) { $r = New-Object Z43+RECT; [Z43]::GetWindowRect([IntPtr]$el.Current.NativeWindowHandle, [ref]$r) | Out-Null; $r }
function Shown($procId, [string]$name) { $w = Win $procId $name; $w -and [Z43]::IsWindowVisible([IntPtr]$w.Current.NativeWindowHandle) }

$d = Join-Path $env:TEMP ("pitwall-split-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force (Join-Path $d "profiles") | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $d "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true, "startup": { "startMinimized": true, "closeToTray": false } }', $utf8)
function Profile([bool]$separate) {
  $sep = if ($separate) { "true" } else { "false" }
  [IO.File]::WriteAllText((Join-Path $d "profiles\Padrão.json"), "{ ""schemaVersion"": $profileSchema, ""name"": ""Padrão"", ""overlays"": { ""inputs"": { ""enabled"": true, ""showIn"": ""Practice, Qualify, Race"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": null } }, ""inputs"": { ""separate"": $sep } }", $utf8)
}
function Start-App() {
  $env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $d; $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
  $p = Start-Process (Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe") -ArgumentList "--autostart" -PassThru
  Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL
  Start-Sleep -Seconds 5
  $p
}
$ok = $true
$app = $null
try {
  Profile $true
  $app = Start-App
  Hotkey @(0x11, 0x10) 0x45  # Ctrl+Shift+E
  Start-Sleep -Seconds 2
  $whole = Shown $app.Id "inputs"
  $parts = @("inputs.trace", "inputs.pedals", "inputs.wheel") | ForEach-Object { [pscustomobject]@{ Id = $_; Shown = (Shown $app.Id $_) } }
  "Separados: Inputs inteiro visível: $whole (esperado False) · partes: $(($parts | ForEach-Object { "$($_.Id)=$($_.Shown)" }) -join ' ')"
  if ($whole -or ($parts | Where-Object { -not $_.Shown })) { $ok = $false }
  $rects = @("inputs.trace", "inputs.pedals", "inputs.wheel") | ForEach-Object { $r = Rect (Win $app.Id $_); "$_ em ($($r.L),$($r.T)) $($r.R - $r.L)x$($r.B - $r.T)" }
  $rects | ForEach-Object { "  $_" }
  $all = @("inputs.trace", "inputs.pedals", "inputs.wheel") | ForEach-Object { Rect (Win $app.Id $_) }
  $minL = [int]::MaxValue; $minT = [int]::MaxValue; $maxR = [int]::MinValue; $maxB = [int]::MinValue
  foreach ($r in $all) { $minL = [Math]::Min($minL, $r.L); $minT = [Math]::Min($minT, $r.T); $maxR = [Math]::Max($maxR, $r.R); $maxB = [Math]::Max($maxB, $r.B) }
  $bmp = New-Object System.Drawing.Bitmap ($maxR - $minL + 40), ($maxB - $minT + 40); $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($minL - 20, $minT - 20, 0, 0, $bmp.Size); $bmp.Save("$S\inputs-separado.png"); $g.Dispose(); $bmp.Dispose()
  "foto: $S\inputs-separado.png"

  # Arrasta só os pedais 300 px para cima.
  $pedals = Win $app.Id "inputs.pedals"; $rp = Rect $pedals
  $gx = $rp.L + [int](($rp.R - $rp.L) / 2); $gy = $rp.T + 70
  [Z43]::SetCursorPos($gx, $gy) | Out-Null; Start-Sleep -Milliseconds 200
  [Z43]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 150
  for ($i = 1; $i -le 15; $i++) { [Z43]::SetCursorPos($gx, $gy - 20 * $i) | Out-Null; Start-Sleep -Milliseconds 30 }
  [Z43]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 400
  $rp2 = Rect $pedals
  "pedais: y de $($rp.T) para $($rp2.T) (esperado ~300 px acima): $(($rp.T - $rp2.T) -gt 250)"
  if (($rp.T - $rp2.T) -le 250) { $ok = $false }
  Hotkey @(0x11, 0x10) 0x45  # sai e salva
  Start-Sleep -Seconds 2
  $prof = Get-Content (Join-Path $d "profiles\Padrão.json") -Raw | ConvertFrom-Json
  $saved = @("inputs.trace", "inputs.pedals", "inputs.wheel") | ForEach-Object { "$_=" + $(if ($prof.overlays.$_.placement) { "rel=({0:0.000},{1:0.000})" -f $prof.overlays.$_.placement.relX, $prof.overlays.$_.placement.relY } else { "sem posição" }) }
  "perfil salvo: $($saved -join ' ')"
  if (-not $prof.overlays."inputs.pedals".placement) { $ok = $false }
  $app.Kill(); $app.WaitForExit(5000) | Out-Null

  # Juntos de novo: o Inputs inteiro volta e as partes somem.
  $json = (Get-Content (Join-Path $d "profiles\Padrão.json") -Raw) -replace '"separate":\s*true', '"separate": false'
  [IO.File]::WriteAllText((Join-Path $d "profiles\Padrão.json"), $json, $utf8)
  $app = Start-App
  Hotkey @(0x11, 0x10) 0x45
  Start-Sleep -Seconds 2
  $whole = Shown $app.Id "inputs"
  $anyPart = @("inputs.trace", "inputs.pedals", "inputs.wheel") | Where-Object { Shown $app.Id $_ }
  "Juntos: Inputs inteiro visível: $whole (esperado True) · partes visíveis: $(@($anyPart).Count) (esperado 0)"
  if (-not $whole -or @($anyPart).Count -gt 0) { $ok = $false }
  Hotkey @(0x11, 0x10) 0x45
  Start-Sleep -Seconds 1
  "--- log:"; Get-Content (Join-Path $d "logs\*.log") -Encoding UTF8 | Select-String "ERR|WRN|FTL" | ForEach-Object { $_.Line -replace '^\S+ ', '' }
  "RESULTADO: $(if ($ok) { 'OK' } else { 'FALHOU' })"
}
finally {
  if ($app -and -not $app.HasExited) { $app.Kill(); $app.WaitForExit(5000) | Out-Null }
  Start-Sleep -Milliseconds 500
  Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue
}
