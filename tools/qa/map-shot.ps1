param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Config = "Debug", [double]$Speed = 4, [int]$Wait = 75, [int]$Burst = 1, [int]$EveryMs = 500, [int]$Drivers = 32, [string]$Tag = "", [string]$MapJson = "", [string]$Replay = "", [string]$TrackMaps = "")
# Fotos do overlay Mapa com o simulador (L.9, docs/04 §8): só o Mapa ligado, com as opções de -MapJson (ex.:
# '"view": "NextTurns", "shape": "Round", "sideBorder": true, "background": false'). O simulador corre $Speed vezes mais rápido para o
# traçado ser gravado na primeira volta limpa (a pista dele não tem mapa oficial); depois de $Wait s, tira $Burst fotos,
# uma a cada $EveryMs ms (o carro ao lado do simulador vem entre 40 e 50 s de cada minuto da sessão: com a velocidade 4,
# 2,5 s a cada 15 s). Pasta de dados temporária nova, apagada no fim; servidor desligado (porta 1); memória "-sim".
# Não clica em nada.
# Com -Replay <arquivo.pwrec>, o app toca a gravação (--replay) no lugar do simulador, que não abre: em tempo real e do
# começo, então $Wait conta da abertura até o momento em que o carro está na pista ($Speed e $Drivers não valem).
# -TrackMaps <pasta> copia os traçados gravados (*.json, ex.: a pasta data\track-maps da corrida de conferência) para a
# pasta temporária, para uma pista sem mapa oficial aparecer já na primeira volta. Nenhum dos dois aceita a pasta de dados
# real. A memória continua "-sim": sem simulador, o app não lê o jogo de verdade.
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere): numa versão antiga, a migração
# mudaria os padrões de fábrica (a v4 liga a conta do Combustível).
$profileSchema = 5
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
if (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) { "PitWall HUD já aberto: feche-o antes"; return }
if (Get-Process -Name "SdkSimulator" -ErrorAction SilentlyContinue) { "SdkSimulator já aberto: feche-o antes"; return }
# A pasta de dados real é recusada em qualquer parâmetro (regra 9), pelo caminho já resolvido.
$realData = @(
  [IO.Path]::Combine([Environment]::GetFolderPath("MyDocuments"), "PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documentos\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documents\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "Documents\PitWallHUD")
) | Where-Object { $_ -and [IO.Path]::IsPathRooted($_) } | ForEach-Object { [IO.Path]::GetFullPath($_).TrimEnd('\') }
# O caminho como o PowerShell o entende: um relativo vale a partir da pasta atual do PowerShell (a do Resolve-Path), e
# não da pasta do processo, que o [IO.Path]::GetFullPath usaria; serve também para um caminho que ainda não existe.
# Num drive que o PowerShell não conhece, um caminho absoluto ainda é resolvido; o resto devolve nulo. Depois, o
# [IO.Path]::GetFullPath normaliza como o Windows ao criar a pasta: tira o ponto e o espaço do fim (…\PitWallHUD. e
# …\PitWallHUD com um espaço no fim são a pasta real).
function FullPath([string]$path) {
  $resolved = $null
  try { $resolved = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($path) }
  catch { try { if ([IO.Path]::IsPathRooted($path)) { $resolved = $path } } catch { } }
  if (-not $resolved) { return $null }
  try { return [IO.Path]::GetFullPath($resolved).TrimEnd('\') } catch { return $null }
}
# Verdadeiro para a pasta de dados real ou algo dentro dela, e para um caminho que não dá para resolver.
function IsRealData([string]$path) {
  if (-not $path) { return $false }
  $full = FullPath $path
  if (-not $full) { return $true }
  $full = $full.TrimEnd('\') + "\"
  foreach ($real in $realData) { if ($full.StartsWith($real + "\", [StringComparison]::OrdinalIgnoreCase)) { return $true } }
  return $false
}
foreach ($given in @($Root, $S, $Replay, $TrackMaps)) {
  if (IsRealData $given) { "pasta de dados real (ou caminho que não dá para resolver): abortado ($given)"; return }
}
# O caminho completo da gravação, para o --replay do app. Outro nome, e não o próprio $Replay reatribuído: o
# dry-check.ps1 acusa variável com o nome de um parâmetro.
$replayFile = ""
if ($Replay) {
  if (-not (Test-Path -LiteralPath $Replay -PathType Leaf)) { "gravação não encontrada: $Replay"; return }
  $replayFile = (Resolve-Path -LiteralPath $Replay).Path
}
if ($TrackMaps -and -not (Test-Path -LiteralPath $TrackMaps -PathType Container)) { "pasta de traçados não encontrada: $TrackMaps"; return }
# Compila o app (e o simulador, se não for uma gravação) no -Config antes de abrir (L.37, decisão 1 da auditoria de
# 2026-11-27): um build velho fotografa outra coisa.
"compilando ($Config)..."
foreach ($project in @("src\PitWall.App\PitWall.App.csproj") + @(if (-not $replayFile) { "tools\SdkSimulator\SdkSimulator.csproj" })) {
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
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }
"@
[Z43]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$data = Join-Path $env:TEMP ("pitwall-map-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force (Join-Path $data "profiles") | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $data "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true, "startup": { "startMinimized": true, "closeToTray": true }, "updates": { "auto": false } }', $utf8)
$ov = (@("standings","relative","inputs","fuel","session","delta","radar","map","sectors") | ForEach-Object { $on = if ($_ -eq "map") { "true" } else { "false" }; """$_"": { ""enabled"": $on, ""showIn"": ""Practice, Qualify, Race"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": null }" }) -join ", "
[IO.File]::WriteAllText((Join-Path $data "profiles\Padrão.json"), "{ ""schemaVersion"": $profileSchema, ""name"": ""Padrão"", ""overlays"": { $ov }, ""map"": { $MapJson } }", $utf8)
if ($TrackMaps) {
  $maps = Join-Path $data "data\track-maps"
  New-Item -ItemType Directory -Force $maps | Out-Null
  Get-ChildItem -LiteralPath $TrackMaps -Filter *.json | ForEach-Object { Copy-Item -LiteralPath $_.FullName -Destination $maps; "traçado: $($_.Name)" }
}
$env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $data; $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
$simArgs = "$($Wait + [Math]::Ceiling($Burst * $EveryMs / 1000) + 30) $([string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', $Speed)) 85 --drivers $Drivers"
$sim = $null; $app = $null
try {
  # Dentro do try: se o simulador ou o app não abrirem, o finally fecha o que abriu e apaga a pasta temporária.
  $appArgs = "--autostart"
  if ($replayFile) {
    $appArgs = "--autostart --replay ""$replayFile"""
  }
  else {
    $sim = Start-Process (Join-Path $Root "tools\SdkSimulator\bin\$Config\net10.0-windows\SdkSimulator.exe") -ArgumentList $simArgs -PassThru -WindowStyle Hidden
    Start-Sleep -Seconds 2
  }
  $app = Start-Process (Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe") -ArgumentList $appArgs -PassThru
  Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL
  Start-Sleep -Seconds $Wait
  $w = $AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $app.Id))) | Where-Object { $_.Current.Name -eq "map" } | Select-Object -First 1
  if (-not $w) { "overlay map não encontrado"; return }
  $name = if ($Tag) { "map-$Tag" } else { "map" }
  for ($i = 1; $i -le $Burst; $i++) {
    $r = New-Object Z43+RECT; [Z43]::GetWindowRect([IntPtr]$w.Current.NativeWindowHandle, [ref]$r) | Out-Null
    $file = if ($Burst -gt 1) { "$S\$name-$($i.ToString('00')).png" } else { "$S\$name.png" }
    $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T); $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $bmp.Save($file); $g.Dispose(); $bmp.Dispose()
    "foto: $file ($($r.R - $r.L)x$($r.B - $r.T))"
    if ($i -lt $Burst) { Start-Sleep -Milliseconds $EveryMs }
  }
  Get-ChildItem (Join-Path $data "logs") -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Encoding UTF8 | Select-String "\[ERR\]|\[WRN\]|\[FTL\]|traçado|mapa" | ForEach-Object { "log: " + $_.Line } }
}
finally {
  Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL -ErrorAction SilentlyContinue
  if ($app -and -not $app.HasExited) { $app.Kill() }
  if ($sim -and -not $sim.HasExited) { $sim.Kill() }
  Start-Sleep -Milliseconds 500
  Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue
}
