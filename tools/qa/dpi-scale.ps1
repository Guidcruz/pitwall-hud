param([int]$ExpectScale = 0, [string]$Monitor = "1920x1080", [string]$Case = "all", [string]$S = "",
  [string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)))
# L.34: a escala do Windows a 125 % e a 150 % (decisão 7 da auditoria de 2026-11-23; docs/11 › "Monitores, DPI e
# posicionamento", docs/05 §5.23 e o checklist manual do docs/10). O Guilherme põe uma tela (por padrão a 1920×1080,
# achada pelo tamanho, de qualquer lado da principal: L.40) a 125 % ou a 150 %, com a principal e as outras a 100 %, e
# roda este roteiro com -ExpectScale 125 ou 150. Ele
# lê e registra a escala de cada tela, para com aviso se a tela não está na escala esperada (ou se outra tela não está a
# 100 %) e chama os roteiros de sempre, cada um com a pasta de dados temporária dele (apagada no fim), as
# atualizações na porta 1 e PITWALL_SDK_SUFFIX=-sim:
#   new-profile  um perfil novo com a tela escalada como "Tela dos overlays" (settings.json numa pasta temporária, sem
#                perfil nenhum): nasce a 70 % a 125 % (864 lógicos) e a 60 % a 150 % (720, pelo piso), pela regra de
#                2026-11-27 (docs/05 §5.23). Confere o log "Perfil novo: overlays a …" e a escala gravada no perfil. Sem mouse nem
#                teclado.
#   grid         tools\qa\edit-mode.ps1 -OnlyGrid -Monitor <tela>, com o Mínimo, o Essencial e o Completo: os overlays
#                dentro da área útil, o fundo do modo edição do tamanho exato da tela e as sobreposições, com os
#                overlays na escala de um perfil novo (o edit-mode.ps1 sem -Scale). Com a regra de 2026-11-27, a 125 %
#                (70 %) e a 150 % (60 %) nenhum dos três pacotes pode se cobrir (docs/11). Sem mouse nem teclado.
#   edit         tools\qa\edit-mode.ps1 -Monitor <tela> -Cross: arrasto com guia, setas (8 lógicos com Shift), Ctrl+Z,
#                "Padrão", e o Standings levado para a principal e de volta (o tamanho lógico, o corpo no cursor, o
#                fundo da principal), com cada arrasto medido e a varredura da divisa (a piscada da L.40). USA O MOUSE
#                E O TECLADO: não mexa neles durante esse caso.
#   bring        tools\qa\game-screen.ps1 -GameMonitor <tela> -Answer: o jogo de mentira na tela escalada, o
#                SdkSimulator e três overlays salvos na principal; o "Trazer os overlays" (o mesmo MoveAllTo do "Trazer
#                todos para esta tela") leva os três com o vão da borda vezes a escala. Sem mouse nem teclado.
#   pages        tools\qa\app-screens.ps1 -Case pages -WindowMonitor <tela>: as 6 páginas do menu e as telas de
#                configuração dos overlays, nos três idiomas, com a janela aberta na tela escalada (o cursor vai até lá
#                antes de cada app, sem clicar, e volta) e inteira dentro dela. Fotos de cada tela, para o olho.
#   intro        tools\qa\app-screens.ps1 -Case intro -WindowMonitor <tela>: a primeira abertura com a introdução na tela
#                escalada (1100×720 lógicos, encolhendo para caber: 1026×672 a 150 %), inteira dentro dela, com a foto
#                de cada passo (o passo 4 pode rolar; em português, medido sem janela, cabe por 1 px). Move o cursor
#                como o pages.
# -Case all roda todos, nessa ordem; um só: -Case grid; vários: -Case grid,bring.
# Travas: aborta com o iRacing, o PitWall HUD, o SdkSimulator ou o FakeUpdateServer abertos, no começo e antes de cada
# caso; recusa a pasta de dados real no -S e num PITWALL_DATA_DIR do terminal; cada roteiro chamado tem as travas dele.
# Fotos e registros em -S (padrão %TEMP%\pitwall-qa-shots\l34-<escala>), uma pasta por caso.
# Rodar: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\dpi-scale.ps1 -ExpectScale 125
function PreAbort([string]$why) { $why; "RESULTADO: FALHOU (pré-checagem: $why)" }
$allCases = @("new-profile", "grid", "edit", "bring", "pages", "intro")
$todo = @(if ($Case -eq "all") { $allCases } else { $Case -split ',' | ForEach-Object { $_.Trim() } | Where-Object { $_ } })
$unknownCases = @($todo | Where-Object { $allCases -notcontains $_ })
if ($todo.Count -eq 0 -or $unknownCases.Count -gt 0) { PreAbort "caso desconhecido: $($unknownCases -join ', ') (use all ou: $($allCases -join ', '))"; return }
if ($ExpectScale -ne 0 -and $ExpectScale -ne 125 -and $ExpectScale -ne 150) { PreAbort "-ExpectScale aceita 125 ou 150"; return }
function Busy {
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { return "iRacing aberto" }
  foreach ($proc in @("PitWallHUD", "SdkSimulator", "FakeUpdateServer")) {
    if (Get-Process -Name $proc -ErrorAction SilentlyContinue) { return "$proc aberto (feche-o antes)" }
  }
  return ""
}
$busy = Busy
if ($busy) { PreAbort "$busy`: abortado"; return }

# A pasta de dados real nunca: nem nas fotos, nem num PITWALL_DATA_DIR deixado no terminal.
$realData = @(
  [IO.Path]::Combine([Environment]::GetFolderPath("MyDocuments"), "PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documentos\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "OneDrive\Documents\PitWallHUD"),
  [IO.Path]::Combine($env:USERPROFILE, "Documents\PitWallHUD")
) | ForEach-Object { [IO.Path]::GetFullPath($_).TrimEnd('\') }
function IsRealData([string]$path) {
  if (-not $path) { return $false }
  try { $full = [IO.Path]::GetFullPath($path).TrimEnd('\') + "\" } catch { return $true }
  foreach ($real in $realData) { if ($full.StartsWith($real + "\", [StringComparison]::OrdinalIgnoreCase)) { return $true } }
  return $false
}
if (IsRealData $env:PITWALL_DATA_DIR) { PreAbort "PITWALL_DATA_DIR do terminal na pasta de dados real: abortado"; return }

Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class DpiScaleQa {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
 // Escala do Windows (1,0 = 100 %) da tela de um ponto, como o app lê (MDT_EFFECTIVE_DPI).
 public static double ZoomAt(int x, int y) {
  POINT p; p.X = x; p.Y = y; uint dx = 96, dy = 96;
  GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out dx, out dy); return dx / 96.0; } }
"@
# Pixels físicos, como o app (PerMonitorV2).
[DpiScaleQa]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
function ScreenZoom($screen) { [DpiScaleQa]::ZoomAt($screen.Bounds.X + 1, $screen.Bounds.Y + 1) }
function Pct([double]$zoom) { [int][Math]::Round($zoom * 100) }

# As telas na numeração do app (a principal é a 1, as outras pela borda esquerda e pela de cima), com a escala de cada uma.
$screens = @([System.Windows.Forms.Screen]::AllScreens | Sort-Object @{ Expression = { -not $_.Primary } }, @{ Expression = { $_.Bounds.X } }, @{ Expression = { $_.Bounds.Y } })
"telas (numeração do app):"
for ($i = 0; $i -lt $screens.Count; $i++) {
  $sc = $screens[$i]
  "  Tela $($i + 1): $($sc.Bounds.Width)x$($sc.Bounds.Height) em ($($sc.Bounds.X),$($sc.Bounds.Y)) · área útil $($sc.WorkingArea.Width)x$($sc.WorkingArea.Height) · Windows $(Pct (ScreenZoom $sc))%$(if ($sc.Primary) { ' · principal' }) · $($sc.DeviceName)"
}
$chosen = $null
if ($Monitor -match '^\d+$') {
  $index = [int]$Monitor
  if ($index -ge 1 -and $index -le $screens.Count) { $chosen = $screens[$index - 1] }
} elseif ($Monitor -match '^(\d+)[xX×](\d+)$') {
  $mw = [int]$Matches[1]; $mh = [int]$Matches[2]
  $found = @($screens | Where-Object { $_.Bounds.Width -eq $mw -and $_.Bounds.Height -eq $mh })
  if ($found.Count -eq 1) { $chosen = $found[0] }
}
if (-not $chosen) { PreAbort "-Monitor ${Monitor}: tela não encontrada (use o número da lista acima ou um tamanho que só uma tela tenha)"; return }
if ($chosen.Primary) { PreAbort "-Monitor ${Monitor} é a principal: a tela escalada tem de ser outra (o arrasto e o 'Trazer' partem da principal a 100 %)"; return }
$zoom = ScreenZoom $chosen
$zoomPct = Pct $zoom
"tela escalada (-Monitor $Monitor): $($chosen.Bounds.Width)x$($chosen.Bounds.Height) a $zoomPct% · $([int][Math]::Round($chosen.Bounds.Width / $zoom))x$([int][Math]::Round($chosen.Bounds.Height / $zoom)) lógicos"
if ($ExpectScale -ne 0 -and $zoomPct -ne $ExpectScale) {
  PreAbort "a tela $($chosen.Bounds.Width)x$($chosen.Bounds.Height) está a $zoomPct%, e não a $ExpectScale%: mude a escala dela (Configurações do Windows › Sistema › Tela) e rode de novo"
  return
}
if ($zoomPct -eq 100) { PreAbort "a tela $($chosen.Bounds.Width)x$($chosen.Bounds.Height) está a 100%: este roteiro é para 125 % ou 150 % (-ExpectScale)"; return }
$others = @($screens | Where-Object { $_.DeviceName -ne $chosen.DeviceName -and (Pct (ScreenZoom $_)) -ne 100 })
if ($others.Count -gt 0) { PreAbort "fora a tela escalada, as telas ficam a 100 % neste teste; $(($others | ForEach-Object { "$($_.Bounds.Width)x$($_.Bounds.Height) a $(Pct (ScreenZoom $_))%" }) -join ', ')"; return }
$sac = (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy" -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState
"Smart App Control: $(switch ($sac) { 0 { 'desligado' } 1 { 'LIGADO (DLL recém-compilada pode ser barrada)' } 2 { 'avaliação' } default { 'desconhecido' } })"

$shots = if ($S) { $S } else { Join-Path $env:TEMP "pitwall-qa-shots\l34-$zoomPct" }
if (IsRealData $shots) { PreAbort "-S na pasta de dados real: abortado"; return }
New-Item -ItemType Directory -Force $shots | Out-Null
"fotos e registros em $shots"
"casos: $($todo -join ', ')"
if ($todo -contains "edit") { "ATENÇÃO: o caso edit USA O MOUSE E O TECLADO (arrasto, setas, Ctrl+Z, cliques no modo edição). Não mexa neles durante ele." }
if ($todo -contains "pages" -or $todo -contains "intro") { "ATENÇÃO: os casos pages e intro MOVEM O CURSOR, sem clicar, para o meio da tela escalada antes de cada app (a janela abre na tela do mouse) e o devolvem quando a janela aparece." }

"compilando o app e o simulador (Debug)..."
foreach ($project in @("src\PitWall.App\PitWall.App.csproj", "tools\SdkSimulator\SdkSimulator.csproj")) {
  $build = & dotnet build (Join-Path $Root $project) -c Debug --nologo -v q 2>&1
  if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "RESULTADO: FALHOU (build)"; return }
}
$appExe = Join-Path $Root "src\PitWall.App\bin\Debug\net10.0-windows\PitWallHUD.exe"
$utf8 = New-Object System.Text.UTF8Encoding($false)
$results = New-Object System.Collections.Generic.List[string]
function Result([string]$name, [bool]$passed, [string]$detail) {
  $line = "{0} · {1} · {2}" -f $(if ($passed) { "PASSOU" } else { "FALHOU" }), $name, $detail
  $results.Add($line); $line
}

# Um roteiro desta pasta, neste mesmo PowerShell (como o run-all.ps1): a saída (também a do Write-Host) aparece na hora,
# vai para o registro do caso e volta para quem chamou.
function Run-Script([string]$name, [string]$file, [hashtable]$arguments) {
  $log = Join-Path $shots "l34-$name.log"
  $lines = New-Object System.Collections.Generic.List[string]
  try { & (Join-Path $PSScriptRoot $file) @arguments 2>&1 6>&1 | ForEach-Object { $text = "$_"; $lines.Add($text); Write-Host $text } }
  catch { $lines.Add("ERRO no roteiro: $($_.Exception.Message)"); Write-Host "ERRO no roteiro: $($_.Exception.Message)" }
  [IO.File]::WriteAllLines($log, [string[]]$lines, $utf8)
  , $lines
}
function LastResult($lines) { @($lines | Where-Object { $_ -match '^RESULTADO:' }) | Select-Object -Last 1 }

# --- new-profile ---------------------------------------------------------------------------------------------------
function Run-NewProfile {
  $d = Join-Path $env:TEMP ("pitwall-l34-perfil-" + [Guid]::NewGuid().ToString("N"))
  if (IsRealData $d) { Result "new-profile" $false "a pasta temporária cai na pasta de dados real"; return }
  New-Item -ItemType Directory -Force $d | Out-Null
  $cb = $chosen.Bounds
  $screenJson = @{ mode = "Monitor"; gamePromptDone = $true; monitor = @{ device = $chosen.DeviceName; x = $cb.X; y = $cb.Y; width = $cb.Width; height = $cb.Height } } | ConvertTo-Json -Compress
  [IO.File]::WriteAllText((Join-Path $d "settings.json"), ('{ "schemaVersion": 2, "onboardingDone": true, "language": "Portuguese", "startup": { "startMinimized": true, "closeToTray": false }, "updates": { "auto": false }, "notifications": { "updates": false, "supportReminder": false }, "overlayScreen": ' + $screenJson + ' }'), $utf8)
  $logical = $cb.Height / $zoom
  # O esperado da 1920×1080 vem da tabela do InitialOverlayScaleTests (a fonte; a regra de 2026-11-27, docs/05 §5.23),
  # e não de uma cópia da conta: 85 % a 100 %, 70 % a 125 %, 60 % a 150 %. Noutra tela, vale a escala do log, e o roteiro
  # só confere que o perfil gravou a mesma.
  $table = @{ 100 = 85; 125 = 70; 150 = 60 }
  $want = if ($cb.Width -eq 1920 -and $cb.Height -eq 1080 -and $table.ContainsKey($zoomPct)) { $table[$zoomPct] } else { $null }
  "new-profile: pasta $d, sem perfil; a tela dos overlays é a $($cb.Width)x$($cb.Height) a $zoomPct% ($([int][Math]::Round($logical)) lógicos de altura): esperado $(if ($null -ne $want) { "$want%" } else { 'o do log' })"
  $app = $null
  try {
    $psi = New-Object System.Diagnostics.ProcessStartInfo $appExe
    $psi.Arguments = "--autostart"; $psi.UseShellExecute = $false; $psi.WorkingDirectory = Split-Path -Parent $appExe
    $psi.EnvironmentVariables["PITWALL_DATA_DIR"] = $d
    $psi.EnvironmentVariables["PITWALL_UPDATE_URL"] = "http://127.0.0.1:1/releases"
    $psi.EnvironmentVariables["PITWALL_SDK_SUFFIX"] = "-sim"
    $app = [Diagnostics.Process]::Start($psi)
    $line = $null
    $sw = [Diagnostics.Stopwatch]::StartNew()
    while (-not $line -and $sw.ElapsedMilliseconds -lt 20000) {
      if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { Result "new-profile" $false "iRacing aberto no meio do caso"; return }
      Start-Sleep -Milliseconds 500
      $line = @(Get-ChildItem -LiteralPath (Join-Path $d "logs") -Filter *.log -ErrorAction SilentlyContinue | ForEach-Object {
          $fs = [IO.File]::Open($_.FullName, 'Open', 'Read', 'ReadWrite')
          try { (New-Object IO.StreamReader($fs, [Text.Encoding]::UTF8)).ReadToEnd() -split "`r?`n" } finally { $fs.Dispose() }
        } | Where-Object { $_ -match 'Perfil novo: overlays a' }) | Select-Object -First 1
    }
    if (-not $line) {
      $why = if ($app.HasExited) { "o app fechou (código $($app.ExitCode)): confira o Smart App Control e o log de eventos" } else { "sem a linha no log em 20 s" }
      Result "new-profile" $false "'Perfil novo: overlays a …' não apareceu ($why)"; return
    }
    "  log: $($line -replace '^\S+ ', '')"
    $logged = if ($line -match 'Perfil novo: overlays a (\d+)%') { [int]$Matches[1] } else { -1 }
    if ($null -eq $want) { $want = $logged }
    $sameScreen = $line.Contains("$($cb.Width)x$($cb.Height) a $zoomPct%")
    Start-Sleep -Seconds 2
    $scales = @()
    foreach ($file in @(Get-ChildItem -LiteralPath (Join-Path $d "profiles") -Filter *.json -ErrorAction SilentlyContinue)) {
      $json = [IO.File]::ReadAllText($file.FullName, [Text.Encoding]::UTF8) | ConvertFrom-Json
      foreach ($p in $json.overlays.PSObject.Properties) { $scales += [int][Math]::Round([double]$p.Value.scale * 100) }
      "  perfil gravado: $($file.Name), escalas dos overlays: $((($scales | Sort-Object -Unique) | ForEach-Object { "$_%" }) -join ', ')"
    }
    $allWant = $scales.Count -gt 0 -and @($scales | Where-Object { $_ -ne $want }).Count -eq 0
    Result "new-profile" ($logged -eq $want -and $sameScreen -and $allWant) "log $logged% (esperado $want%) · medido na tela escalada: $sameScreen · perfil com todos a $want%: $allWant"
  }
  finally {
    if ($app -and -not $app.HasExited) { $app.Kill(); $app.WaitForExit(5000) | Out-Null }
    Start-Sleep -Milliseconds 500
    Remove-Item -LiteralPath $d -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $d) { "  AVISO: a pasta temporária ficou: $d" }
  }
}

# --- Execução ------------------------------------------------------------------------------------------------------
foreach ($c in $todo) {
  ""; "=== $c"
  $busy = Busy
  if ($busy) { Result $c $false "$busy antes do caso: parado"; break }
  switch ($c) {
    "new-profile" { Run-NewProfile }
    "grid" {
      foreach ($pack in @("Minimal", "Essential", "Complete")) {
        $busy = Busy
        if ($busy) { Result "grid $pack" $false "$busy antes do pacote: parado"; break }
        $lines = Run-Script "grid-$pack" "edit-mode.ps1" @{ Root = $Root; S = (Join-Path $shots "grid-$pack"); OnlyGrid = $true; Monitor = $Monitor; Pack = $pack }
        $crossings = @($lines | Where-Object { $_ -match '^sobreposições: (\d+)' } | ForEach-Object { [int]($_ -replace '^sobreposições: (\d+).*$', '$1') }) | Select-Object -Last 1
        $child = LastResult $lines
        $childOk = $child -match '^RESULTADO: OK'
        # docs/11: a 125 % cabem o Mínimo e o Essencial; a 150 %, nenhum (com as referências), e aí só se registra.
        # docs/11 (a regra de 2026-11-27): na 1080p a 125 % e a 150 %, com os overlays na escala de um perfil novo, os
        # três pacotes cabem.
        $mustFit = $zoomPct -eq 125 -or $zoomPct -eq 150
        $fitOk = (-not $mustFit) -or $crossings -eq 0
        $note = if ($mustFit) { "o docs/11 garante: nada se cobre" } else { "o docs/11 não garante nada nesta escala" }
        Result "grid $pack" ($childOk -and $fitOk) "sobreposições: $crossings ($note) · edit-mode: $child"
      }
    }
    "edit" {
      $lines = Run-Script "edit" "edit-mode.ps1" @{ Root = $Root; S = (Join-Path $shots "edit"); Monitor = $Monitor; Cross = $true }
      $child = LastResult $lines
      Result "edit" ($child -match '^RESULTADO: OK') "edit-mode -Cross: $child"
    }
    "bring" {
      $lines = Run-Script "bring" "game-screen.ps1" @{ Root = $Root; S = (Join-Path $shots "bring"); GameMonitor = $Monitor; Answer = $true }
      $child = LastResult $lines
      Result "bring" ($child -match '^RESULTADO: OK') "game-screen -Answer: $child"
    }
    "pages" {
      $lines = Run-Script "pages" "app-screens.ps1" @{ Root = $Root; S = (Join-Path $shots "pages"); Case = "pages"; WindowMonitor = $Monitor }
      $child = LastResult $lines
      Result "pages" ($child -match '^RESULTADO: OK') "app-screens -Case pages: $child"
    }
    "intro" {
      $lines = Run-Script "intro" "app-screens.ps1" @{ Root = $Root; S = (Join-Path $shots "intro"); Case = "intro"; WindowMonitor = $Monitor }
      $child = LastResult $lines
      Result "intro" ($child -match '^RESULTADO: OK') "app-screens -Case intro: $child"
    }
  }
}
$fails = @($results | Where-Object { $_ -like "FALHOU*" })
""; "=== resumo (tela $($chosen.Bounds.Width)x$($chosen.Bounds.Height) a $zoomPct%)"
foreach ($line in $results) { $line }
$verdict = if ($results.Count -eq 0) { "FALHOU (nenhum caso rodou)" } elseif ($fails.Count -eq 0) { "OK" } else { "FALHOU ($($fails.Count))" }
"RESULTADO: $verdict · fotos e registros em $shots"
