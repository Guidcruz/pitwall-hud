param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"),
  [string]$GameMonitor = "2", [switch]$Answer)
# A pergunta da tela do jogo (L.20), sem o jogo: o jogo de mentira (tools\qa\fake-game.ps1) numa tela que não é a
# principal, o tools\SdkSimulator para o app ver o jogo "conectado", e o app com "Na tela do jogo" e três overlays
# (Standings, Relative e Radar, "Mostrar em" com as três sessões e o Radar em "Aparecer: sempre") salvos na principal. O app tem de mostrar a faixa "O jogo está na
# Tela N. Trazer os overlays para lá?" na janela principal (foto). Com -Answer, clica em "Trazer os overlays" (UI
# Automation, sem mouse nem teclado) e confere: os três na tela do jogo, a distância da borda (docs/05 §5.23: o Standings
# preso à esquerda e ao alto, o Relative à direita e ao alto, o Radar no meio, com o mesmo centro relativo), o backup
# "antes-da-tela" e a pergunta marcada como feita no settings.json (fotos da janela principal e da tela do jogo).
# -GameMonitor: a tela do jogo, pelo número da lista do app (1 = a principal, que aqui não vale) ou pelo tamanho.
# Travas: aborta com o iRacing, o PitWall HUD ou o SdkSimulator abertos; pasta de dados temporária (apagada no fim),
# servidor na porta 1 e PITWALL_SDK_SUFFIX=-sim no app e no simulador. Não usa o mouse nem o teclado.
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; "RESULTADO: FALHOU (pré-checagem)"; return }
foreach ($proc in @("PitWallHUD", "SdkSimulator")) {
  if (Get-Process -Name $proc -ErrorAction SilentlyContinue) { "$proc já aberto: feche-o antes"; "RESULTADO: FALHOU (pré-checagem)"; return }
}
$profileSchema = 5
"compilando o app e o simulador (Debug)..."
foreach ($project in @("src\PitWall.App\PitWall.App.csproj", "tools\SdkSimulator\SdkSimulator.csproj")) {
  $build = & dotnet build (Join-Path $Root $project) -c Debug --nologo -v q 2>&1
  if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou: abortado"; "RESULTADO: FALHOU (build)"; return }
}
$appExe = Join-Path $Root "src\PitWall.App\bin\Debug\net10.0-windows\PitWallHUD.exe"
$simExe = Join-Path $Root "tools\SdkSimulator\bin\Debug\net10.0-windows\SdkSimulator.exe"
New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes, System.Windows.Forms
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class GameScreenQa {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] static extern IntPtr MonitorFromPoint(POINT p, uint flags);
 [DllImport("shcore.dll")] static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
 [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
 // Escala do Windows (1,0 = 100 %) da tela de um ponto.
 public static double ZoomAt(int x, int y) {
  POINT p; p.X = x; p.Y = y; uint dx = 96, dy = 96;
  GetDpiForMonitor(MonitorFromPoint(p, 2), 0, out dx, out dy); return dx / 96.0; }
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowW(string c, string n);
 [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
 // A mesma busca do conector (GameWindow.Find com PITWALL_SDK_SUFFIX): a classe nula vai pelo C#, porque o PowerShell
 // troca o $null de um parâmetro string por "" e aí o FindWindowW procura a classe "" e não acha nada (2026-11-16).
 // Devolve o retângulo da janela visível e não minimizada, ou null.
 public static RECT? SimGameWindow(string title) {
  IntPtr h = FindWindowW(null, title); RECT r;
  if (h == IntPtr.Zero || !IsWindowVisible(h) || IsIconic(h) || !GetWindowRect(h, out r) || r.R <= r.L || r.B <= r.T) return null;
  return r; }
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }
"@
[GameScreenQa]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
function Shot([string]$name, $rect) {
  $bmp = New-Object System.Drawing.Bitmap $rect.Width, $rect.Height; $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($rect.X, $rect.Y, 0, 0, $bmp.Size); $bmp.Save("$S\$name.png"); $g.Dispose(); $bmp.Dispose(); "foto: $S\$name.png"
}
function Windows($procId) { $AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $procId))) }
function WaitFor([scriptblock]$Until, [int]$TimeoutMs) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  do { try { $value = & $Until; if ($value) { return $value } } catch { }; Start-Sleep -Milliseconds 500 } while ($sw.ElapsedMilliseconds -lt $TimeoutMs)
  return $null
}
# A tela (System.Windows.Forms.Screen) em que fica o canto de cima à esquerda de cada overlay visível.
function OverlayScreens($procId) {
  foreach ($oid in @("standings", "relative", "radar")) {
    $el = Windows $procId | Where-Object { $_.Current.Name -eq $oid } | Select-Object -First 1
    if (-not $el) { [pscustomobject]@{ Id = $oid; Screen = $null }; continue }
    $hwnd = [IntPtr]$el.Current.NativeWindowHandle
    if (-not [GameScreenQa]::IsWindowVisible($hwnd)) { [pscustomobject]@{ Id = $oid; Screen = $null }; continue }
    $r = New-Object GameScreenQa+RECT; [GameScreenQa]::GetWindowRect($hwnd, [ref]$r) | Out-Null
    [pscustomobject]@{ Id = $oid; Screen = [System.Windows.Forms.Screen]::FromPoint((New-Object System.Drawing.Point ($r.L + 40), ($r.T + 60))); L = $r.L; T = $r.T; R = $r.R; B = $r.B }
  }
}
# Um eixo da regra do "Trazer todos" (PlacementMath.MoveToMonitor): a âncora mais perto (início, fim ou meio) e o
# valor que ela guarda (o vão até a borda, ou a fração do centro). Fora do modo edição a janela é o corpo do overlay.
function Anchor([int]$lo, [int]$hi, [int]$origin, [int]$length) {
  $start = [Math]::Max(0, $lo - $origin); $end = [Math]::Max(0, $origin + $length - $hi)
  $center = ($lo + $hi) / 2.0 - $origin
  if ([Math]::Abs($center - $length / 2.0) -lt [Math]::Min($start, $end)) { return [pscustomobject]@{ Kind = "meio"; Value = $center / $length } }
  if ($start -le $end) { return [pscustomobject]@{ Kind = "início"; Value = $start } }
  return [pscustomobject]@{ Kind = "fim"; Value = $end }
}
function AxisText($a, [string]$startName, [string]$endName) {
  switch ($a.Kind) { "meio" { "centro em {0:P1}" -f $a.Value } "início" { "$($a.Value) $startName" } default { "$($a.Value) $endName" } }
}

# As telas na numeração do app (a principal é a 1); a do jogo não pode ser a principal.
$screens = @([System.Windows.Forms.Screen]::AllScreens | Sort-Object @{ Expression = { -not $_.Primary } }, @{ Expression = { $_.Bounds.X } }, @{ Expression = { $_.Bounds.Y } })
$primary = $screens[0]
$game = $null
if ($GameMonitor -match '^\d+$') { $gi = [int]$GameMonitor; if ($gi -ge 1 -and $gi -le $screens.Count) { $game = $screens[$gi - 1] } }
elseif ($GameMonitor -match '^(\d+)[xX×](\d+)$') { $gw = [int]$Matches[1]; $gh = [int]$Matches[2]; $game = @($screens | Where-Object { $_.Bounds.Width -eq $gw -and $_.Bounds.Height -eq $gh }) | Select-Object -First 1 }
if (-not $game) { "-GameMonitor ${GameMonitor}: tela não encontrada"; "RESULTADO: FALHOU (pré-checagem)"; return }
if ($game.Primary) { "-GameMonitor ${GameMonitor} é a principal: escolha outra tela (a pergunta só aparece com o jogo em outra tela)"; "RESULTADO: FALHOU (pré-checagem)"; return }
$gameNumber = [Array]::IndexOf($screens, $game) + 1
function ScreenZoom($screen) { [GameScreenQa]::ZoomAt($screen.Bounds.X + 1, $screen.Bounds.Y + 1) }
"telas: " + ((1..$screens.Count | ForEach-Object { $sc = $screens[$_ - 1]; "$_ = $($sc.Bounds.Width)x$($sc.Bounds.Height) em ($($sc.Bounds.X),$($sc.Bounds.Y)) a $([int][Math]::Round((ScreenZoom $sc) * 100))%$(if ($sc.Primary) { ' principal' })" }) -join "; ")
"tela do jogo: Tela $gameNumber ($($game.Bounds.Width)x$($game.Bounds.Height) em ($($game.Bounds.X),$($game.Bounds.Y)) a $([int][Math]::Round((ScreenZoom $game) * 100))%); principal: $($primary.Bounds.Width)x$($primary.Bounds.Height) a $([int][Math]::Round((ScreenZoom $primary) * 100))%"

# Pasta de dados temporária: "Na tela do jogo" (o padrão), a pergunta ainda não feita, e três overlays salvos na principal.
$d = Join-Path $env:TEMP ("pitwall-gamescreen-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force (Join-Path $d "profiles") | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
[IO.File]::WriteAllText((Join-Path $d "settings.json"), '{ "schemaVersion": 2, "onboardingDone": true, "language": "Portuguese", "startup": { "startMinimized": false, "closeToTray": false }, "updates": { "auto": false }, "notifications": { "updates": false, "supportReminder": false } }', $utf8)
$pb = $primary.Bounds
$device = ($primary.DeviceName | ConvertTo-Json)
function Placed([string]$id, [double]$relX, [double]$relY) {
  $rx = $relX.ToString([Globalization.CultureInfo]::InvariantCulture); $ry = $relY.ToString([Globalization.CultureInfo]::InvariantCulture)
  """$id"": { ""enabled"": true, ""showIn"": ""Practice, Qualify, Race"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": { ""monitorDevice"": $device, ""monitorX"": $($pb.X), ""monitorY"": $($pb.Y), ""monitorWidth"": $($pb.Width), ""monitorHeight"": $($pb.Height), ""relX"": $rx, ""relY"": $ry } }"
}
$ov = @((Placed "standings" 0.02 0.05), (Placed "relative" 0.8 0.05), (Placed "radar" 0.45 0.45)) -join ", "
[IO.File]::WriteAllText((Join-Path $d "profiles\Padrão.json"), "{ ""schemaVersion"": $profileSchema, ""name"": ""Padrão"", ""overlays"": { $ov }, ""radar"": { ""appear"": ""Always"" } }", $utf8)
[xml]$resx = [IO.File]::ReadAllText((Join-Path $Root "src\PitWall.UI\Localization\Strings.resx"), [Text.Encoding]::UTF8)
$texts = @{}; foreach ($entry in $resx.root.data) { $texts[[string]$entry.name] = [string]$entry.value }
$promptText = $texts["Screen.Prompt"] -replace '\{0\}', "$gameNumber"

$fake = $null; $sim = $null; $app = $null; $ok = $true
$fakeOut = Join-Path $d "fake-game.out.txt"; $fakeErr = Join-Path $d "fake-game.err.txt"
try {
  # O caminho entre aspas: o Start-Process do PowerShell 5.1 junta os argumentos com espaço e não põe aspas, e a pasta
  # do repositório tem espaço ("Projetos Tech"). Sem elas, o -File recebia só "…\Projetos" e a janela de mentira não
  # abria (2026-11-16: a faixa não apareceu e o log não teve "Jogo na tela"). A saída dela fica em arquivo.
  $fakeScript = '"' + (Join-Path $PSScriptRoot "fake-game.ps1") + '"'
  $fake = Start-Process powershell -ArgumentList @("-NoProfile", "-ExecutionPolicy", "Bypass", "-File", $fakeScript, "-Monitor", "$gameNumber", "-Seconds", "300") -PassThru -RedirectStandardOutput $fakeOut -RedirectStandardError $fakeErr
  $fakeWindow = WaitFor { [GameScreenQa]::SimGameWindow("PitWallSimGame-sim") } 20000
  if ($fakeWindow) {
    $fakeScreen = [System.Windows.Forms.Screen]::FromPoint((New-Object System.Drawing.Point ([int](($fakeWindow.L + $fakeWindow.R) / 2)), ([int](($fakeWindow.T + $fakeWindow.B) / 2))))
    "janela de mentira 'PitWallSimGame-sim': aberta, $($fakeWindow.R - $fakeWindow.L)x$($fakeWindow.B - $fakeWindow.T) em ($($fakeWindow.L),$($fakeWindow.T)), na $($fakeScreen.DeviceName)"
    if ($fakeScreen.DeviceName -ne $game.DeviceName) { "  a janela não está na tela do jogo ($($game.DeviceName))"; $ok = $false; return }
  } else { "janela de mentira 'PitWallSimGame-sim': NÃO achada em 20 s (visível e não minimizada, como o conector procura)"; $ok = $false; return }
  $psi = New-Object System.Diagnostics.ProcessStartInfo $simExe
  $psi.Arguments = "300 1 85"; $psi.UseShellExecute = $false; $psi.CreateNoWindow = $true; $psi.WorkingDirectory = Split-Path -Parent $simExe
  $psi.EnvironmentVariables["PITWALL_SDK_SUFFIX"] = "-sim"
  $sim = [Diagnostics.Process]::Start($psi)
  Start-Sleep -Seconds 2
  $env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $d; $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
  $app = Start-Process $appExe -PassThru
  Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL

  $main = WaitFor { Windows $app.Id | Where-Object { $_.Current.Name -eq $texts["App.Name"] } | Select-Object -First 1 } 20000
  if (-not $main) { "janela principal não encontrada"; $ok = $false; return }
  # O perfil do roteiro tem de ter sido lido: um "Perfil novo" no log quer dizer que o arquivo não abriu (em 2026-11-16 o
  # "Mostrar em" Always, que não existe, fez o app criar um perfil do zero, só com o Standings e sem posição salva).
  Start-Sleep -Seconds 1
  $fresh = @(Get-Content (Join-Path $d "logs\*.log") -Encoding UTF8 -ErrorAction SilentlyContinue | Select-String "Perfil novo")
  "perfil do roteiro lido: $(if ($fresh.Count -eq 0) { 'sim' } else { 'NÃO (o app criou um perfil novo)' })"
  if ($fresh.Count -gt 0) { $ok = $false; return }
  $before = @(OverlayScreens $app.Id)
  "antes: " + (($before | ForEach-Object { "$($_.Id) na $(if ($_.Screen) { $_.Screen.DeviceName } else { '(não visível)' })" }) -join "; ")
  $banner = WaitFor { $main.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $promptText))) } 30000
  "faixa ""$promptText"": $(if ($banner) { 'apareceu' } else { 'NÃO apareceu em 30 s' })"
  # A prova de que o conector do app achou a janela: o "Jogo na tela …" que o OverlayScreenService grava quando o
  # FindGameWindow devolve um retângulo, com a tela do jogo.
  $found = @(Get-Content (Join-Path $d "logs\*.log") -Encoding UTF8 -ErrorAction SilentlyContinue | Select-String "Jogo na tela")
  $foundLine = if ($found.Count -gt 0) { $found[-1].Line -replace '^\S+ ', '' } else { "" }
  "conector achou o jogo: $(if ($foundLine) { $foundLine } else { 'NÃO (sem "Jogo na tela" no log)' })"
  if (-not $foundLine -or -not $foundLine.Contains($game.DeviceName)) { $ok = $false }
  $mr = $main.Current.BoundingRectangle
  Shot "gamescreen-1-faixa" ([System.Drawing.Rectangle]::new([int]$mr.X, [int]$mr.Y, [int]$mr.Width, [int]$mr.Height))
  if (-not $banner) { $ok = $false; return }
  if (-not $Answer) { "sem -Answer: para aqui (a faixa fica sem resposta)"; return }

  $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
  $buttonId = [System.Windows.Automation.ControlType]::Button.Id
  $yes = $null
  foreach ($found in $main.FindAll($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $texts["Screen.PromptYes"])))) {
    $node = $found
    for ($up = 0; $up -le 3 -and $node -and $node.Current.ControlType.Id -ne $buttonId; $up++) { $node = $walker.GetParent($node) }
    if ($node -and $node.Current.ControlType.Id -eq $buttonId) { $yes = $node; break }
  }
  if (-not $yes) { "botão ""$($texts["Screen.PromptYes"])"" não encontrado"; $ok = $false; return }
  # A medida de antes, já com os overlays desenhados (a faixa só aparece depois do jogo conectado).
  $before = @(OverlayScreens $app.Id)
  $yes.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
  Start-Sleep -Seconds 3
  $after = @(OverlayScreens $app.Id)
  "depois: " + (($after | ForEach-Object { "$($_.Id) na $(if ($_.Screen) { $_.Screen.DeviceName } else { '(não visível)' })" }) -join "; ")
  $wrong = @($after | Where-Object { -not $_.Screen -or $_.Screen.DeviceName -ne $game.DeviceName })
  "janelas na tela do jogo: $($after.Count - $wrong.Count) de $($after.Count)"
  if ($wrong.Count -gt 0) { $ok = $false }
  # A distância da borda (decisão do Guilherme de 2026-11-16): em cada eixo, a mesma âncora antes e depois; preso a uma
  # borda, o mesmo vão vezes a escala do Windows nova ÷ antiga (docs/05 §5.23; L.34: da 2K a 100 % para a 1080p a 150 %,
  # 32 vira 48), com 2 px de folga para o arredondamento; no meio, o mesmo centro relativo (0,2 % de folga). O tamanho
  # também acompanha a escala: o lógico (o físico ÷ a escala) fica o mesmo, com 2 px mais 2 % de folga (abaixo).
  foreach ($a in $after) {
    $b = $before | Where-Object { $_.Id -eq $a.Id } | Select-Object -First 1
    if (-not $b -or -not $b.Screen -or -not $a.Screen) { "  $($a.Id): sem medida antes ou depois"; $ok = $false; continue }
    $bw = $b.Screen.WorkingArea; $aw = $a.Screen.WorkingArea
    $zoomBefore = ScreenZoom $b.Screen; $zoomAfter = ScreenZoom $a.Screen
    $factor = $zoomAfter / $zoomBefore
    $axes = @(
      @{ B = (Anchor $b.L $b.R $bw.X $bw.Width); A = (Anchor $a.L $a.R $aw.X $aw.Width); Start = "da esquerda"; End = "da direita" },
      @{ B = (Anchor $b.T $b.B $bw.Y $bw.Height); A = (Anchor $a.T $a.B $aw.Y $aw.Height); Start = "do alto"; End = "de baixo" })
    $texts2 = @(); $same = $true
    foreach ($axis in $axes) {
      $tolerance = if ($axis.B.Kind -eq "meio") { 0.002 } else { 2 }
      $want = if ($axis.B.Kind -eq "meio") { $axis.B.Value } else { [Math]::Round($axis.B.Value * $factor) }
      if ($axis.B.Kind -ne $axis.A.Kind -or [Math]::Abs($want - $axis.A.Value) -gt $tolerance) { $same = $false }
      $texts2 += "$(AxisText $axis.B $axis.Start $axis.End) -> $(AxisText $axis.A $axis.Start $axis.End)$(if ($axis.B.Kind -ne 'meio' -and $factor -ne 1) { " (esperado $want)" })"
    }
    $logicalBefore = "$([int][Math]::Round(($b.R - $b.L) / $zoomBefore))×$([int][Math]::Round(($b.B - $b.T) / $zoomBefore))"
    $logicalAfter = "$([int][Math]::Round(($a.R - $a.L) / $zoomAfter))×$([int][Math]::Round(($a.B - $a.T) / $zoomAfter))"
    # O tamanho lógico com folga de 2 px mais 2 %: na tela com outra escala o WPF mede o conteúdo de novo, com os textos e
    # o arredondamento de layout no grão de pixel dela, e o tamanho lógico muda uns pixels (na 1ª rodada a 125 %, em
    # 2026-11-27: o Standings de 778×270 para 783×266, o Relative de 439×284 para 442×284). Não é o app errando a escala
    # (aí seriam 25 % de diferença); o vão até a borda presa continua exato (2 px de folga do arredondamento, acima).
    $bw = ($b.R - $b.L) / $zoomBefore; $bh = ($b.B - $b.T) / $zoomBefore
    $sizeSame = [Math]::Abs($bw - ($a.R - $a.L) / $zoomAfter) -le (2 + 0.02 * $bw) -and [Math]::Abs($bh - ($a.B - $a.T) / $zoomAfter) -le (2 + 0.02 * $bh)
    if (-not $sizeSame) { $same = $false }
    "  $($a.Id): $($texts2 -join '; '); tamanho lógico $logicalBefore -> $logicalAfter, Windows $([int][Math]::Round($zoomBefore * 100))% -> $([int][Math]::Round($zoomAfter * 100))% ($(if ($same) { 'ok' } else { 'DIFERENTE' }))"
    if (-not $same) { $ok = $false }
  }
  # O que vale para a próxima abertura: a posição salva no perfil, na tela do jogo.
  $saved = (Get-Content (Join-Path $d "profiles\Padrão.json") -Raw -Encoding UTF8 | ConvertFrom-Json).overlays
  $savedWrong = @(@("standings", "relative", "radar") | Where-Object { $saved.$_.placement.monitorDevice -ne $game.DeviceName })
  "posições salvas na tela do jogo: $(3 - $savedWrong.Count) de 3$(if ($savedWrong.Count -gt 0) { ' (fora: ' + ($savedWrong -join ', ') + ')' })"
  if ($savedWrong.Count -gt 0) { $ok = $false }
  $backup = @(Get-ChildItem (Join-Path $d "backups") -Filter "*-antes-da-tela.pwhud" -ErrorAction SilentlyContinue)
  "backup antes de trazer: $($backup.Count) (esperado 1)"
  if ($backup.Count -ne 1) { $ok = $false }
  $done = (Get-Content (Join-Path $d "settings.json") -Raw -Encoding UTF8 | ConvertFrom-Json).overlayScreen.gamePromptDone
  "pergunta marcada como feita: $done"
  if ($done -ne $true) { $ok = $false }
  $stillThere = $main.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $promptText)))
  "faixa depois de responder: $(if ($stillThere) { 'ainda na tela (FALHA)' } else { 'sumiu' })"
  if ($stillThere) { $ok = $false }
  Shot "gamescreen-2-janela" ([System.Drawing.Rectangle]::new([int]$mr.X, [int]$mr.Y, [int]$mr.Width, [int]$mr.Height))
  Shot "gamescreen-3-tela-do-jogo" $game.Bounds
}
finally {
  if ($d -and (Test-Path (Join-Path $d "logs"))) {
    "--- log:"; Get-Content (Join-Path $d "logs\*.log") -Encoding UTF8 | Select-String "Jogo na tela|trazidos|Trazer todos|Tela dos overlays|ERR|WRN|FTL" | ForEach-Object { $_.Line -replace '^\S+ ', '' }
  }
  foreach ($proc in @($app, $sim, $fake)) { if ($proc -and -not $proc.HasExited) { $proc.Kill(); $proc.WaitForExit(5000) | Out-Null } }
  # A janela de mentira é do PowerShell filho (com o console dele à vista: escondido, o Windows esconderia a janela também).
  Start-Sleep -Milliseconds 500
  # Na falha, o log inteiro, o settings.json, o perfil e a saída da janela de mentira ficam em -S antes de a pasta
  # temporária ser apagada (só arquivos de teste: a pasta é a temporária do roteiro, nunca a real).
  if (-not $ok -and $d -and (Test-Path $d)) {
    $keep = Join-Path $S ("gamescreen-falha-" + (Get-Date -Format "yyyyMMdd-HHmmss"))
    New-Item -ItemType Directory -Force $keep | Out-Null
    foreach ($item in @("logs", "settings.json", "profiles", "fake-game.out.txt", "fake-game.err.txt")) {
      $from = Join-Path $d $item
      if (Test-Path $from) { Copy-Item -Recurse -Force $from $keep }
    }
    "guardado para conferir: $keep"
  }
  Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue
  "RESULTADO: $(if ($ok) { 'OK' } else { 'FALHOU' })"
}
