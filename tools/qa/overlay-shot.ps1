param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Config = "Debug", [string]$Overlay = "standings", [int]$Drivers = 32, [int]$Wait = 40, [string]$Tag = "", [string]$ProfileExtra = "", [double]$Speed = 1, [ValidatePattern('^(Practice|Qualify|Race)(\s*,\s*(Practice|Qualify|Race))*$')][string]$ShowIn = "Practice, Qualify, Race", [ValidateSet("Always", "CarsNearby", "CarsApproaching")][string]$RadarAppear = "Always", [ValidateSet("Race", "Practice", "Qualify", "Warmup")][string]$Session = "Race", [switch]$FactoryTables)
# Foto de um overlay com o simulador (todas as colunas e opções, todos os carros): para conferir no olho o que a
# tabela mostra depois de $Wait s de corrida (ordem das linhas, colunas, formatos). -ProfileExtra acrescenta campos ao
# perfil (ex.: '"inputs": { "wheel": "Formula" }'). Pasta temporária, servidor desligado.
# -Speed N: o simulador corre N vezes mais rápido (ex.: 10 para o Combustível ter voltas válidas e a caixa de pit, ou o
# Delta ter volta de referência, sem esperar voltas em tempo real). $Wait continua em segundos de relógio; a bandeirada
# do simulador vem aos 2700 s de sessão (2700 / N s de relógio).
# -ShowIn: as sessões marcadas no "Mostrar em" do overlay da foto, entre aspas e separadas por vírgula (padrão as três;
# os outros overlays ficam com as três). Ex.: -Session Practice -ShowIn "Qualify, Race": o overlay fica escondido no
# treino e o roteiro avisa que não o encontrou (L.19).
# -RadarAppear: o "Aparecer" do Radar com -Overlay radar (padrão Always, sempre visível). Ex.: -RadarAppear
# CarsApproaching, para o Radar aparecer só com carro chegando; sem ninguém perto na hora da foto, ele está escondido e o
# roteiro avisa. Um -ProfileExtra com "radar" fica no lugar do bloco do -RadarAppear (ponha o "appear" nele).
# -Session: o tipo da sessão do simulador (--session); Practice, Qualify ou Warmup para conferir as regras por sessão
# das tabelas (colunas de corrida que somem, a Melhor volta que entra: docs/04 §1, L.18).
# -FactoryTables: Standings e Relative com as configurações de fábrica (sem o bloco de todas as colunas e todos os
# carros); com -ProfileExtra dá para mudar só um campo, ex.: '"standings": { "bestOutsideRace": false }'. Um
# -ProfileExtra com "standings" ou "relative" exige o -FactoryTables: sem ele, o perfil já traz esses blocos e o JSON
# ficaria com a chave repetida.
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere): numa versão antiga, a migração
# mudaria os padrões de fábrica (a v4 liga a conta do Combustível; a v5 põe o Radar em "Aparecer: sempre").
$profileSchema = 5
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
if (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) { "PitWall HUD já aberto: feche-o antes"; return }
# Compila o app e o simulador no -Config antes de abrir (L.37, decisão 1 da auditoria de 2026-11-27): um build velho
# fotografa outra coisa.
"compilando o app e o simulador ($Config)..."
foreach ($project in @("src\PitWall.App\PitWall.App.csproj", "tools\SdkSimulator\SdkSimulator.csproj")) {
  $build = & dotnet build (Join-Path $Root $project) -c $Config --nologo -v q 2>&1
  if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou: abortado"; "RESULTADO: FALHOU (build)"; return }
}
New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Z42 {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }
"@
[Z42]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$data = Join-Path $env:TEMP ("pitwall-shot-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force (Join-Path $data "profiles") | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $data "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true, "startup": { "startMinimized": true, "closeToTray": true }, "updates": { "auto": false } }', $utf8)
$cols = '{ "status": true, "overall": true, "gained": true, "number": true, "flag": true, "car": true, "iRating": true, "iRatingDelta": true, "license": true, "pit": true, "tire": true, "stint": true, "last": true, "best": true, "gap": true, "interval": true, "trend": true }'
$ov = (@("standings","relative","inputs","fuel","session","delta","radar","map","sectors") | ForEach-Object { $on = if ($_ -eq $Overlay) { "true" } else { "false" }; $when = if ($_ -eq $Overlay) { $ShowIn } else { "Practice, Qualify, Race" }; """$_"": { ""enabled"": $on, ""showIn"": ""$when"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": null }" }) -join ", "
$tables = if ($FactoryTables) { "" } else { ", ""standings"": { ""myClassTop"": 2147483647, ""otherClassesTop"": 2147483647, ""around"": 4, ""columns"": $cols }, ""relative"": { ""ahead"": 4, ""behind"": 4, ""gapDecimals"": 3 }" }
# O "Aparecer" do Radar (L.19) mora no bloco "radar" do perfil; sem ele, o perfil abriria no padrão (com carro chegando).
$radar = if ($Overlay -eq "radar" -and $ProfileExtra -notmatch '"radar"') { ", ""radar"": { ""appear"": ""$RadarAppear"" }" } else { "" }
[IO.File]::WriteAllText((Join-Path $data "profiles\Padrão.json"), "{ ""schemaVersion"": $profileSchema, ""name"": ""Padrão"", ""overlays"": { $ov }$tables$radar$(if ($ProfileExtra) { ", " + $ProfileExtra }) }", $utf8)
$env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $data; $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
# O 1º argumento do simulador é a duração em segundos de relógio (não de sessão): $Wait + 60 cobre a foto em qualquer
# velocidade. O 2º é a velocidade, com ponto decimal (InvariantCulture), como no map-shot.ps1.
$simArgs = "$($Wait + 60) $([string]::Format([Globalization.CultureInfo]::InvariantCulture, '{0}', $Speed)) 85 --drivers $Drivers --session $($Session.ToLowerInvariant())"
$sim = Start-Process (Join-Path $Root "tools\SdkSimulator\bin\$Config\net10.0-windows\SdkSimulator.exe") -ArgumentList $simArgs -PassThru -WindowStyle Hidden
Start-Sleep -Seconds 2
$app = Start-Process (Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe") -ArgumentList "--autostart" -PassThru
Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL
try {
  Start-Sleep -Seconds $Wait
  $w = $AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $app.Id))) | Where-Object { $_.Current.Name -eq $Overlay } | Select-Object -First 1
  if (-not $w) { "overlay $Overlay não encontrado"; return }
  $r = New-Object Z42+RECT; [Z42]::GetWindowRect([IntPtr]$w.Current.NativeWindowHandle, [ref]$r) | Out-Null
  $name = if ($Tag) { "$Overlay-$Tag" } else { $Overlay }
  $bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T); $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $bmp.Save("$S\$name.png"); $g.Dispose(); $bmp.Dispose()
  "foto: $S\$name.png ($($r.R - $r.L)x$($r.B - $r.T))"
  Get-ChildItem (Join-Path $data "logs") -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object { Get-Content $_.FullName -Encoding UTF8 | Select-String "\[ERR\]|\[WRN\]|\[FTL\]" | ForEach-Object { "log: " + $_.Line } }
}
finally {
  if (-not $app.HasExited) { $app.Kill() }
  if (-not $sim.HasExited) { $sim.Kill() }
  Start-Sleep -Milliseconds 500
  Remove-Item -Recurse -Force $data -ErrorAction SilentlyContinue
}
