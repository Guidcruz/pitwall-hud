param([string]$Root = "", [string]$S = (Join-Path $env:TEMP "pitwall-qa-shots"), [string]$Case = "all")
# Casos especiais e combustível na tela (L.6, parte 3; docs/11 §Bandeira amarela, §Corridas de equipe, §Desconexão e
# falhas; docs/04 §3; docs/05 §5.1), com o tools/SdkSimulator na memória -sim e só com as opções que ele já tem
# (--caution, --team, --pause, o combustível inicial e a velocidade). Um app por caso, cada um numa pasta de dados
# temporária nova, apagada no fim; o simulador sai do ar no fim de cada caso. -Case (padrão all, todos em sequência;
# special e fuel rodam o grupo):
#   caution            amarela/safety car da sessão 560 a 1060 s (--caution, 10×): a média do Combustível é 2,84 L/v
#                      antes, a "Última volta" sob amarela é 1,70 e a média continua 2,84 (não "estimado") depois de
#                      duas voltas verdes; fotos do Combustível, do Standings e da Sessão antes, durante e depois.
#   team               corrida de equipe (--team, 10×) com a coluna Piloto em "Os dois": "PitWall Racing · … Almeida" no
#                      Standings; na volta 3 o simulador troca o piloto e o Standings e o Relative passam a "… Teixeira".
#   pause              jogo travado (--pause 520:25, 10×): sem dados, "Aguardando o jogo…" e os overlays somem; depois de
#                      10 s o app procura o jogo de novo (log); quando os dados voltam, conecta, os overlays voltam e a
#                      média do Combustível continua a mesma, sem "estimado" (o histórico da sessão fica guardado).
#   reconnect          jogo fechado e aberto de novo: o simulador 1 termina (fim da simulação: a memória diz
#                      "desconectado"), o app mostra "Aguardando o jogo…" e esconde os overlays; depois que o app solta a
#                      memória (log "procurando o jogo de novo"), o simulador 2 abre e o app conecta de novo.
#   fuel-low           combustível baixo (12 L, 5×): a faixa "ENTRE NO BOX NESTA VOLTA · … voltas no tanque" aparece
#                      no Combustível; foto.
#   fuel-planner       sem licença nenhuma (tudo grátis desde o GR-020): uma corrida inteira a 20× até a bandeirada
#                      (2700 s de sessão) salva o consumo (log "Consumo salvo: Ferrari 296 GT3 …" e
#                      data\fuel-history.json); o simulador fecha, um novo abre em tempo real e, na volta de apresentação,
#                      o Combustível mostra o PLANEJADOR com "1 corrida" e "Largar com"; depois da largada, o planejador
#                      some. (O antigo fuel-planner-free, que conferia a versão gratuita sem planejador, saiu no GR-020.2.)
# Fora do roteiro (o simulador não tem a opção; L.6 parte 3, nota no diário): treino → corrida (a sessão do simulador
# é sempre corrida), a marca de reabastecimento (o carro do jogador nunca para no box), o Inputs e o Radar escondidos
# quando outro piloto da equipe está ao volante (o simulador não tira o jogador do carro) e a "parada sob SC custa ~X s"
# do docs/11 (não existe no app).
# Travas: aborta com o iRacing, o PitWall HUD, o SdkSimulator ou o FakeUpdateServer abertos, no começo e antes de cada
# caso (e de cada simulador); recusa a pasta de dados real em qualquer parâmetro e num PITWALL_DATA_DIR do terminal; só
# o build Debug; PITWALL_SDK_SUFFIX=-sim no app e no simulador (conferido no ambiente dos dois processos);
# PITWALL_UPDATE_URL na porta 1, conferido no ambiente do app antes de abrir,
# com a porta 1 fechada. O roteiro não clica em nada (só lê a tela).
# Não usa o mouse nem o teclado: só lê a tela (UI Automation e Win32) e tira fotos. Nenhuma foto com uma caixa #32770
# do app aberta. Fotos, a saída do simulador e as linhas do log do app vão para $S (especiais-<caso>-*); no fim, um
# PASSOU ou FALHOU por passo e o RESULTADO (FALHOU sem nenhum passo).
# Rodar: powershell -NoProfile -ExecutionPolicy Bypass -File tools\qa\special-cases.ps1 [-Case caution] [-S <pasta das fotos>]
# A versão atual do perfil (Profile.CurrentSchemaVersion; o OverlayPacksTests confere): numa versão antiga, a migração
# mudaria os padrões de fábrica (a v4 liga a conta do Combustível).
$profileSchema = 5
if (-not $Root) { $Root = Split-Path -Parent (Split-Path -Parent $PSScriptRoot) }
# Aborto antes de qualquer caso: o motivo e um RESULTADO de FALHOU, para quem lê só o fim do log (run-all).
function PreAbort([string]$why) { $why; "RESULTADO: FALHOU (pré-checagem: $why)" }
$groups = [ordered]@{
  special = @("caution", "team", "pause", "reconnect")
  fuel    = @("fuel-low", "fuel-planner")
}
$allCases = @($groups.Values | ForEach-Object { $_ })
$todo = @(if ($Case -eq "all") { $allCases } elseif ($groups.Contains($Case)) { $groups[$Case] } elseif ($allCases -contains $Case) { $Case })
if ($todo.Count -eq 0) { PreAbort "caso desconhecido: $Case (use all, $(@($groups.Keys) -join ', ') ou um destes: $($allCases -join ', '))"; return }
if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { PreAbort "iRacing aberto: abortado"; return }
foreach ($proc in @("PitWallHUD", "SdkSimulator", "FakeUpdateServer")) {
  if (Get-Process -Name $proc -ErrorAction SilentlyContinue) { PreAbort "$proc já aberto: feche-o antes"; return }
}

# --- Travas de pasta e de servidor --------------------------------------------------------------------------------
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
foreach ($given in @($Root, $S, $env:PITWALL_DATA_DIR)) {
  if (IsRealData $given) { PreAbort "pasta de dados real (ou caminho que não dá para resolver): abortado ($given)"; return }
}
$DeadUrl = "http://127.0.0.1:1/"
if ($env:PITWALL_UPDATE_URL -and $env:PITWALL_UPDATE_URL -cne ($DeadUrl + "releases")) { PreAbort "PITWALL_UPDATE_URL fora do permitido neste terminal ($env:PITWALL_UPDATE_URL): abortado"; return }

# Só o build Debug.
$appExe = Join-Path $Root "src\PitWall.App\bin\Debug\net10.0-windows\PitWallHUD.exe"
$simExe = Join-Path $Root "tools\SdkSimulator\bin\Debug\net10.0-windows\SdkSimulator.exe"
$exes = @($appExe, $simExe)
foreach ($exe in $exes) {
  if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { PreAbort "falta $exe (rode dotnet build PitWallHUD.sln, em Debug): abortado"; return }
}

function PortOpen([int]$port) {
  $client = New-Object Net.Sockets.TcpClient
  try { $client.Connect("127.0.0.1", $port); return $true } catch { return $false } finally { $client.Close() }
}
if (PortOpen 1) { PreAbort "a porta 1 respondeu: o servidor 'fora do ar' não vale: abortado"; return }

$sac = (Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Control\CI\Policy" -ErrorAction SilentlyContinue).VerifiedAndReputablePolicyState
$sacText = switch ($sac) { 0 { "desligado" } 1 { "LIGADO (DLL recém-compilada pode ser barrada)" } 2 { "avaliação" } default { "desconhecido" } }

# --- Textos da interface, do .resx neutro (pt-BR; o app abre em Português) -----------------------------------------
[xml]$resx = [IO.File]::ReadAllText((Join-Path $Root "src\PitWall.UI\Localization\Strings.resx"), [Text.Encoding]::UTF8)
$T = @{}
foreach ($d in $resx.root.data) { $T[[string]$d.name] = [string]$d.value }
$needed = @("App.Name", "Nav.About", "Game.Connected", "Game.Waiting", "Fuel.Stat.Average", "Fuel.Stat.LastLap",
  "Fuel.Sub.Estimated", "Fuel.BoxNowLaps", "Fuel.Plan.Title", "Fuel.Plan.OneRace", "Fuel.Plan.Start")
$missing = @($needed | Where-Object { -not $T.ContainsKey($_) })
if ($missing.Count -gt 0) { PreAbort "textos não encontrados no Strings.resx: $($missing -join ', '): abortado"; return }

New-Item -ItemType Directory -Force $S | Out-Null
Add-Type -AssemblyName System.Drawing, System.Windows.Forms, UIAutomationClient, UIAutomationTypes
$q67 = @'
using System; using System.Collections.Generic; using System.Diagnostics; using System.IO; using System.Runtime.InteropServices;
using System.Text; using System.Threading;

public static class Q67Win {
 [DllImport("user32.dll")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
 [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
 [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
 [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr h, uint msg, IntPtr w, IntPtr l);
 public delegate bool EnumProc(IntPtr h, IntPtr l);
 [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
 [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
 [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
 [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
 // Janelas de primeiro nível do processo (as escondidas também: um overlay escondido continua existindo).
 public static IntPtr[] TopWindows(uint pid) {
  var list = new List<IntPtr>();
  EnumWindows(delegate (IntPtr h, IntPtr l) { uint p; GetWindowThreadProcessId(h, out p); if (p == pid) list.Add(h); return true; }, IntPtr.Zero);
  return list.ToArray(); }
 public static string ClassOf(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, s.Capacity); return s.ToString(); }
 public static string TitleOf(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, s.Capacity); return s.ToString(); }
 [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; } }

// O simulador sem janela, só com PITWALL_SDK_SUFFIX=-sim no ambiente dele, e a saída (stdout e stderr) num arquivo,
// linha a linha: o roteiro lê o "t=…s" para saber o tempo de sessão. O arquivo fecha quando o processo termina.
public static class Q67Proc {
 public static Process Start(string exe, string args, string logPath) {
  var psi = new ProcessStartInfo(exe, args);
  psi.UseShellExecute = false; psi.CreateNoWindow = true;
  psi.WorkingDirectory = Path.GetDirectoryName(exe);
  psi.RedirectStandardOutput = true; psi.RedirectStandardError = true;
  psi.StandardOutputEncoding = Encoding.UTF8; psi.StandardErrorEncoding = Encoding.UTF8;
  psi.EnvironmentVariables["PITWALL_SDK_SUFFIX"] = "-sim";
  var stream = new FileStream(logPath, FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete);
  var writer = new StreamWriter(stream, new UTF8Encoding(false));
  writer.AutoFlush = true;
  object gate = new object();
  bool closed = false;
  var p = new Process();
  p.StartInfo = psi;
  DataReceivedEventHandler h = delegate (object s, DataReceivedEventArgs e) { if (e.Data != null) lock (gate) { if (!closed) writer.WriteLine(e.Data); } };
  p.OutputDataReceived += h; p.ErrorDataReceived += h;
  p.Start();
  p.BeginOutputReadLine(); p.BeginErrorReadLine();
  var t = new Thread(delegate () { try { p.WaitForExit(); } catch { } lock (gate) { closed = true; writer.Dispose(); } });
  t.IsBackground = true; t.Start();
  return p; }
 public static string SuffixOf(Process p) { return p.StartInfo.EnvironmentVariables["PITWALL_SDK_SUFFIX"]; } }
'@
Add-Type -TypeDefinition $q67
[Q67Win]::SetProcessDpiAwarenessContext([IntPtr](-4)) | Out-Null
$AE = [System.Windows.Automation.AutomationElement]; $TS = [System.Windows.Automation.TreeScope]
$CT = [System.Windows.Automation.ControlType]; $Walker = [System.Windows.Automation.TreeWalker]::ControlViewWalker
$utf8 = New-Object System.Text.UTF8Encoding($false)
$overlayIds = @("standings", "relative", "inputs", "fuel", "session", "delta", "radar", "map", "sectors")
# Os overlays ligados em todos os casos (com as três sessões): Standings, Relative, Combustível e Sessão.
$shownIds = @("standings", "relative", "fuel", "session")

# --- Registro ------------------------------------------------------------------------------------------------------
$script:results = New-Object System.Collections.Generic.List[string]
$script:caseName = ""
function Say([string]$text) { Write-Host $text }
function Step([string]$what, [bool]$ok, [string]$detail = "") {
  $line = "{0} · {1} · {2}{3}" -f $(if ($ok) { "PASSOU" } else { "FALHOU" }), $script:caseName, $what, $(if ($detail) { " ($detail)" } else { "" })
  $script:results.Add($line); Say $line
}
function ReadShared([string]$path) {
  if (-not $path -or -not (Test-Path -LiteralPath $path)) { return @() }
  $fs = [IO.File]::Open($path, 'Open', 'Read', 'ReadWrite')
  try { $reader = New-Object IO.StreamReader($fs, [Text.Encoding]::UTF8); return @($reader.ReadToEnd() -split "`r?`n" | Where-Object { $_ }) }
  finally { $fs.Dispose() }
}
function AppLog {
  $dir = Join-Path $script:data "logs"
  if (-not (Test-Path -LiteralPath $dir)) { return @() }
  foreach ($file in Get-ChildItem -LiteralPath $dir -Filter *.log) { ReadShared $file.FullName }
}
function AppHas([string]$pattern) { @(AppLog | Where-Object { $_ -match $pattern }).Count -gt 0 }
function AppCount([string]$pattern) { @(AppLog | Where-Object { $_ -match $pattern }).Count }
function AppLine([string]$pattern) { @(AppLog | Where-Object { $_ -match $pattern }) | Select-Object -Last 1 }
function AppErrors { @(AppLog | Where-Object { $_ -match "\[ERR\]|\[FTL\]" }) }

# --- Arquivos de teste (só na pasta temporária do caso) --------------------------------------------------------------
# Português, atualização automática DESLIGADA, sem lembrete de apoio, janela principal aberta e não minimizada.
$settingsJson = '{ "schemaVersion": 2, "onboardingDone": true, "language": "Portuguese", "windowSize": "Medium", "activeProfile": "Padrão", "startup": { "startWithWindows": false, "startMinimized": false, "closeToTray": false }, "updates": { "auto": false, "channel": "Stable" }, "notifications": { "updates": false, "supportReminder": false, "backupCreated": false }, "backup": { "auto": false } }'
function ProfileJson([string]$extra = "") {
  $ov = ($overlayIds | ForEach-Object { $on = if ($shownIds -contains $_) { "true" } else { "false" }; """$_"": { ""enabled"": $on, ""showIn"": ""Practice, Qualify, Race"", ""scale"": 1.0, ""opacityOverride"": null, ""placement"": null }" }) -join ", "
  '{ "schemaVersion": ' + $profileSchema + ', "name": "Padrão", "overlays": { ' + $ov + ' }' + $(if ($extra) { ", " + $extra } else { "" }) + ' }'
}

# O ambiente do app: pasta temporária, atualizações na porta 1, memória do simulador. Conferido antes de abrir.
function Assert-AppEnv([string]$what) {
  $envs = $script:psi.EnvironmentVariables
  if ($envs["PITWALL_DATA_DIR"] -cne $script:data -or (IsRealData $envs["PITWALL_DATA_DIR"])) { throw "ABORTADO antes de '$what': PITWALL_DATA_DIR do app é '$($envs["PITWALL_DATA_DIR"])'" }
  if ($envs["PITWALL_UPDATE_URL"] -cne ($DeadUrl + "releases")) { throw "ABORTADO antes de '$what': PITWALL_UPDATE_URL do app é '$($envs["PITWALL_UPDATE_URL"])'" }
  if ($envs["PITWALL_SDK_SUFFIX"] -cne "-sim") { throw "ABORTADO antes de '$what': PITWALL_SDK_SUFFIX do app é '$($envs["PITWALL_SDK_SUFFIX"])'" }
  if (PortOpen 1) { throw "ABORTADO antes de '$what': a porta 1 respondeu" }
}

# --- O simulador -----------------------------------------------------------------------------------------------------
# Um de cada vez, só na memória -sim, sem janela; a saída vai para work\sim-<n>.log (e para $S no fim do caso).
function Start-Sim([string]$simArgs) {
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { throw "iRacing aberto: o simulador não abre" }
  if (Get-Process -Name "SdkSimulator" -ErrorAction SilentlyContinue) { throw "SdkSimulator já aberto: o simulador não abre" }
  $script:simN++
  $script:simLog = Join-Path $script:work ("sim-{0}.log" -f $script:simN)
  $p = [Q67Proc]::Start($simExe, $simArgs, $script:simLog)
  if ([Q67Proc]::SuffixOf($p) -cne "-sim") { $p.Kill(); throw "ABORTADO: o simulador abriu sem PITWALL_SDK_SUFFIX=-sim" }
  $script:sim = $p
  $script:sims.Add($p)
  Say "simulador $($script:simN): SdkSimulator $simArgs (PITWALL_SDK_SUFFIX=-sim)"
  return (WaitFor { (SimHas "Simulando o SDK") -or $p.HasExited } 8000) -and -not $p.HasExited
}
function SimLines { ReadShared $script:simLog }
function SimHas([string]$pattern) { @(SimLines | Where-Object { $_ -match $pattern }).Count -gt 0 }
# O tempo de sessão que o simulador escreveu por último ("t=450s", a cada 5 s de relógio).
function SimTime {
  $last = @(SimLines | Where-Object { $_ -match '^t=(\d+)s' }) | Select-Object -Last 1
  if ($last -and $last -match '^t=(\d+)s') { return [int]$Matches[1] }
  return -1
}
function WaitSim([int]$sessionSec, [int]$TimeoutMs) {
  $ok = WaitFor { (SimTime) -ge $sessionSec -or ($script:sim -and $script:sim.HasExited) } $TimeoutMs
  $ok -and (SimTime) -ge $sessionSec
}

# --- UI Automation e janelas ---------------------------------------------------------------------------------------
# A cada volta da espera (e no WaitSim, que usa esta), o iRacing: se ele abrir no meio de um caso, o caso para (throw,
# pego pelo Run-Case, que fecha o app e o simulador). A espera entre um caso e outro usa -NoGameCheck: ali quem confere
# é o laço dos casos, sem perder o resumo.
function WaitFor([scriptblock]$Until, [int]$TimeoutMs = 10000, [switch]$NoGameCheck) {
  $sw = [Diagnostics.Stopwatch]::StartNew()
  do {
    if (-not $NoGameCheck -and (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue)) { throw "iRacing aberto no meio do caso: parado" }
    try { if (& $Until) { return $true } } catch { }
    Start-Sleep -Milliseconds 250
  } while ($sw.ElapsedMilliseconds -lt $TimeoutMs)
  return $false
}
function Cond($prop, $value) { New-Object System.Windows.Automation.PropertyCondition($prop, $value) }
function Shown($el) {
  try { $r = $el.Current.BoundingRectangle; return ((-not $r.IsEmpty) -and $r.Width -gt 0 -and $r.Height -gt 0) } catch { return $false }
}
function Named($scope, [string]$name) { @($scope.FindAll($TS::Descendants, (Cond $AE::NameProperty $name)) | Where-Object { Shown $_ }) }
function HasText($scope, [string]$text) { @(Named $scope $text).Count -gt 0 }
function Matching($scope, [string]$pattern) {
  @($scope.FindAll($TS::Descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { (Shown $_) -and $_.Current.Name -match $pattern } | ForEach-Object { $_.Current.Name })
}
function HasMatch($scope, [string]$pattern) { @(Matching $scope $pattern).Count -gt 0 }
# Um texto do .resx com {0}, {1}… vira um padrão: os valores dados entram literais, os outros casam com qualquer coisa.
function FormatPattern([string]$template, [hashtable]$known = @{}) {
  $parts = [regex]::Split($template, '(\{\d+\})')
  $out = foreach ($part in $parts) {
    if ($part -match '^\{(\d+)\}$') { $i = [int]$Matches[1]; if ($known.ContainsKey($i)) { [regex]::Escape([string]$known[$i]) } else { '.*' } }
    else { [regex]::Escape($part) }
  }
  '^' + ($out -join '') + '$'
}
function Ancestor($el, $type, [int]$levels) {
  $p = $el
  for ($i = 0; $i -le $levels -and $p; $i++) {
    if ($p.Current.ControlType.Id -eq $type.Id) { return $p }
    $p = $Walker.GetParent($p)
  }
  return $null
}
function RadioFor($win, [string]$text) {
  foreach ($el in @(Named $win $text)) { $r = Ancestor $el $CT::RadioButton 6; if ($r) { return $r } }
  return $null
}
function AppWindows { $AE::RootElement.FindAll($TS::Children, (Cond $AE::ProcessIdProperty $script:app.Id)) }
function MainWindow {
  $script:mainWin = $null
  WaitFor { $script:mainWin = AppWindows | Where-Object { $_.Current.Name -eq $T["App.Name"] -and $null -ne (RadioFor $_ $T["Nav.About"]) } | Select-Object -First 1; $null -ne $script:mainWin } 30000 | Out-Null
  $script:mainWin
}
function Connected { HasMatch $script:mainWin (FormatPattern $T["Game.Connected"]) }
function Waiting { HasText $script:mainWin $T["Game.Waiting"] }
# A janela de um overlay pelo título (o id), visível ou não (Win32).
function OverlayHandle([string]$id) {
  if (-not $script:app -or $script:app.HasExited) { return $null }
  @([Q67Win]::TopWindows([uint32]$script:app.Id) | Where-Object { [Q67Win]::TitleOf($_) -ceq $id }) | Select-Object -First 1
}
function OverlayVisible([string]$id) { $h = OverlayHandle $id; return ($null -ne $h -and [Q67Win]::IsWindowVisible($h)) }
function VisibleOverlays { @($shownIds | Where-Object { OverlayVisible $_ }) }
# Os textos visíveis de um overlay (elementos Text do UI Automation).
function OverlayTexts([string]$id) {
  if (-not (OverlayVisible $id)) { return @() }
  $el = $AE::FromHandle([IntPtr](OverlayHandle $id))
  @($el.FindAll($TS::Descendants, (Cond $AE::ControlTypeProperty $CT::Text)) | Where-Object { Shown $_ })
}
function OverlayHas([string]$id, [string]$pattern) { @(OverlayTexts $id | Where-Object { $_.Current.Name -match $pattern }).Count -gt 0 }
function OverlayDump([string]$id) { (@(OverlayTexts $id | ForEach-Object { $_.Current.Name } | Where-Object { $_ }) -join " | ") }
# Uma estatística da grade do Combustível: o rótulo ("Média") e, embaixo dele na mesma coluna, o valor e a linha menor.
function FuelStat([string]$labelKey) {
  $els = @(OverlayTexts "fuel")
  $label = $els | Where-Object { $_.Current.Name -ceq $T[$labelKey] } | Select-Object -First 1
  if (-not $label) { return [pscustomobject]@{ Found = $false; Value = ""; Sub = "" } }
  $lr = $label.Current.BoundingRectangle
  $below = @($els | Where-Object { $r = $_.Current.BoundingRectangle; [Math]::Abs($r.X - $lr.X) -le 4 -and $r.Y -ge ($lr.Y + $lr.Height - 2) } | Sort-Object { $_.Current.BoundingRectangle.Y })
  [pscustomobject]@{ Found = $true; Value = $(if ($below.Count -ge 1) { $below[0].Current.Name } else { "" }); Sub = $(if ($below.Count -ge 2) { $below[1].Current.Name } else { "" }) }
}
# A média do Combustível em 2,84 L/v (o consumo do simulador com bandeira verde), sem "estimado".
function AverageIs284 {
  $st = FuelStat "Fuel.Stat.Average"
  $st.Found -and $st.Value -match '^2,84' -and $st.Sub -notmatch [regex]::Escape($T["Fuel.Sub.Estimated"])
}
function AverageText { $st = FuelStat "Fuel.Stat.Average"; if ($st.Found) { "Média '$($st.Value)' · '$($st.Sub)'" } else { "Média não encontrada; Combustível: $(OverlayDump 'fuel')" } }

# --- Caixas do Windows e fotos ---------------------------------------------------------------------------------------
function DialogHandles {
  if (-not $script:app -or $script:app.HasExited) { return @() }
  @([Q67Win]::TopWindows([uint32]$script:app.Id) | Where-Object { [Q67Win]::IsWindowVisible($_) -and [Q67Win]::ClassOf($_) -eq "#32770" })
}
function UiaDialog {
  if (-not $script:app -or $script:app.HasExited) { return $null }
  $d = AppWindows | Where-Object { $_.Current.ClassName -eq "#32770" } | Select-Object -First 1
  if ($d) { return $d }
  if ($script:mainWin) {
    $d = @($script:mainWin.FindAll($TS::Descendants, (Cond $AE::ClassNameProperty "#32770"))) | Select-Object -First 1
    if ($d) { return $d }
  }
  return $null
}
function Hwnd($el) {
  if (-not $el) { return [IntPtr]::Zero }
  try { $raw = $el.Current.NativeWindowHandle } catch { return [IntPtr]::Zero }
  if (-not $raw) { return [IntPtr]::Zero }
  return [IntPtr]$raw
}
function DialogState {
  try {
    if (@(DialogHandles).Count -gt 0) { return "aberta" }
    if ($null -ne (UiaDialog)) { return "aberta" }
    return "fechada"
  }
  catch { return "desconhecido" }
}
function CloseDialog {
  $handles = @(DialogHandles)
  $hu = Hwnd (UiaDialog)
  if ($hu -ne [IntPtr]::Zero) { $handles += $hu }
  foreach ($h in $handles) {
    if (-not $h) { continue }
    Say "  caixa do Windows aberta: título '$([Q67Win]::TitleOf([IntPtr]$h))'; fechando (WM_CLOSE)"
    [Q67Win]::PostMessage([IntPtr]$h, 0x0010, [IntPtr]::Zero, [IntPtr]::Zero) | Out-Null
  }
  WaitFor { (DialogState) -eq "fechada" } 5000 | Out-Null
}
$script:shotN = 0
function ShotHandle([IntPtr]$h, [string]$slug) {
  $state = DialogState
  if ($state -ne "fechada") { Say "foto pulada (caixa do Windows: $state): $slug"; return }
  if ($h -eq [IntPtr]::Zero -or -not [Q67Win]::IsWindowVisible($h)) { Say "foto pulada (janela escondida): $slug"; return }
  $script:shotN++
  $r = New-Object Q67Win+RECT; [Q67Win]::GetWindowRect($h, [ref]$r) | Out-Null
  $w = $r.R - $r.L; $hh = $r.B - $r.T
  if ($w -le 0 -or $hh -le 0) { Say "foto pulada (recorte vazio): $slug"; return }
  $file = Join-Path $S ("especiais-{0}-{1:00}-{2}.png" -f $script:caseName, $script:shotN, $slug)
  $bmp = New-Object System.Drawing.Bitmap $w, $hh; $g = [System.Drawing.Graphics]::FromImage($bmp)
  $g.CopyFromScreen($r.L, $r.T, 0, 0, $bmp.Size); $bmp.Save($file); $g.Dispose(); $bmp.Dispose()
  Say "foto: $file"
}
# Os overlays ficam "sempre por cima"; a janela principal vai para cima só durante a foto dela.
function ShotOverlays([string]$slug, [string[]]$ids = $shownIds) {
  foreach ($id in $ids) { $h = OverlayHandle $id; if ($h) { ShotHandle ([IntPtr]$h) "$id-$slug" } }
}
function ShotMain([string]$slug) {
  $h = Hwnd $script:mainWin
  if ($h -eq [IntPtr]::Zero) { Say "foto pulada (janela principal sem HWND): $slug"; return }
  [Q67Win]::SetWindowPos($h, [IntPtr](-1), 0, 0, 0, 0, 0x13) | Out-Null  # HWND_TOPMOST, sem mover, sem ativar
  try { Start-Sleep -Milliseconds 400; ShotHandle $h "janela-$slug" }
  finally { [Q67Win]::SetWindowPos($h, [IntPtr](-2), 0, 0, 0, 0, 0x13) | Out-Null }  # HWND_NOTOPMOST
}

# --- Um caso: pasta nova, app, simulador(es), passos, registro e limpeza ---------------------------------------------
# $opt: ProfileExtra (campos a mais no perfil).
function Run-Case([string]$name, [hashtable]$opt, [scriptblock]$body) {
  $script:caseName = $name; $script:shotN = 0; $script:app = $null; $script:psi = $null; $script:mainWin = $null
  $script:sim = $null; $script:simN = 0; $script:simLog = $null
  $script:sims = New-Object System.Collections.Generic.List[System.Diagnostics.Process]
  $script:tmp = Join-Path $env:TEMP ("pitwall-especiais-" + [Guid]::NewGuid().ToString("N"))
  $script:data = Join-Path $script:tmp "data"; $script:work = Join-Path $script:tmp "work"
  Say ""; Say "=== $name · pasta $script:tmp"
  try {
    # De novo antes de cada app: o jogo pode ter sido aberto durante os casos anteriores.
    if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { throw "iRacing aberto: abortado antes de abrir o app" }
    foreach ($proc in @("PitWallHUD", "SdkSimulator", "FakeUpdateServer")) { if (Get-Process -Name $proc -ErrorAction SilentlyContinue) { throw "$proc aberto: abortado antes de abrir o app" } }
    if ((IsRealData $script:tmp) -or (IsRealData $script:data)) { throw "a pasta temporária cai na pasta de dados real" }
    New-Item -ItemType Directory -Force (Join-Path $script:data "profiles"), $script:work | Out-Null
    [IO.File]::WriteAllText((Join-Path $script:data "settings.json"), $settingsJson, $utf8)
    [IO.File]::WriteAllText((Join-Path $script:data "profiles\Padrão.json"), (ProfileJson ([string]$opt["ProfileExtra"])), $utf8)

    $psi = New-Object System.Diagnostics.ProcessStartInfo $appExe
    $psi.UseShellExecute = $false; $psi.WorkingDirectory = Split-Path -Parent $appExe
    $psi.EnvironmentVariables["PITWALL_DATA_DIR"] = $script:data
    $psi.EnvironmentVariables["PITWALL_UPDATE_URL"] = $DeadUrl + "releases"
    $psi.EnvironmentVariables["PITWALL_SDK_SUFFIX"] = "-sim"
    $script:psi = $psi
    Assert-AppEnv "abrir o app"
    $script:app = [Diagnostics.Process]::Start($psi)
    $win = MainWindow
    if (-not $win) {
      $state = if ($script:app.HasExited) { "o app fechou (código $($script:app.ExitCode)): confira o Smart App Control e o log de eventos" } else { "o app continua aberto" }
      Step "janela principal" $false "não apareceu em 30 s; $state"
      return
    }
    Step "app aberto na pasta temporária" (WaitFor { @(AppLog).Count -gt 0 } 5000)
    Step "status '$($T['Game.Waiting'])' antes do simulador" (WaitFor { Waiting } 8000)
    & $body
    if ((DialogState) -ne "fechada") { CloseDialog; Step "nenhuma caixa do Windows aberta no fim" $false }
    $errs = @(AppErrors)
    Step "log sem [ERR] nem [FTL]" ($errs.Count -eq 0) ($errs -join " | ")
  }
  catch { Step "roteiro interrompido" $false $_.Exception.Message }
  finally {
    if ($script:app -and -not $script:app.HasExited) { $script:app.Kill(); $script:app.WaitForExit(5000) | Out-Null }
    foreach ($p in $script:sims) { if (-not $p.HasExited) { $p.Kill(); $p.WaitForExit(5000) | Out-Null } }
    for ($n = 1; $n -le $script:simN; $n++) {
      $src = Join-Path $script:work ("sim-{0}.log" -f $n)
      $lines = [string[]]@(ReadShared $src)
      [IO.File]::WriteAllLines((Join-Path $S ("especiais-{0}-simulador-{1}.log" -f $name, $n)), $lines, $utf8)
      Say "--- simulador $n ($($lines.Count) linhas; a última: $(@($lines) | Select-Object -Last 1))"
    }
    $appLines = [string[]]@(AppLog | Where-Object { $_ -match "SDK|jogo|Consumo|Conector|\[ERR\]|\[WRN\]|\[FTL\]" })
    Say "--- app:"
    foreach ($line in $appLines) { Say "app: $($line -replace '^\S+ ', '')" }
    [IO.File]::WriteAllLines((Join-Path $S "especiais-$name-app.log"), $appLines, $utf8)
    Start-Sleep -Milliseconds 800
    Remove-Item -LiteralPath $script:tmp -Recurse -Force -ErrorAction SilentlyContinue
    if (Test-Path -LiteralPath $script:tmp) { Say "AVISO: a pasta temporária ficou: $script:tmp" }
  }
}
# O simulador no ar e o app conectado, com os overlays ligados à vista.
function SimUp([string]$simArgs) {
  Step "simulador no ar ($simArgs)" (Start-Sim $simArgs) "$(@(SimLines) | Select-Object -Last 1)"
  Step "status conectado no topo ('$($T['Game.Connected'] -f '…', '…')')" (WaitFor { Connected } 20000)
  Step "overlays ligados à vista ($($shownIds -join ', '))" (WaitFor { @(VisibleOverlays).Count -eq $shownIds.Count } 10000) "à vista: $(@(VisibleOverlays) -join ', ')"
}

# --- Casos especiais -----------------------------------------------------------------------------------------------
$bodyCaution = {
  SimUp "200 10 85 --caution 560-1060"
  Step "sessão 460 s (duas voltas verdes)" (WaitSim 460 70000) "t=$(SimTime)"
  Step "antes da amarela: média 2,84 sem 'estimado'" (WaitFor { AverageIs284 } 8000) (AverageText)
  ShotOverlays "1-antes-da-amarela"
  Step "sessão 700 s (sob amarela)" (WaitSim 700 40000) "t=$(SimTime)"
  $lastLap = { $st = FuelStat "Fuel.Stat.LastLap"; $st.Found -and $st.Value -match '^1,70' }
  Step "sob amarela: 'Última volta' 1,70 (o simulador gasta menos)" (WaitFor $lastLap 8000) "Última volta '$((FuelStat 'Fuel.Stat.LastLap').Value)'"
  ShotOverlays "2-sob-amarela"
  Step "sessão 1400 s (duas voltas verdes depois da amarela)" (WaitSim 1400 90000) "t=$(SimTime)"
  Step "depois da amarela: média continua 2,84, sem 'estimado'" (WaitFor { AverageIs284 } 8000) (AverageText)
  ShotOverlays "3-depois-da-amarela"
}

# Coluna Piloto em "Os dois" (equipe · piloto), no Standings; o Relative segue o Standings.
$teamProfile = '"standings": { "teamName": "Both" }'
$bodyTeam = {
  SimUp "120 10 85 --team"
  Step "Standings: 'PitWall Racing · … Almeida' (equipe e piloto)" (WaitFor { OverlayHas "standings" 'PitWall Racing · .*Almeida' } 20000) (OverlayDump "standings")
  ShotOverlays "1-antes-da-troca" @("standings", "relative")
  Step "o simulador troca o piloto na volta 3" (WaitFor { SimHas "troca de piloto" } 70000) "t=$(SimTime)"
  Step "Standings: 'PitWall Racing · … Teixeira' depois da troca" (WaitFor { OverlayHas "standings" 'PitWall Racing · .*Teixeira' } 15000) (OverlayDump "standings")
  Step "Relative: '… Teixeira' depois da troca" (WaitFor { OverlayHas "relative" 'Teixeira' } 10000) (OverlayDump "relative")
  Step "o Combustível continua à vista na troca" (OverlayVisible "fuel")
  ShotOverlays "2-depois-da-troca" @("standings", "relative", "fuel")
}

$bodyPause = {
  SimUp "150 10 85 --pause 520:25"
  Step "sessão 460 s (duas voltas verdes)" (WaitSim 460 70000) "t=$(SimTime)"
  Step "antes da pausa: média 2,84 sem 'estimado'" (WaitFor { AverageIs284 } 8000) (AverageText)
  ShotOverlays "1-antes-da-pausa"
  $reopenBefore = AppCount "procurando o jogo de novo"
  Step "o simulador para de publicar (pausa)" (WaitFor { SimHas "pausa de" } 30000)
  Step "jogo travado: '$($T['Game.Waiting'])'" (WaitFor { Waiting } 8000)
  Step "jogo travado: os overlays somem" (WaitFor { @(VisibleOverlays).Count -eq 0 } 5000) "à vista: $(@(VisibleOverlays) -join ', ')"
  ShotMain "2-aguardando"
  Step "log: 'Sem dados há … s; procurando o jogo de novo'" (WaitFor { (AppCount "procurando o jogo de novo") -gt $reopenBefore } 20000)
  Step "o simulador volta a publicar" (WaitFor { SimHas "^de volta" } 30000)
  Step "conectado de novo" (WaitFor { Connected } 20000)
  Step "os overlays voltam" (WaitFor { @(VisibleOverlays).Count -eq $shownIds.Count } 10000) "à vista: $(@(VisibleOverlays) -join ', ')"
  Step "log: memória do SDK aberta de novo" ((AppCount "Memória do SDK aberta") -ge 2)
  Step "depois da pausa: média continua 2,84, sem 'estimado' (histórico guardado)" (WaitFor { AverageIs284 } 8000) (AverageText)
  ShotOverlays "3-depois-da-pausa"
}

$bodyReconnect = {
  SimUp "55 10 85"
  Say "antes de fechar: $(AverageText)"
  ShotOverlays "1-conectado"
  $reopenBefore = AppCount "procurando o jogo de novo"
  Step "o simulador 1 termina (fim da simulação)" (WaitFor { $script:sim.HasExited } 75000) "$(@(SimLines) | Select-Object -Last 1)"
  Step "jogo fechado: '$($T['Game.Waiting'])'" (WaitFor { Waiting } 8000)
  Step "jogo fechado: os overlays somem" (WaitFor { @(VisibleOverlays).Count -eq 0 } 5000) "à vista: $(@(VisibleOverlays) -join ', ')"
  ShotMain "2-jogo-fechado"
  # O simulador novo cria a memória -sim de novo: só depois que o app soltou a antiga.
  Step "log: o app solta a memória e procura o jogo de novo" (WaitFor { (AppCount "procurando o jogo de novo") -gt $reopenBefore } 20000)
  Start-Sleep -Seconds 2
  SimUp "60 10 85"
  Step "log: memória do SDK aberta de novo" ((AppCount "Memória do SDK aberta") -ge 2)
  ShotOverlays "3-reconectado"
}

# --- Combustível ---------------------------------------------------------------------------------------------------
$bodyFuelLow = {
  SimUp "200 5 12"
  $band = FormatPattern $T["Fuel.BoxNowLaps"]
  Step "faixa '$($T['Fuel.BoxNowLaps'] -f '…')'" (WaitFor { OverlayHas "fuel" $band } 180000) "t=$(SimTime) · Combustível: $(OverlayDump 'fuel')"
  ShotOverlays "faixa-entre-no-box" @("fuel")
}

# A corrida inteira a 20× (bandeirada aos 2700 s de sessão, ~135 s de relógio), depois um simulador novo em tempo real
# para a volta de apresentação (os primeiros 30 s de sessão).
$historyFile = { Join-Path $script:data "data\fuel-history.json" }
$bodyFuelPlanner = {
  SimUp "165 20 85"
  Step "bandeirada: log 'Consumo salvo: Ferrari 296 GT3 …'" (WaitFor { AppHas "Consumo salvo: Ferrari 296 GT3" } 190000) "$(AppLine 'Consumo salvo') · t=$(SimTime)"
  Step "consumo salvo a 2,84 L/v" (AppHas "Consumo salvo: Ferrari 296 GT3 .*: 2[.,]84 L/v")
  Step "data\fuel-history.json gravado" (Test-Path -LiteralPath (& $historyFile))
  $reopenBefore = AppCount "procurando o jogo de novo"
  Step "o simulador 1 termina" (WaitFor { $script:sim.HasExited } 45000)
  Step "log: o app procura o jogo de novo" (WaitFor { (AppCount "procurando o jogo de novo") -gt $reopenBefore } 25000)
  Start-Sleep -Seconds 2
  SimUp "45 1 85"
  Step "apresentação: '$($T['Fuel.Plan.Title'])' no Combustível" (WaitFor { OverlayHas "fuel" ('^' + [regex]::Escape($T["Fuel.Plan.Title"]) + '$') } 15000) (OverlayDump "fuel")
  Step "planejador com '$($T['Fuel.Plan.OneRace'])' e '$($T['Fuel.Plan.Start'])'" ((OverlayHas "fuel" ('^' + [regex]::Escape($T["Fuel.Plan.OneRace"]) + '$')) -and (OverlayHas "fuel" ('^' + [regex]::Escape($T["Fuel.Plan.Start"]) + '$'))) (OverlayDump "fuel")
  ShotOverlays "planejador" @("fuel")
  Step "depois da largada, o planejador some" (WaitFor { -not (OverlayHas "fuel" ('^' + [regex]::Escape($T["Fuel.Plan.Title"]) + '$')) } 40000) "t=$(SimTime)"
  ShotOverlays "depois-da-largada" @("fuel")
}
# --- Execução ------------------------------------------------------------------------------------------------------
Say "Casos especiais e combustível · build Debug · Smart App Control: $sacText · fotos e registros em $S"
Say "Casos: $($todo -join ', ')"
foreach ($c in $todo) {
  if (Get-Process -Name "iRacingSim64DX11" -ErrorAction SilentlyContinue) { Say "iRacing aberto: parando antes do caso $c"; $script:results.Add("FALHOU · $c · iRacing aberto: caso não rodado"); break }
  switch ($c) {
    "caution" { Run-Case $c @{} $bodyCaution }
    "team" { Run-Case $c @{ ProfileExtra = $teamProfile } $bodyTeam }
    "pause" { Run-Case $c @{} $bodyPause }
    "reconnect" { Run-Case $c @{} $bodyReconnect }
    "fuel-low" { Run-Case $c @{} $bodyFuelLow }
    "fuel-planner" { Run-Case $c @{} $bodyFuelPlanner }
    default { $script:results.Add("FALHOU · '$c' · caso desconhecido: não rodou"); Say "caso desconhecido: '$c'" }
  }
  # Nada fica aberto entre um caso e outro.
  if (-not (WaitFor { -not (Get-Process -Name "PitWallHUD", "SdkSimulator" -ErrorAction SilentlyContinue) } 10000 -NoGameCheck)) {
    Say "AVISO: ainda há PitWallHUD ou SdkSimulator aberto; parando aqui"
    $script:results.Add("FALHOU · $c · processo ainda aberto; casos seguintes não rodaram"); break
  }
}
$fails = @($script:results | Where-Object { $_ -like "FALHOU*" })
Say ""; Say "=== resumo"
foreach ($line in $script:results) { Say $line }
# Nenhum passo rodado não é sucesso (em 2026-11-15 um erro de nome fez o roteiro da parte 1 pular todos os casos).
$verdict = if ($script:results.Count -eq 0) { "FALHOU (nenhum passo rodou)" } elseif ($fails.Count -eq 0) { "OK" } else { "FALHOU ($($fails.Count))" }
Say ("RESULTADO: {0} · {1} passos · fotos e registros em {2}" -f $verdict, $script:results.Count, $S)
