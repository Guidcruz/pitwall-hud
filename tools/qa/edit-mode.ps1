param([string]$Root = (Split-Path -Parent (Split-Path -Parent $PSScriptRoot)), [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Config = "Debug",
  [switch]$OnlyGrid, [double]$Scale = 0, [string]$Pack = "", [string]$Monitor = "", [switch]$Cross)
# Modo edição na tela (sem o jogo: os overlays mostram a cena de exemplo): fundo só no monitor com overlays, grade,
# guias ao arrastar o Standings até encostar no Relative, setas e Ctrl+Z pelo teclado, "Padrão", e as posições
# salvas ao sair. Pasta de dados temporária, servidor desligado. Usa o mouse e o teclado de verdade: não mexa neles.
# Depois da foto da grade, lista cada janela de overlay (o corpo, sem a margem do modo edição) e os pares que se
# cruzam, com a área: o perfil é novo e sem posição salva, então são as posições padrão com os tamanhos reais.
# -OnlyGrid: entra no modo edição pelo botão da janela principal (UI Automation), minimiza a janela, tira a foto, lista
# e fecha; não usa o mouse nem o teclado. A escala dos 9 overlays no perfil do roteiro é a de um perfil novo na tela dos
# overlays (docs/05 §5.23, a regra de 2026-11-27: 85 % × altura lógica ÷ 1080, no passo de 5 %, com o piso de 0,85 na
# escala do overlay vezes a do Windows e o teto de 100 %), a mesma para onde volta o "Padrão"; -Scale 0.9 (de 0.5 a
# 1.15, no passo de 0.05) grava outra.
# -Pack Minimal, Essential ou Complete: liga só os overlays do pacote (L.16; os outros ficam como fantasmas desligados)
# e grava o pacote no perfil; o Complete grava também o "tudo ligado" de tools\qa\pack-complete.json (o mesmo do
# PackDefaults, conferido no OverlayPacksTests). As sobreposições contam só os overlays do pacote. Sem -Pack, os 9
# ligados com os padrões de fábrica, como antes.
# -Monitor 2 ou -Monitor 1920x1080: a tela dos overlays deste teste (L.20), sem trocar a principal do Windows. O número é
# o da lista do app (Configurações › Tela dos overlays: a principal é a Tela 1, as outras da esquerda para a direita);
# o tamanho, em pixels do Windows, precisa ser de uma tela só. Vai para o settings.json da pasta temporária ("overlayScreen"
# com a tela escolhida), e as fotos, a lista e a conta das sobreposições passam a ser dessa tela, como a escala de um
# perfil novo (sem -Scale). Sem -Monitor, a principal, como antes.
# Escala do Windows acima de 100 % (L.34): a margem do modo edição (14 dos lados, 34 em cima), o passo das setas (8 com
# Shift) e a atração das guias são lógicos, e o roteiro os multiplica pela escala da tela. O fundo do modo edição tem de
# ter o retângulo exato da tela (com outra escala, o Windows sugere um retângulo maior ou menor). -Cross (sem -OnlyGrid):
# no fim, arrasta o Standings da tela dos overlays para a principal e de volta, e confere que o tamanho lógico não muda
# (o físico acompanha a escala de cada tela), que o corpo acompanha o mouse (até 8 lógicos de encaixe) e que a principal
# ganha um fundo do tamanho dela. Precisa de -Monitor numa tela que não seja a principal e que encoste nela por um lado
# inteiro: à esquerda, à direita, acima ou abaixo (L.40; o lado sai da posição da tela, e a tela do -Monitor 1920x1080 é
# achada pelo tamanho). Cada arrasto do -Cross é medido (a piscada da L.40): a janela amostrada a cada milissegundo e a
# etiqueta lida a cada passo do mouse; reprova a escala da janela trocando mais de uma vez num sentido, a altura da
# janela mudando com o botão apertado ou mais de uma vez, o tamanho lógico da etiqueta mudando e, depois de soltar, a
# janela fora da escala da tela com a maior parte do corpo. Depois do "de volta", a varredura da divisa: o Standings
# atravessa a divisa devagar até ficar inteiro na principal e volta, cada sentido medido; as amostras ficam em
# <S>\arrasto-*.csv. No fim (tela à esquerda ou à direita), o Delta encaixado na borda direita da tela da esquerda, com
# a etiqueta passando para a outra (o corpo numa tela, a janela na outra: o B1 da 2ª rodada da revisão), e depois levado
# para dentro da tela da direita: tem de terminar na escala dela, com o mesmo tamanho lógico.
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere): numa versão antiga, a migração
# mudaria os padrões de fábrica (a v4 liga a conta do Combustível).
$profileSchema = 5
if ($Scale -ne 0 -and ($Scale -lt 0.5 -or $Scale -gt 1.15 -or [Math]::Abs($Scale / 0.05 - [Math]::Round($Scale / 0.05)) -gt 1e-6)) { "-Scale aceita de 0.5 a 1.15, no passo de 0.05 (sem -Scale: a de um perfil novo)"; return }
# Os overlays de cada pacote (OverlayPacks.Ids; o OverlayPacksTests confere estas linhas).
$packIds = @{
  "Minimal" = @("standings", "relative", "radar")
  "Essential" = @("standings", "relative", "fuel", "radar", "map")
  "Complete" = @("standings", "relative", "inputs", "fuel", "session", "delta", "radar", "map", "sectors")
}
if ($Pack -and -not $packIds.ContainsKey($Pack)) { "-Pack aceita Minimal, Essential ou Complete"; return }
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { "iRacing aberto: abortado"; return }
if (Get-Process -Name "PitWallHUD" -ErrorAction SilentlyContinue) { "PitWall HUD já aberto: feche-o antes"; return }
# Recompila o app no -Config antes da foto: em 2026-11-16 a foto saiu com um build velho da main (L.17).
"compilando o app ($Config)..."
$build = & dotnet build (Join-Path $Root "src\PitWall.App\PitWall.App.csproj") -c $Config --nologo -v q 2>&1
if ($LASTEXITCODE -ne 0) { $build | Select-Object -Last 20; "build falhou: abortado"; return }
New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName System.Drawing, UIAutomationClient, UIAutomationTypes, System.Windows.Forms, WindowsBase
Add-Type @"
using System; using System.Runtime.InteropServices;
public static class Z44 {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 [DllImport("user32.dll")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint flags);
 [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(PT p, uint flags);
 [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr m, int type, out uint x, out uint y);
 [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
 [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
 [DllImport("user32.dll")] public static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);
 [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
 [DllImport("user32.dll")] public static extern uint GetDpiForWindow(IntPtr h);
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
 // L.40: uma amostra da janela de um overlay no arrasto (o retângulo e a escala que o Windows deu a ela).
 public struct Sample { public long Ms; public int Step; public bool Down; public int L, T, W, H; public uint Dpi; }
 // Amostra a janela a cada milissegundo durante ms milissegundos (a piscada pode durar um quadro só).
 public static void Watch(IntPtr h, int ms, int step, bool down, System.Diagnostics.Stopwatch clock, System.Collections.Generic.List<Sample> into) {
  long end = clock.ElapsedMilliseconds + ms; long last = -1;
  while (clock.ElapsedMilliseconds < end) {
   long now = clock.ElapsedMilliseconds;
   if (now == last) { System.Threading.Thread.SpinWait(200); continue; }
   last = now; RECT r; GetWindowRect(h, out r);
   Sample s = new Sample(); s.Ms = now; s.Step = step; s.Down = down; s.L = r.L; s.T = r.T; s.W = r.R - r.L; s.H = r.B - r.T; s.Dpi = GetDpiForWindow(h);
   into.Add(s); } } }
"@
[Z44]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
function Shot([string]$name, [int]$x, [int]$y, [int]$w, [int]$h) {
  $bmp = New-Object System.Drawing.Bitmap $w, $h; $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($x, $y, 0, 0, $bmp.Size); $bmp.Save("$S\$name.png"); $g.Dispose(); $bmp.Dispose(); "foto: $name.png"
}
function Key([byte]$vk, [bool]$down) { [Z44]::keybd_event($vk, 0, $(if ($down) { 0 } else { 2 }), [UIntPtr]::Zero) }
function Hotkey([byte[]]$mods, [byte]$vk) { foreach ($m in $mods) { Key $m $true }; Key $vk $true; Start-Sleep -Milliseconds 60; Key $vk $false; foreach ($m in $mods) { Key $m $false } }
function Windows($procId) { $AE::RootElement.FindAll($TS::Children, (New-Object System.Windows.Automation.PropertyCondition($AE::ProcessIdProperty, $procId))) }
function Rect($el) { $r = New-Object Z44+RECT; [Z44]::GetWindowRect([IntPtr]$el.Current.NativeWindowHandle, [ref]$r) | Out-Null; $r }
function Overlay($procId, [string]$id) { Windows $procId | Where-Object { $_.Current.Name -eq $id } | Select-Object -First 1 }
function Coords($el) { ($el.FindAll($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Text))) | ForEach-Object { $_.Current.Name } | Where-Object { $_ -like "x *" }) -join "" }
function Click([int]$x, [int]$y) { [Z44]::SetCursorPos($x, $y) | Out-Null; Start-Sleep -Milliseconds 150; [Z44]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80; [Z44]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero) }
# Escala do Windows (1,0 = 100 %) do monitor de uma janela ou de um ponto.
function Zoom([IntPtr]$hmon) { $dpiX = [uint32]96; $dpiY = [uint32]96; [Z44]::GetDpiForMonitor($hmon, 0, [ref]$dpiX, [ref]$dpiY) | Out-Null; $dpiX / 96.0 }
function ZoomAt([int]$x, [int]$y) { $p = New-Object Z44+PT; $p.X = $x; $p.Y = $y; Zoom ([Z44]::MonitorFromPoint($p, 2)) }
# A escala de um perfil novo numa tela (InitialOverlayScale.For, docs/05 §5.23; a regra de 2026-11-27): 85 % × altura
# lógica ÷ 1080 no passo de 5 % mais perto; o piso, escala × escala do Windows ≥ 0,85, no passo de cima; o teto, 100 %.
# Aqui é uma cópia da conta, porque o roteiro grava o perfil antes de abrir o app (não há log para ler). A fonte é o
# InitialOverlayScaleTests: mudou a regra lá, muda aqui (o passo "Padrão" falha se as duas discordarem).
function InitialScale([int]$heightPx, [double]$zoom) {
  if ($heightPx -le 0 -or $zoom -le 0) { return 1.0 }
  $byHeight = [Math]::Round(0.85 * ($heightPx / $zoom) / 1080 / 0.05, [MidpointRounding]::AwayFromZero) * 0.05
  $floor = [Math]::Ceiling(0.85 / $zoom / 0.05 - 1e-9) * 0.05
  [Math]::Round([Math]::Min(1.0, [Math]::Max($byHeight, $floor)), 2)
}
# O corpo de cada janela de overlay visível, em pixels físicos, e o canto da área útil do monitor dela. Com o conteúdo
# do overlay na tela, o retângulo dele pelo UI Automation (o elemento Custom de dentro, do tamanho do corpo); no
# fantasma, que não tem esse elemento, a janela menos a margem do modo edição (OverlayWindow.BodyOrigin: 14 lógicos
# dos lados e embaixo e 34 em cima). Com escala não inteira a margem da direita e a de baixo não são a da esquerda e a
# de cima: na 1ª rodada a 125 % (2026-11-27), 14 × 1,25 = 17,5 dava 18 à esquerda e 17 à direita (o WPF arredonda o
# tamanho da janela à parte), e a borda direita do Standings saía 1 pixel antes da verdadeira ("grudou: False" com os
# dois encostados; o Delta pelo UI Automation tinha 358 de largura, pela margem 357).
$overlayIds = @("standings", "relative", "inputs", "inputs.trace", "inputs.pedals", "inputs.wheel", "fuel", "session", "delta", "radar", "map", "sectors")
$customType = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Custom)
function BodyOf($el) {
  $hwnd = [IntPtr]$el.Current.NativeWindowHandle
  $r = New-Object Z44+RECT; [Z44]::GetWindowRect($hwnd, [ref]$r) | Out-Null
  $zoom = Zoom ([Z44]::MonitorFromWindow($hwnd, 2))
  $work = [System.Windows.Forms.Screen]::FromHandle($hwnd).WorkingArea
  $content = $null
  try { $content = $el.FindFirst($TS::Descendants, $customType) } catch { }
  $box = if ($content) { $content.Current.BoundingRectangle } else { [System.Windows.Rect]::Empty }
  if (-not $box.IsEmpty -and $box.Width -gt 0 -and $box.Height -gt 0) {
    $x = [int][Math]::Round($box.X); $y = [int][Math]::Round($box.Y)
    $w = [int][Math]::Round($box.X + $box.Width) - $x; $h = [int][Math]::Round($box.Y + $box.Height) - $y
    $how = "conteúdo"
  } else {
    $side = [int][Math]::Round(14 * $zoom); $top = [int][Math]::Round(34 * $zoom)
    $x = $r.L + $side; $y = $r.T + $top; $w = $r.R - $r.L - 2 * $side; $h = $r.B - $r.T - $top - $side
    $how = "margem"
  }
  [pscustomobject]@{ X = $x; Y = $y; W = $w; H = $h; Zoom = $zoom; WorkX = $work.X; WorkY = $work.Y; How = $how }
}
function Bodies($procId) {
  $all = @(Windows $procId)
  foreach ($oid in $overlayIds) {
    $el = $all | Where-Object { $_.Current.Name -eq $oid } | Select-Object -First 1
    if (-not $el) { continue }
    if (-not [Z44]::IsWindowVisible([IntPtr]$el.Current.NativeWindowHandle)) { continue }
    $b = BodyOf $el
    [pscustomobject]@{ Id = $oid; X = $b.X; Y = $b.Y; W = $b.W; H = $b.H; Zoom = $b.Zoom; WorkX = $b.WorkX; WorkY = $b.WorkY; How = $b.How }
  }
}
# Uma linha por corpo: físico (na tela) e lógico (como a etiqueta do modo edição: a partir do canto da área útil).
function BodyLine($b) {
  "  {0,-14} físico ({1},{2}) {3}×{4} · lógico ({5},{6}) {7}×{8} · Windows {9}%" -f $b.Id, $b.X, $b.Y, $b.W, $b.H,
    [int][Math]::Round(($b.X - $b.WorkX) / $b.Zoom), [int][Math]::Round(($b.Y - $b.WorkY) / $b.Zoom),
    [int][Math]::Round($b.W / $b.Zoom), [int][Math]::Round($b.H / $b.Zoom), [int][Math]::Round($b.Zoom * 100)
}
# Os pares de corpos que se cruzam, com o retângulo em comum (pixels físicos).
function Crossings($list) {
  $items = @($list)
  for ($ia = 0; $ia -lt $items.Count; $ia++) {
    for ($ib = $ia + 1; $ib -lt $items.Count; $ib++) {
      $one = $items[$ia]; $two = $items[$ib]
      $left = [Math]::Max($one.X, $two.X); $right = [Math]::Min($one.X + $one.W, $two.X + $two.W)
      $upper = [Math]::Max($one.Y, $two.Y); $lower = [Math]::Min($one.Y + $one.H, $two.Y + $two.H)
      if ($right -gt $left -and $lower -gt $upper) {
        [pscustomobject]@{ A = $one.Id; B = $two.Id; X = $left; Y = $upper; W = $right - $left; H = $lower - $upper; Area = ($right - $left) * ($lower - $upper) }
      }
    }
  }
}

# As telas na numeração do app (ScreenList.Ordered: a principal primeiro, depois pela borda esquerda e pela de cima), em
# pixels físicos (o roteiro já declarou a escala por monitor). -Monitor escolhe uma delas; sem ele, a principal.
$screens = @([System.Windows.Forms.Screen]::AllScreens | Sort-Object @{ Expression = { -not $_.Primary } }, @{ Expression = { $_.Bounds.X } }, @{ Expression = { $_.Bounds.Y } })
"telas (numeração do app): " + ((1..$screens.Count | ForEach-Object { $sb = $screens[$_ - 1].Bounds; "$_ = $($sb.Width)x$($sb.Height) em ($($sb.X),$($sb.Y)) a $([int][Math]::Round((ZoomAt ($sb.X + 1) ($sb.Y + 1)) * 100))%$(if ($screens[$_ - 1].Primary) { ' principal' })" }) -join "; ")
$chosen = [System.Windows.Forms.Screen]::PrimaryScreen
if ($Monitor) {
  if ($Monitor -match '^\d+$') {
    $index = [int]$Monitor
    if ($index -lt 1 -or $index -gt $screens.Count) { "-Monitor ${Monitor}: há $($screens.Count) telas"; return }
    $chosen = $screens[$index - 1]
  } elseif ($Monitor -match '^(\d+)[xX×](\d+)$') {
    $mw = [int]$Matches[1]; $mh = [int]$Matches[2]
    $found = @($screens | Where-Object { $_.Bounds.Width -eq $mw -and $_.Bounds.Height -eq $mh })
    if ($found.Count -ne 1) { "-Monitor ${Monitor}: $($found.Count) telas com esse tamanho (precisa ser uma)"; return }
    $chosen = $found[0]
  } else { "-Monitor aceita o número da tela (1 = a principal) ou o tamanho, como 5120x1440"; return }
}
if ($Cross -and ($OnlyGrid -or -not $Monitor -or $chosen.Primary)) { "-Cross precisa de -Monitor numa tela que não seja a principal, e sem -OnlyGrid"; return }
$overlayScale = if ($Scale -gt 0) { $Scale } else { InitialScale $chosen.Bounds.Height (ZoomAt ($chosen.Bounds.X + 1) ($chosen.Bounds.Y + 1)) }

$d = Join-Path $env:TEMP ("pitwall-edit-" + [Guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Force (Join-Path $d "profiles") | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
# -OnlyGrid abre a janela principal (em português, para achar o botão "Modo edição" pelo texto do .resx).
$settingsJson = if ($OnlyGrid) {
  '{ "schemaVersion": 2, "onboardingDone": true, "language": "Portuguese", "startup": { "startMinimized": false, "closeToTray": false }, "updates": { "auto": false }, "notifications": { "updates": false, "supportReminder": false } }'
} else { '{ "schemaVersion": 2, "onboardingDone": true, "startup": { "startMinimized": true, "closeToTray": false } }' }
if ($Monitor) {
  # A tela escolhida como o app grava (OverlayScreenSettings: nome e retângulo; o identificador fica de fora, e o app acha
  # a tela pelo nome e retângulo). A pergunta da tela do jogo fica marcada como feita: aqui não há jogo.
  $cb = $chosen.Bounds
  $screenJson = @{ mode = "Monitor"; gamePromptDone = $true; monitor = @{ device = $chosen.DeviceName; x = $cb.X; y = $cb.Y; width = $cb.Width; height = $cb.Height } } | ConvertTo-Json -Compress
  $settingsJson = $settingsJson.Substring(0, $settingsJson.LastIndexOf('}')) + ", ""overlayScreen"": $screenJson }"
}
[IO.File]::WriteAllText((Join-Path $d "settings.json"), $settingsJson, $utf8)
$scaleText = ([double]$overlayScale).ToString([Globalization.CultureInfo]::InvariantCulture)
$ov = (@("standings","relative","inputs","fuel","session","delta","radar","map","sectors") | ForEach-Object {
  $on = if (-not $Pack -or $packIds[$Pack] -contains $_) { "true" } else { "false" }
  """$_"": { ""enabled"": $on, ""showIn"": ""Practice, Qualify, Race"", ""scale"": $scaleText, ""opacityOverride"": null, ""placement"": null }" }) -join ", "
# O pacote e, no Completo, a configuração de cada overlay (o objeto do pack-complete.json, sem as chaves de fora).
$packJson = ""
if ($Pack) { $packJson = ", ""pack"": ""$Pack""" }
if ($Pack -eq "Complete") {
  $complete = [IO.File]::ReadAllText((Join-Path $PSScriptRoot "pack-complete.json"), [Text.Encoding]::UTF8).Trim()
  $packJson += ", " + $complete.Substring(1, $complete.Length - 2).Trim()
}
[IO.File]::WriteAllText((Join-Path $d "profiles\Padrão.json"), "{ ""schemaVersion"": $profileSchema, ""name"": ""Padrão"", ""overlays"": { $ov }$packJson }", $utf8)
"pacote: $(if ($Pack) { $Pack } else { 'nenhum (os 9 ligados, padrões de fábrica)' })"
[xml]$resx = [IO.File]::ReadAllText((Join-Path $Root "src\PitWall.UI\Localization\Strings.resx"), [Text.Encoding]::UTF8)
$texts = @{}; foreach ($entry in $resx.root.data) { $texts[[string]$entry.name] = [string]$entry.value }
$exe = Join-Path $Root "src\PitWall.App\bin\$Config\net10.0-windows\PitWallHUD.exe"
$env:PITWALL_SDK_SUFFIX = "-sim"; $env:PITWALL_DATA_DIR = $d; $env:PITWALL_UPDATE_URL = "http://127.0.0.1:1/releases"
$app = if ($OnlyGrid) { Start-Process $exe -PassThru } else { Start-Process $exe -ArgumentList "--autostart" -PassThru }
Remove-Item Env:\PITWALL_SDK_SUFFIX, Env:\PITWALL_DATA_DIR, Env:\PITWALL_UPDATE_URL
$ok = $true
$straddled = $false
try {
  Start-Sleep -Seconds 5
  # A tela dos overlays: a do -Monitor ou a principal.
  $screen = $chosen.Bounds
  $screenWork = $chosen.WorkingArea
  $screenZoom = ZoomAt ($screen.X + 1) ($screen.Y + 1)
  "tela dos overlays$(if ($Monitor) { " (-Monitor $Monitor)" } else { ' (a principal)' }): $($screen.Width)x$($screen.Height) em ($($screen.X),$($screen.Y)) · área útil $($screenWork.Width)x$($screenWork.Height) em ($($screenWork.X),$($screenWork.Y)) · Windows $([int][Math]::Round($screenZoom * 100))% · overlays a $([int][Math]::Round($overlayScale * 100))%$(if ($Scale -le 0) { ' (de um perfil novo nesta tela)' })$(if ($Monitor -and -not $chosen.Primary) { ' · a principal não mudou' })"
  if ($OnlyGrid) {
    # Sem teclado: o botão "Modo edição" da janela principal, por UI Automation; depois a janela é minimizada.
    $main = $null
    for ($try = 0; $try -lt 40 -and -not $main; $try++) {
      $main = Windows $app.Id | Where-Object { $_.Current.Name -eq $texts["App.Name"] } | Select-Object -First 1
      if (-not $main) { Start-Sleep -Milliseconds 500 }
    }
    if (-not $main) { "janela principal não encontrada"; $ok = $false; return }
    $walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
    $buttonId = [System.Windows.Automation.ControlType]::Button.Id
    $editButton = $null
    foreach ($found in $main.FindAll($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, $texts["Head.EditMode"])))) {
      $node = $found
      for ($up = 0; $up -le 3 -and $node -and $node.Current.ControlType.Id -ne $buttonId; $up++) { $node = $walker.GetParent($node) }
      if ($node -and $node.Current.ControlType.Id -eq $buttonId) { $editButton = $node; break }
    }
    if (-not $editButton) { "botão ""$($texts["Head.EditMode"])"" não encontrado"; $ok = $false; return }
    $editButton.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Seconds 1
    $main.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Minimized)
  } else {
    Hotkey @(0x11, 0x10) 0x45  # Ctrl+Shift+E
  }
  Start-Sleep -Seconds 2
  $wins = @(Windows $app.Id)
  $backdrops = @($wins | Where-Object { $r = Rect $_; ($r.R - $r.L) -ge 1900 -and ($r.B - $r.T) -ge 1000 -and $_.Current.Name -eq "" })
  "fundos de tela cheia: $($backdrops.Count) (esperado 1: só o monitor com overlays)"
  if ($backdrops.Count -ne 1) { $ok = $false }
  # L.34: o fundo com o retângulo exato da tela dos overlays, também com outra escala (o Windows sugere outro tamanho).
  function BackdropOn($bounds) {
    @(Windows $app.Id | Where-Object { $_.Current.Name -eq "" } | Where-Object { $r = Rect $_; $cx = [int](($r.L + $r.R) / 2); $cy = [int](($r.T + $r.B) / 2); $cx -ge $bounds.X -and $cx -lt $bounds.Right -and $cy -ge $bounds.Y -and $cy -lt $bounds.Bottom -and ($r.R - $r.L) -ge 400 })
  }
  function BackdropText($el, $bounds) {
    $r = Rect $el
    "$($r.R - $r.L)x$($r.B - $r.T) em ($($r.L),$($r.T)); a tela: $($bounds.Width)x$($bounds.Height) em ($($bounds.X),$($bounds.Y))"
  }
  function BackdropFits($el, $bounds) { $r = Rect $el; $r.L -eq $bounds.X -and $r.T -eq $bounds.Y -and $r.R -eq $bounds.Right -and $r.B -eq $bounds.Bottom }
  $onScreen = @(BackdropOn $chosen.Bounds)
  if ($onScreen.Count -eq 1) {
    $fits = BackdropFits $onScreen[0] $chosen.Bounds
    "fundo da tela dos overlays: $(BackdropText $onScreen[0] $chosen.Bounds) · do tamanho da tela: $fits"
    if (-not $fits) { $ok = $false }
  } else { "fundo da tela dos overlays: $($onScreen.Count) janelas (esperado 1)"; $ok = $false }
  Shot "edit-1-grade" $screen.X $screen.Y $screen.Width $screen.Height

  # Tamanhos reais e sobreposições das posições padrão (perfil novo, nada salvo).
  $bodies = @(Bodies $app.Id)
  "janelas de overlay: $($bodies.Count) (corpo, sem a margem do modo edição)"
  foreach ($body in $bodies) {
    $ghost = $Pack -and -not ($packIds[$Pack] -contains $body.Id -or ($Pack -eq "Complete" -and $body.Id -like "inputs.*"))
    "$(BodyLine $body)$(if ($ghost) { ' · desligado (fantasma)' })"
  }
  # L.20: todos nascem na tela dos overlays (a do -Monitor), não na principal.
  $outside = @($bodies | Where-Object { $_.X -lt $screenWork.X -or $_.Y -lt $screenWork.Y -or ($_.X + $_.W) -gt $screenWork.Right -or ($_.Y + $_.H) -gt $screenWork.Bottom })
  "fora da área útil da tela dos overlays: $($outside.Count)$(if ($outside.Count -gt 0) { ' (' + (($outside | ForEach-Object { $_.Id }) -join ', ') + ')' })"
  if ($outside.Count -gt 0) { $ok = $false }
  "referência do PlacementMath (lógico a 100 %, vezes a escala; a conta usa o maior entre ela e o real): Standings 858×438, Relative 443×314, Inputs 355×132, Combustível 294×421, Session 286×259, Delta 286×91, Radar 160×160, Mapa 307×212, Setores 333×171"
  # Com -Pack, só os overlays do pacote contam (os fantasmas dos desligados não aparecem na corrida).
  $counted = if ($Pack) { @($bodies | Where-Object { $packIds[$Pack] -contains $_.Id -or ($Pack -eq "Complete" -and $_.Id -like "inputs.*") }) } else { $bodies }
  $crossed = @(Crossings $counted)
  "sobreposições: $($crossed.Count)"
  foreach ($c in $crossed) {
    "  {0} × {1}: {2}×{3} = {4} px² físicos, de ({5},{6}) a ({7},{8})" -f $c.A, $c.B, $c.W, $c.H, $c.Area, $c.X, $c.Y, ($c.X + $c.W), ($c.Y + $c.H)
  }
  # docs/04, "Posições padrão": de 1920×1080 a 100 % para cima (em pixels lógicos), nenhum pacote se cobre.
  $completeFits = ($screen.Width / $screenZoom) -ge 1920 -and ($screen.Height / $screenZoom) -ge 1080
  if ($crossed.Count -gt 0) {
    if ($completeFits) { "  (docs/04: nesta tela os overlays $(if ($Pack) { "do $Pack" } else { 'ligados' }) não podem se cobrir)"; $ok = $false }
    else { "  (tela menor que 1920×1080 lógicos: o docs/04 aceita o centro cruzando o Combustível ou o Radar)" }
  }
  if ($OnlyGrid) {
    "--- log:"; Get-Content (Join-Path $d "logs\*.log") -Encoding UTF8 | Select-String "edição|ERR|WRN|FTL" | ForEach-Object { $_.Line -replace '^\S+ ', '' }
    "RESULTADO: $(if ($ok) { 'OK' } else { 'FALHOU' })"
    return
  }

  $std = Overlay $app.Id "standings"; $rel = Overlay $app.Id "relative"
  if (-not $std -or -not $rel) { "overlays não encontrados"; $ok = $false; return }
  # O passo das setas com Shift em pixels da tela (8 lógicos; L.34).
  $nudge = [int][Math]::Round(8 * $screenZoom)
  # O encaixe, como sempre: o Standings arrastado até a borda direita dele ficar a 5 px da esquerda do Relative (deve
  # grudar: a atração é de 8 lógicos). A 150 % (1º teste na tela, 2026-11-27) os dois já nascem sobrepostos (61 px), e
  # levar o Standings até o Relative o fazia cruzar a divisa com a 2K: aí é o Relative que vai, para a direita, até a
  # borda esquerda dele ficar a 5 px da direita do Standings (na tela a 150 %, nenhuma outra borda fica mais perto que
  # esses 5; o Relative passa uns pixels da borda direita da tela e continua contado nela: com a tela à esquerda da
  # principal, esses pixels caem na principal, mas a maior parte dele fica na tela dos overlays, e a escala não troca).
  # As bordas dos corpos pelo BodyOf.
  $sb0 = BodyOf $std; $rb0 = BodyOf $rel
  if (($sb0.X + $sb0.W) -le $rb0.X - 20) {
    $mover = $std; $moverName = "Standings"; $target = $rel; $targetName = "Relative"; $toRight = $true
  } else {
    $mover = $rel; $moverName = "Relative"; $target = $std; $targetName = "Standings"; $toRight = $false
    "encaixe: o Standings e o Relative nascem sobrepostos nesta tela; o Relative vai até a borda direita do Standings"
  }
  $rs = Rect $mover
  $mb0 = BodyOf $mover; $tb0 = BodyOf $target
  $grabX = $mb0.X + [int](40 * $mb0.Zoom); $grabY = $mb0.Y + [int](40 * $mb0.Zoom)
  # Onde soltar: o vão até a borda do alvo (5 px, como sempre) tem de deixar essa borda como a única guia mais perto do
  # que se move. O encaixe do app (SnapMath.Axis) puxa a borda, o centro ou a outra borda do que se move para a linha
  # mais perto entre as da área útil e as de todos os outros overlays, até 8 lógicos (8 × a escala do Windows, em
  # pixels). No teste a 150 % (2026-11-27, no eeb8890), com os overlays a 60 %, a borda direita do Standings a 5 px do
  # Relative deixava o centro dele a 4 px da borda direita do Delta, e o encaixe foi para o Delta ("grudou: False", 9 px
  # entre os dois): o app estava certo, o alvo do roteiro é que não era o mais perto. Agora o roteiro faz a mesma conta e
  # escolhe o vão (5, e depois 4, 3, 2, 1, 6 e 7) em que a borda do alvo é a única mais perto.
  $attraction = 8 * $mb0.Zoom
  $others = @(Bodies $app.Id | Where-Object { $_.Id -ne $(if ($toRight) { "standings" } else { "relative" }) })
  $lines = New-Object System.Collections.Generic.List[int]
  $lines.Add($screenWork.X); $lines.Add($screenWork.X + [Math]::Floor($screenWork.Width / 2)); $lines.Add($screenWork.Right)
  foreach ($o in $others) { $lines.Add($o.X); $lines.Add($o.X + [Math]::Floor($o.W / 2)); $lines.Add($o.X + $o.W) }
  $targetLine = if ($toRight) { $tb0.X } else { $tb0.X + $tb0.W }
  $gap = $null
  foreach ($g in @(5, 4, 3, 2, 1, 6, 7)) {
    $start = if ($toRight) { $targetLine - $g - $mb0.W } else { $targetLine + $g }
    $points = @($start, ($start + [Math]::Floor($mb0.W / 2)), ($start + $mb0.W))
    $best = [double]::MaxValue; $bestLine = $null; $tie = $false
    foreach ($p in $points) {
      foreach ($l in $lines) {
        $dist = [Math]::Abs($l - $p)
        if ($dist -gt $attraction) { continue }
        if ($dist -lt $best) { $best = $dist; $bestLine = $l; $tie = $false } elseif ($dist -eq $best -and $l -ne $bestLine) { $tie = $true }
      }
    }
    if ($bestLine -eq $targetLine -and -not $tie) { $gap = $g; break }
  }
  if ($null -eq $gap) { "encaixe: nenhum vão de 1 a 7 px deixa a borda do $targetName como a guia mais perto; passo não conferido"; $ok = $false; $gap = 5 }
  elseif ($gap -ne 5) { "encaixe: a 5 px outra guia ficava mais perto; o $moverName é solto a $gap px da borda do $targetName" }
  $dx = if ($toRight) { ($tb0.X - $gap) - ($mb0.X + $mb0.W) } else { ($tb0.X + $tb0.W + $gap) - $mb0.X }
  $dy = if ($toRight) { 40 } else { 0 }
  [Z44]::SetCursorPos($grabX, $grabY) | Out-Null; Start-Sleep -Milliseconds 200
  [Z44]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 150
  for ($i = 1; $i -le 20; $i++) { [Z44]::SetCursorPos($grabX + [int]($dx * $i / 20), $grabY + [int]($dy * $i / 20)) | Out-Null; Start-Sleep -Milliseconds 30 }
  Start-Sleep -Milliseconds 400
  Shot "edit-2-guia" $screen.X $screen.Y $screen.Width $screen.Height
  [Z44]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 500
  $rs2 = Rect $mover
  # As bordas dos corpos (o conteúdo pelo UI Automation; BodyOf), e não a janela menos a margem: a 125 % a margem da
  # direita tem 1 pixel a menos que a da esquerda.
  $mb = BodyOf $mover; $tb = BodyOf $target
  if ($toRight) {
    $snapped = ($mb.X + $mb.W) -eq $tb.X
    "arrasto: borda direita do $moverName = $($mb.X + $mb.W) ($($mb.How)) · borda esquerda do $targetName = $($tb.X) ($($tb.How)) · grudou: $snapped · $(Coords $mover)"
  } else {
    $snapped = $mb.X -eq ($tb.X + $tb.W)
    "arrasto: borda esquerda do $moverName = $($mb.X) ($($mb.How)) · borda direita do $targetName = $($tb.X + $tb.W) ($($tb.How)) · grudou: $snapped · $(Coords $mover)"
  }
  if (-not $snapped) { $ok = $false }
  $moverScreen = [System.Windows.Forms.Screen]::FromPoint((New-Object System.Drawing.Point ($mb.X + [int]($mb.W / 2)), ($mb.Y + [int]($mb.H / 2))))
  if ($moverScreen.DeviceName -ne $chosen.DeviceName) { "  o $moverName saiu da tela dos overlays no arrasto ($($moverScreen.DeviceName))"; $ok = $false }

  for ($i = 0; $i -lt 3; $i++) { Hotkey @(0x10) 0x27; Start-Sleep -Milliseconds 120 }  # Shift+→ ×3
  Start-Sleep -Milliseconds 300
  $rs3 = Rect $mover
  "3× Shift+→: x de $($rs2.L) para $($rs3.L) (esperado +$(3 * $nudge), 3 × 8 lógicos a $([int][Math]::Round($screenZoom * 100))%): $(($rs3.L - $rs2.L) -eq 3 * $nudge)"
  if (($rs3.L - $rs2.L) -ne 3 * $nudge) { $ok = $false }
  Hotkey @(0x11) 0x5A  # Ctrl+Z
  Start-Sleep -Milliseconds 400
  $rs4 = Rect $mover
  "Ctrl+Z: x = $($rs4.L) (esperado $($rs2.L)): $($rs4.L -eq $rs2.L)"
  if ($rs4.L -ne $rs2.L) { $ok = $false }
  Shot "edit-3-etiqueta" ($rs4.L - 20) ($rs4.T - 50) ([Math]::Min(900, $screen.Right - $rs4.L + 20)) 120

  $pad = $mover.FindFirst($TS::Descendants, (New-Object System.Windows.Automation.PropertyCondition($AE::NameProperty, "Padrão")))
  if ($pad) {
    $pr = $pad.Current.BoundingRectangle
    Click ([int]($pr.X + $pr.Width / 2)) ([int]($pr.Y + $pr.Height / 2))
    Start-Sleep -Milliseconds 500
    $rs5 = Rect $mover
    "Padrão: $moverName de volta em ($($rs5.L),$($rs5.T)) (inicial ($($rs.L),$($rs.T))): $(($rs5.L -eq $rs.L) -and ($rs5.T -eq $rs.T))"
    if ($rs5.L -ne $rs.L -or $rs5.T -ne $rs.T) { $ok = $false }
  } else { "pílula Padrão não encontrada"; $ok = $false }

  # Clicar num overlay estreito não pode alargá-lo (a etiqueta é mais larga que ele): o Delta antes e depois.
  $delta = Overlay $app.Id "delta"
  if ($delta) {
    $custom = New-Object System.Windows.Automation.PropertyCondition($AE::ControlTypeProperty, [System.Windows.Automation.ControlType]::Custom)
    $before = $delta.FindFirst($TS::Descendants, $custom).Current.BoundingRectangle
    $rd = Rect $delta
    Click ($rd.L + 40) ($rd.T + 60)
    Start-Sleep -Milliseconds 600
    $after = $delta.FindFirst($TS::Descendants, $custom).Current.BoundingRectangle
    "Delta ao selecionar: corpo $([int]$before.Width)x$([int]$before.Height) → $([int]$after.Width)x$([int]$after.Height) (não pode crescer): $(($after.Width -eq $before.Width) -and ($after.Height -eq $before.Height)) · $(Coords $delta)"
    if ($after.Width -ne $before.Width -or $after.Height -ne $before.Height) { $ok = $false }
    Shot "edit-4-delta" ($rd.L - 20) ($rd.T - 50) 700 260
  } else { "Delta não encontrado"; $ok = $false }

  if ($Cross) {
    # L.34: o Standings levado pelo mouse da tela dos overlays para a principal e de volta. Em cada ponta: a tela e a
    # escala da janela, o tamanho lógico (o físico ÷ a escala) igual ao de antes (2 px de folga do arredondamento), o
    # corpo a mesma distância do cursor (até 8 lógicos do encaixe, mais 1) e, na principal, um fundo do tamanho dela.
    # L.40: a tela dos overlays pode ficar de qualquer lado da principal (achada pelo tamanho no -Monitor, e o lado pela
    # posição: à esquerda, à direita, acima ou abaixo), e cada arrasto é medido (MeasuredDrag, a piscada).
    $primary = [System.Windows.Forms.Screen]::PrimaryScreen
    $cb = $chosen.Bounds; $pbx = $primary.Bounds
    $side = if ($cb.Right -eq $pbx.X) { "esquerda" } elseif ($cb.X -eq $pbx.Right) { "direita" } elseif ($cb.Bottom -eq $pbx.Y) { "acima" } elseif ($cb.Y -eq $pbx.Bottom) { "abaixo" } else { "" }
    $sideText = switch ($side) { "esquerda" { "à esquerda da principal" } "direita" { "à direita da principal" } "acima" { "acima da principal" } "abaixo" { "abaixo da principal" } default { "sem um lado encostado na principal" } }
    "-Cross: a tela dos overlays fica $sideText (a divisa é onde a escala troca)"
    function BodyById([string]$id) { @(Bodies $app.Id) | Where-Object { $_.Id -eq $id } | Select-Object -First 1 }
    function StandingsBody { BodyById "standings" }
    # A tela com a maior parte do corpo (PlacementMath.MonitorOfBody), a regra do app.
    function ScreenOfBody($b) {
      $best = $null; $bestArea = [long]0
      foreach ($sc in [System.Windows.Forms.Screen]::AllScreens) {
        $w = [Math]::Min($b.X + $b.W, $sc.Bounds.Right) - [Math]::Max($b.X, $sc.Bounds.X)
        $h = [Math]::Min($b.Y + $b.H, $sc.Bounds.Bottom) - [Math]::Max($b.Y, $sc.Bounds.Y)
        if ($w -gt 0 -and $h -gt 0 -and ([long]$w * $h) -gt $bestArea) { $best = $sc; $bestArea = [long]$w * $h }
      }
      $best
    }
    # O tamanho lógico que a etiqueta do modo edição mostra ("x · y · L×A · %").
    function LabelSize($el) { $t = Coords $el; if ($t -match '(\d+)×(\d+)') { [pscustomobject]@{ W = [int]$Matches[1]; H = [int]$Matches[2] } } else { $null } }
    # Os valores seguidos sem repetir (100 → 150 → 100), para o registro.
    function Chain($values) {
      $out = New-Object System.Collections.Generic.List[string]
      foreach ($v in $values) { if ($out.Count -eq 0 -or $out[$out.Count - 1] -ne $v) { $out.Add($v) } }
      $out -join " → "
    }
    # L.40, a piscada: um arrasto medido, num sentido só (do Standings, ou do overlay do $id). A cada passo do mouse,
    # a janela é amostrada a cada milissegundo por 30 ms (o retângulo e a escala que o Windows deu a ela,
    # GetDpiForWindow) e a etiqueta é lida (o tamanho lógico que o app mostra); antes de soltar, mais 400 ms; depois,
    # 1,5 s. Reprova:
    #   - a escala da janela trocando mais de uma vez (trocar e voltar é a piscada);
    #   - a altura da janela mudando mais de uma vez, ou no meio do arrasto (desde a L.40 a escala nova fica para o
    #     soltar; mudança é mais de 6 % ou 8 px entre duas amostras). A altura, e não a largura (rodada 4): a altura é
    #     (corpo + 48 lógicos de margem) vezes a escala em que o WPF desenha, porque a etiqueta fica dentro da margem de
    #     cima (Margin −28 nos 34) e não a aumenta; a largura é a maior entre o corpo e a etiqueta, mais 28, e a etiqueta
    #     cresce ao selecionar e muda com os dígitos de x e y e com as pílulas "Tela · N%" ao trocar de tela. Uma piscada
    #     de verdade é o WPF trocando de escala e voltando: a altura pula 1,5 vez e volta, duas mudanças ou uma com o
    #     botão apertado, e reprova do mesmo jeito;
    #   - o tamanho lógico da etiqueta mudando em alguma leitura (2 px mais 2 % de folga);
    #   - depois de soltar, a janela noutra escala que a da tela com a maior parte do corpo, ou com outro tamanho lógico.
    # As amostras vão para <S>\arrasto-<nome>.csv (ms, passo, apertado, janela e escala).
    function MeasuredDrag([string]$name, [int]$fromX, [int]$fromY, [int]$toX, [int]$toY, [int]$steps, [string]$id = "standings") {
      $el = Overlay $app.Id $id
      $hwnd = [IntPtr]$el.Current.NativeWindowHandle
      $start = BodyById $id
      $startScreen = ScreenOfBody $start
      $startZoom = ZoomAt ($startScreen.Bounds.X + 1) ($startScreen.Bounds.Y + 1)
      $clock = [Diagnostics.Stopwatch]::StartNew()
      $samples = New-Object 'System.Collections.Generic.List[Z44+Sample]'
      $labels = New-Object System.Collections.Generic.List[object]
      [Z44]::SetCursorPos($fromX, $fromY) | Out-Null; Start-Sleep -Milliseconds 200
      [Z44]::Watch($hwnd, 60, 0, $false, $clock, $samples)
      [Z44]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 150
      $first = $null
      try {
        # A etiqueta só aparece no selecionado, e o clique é que seleciona. Dentro do try: se a leitura falhar, o finally
        # solta o botão.
        $first = LabelSize $el
        for ($i = 1; $i -le $steps; $i++) {
          [Z44]::SetCursorPos($fromX + [int](($toX - $fromX) * $i / $steps), $fromY + [int](($toY - $fromY) * $i / $steps)) | Out-Null
          [Z44]::Watch($hwnd, 30, $i, $true, $clock, $samples)
          $read = LabelSize $el
          if ($read) { $labels.Add($read) }
        }
        [Z44]::Watch($hwnd, 400, $steps, $true, $clock, $samples)
      }
      finally { [Z44]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero) }
      [Z44]::Watch($hwnd, 1500, $steps + 1, $false, $clock, $samples)
      $read = LabelSize $el
      if ($read) { $labels.Add($read) }
      $csv = New-Object System.Collections.Generic.List[string]
      $csv.Add("ms,passo,apertado,x,y,largura,altura,escala")
      # (Não $s: no PowerShell é o mesmo nome do -S, a pasta das fotos.)
      foreach ($smp in $samples) { $csv.Add(("{0},{1},{2},{3},{4},{5},{6},{7}" -f $smp.Ms, $smp.Step, $(if ($smp.Down) { 1 } else { 0 }), $smp.L, $smp.T, $smp.W, $smp.H, [int][Math]::Round($smp.Dpi * 100 / 96))) }
      [IO.File]::WriteAllLines((Join-Path $S "arrasto-$name.csv"), [string[]]$csv, $utf8)

      $dpiChanges = 0; $jumps = 0; $jumpsDown = 0
      $changes = New-Object System.Collections.Generic.List[string]
      for ($k = 1; $k -lt $samples.Count; $k++) {
        $a = $samples[$k - 1]; $c = $samples[$k]
        $dpiChanged = $a.Dpi -ne $c.Dpi
        # Só a altura (rodada 4; o porquê no comentário acima): a largura carrega a etiqueta.
        $jumped = [Math]::Abs($a.H - $c.H) -gt [Math]::Max(8, 0.06 * $a.H)
        if ($dpiChanged) { $dpiChanges++ }
        if ($jumped) { $jumps++; if ($c.Down) { $jumpsDown++ } }
        if (($dpiChanged -or $jumped) -and $changes.Count -lt 30) {
          $changes.Add(("    {0} ms · passo {1} · {2} · janela {3}×{4} em ({5},{6}) · escala {7}%" -f $c.Ms, $c.Step, $(if ($c.Down) { "apertado" } else { "solto" }), $c.W, $c.H, $c.L, $c.T, [int][Math]::Round($c.Dpi * 100 / 96)))
        }
      }
      $scales = Chain @($samples | ForEach-Object { "$([int][Math]::Round($_.Dpi * 100 / 96))%" })
      $heights = Chain @($samples | ForEach-Object { "$($_.H)" })
      $widths = Chain @($samples | ForEach-Object { "$($_.W)" })
      $labelOk = $null -ne $first -and $labels.Count -gt 0
      if ($labelOk) {
        foreach ($l in $labels) { if ([Math]::Abs($l.W - $first.W) -gt (2 + 0.02 * $first.W) -or [Math]::Abs($l.H - $first.H) -gt (2 + 0.02 * $first.H)) { $labelOk = $false } }
      }
      $labelSeq = Chain @($labels | ForEach-Object { "$($_.W)×$($_.H)" })
      $end = BodyById $id
      $endScreen = ScreenOfBody $end
      $endZoom = ZoomAt ($endScreen.Bounds.X + 1) ($endScreen.Bounds.Y + 1)
      $last = $samples[$samples.Count - 1]
      $agree = [Math]::Abs($last.Dpi / 96.0 - $endZoom) -lt 0.01
      $sw = $start.W / $startZoom; $sh = $start.H / $startZoom; $ew = $end.W / $endZoom; $eh = $end.H / $endZoom
      $logicalSame = [Math]::Abs($sw - $ew) -le (2 + 0.02 * $sw) -and [Math]::Abs($sh - $eh) -le (2 + 0.02 * $sh)
      # O ponto parado ao soltar (rodada 4): o vão entre o cursor e o canto do corpo na última amostra com o botão
      # apertado (já com o encaixe, que mexe o corpo até 8 lógicos em relação ao mouse) e na última depois de soltar,
      # os dois pela janela menos a margem do modo edição (14 e 34 lógicos) na escala em que a janela desenhava: a do
      # começo antes (a escala fica para o soltar), a da tela do corpo depois. Com a escala trocada, o vão de depois tem
      # de ser o de antes vezes a escala nova ÷ a antiga (3 px de arredondamento); sem troca, o mesmo. Só vale quando o
      # app não teve de prender o corpo na área útil (solto no meio da tela, como os dois arrastos do -Cross); quem
      # confere é o Compare-Ends, e nos outros arrastos fica só no registro.
      $held = $null
      for ($k = $samples.Count - 1; $k -ge 0 -and $null -eq $held; $k--) { if ($samples[$k].Down) { $held = $samples[$k] } }
      $anchorOk = $false; $anchorText = "sem amostra com o botão apertado"
      if ($null -ne $held) {
        $relX = $toX - ($held.L + [int][Math]::Round(14 * $startZoom)); $relY = $toY - ($held.T + [int][Math]::Round(34 * $startZoom))
        $wantX = [int][Math]::Round($relX * $endZoom / $startZoom); $wantY = [int][Math]::Round($relY * $endZoom / $startZoom)
        $gotX = $toX - ($last.L + [int][Math]::Round(14 * $endZoom)); $gotY = $toY - ($last.T + [int][Math]::Round(34 * $endZoom))
        $anchorOk = [Math]::Abs($gotX - $wantX) -le 3 -and [Math]::Abs($gotY - $wantY) -le 3
        $anchorText = "o cursor a ($relX,$relY) do corpo ao soltar, a $([int][Math]::Round($startZoom * 100))% · depois ($gotX,$gotY), esperado ($wantX,$wantY) a $([int][Math]::Round($endZoom * 100))%: $anchorOk"
      }
      $passed = $dpiChanges -le 1 -and $jumps -le 1 -and $jumpsDown -eq 0 -and $labelOk -and $agree -and $logicalSame
      $lines = New-Object System.Collections.Generic.List[string]
      $lines.Add("  arrasto ${name}: $($samples.Count) amostras em $steps passos · $(if ($passed) { 'PASSOU' } else { 'FALHOU' })")
      $lines.Add("    escala da janela: $scales ($dpiChanges troca(s); no máximo 1) · altura da janela: $heights ($jumps mudança(s), $jumpsDown com o botão apertado; no máximo 1, ao soltar) · largura (com a etiqueta, só registro): $widths")
      $lines.Add("    etiqueta: $labelSeq em $($labels.Count) leituras (não pode mudar): $labelOk · depois de soltar: janela a $([int][Math]::Round($last.Dpi * 100 / 96))%, a tela do corpo a $([int][Math]::Round($endZoom * 100))%: $agree · lógico $([int][Math]::Round($sw))×$([int][Math]::Round($sh)) → $([int][Math]::Round($ew))×$([int][Math]::Round($eh)): $logicalSame")
      $lines.Add("    ponto parado: $anchorText")
      if (-not $passed) { foreach ($line in $changes) { $lines.Add($line) } }
      [pscustomobject]@{ Lines = $lines; Ok = $passed; AnchorOk = $anchorOk }
    }
    function Drag([int]$fromX, [int]$fromY, [int]$toX, [int]$toY) {
      [Z44]::SetCursorPos($fromX, $fromY) | Out-Null; Start-Sleep -Milliseconds 200
      [Z44]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 150
      try {
        for ($i = 1; $i -le 30; $i++) { [Z44]::SetCursorPos($fromX + [int](($toX - $fromX) * $i / 30), $fromY + [int](($toY - $fromY) * $i / 30)) | Out-Null; Start-Sleep -Milliseconds 30 }
        Start-Sleep -Milliseconds 400
      }
      finally { [Z44]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 600 }
    }
    # Devolve as linhas do registro e o resultado separados: na 1ª rodada a 125 % (2026-11-27) a função devolvia as linhas
    # junto com o verdadeiro/falso, o "if (-not (Compare-Ends …))" recebia uma lista (sempre verdadeira) e nem as linhas
    # saíam nem a conferência valia. O tamanho lógico com folga de 2 px mais 2 % (o conteúdo medido de novo noutra
    # escala muda uns pixels; o mesmo do game-screen.ps1). O corpo no cursor (L.40): a escala nova vem ao soltar, e o corpo
    # muda de tamanho em volta do ponto que o mouse segura. Até a rodada 4, o vão esperado era o de quando o mouse pegou,
    # vezes a escala nova ÷ a antiga, com 8 lógicos de folga do encaixe: no teste a 150 % (2026-11-28, o "de volta") o
    # encaixe deixou o corpo 11 px mais perto do mouse antes de soltar (o vão de 37 virou 26), a escala nova multiplicou o
    # 26 por 1,5 (39, e não os 56 de 37 × 1,5), e a folga de 13 não cobria. Agora vale o ponto parado medido ao soltar, já
    # com o encaixe (o AnchorOk do MeasuredDrag, em $drag); o vão desde o pegar fica só no registro.
    function Compare-Ends($label, $before, $after, [int]$cursorX, [int]$cursorY, [int]$offsetX, [int]$offsetY, [double]$offsetZoom, $screenOfAfter, $drag) {
      $bw = $before.W / $before.Zoom; $bh = $before.H / $before.Zoom; $aw = $after.W / $after.Zoom; $ah = $after.H / $after.Zoom
      $logicalSame = [Math]::Abs($bw - $aw) -le (2 + 0.02 * $bw) -and [Math]::Abs($bh - $ah) -le (2 + 0.02 * $bh)
      $wantX = [int][Math]::Round($offsetX * $after.Zoom / $offsetZoom); $wantY = [int][Math]::Round($offsetY * $after.Zoom / $offsetZoom)
      $follows = [bool]$drag.AnchorOk
      $onScreen = $after.X -ge $screenOfAfter.Bounds.X -and $after.X -lt $screenOfAfter.Bounds.Right -and $after.Y -ge $screenOfAfter.Bounds.Y -and $after.Y -lt $screenOfAfter.Bounds.Bottom
      $zoomOk = [Math]::Abs($after.Zoom - (ZoomAt ($screenOfAfter.Bounds.X + 1) ($screenOfAfter.Bounds.Y + 1))) -lt 0.01
      $lines = @(
        "  ${label}: $(BodyLine $after)",
        "    na tela certa: $onScreen · janela na escala dela: $zoomOk · tamanho lógico $([int][Math]::Round($bw))×$([int][Math]::Round($bh)) → $([int][Math]::Round($aw))×$([int][Math]::Round($ah)): $logicalSame · corpo a ($($cursorX - $after.X),$($cursorY - $after.Y)) do cursor (desde o pegar, sem o encaixe, seriam ($wantX,$wantY)) · o ponto sob o mouse ao soltar continua sob ele: $follows")
      [pscustomobject]@{ Lines = $lines; Ok = ($onScreen -and $zoomOk -and $logicalSame -and $follows) }
    }
    $b1 = StandingsBody
    if (-not $b1) { "-Cross: Standings não encontrado"; $ok = $false }
    else {
      "-Cross: o Standings da tela dos overlays ($([int][Math]::Round($b1.Zoom * 100))%) para a principal ($([int][Math]::Round((ZoomAt ($primary.Bounds.X + 1) ($primary.Bounds.Y + 1)) * 100))%) e de volta"
      "  antes: $(BodyLine $b1)"
      # Pega o corpo 40×40 lógicos para dentro do canto e leva o cursor para o meio da área útil da principal.
      $grabX = $b1.X + [int](40 * $b1.Zoom); $grabY = $b1.Y + [int](40 * $b1.Zoom)
      $offX = $grabX - $b1.X; $offY = $grabY - $b1.Y
      $pw = $primary.WorkingArea
      $dropX = [int]($pw.X + $pw.Width / 2); $dropY = [int]($pw.Y + $pw.Height / 2)
      $m = MeasuredDrag "para-a-principal" $grabX $grabY $dropX $dropY 30
      $m.Lines
      if (-not $m.Ok) { $ok = $false }
      $b2 = StandingsBody
      if (-not $b2) { "  na principal: Standings sumiu"; $ok = $false }
      else {
        $cmp = Compare-Ends "na principal" $b1 $b2 $dropX $dropY $offX $offY $b1.Zoom $primary $m
        $cmp.Lines
        if (-not $cmp.Ok) { $ok = $false }
        $back = @(BackdropOn $primary.Bounds)
        if ($back.Count -eq 1) {
          $fits = BackdropFits $back[0] $primary.Bounds
          "    fundo da principal: $(BackdropText $back[0] $primary.Bounds) · do tamanho da tela: $fits"
          if (-not $fits) { $ok = $false }
        } else { "    fundo da principal: $($back.Count) janelas (esperado 1, criado ao soltar)"; $ok = $false }
        Shot "edit-5-na-principal" ([Math]::Max($primary.Bounds.X, $b2.X - 60)) ([Math]::Max($primary.Bounds.Y, $b2.Y - 80)) ([Math]::Min(1400, $primary.Bounds.Right - [Math]::Max($primary.Bounds.X, $b2.X - 60))) ([Math]::Min(800, $primary.Bounds.Bottom - [Math]::Max($primary.Bounds.Y, $b2.Y - 80)))
        # De volta: pega no mesmo ponto do corpo (o cursor ficou nele) e leva ao ponto em que pegou da primeira vez.
        $m = MeasuredDrag "de-volta" $dropX $dropY $grabX $grabY 30
        $m.Lines
        if (-not $m.Ok) { $ok = $false }
        $b3 = StandingsBody
        if (-not $b3) { "  de volta: Standings sumiu"; $ok = $false }
        else {
          $cmp = Compare-Ends "de volta" $b1 $b3 $grabX $grabY ($dropX - $b2.X) ($dropY - $b2.Y) $b2.Zoom $chosen $m
          $cmp.Lines
          if (-not $cmp.Ok) { $ok = $false }
          $sameSize = [Math]::Abs($b3.W - $b1.W) -le 2 -and [Math]::Abs($b3.H - $b1.H) -le 2
          "    mesmo tamanho físico de antes: $sameSize ($($b1.W)×$($b1.H) → $($b3.W)×$($b3.H))"
          if (-not $sameSize) { $ok = $false }
          Shot "edit-6-de-volta" $screen.X $screen.Y $screen.Width $screen.Height
          $horizontal = $side -eq "esquerda" -or $side -eq "direita"
          # A faixa comum das duas áreas úteis ao longo da divisa (na vertical, com a tela ao lado; na horizontal, acima ou
          # abaixo), onde o Standings atravessa sem sair de nenhuma das duas.
          $cw = $chosen.WorkingArea
          if ($horizontal) { $bandA = [Math]::Max($cw.Y, $pw.Y); $bandB = [Math]::Min($cw.Bottom, $pw.Bottom) }
          else { $bandA = [Math]::Max($cw.X, $pw.X); $bandB = [Math]::Min($cw.Right, $pw.Right) }
          $across = if ($horizontal) { $b3.H } else { $b3.W }
          # A divisa e o sentido da principal (+1: a principal fica do lado das coordenadas maiores).
          $divide = switch ($side) { "esquerda" { $cb.Right } "direita" { $cb.X } "acima" { $cb.Bottom } "abaixo" { $cb.Y } default { 0 } }
          $toPrimary = if ($side -eq "esquerda" -or $side -eq "acima") { 1 } else { -1 }
          if (-not $side) {
            "  divisa: a tela dos overlays não encosta na principal por um lado inteiro; a varredura e o passo sobre a divisa não conferiram nada"
            $ok = $false
          } elseif ($bandB - $bandA -lt $across + 40) {
            "  divisa: a faixa comum das duas telas ao longo da divisa ($($bandB - $bandA) px) é menor que o Standings ($across px); a varredura e o passo sobre a divisa não conferiram nada"
            $ok = $false
          } else {
            # L.40, a varredura da divisa: é onde a tela escalada à esquerda ou acima piscava (a janela trocava de escala,
            # crescia a partir do canto em direção à divisa, a maior parte dela voltava para a outra tela e a escala trocava
            # de novo). O Standings vai para perto da divisa, 20 px antes dela, do lado da tela dos overlays, no meio da faixa
            # comum (sem medir: não atravessa), atravessa devagar (uns 12 px por passo) até ficar inteiro na principal, 20 px
            # depois da divisa, e volta até ficar inteiro na tela dos overlays. Pego pelo meio; cada sentido é medido à parte.
            $bandPos = $bandA + [int](($bandB - $bandA - $across) / 2)
            $along = if ($horizontal) { $b3.W } else { $b3.H }
            $near = if ($toPrimary -gt 0) { $divide - 20 - $along } else { $divide + 20 }
            $nx = if ($horizontal) { $near } else { $bandPos }; $ny = if ($horizontal) { $bandPos } else { $near }
            $gx = $b3.X + [int]($b3.W / 2); $gy = $b3.Y + [int]($b3.H / 2)
            Drag $gx $gy ($gx + $nx - $b3.X) ($gy + $ny - $b3.Y)
            foreach ($way in @("para-a-principal", "para-a-tela-dos-overlays")) {
              $bs = StandingsBody
              $along = if ($horizontal) { $bs.W } else { $bs.H }
              $pos = if ($horizontal) { $bs.X } else { $bs.Y }
              $intoPrimary = $way -eq "para-a-principal"
              $endPos = if ($intoPrimary -eq ($toPrimary -gt 0)) { $divide + 20 } else { $divide - 20 - $along }
              $travel = $endPos - $pos
              $steps = [Math]::Max(40, [Math]::Min(150, [int]([Math]::Abs($travel) / 12)))
              $gx = $bs.X + [int]($bs.W / 2); $gy = $bs.Y + [int]($bs.H / 2)
              $tx = if ($horizontal) { $gx + $travel } else { $gx }; $ty = if ($horizontal) { $gy } else { $gy + $travel }
              "  varredura da divisa, $(if ($intoPrimary) { 'para a principal' } else { 'para a tela dos overlays' }): de $(BodyLine $bs) por $travel px"
              $m = MeasuredDrag "divisa-$way" $gx $gy $tx $ty $steps
              $m.Lines
              if (-not $m.Ok) { $ok = $false }
            }
            $b3 = StandingsBody
            "  depois da varredura: $(BodyLine $b3)"
            Shot "edit-7-divisa" ([Math]::Min($cb.X, $pbx.X)) ([Math]::Min($cb.Y, $pbx.Y)) ([Math]::Max($cb.Right, $pbx.Right) - [Math]::Min($cb.X, $pbx.X)) ([Math]::Max($cb.Bottom, $pbx.Bottom) - [Math]::Min($cb.Y, $pbx.Y))

            # Um pouco sobre a divisa (L.34): o Standings com 20 pixels na principal e o resto na tela dos overlays continua
            # contado nela, a da maior parte (PlacementMath.MonitorOfBody): a etiqueta mede a partir da área útil dela, a
            # janela fica na escala dela e, ao sair do modo edição, a posição é salva nela. No 1º teste a 150 % (2026-11-27)
            # a etiqueta dizia "x 2540" (medida na principal) e a posição foi salva na principal. Desde a L.40, de qualquer
            # lado da principal.
            $along = if ($horizontal) { $b3.W } else { $b3.H }
            $into = if ($toPrimary -gt 0) { $divide + 20 - $along } else { $divide - 20 }
            $fromX = $b3.X + [int](40 * $b3.Zoom); $fromY = $b3.Y + [int](40 * $b3.Zoom)
            $dx = if ($horizontal) { $into - $b3.X } else { 0 }; $dy = if ($horizontal) { 0 } else { $into - $b3.Y }
            $m = MeasuredDrag "sobre-a-divisa" $fromX $fromY ($fromX + $dx) ($fromY + $dy) 30
            $m.Lines
            if (-not $m.Ok) { $ok = $false }
            $b4 = StandingsBody
            $label = Coords $std
            $axisName = if ($horizontal) { "x" } else { "y" }
            $labelPos = if ($label -match "$axisName\s*(-?\d+)") { [int]$Matches[1] } else { $null }
            $outside = if ($horizontal) { if ($toPrimary -gt 0) { $b4.X + $b4.W - $divide } else { $divide - $b4.X } } else { if ($toPrimary -gt 0) { $b4.Y + $b4.H - $divide } else { $divide - $b4.Y } }
            $zoomOk = [Math]::Abs($b4.Zoom - $screenZoom) -lt 0.01
            $wantPos = if ($horizontal) { [int][Math]::Round(($b4.X - $cw.X) / $screenZoom) } else { [int][Math]::Round(($b4.Y - $cw.Y) / $screenZoom) }
            $labelOk = $null -ne $labelPos -and [Math]::Abs($labelPos - $wantPos) -le 1
            "  sobre a divisa: $(BodyLine $b4) · $outside px na principal · etiqueta '$label' ($axisName esperado $wantPos) · na escala da tela dos overlays: $zoomOk · etiqueta medida nela: $labelOk"
            if ($outside -le 0) { "    o Standings não passou da divisa (o encaixe o segurou?); o passo não conferiu nada"; $ok = $false }
            if (-not $zoomOk -or -not $labelOk) { $ok = $false }
            $straddled = $true

            # 2ª rodada da revisão da L.40 (B1): um overlay estreito com a etiqueta mais larga que ele (o Delta) encaixado na
            # borda direita da tela da esquerda, com a etiqueta passando para a da direita: o corpo fica numa tela e a maior
            # parte da janela na outra, e o Windows vê a janela na escala da outra. Levado depois para dentro da outra tela, o
            # Windows não manda aviso nenhum; antes da correção, o overlay ficava na escala de onde saiu (a 100 % numa tela a
            # 150 %, com a 1920 à direita). A etiqueta passa para a direita do corpo: o passo vale com a tela dos overlays à
            # esquerda ou à direita da principal. Tem de terminar na escala da tela da direita, com o mesmo tamanho lógico.
            if (-not $horizontal) { "  Delta na borda: com a tela dos overlays $sideText, a etiqueta não passa da divisa; passo não conferido" }
            else {
              $leftScreen = if ($side -eq "esquerda") { $chosen } else { $primary }
              $rightScreen = if ($side -eq "esquerda") { $primary } else { $chosen }
              $dl = BodyById "delta"
              if (-not $dl) { "  Delta na borda: Delta não encontrado"; $ok = $false }
              else {
                # 1) Para a tela da esquerda, 400 px antes da divisa, no meio da faixa comum (sem medir).
                $dlBand = $bandA + [int](($bandB - $bandA - $dl.H) / 2)
                $gx = $dl.X + [int]($dl.W / 2); $gy = $dl.Y + [int]($dl.H / 2)
                Drag $gx $gy ($gx + ($divide - 400 - $dl.W) - $dl.X) ($gy + $dlBand - $dl.Y)
                # 2) Encaixado na borda: a borda direita do corpo levada a 3 px da divisa (a atração da borda da área útil a
                #    puxa até ela).
                $dl = BodyById "delta"
                $gx = $dl.X + [int]($dl.W / 2); $gy = $dl.Y + [int]($dl.H / 2)
                Drag $gx $gy ($gx + ($divide - 3) - ($dl.X + $dl.W)) $gy
                $dl = BodyById "delta"
                $deltaWin = [IntPtr](Overlay $app.Id "delta").Current.NativeWindowHandle
                $winZoom = [Z44]::GetDpiForWindow($deltaWin) / 96.0
                $bodyScreen = ScreenOfBody $dl
                $bodyZoom = ZoomAt ($bodyScreen.Bounds.X + 1) ($bodyScreen.Bounds.Y + 1)
                $formed = $bodyScreen.DeviceName -eq $leftScreen.DeviceName -and [Math]::Abs($winZoom - $bodyZoom) -gt 0.01
                "  Delta na borda: $(BodyLine $dl) · borda direita a $($divide - ($dl.X + $dl.W)) px da divisa · corpo numa tela a $([int][Math]::Round($bodyZoom * 100))% · o Windows vê a janela a $([int][Math]::Round($winZoom * 100))%: $(if ($formed) { 'o corpo numa tela e a janela na outra (o caso do B1)' } else { 'o caso do B1 não se formou' })"
                if (-not $formed) { "    sem o caso formado, o passo não confere a correção (a etiqueta não passou da divisa?)"; $ok = $false }
                else {
                  # 3) Para dentro da tela da direita, 300 px depois da divisa, medido.
                  $gx = $dl.X + [int]($dl.W / 2); $gy = $dl.Y + [int]($dl.H / 2)
                  $m = MeasuredDrag "delta-para-dentro" $gx $gy ($gx + ($divide + 300) - $dl.X) $gy 40 "delta"
                  $m.Lines
                  if (-not $m.Ok) { $ok = $false }
                  # A prova é a escala em que o app desenha, e não o GetDpiForWindow: no caso do B1 o Windows já via a
                  # janela na escala da tela da direita antes da correção, e só o tamanho mostrava o overlay preso na escala
                  # de onde saiu. O tamanho lógico do corpo na borda (pela escala da tela dele) e dentro da tela da direita
                  # (pela escala dela) tem de ser o mesmo, com 2 px mais 2 % de folga.
                  $edgeW = $dl.W / $bodyZoom; $edgeH = $dl.H / $bodyZoom
                  $dl = BodyById "delta"
                  $rightZoom = ZoomAt ($rightScreen.Bounds.X + 1) ($rightScreen.Bounds.Y + 1)
                  $winZoom = [Z44]::GetDpiForWindow($deltaWin) / 96.0
                  $inRight = (ScreenOfBody $dl).DeviceName -eq $rightScreen.DeviceName
                  $insideW = $dl.W / $rightZoom; $insideH = $dl.H / $rightZoom
                  $sameLogical = [Math]::Abs($edgeW - $insideW) -le (2 + 0.02 * $edgeW) -and [Math]::Abs($edgeH - $insideH) -le (2 + 0.02 * $edgeH)
                  $scaleOk = $inRight -and $sameLogical
                  "    Delta dentro da tela da direita: $(BodyLine $dl) · na tela da direita: $inRight · lógico $([int][Math]::Round($edgeW))×$([int][Math]::Round($edgeH)) na borda → $([int][Math]::Round($insideW))×$([int][Math]::Round($insideH)) dentro, a tela a $([int][Math]::Round($rightZoom * 100))% (o Windows vê a janela a $([int][Math]::Round($winZoom * 100))%, que sozinho não prova nada) · corpo na escala da tela da direita: $scaleOk"
                  if (-not $scaleOk) { $ok = $false }
                }
              }
            }
          }
        }
      }
    }
  }

  Hotkey @(0x11, 0x10) 0x45  # sai do modo edição
  Start-Sleep -Seconds 2
  $placement = (Get-Content (Join-Path $d "profiles\Padrão.json") -Raw | ConvertFrom-Json).overlays.standings.placement
  "perfil salvo: monitor $($placement.monitorDevice) id=$(if ($placement.monitorId) { 'sim' } else { 'nulo' }) rel=($([Math]::Round($placement.relX, 3)),$([Math]::Round($placement.relY, 3)))"
  # Com -Monitor, o Standings termina na tela dos overlays (no "Padrão", de volta do -Cross ou sobre a divisa, com a
  # maior parte nela): a posição tem de ser salva nela (L.34).
  if ($Monitor) {
    $savedOk = $placement.monitorDevice -eq $chosen.DeviceName
    "  salvo na tela dos overlays ($($chosen.DeviceName))$(if ($straddled) { ', com o Standings sobre a divisa' }): $savedOk"
    if (-not $savedOk) { $ok = $false }
  }
  "--- log:"; Get-Content (Join-Path $d "logs\*.log") -Encoding UTF8 | Select-String "edição|salvas|ERR|WRN|FTL" | ForEach-Object { $_.Line -replace '^\S+ ', '' }
  "RESULTADO: $(if ($ok) { 'OK' } else { 'FALHOU' })"
}
finally {
  if (-not $app.HasExited) { $app.Kill(); $app.WaitForExit(5000) | Out-Null }
  Start-Sleep -Milliseconds 500
  Remove-Item -Recurse -Force $d -ErrorAction SilentlyContinue
}
